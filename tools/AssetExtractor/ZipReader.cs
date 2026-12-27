using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using ZstdSharp;

namespace OptimizerGL.AssetExtractor;

public sealed class ZipEntryInfo
{
    public string Name;
    public int Method;
    public int Flags;
    public uint Crc32;
    public long CompressedSize;
    public long UncompressedSize;
    public long LocalHeaderOffset;
}

public sealed class ZipReader : IDisposable
{
    private const uint EndOfCentralDirectorySignature = 0x06054b50;
    private const uint CentralDirectorySignature = 0x02014b50;
    private const uint LocalHeaderSignature = 0x04034b50;
    private static readonly uint[] Crc32Table = BuildCrc32Table();
    private readonly FileStream stream;
    private readonly string path;
    private readonly List<ZipEntryInfo> entries = new();
    private readonly Decompressor zstd = new();

    public IReadOnlyList<ZipEntryInfo> Entries => entries;

    public ZipReader(string archivePath)
    {
        path = archivePath;
        stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 1024);
        ReadCentralDirectory();
    }

    public byte[] ReadEntry(ZipEntryInfo entry)
    {
        if (entry.UncompressedSize < 0 || entry.UncompressedSize > int.MaxValue)
        {
            throw new InvalidDataException($"entrada demasiado grande: {entry.Name}");
        }

        stream.Position = entry.LocalHeaderOffset;
        byte[] header = new byte[30];
        ReadExact(stream, header, 0, header.Length);
        if (BinaryPrimitives.ReadUInt32LittleEndian(header) != LocalHeaderSignature)
        {
            throw new InvalidDataException($"cabecera local inválida en {entry.Name}");
        }

        int nameLength = BinaryPrimitives.ReadUInt16LittleEndian(header.AsSpan(26));
        int extraLength = BinaryPrimitives.ReadUInt16LittleEndian(header.AsSpan(28));
        long dataOffset = entry.LocalHeaderOffset + 30 + nameLength + extraLength;
        if (entry.CompressedSize < 0 || entry.CompressedSize > int.MaxValue)
        {
            throw new InvalidDataException($"entrada comprimida demasiado grande: {entry.Name}");
        }

        byte[] compressed = new byte[entry.CompressedSize];
        stream.Position = dataOffset;
        ReadExact(stream, compressed, 0, compressed.Length);

        if (entry.Method == 0)
        {
            if (compressed.Length != entry.UncompressedSize)
            {
                throw new InvalidDataException($"tamaño almacenado inválido en {entry.Name}");
            }
            VerifyCrc(entry, compressed);
            return compressed;
        }

        if (entry.Method == 8)
        {
            using var input = new MemoryStream(compressed, writable: false);
            using var deflate = new DeflateStream(input, CompressionMode.Decompress);
            byte[] result = new byte[entry.UncompressedSize];
            ReadExact(deflate, result, 0, result.Length);
            VerifyCrc(entry, result);
            return result;
        }

        if (entry.Method == 93)
        {
            byte[] result = new byte[entry.UncompressedSize];
            Span<byte> unpacked = zstd.Unwrap(new ReadOnlySpan<byte>(compressed), (int)entry.UncompressedSize);
            if (unpacked.Length != result.Length)
            {
                throw new InvalidDataException($"tamaño zstd inválido en {entry.Name}");
            }
            unpacked.CopyTo(result);
            VerifyCrc(entry, result);
            return result;
        }

        throw new NotSupportedException($"método de compresión ZIP no soportado ({entry.Method}) en {entry.Name}");
    }

    public void Dispose()
    {
        stream.Dispose();
        zstd.Dispose();
    }

    public static bool IsSafeRelativePath(string pathValue)
    {
        if (string.IsNullOrWhiteSpace(pathValue) || pathValue.Contains('\0'))
        {
            return false;
        }
        string normalized = pathValue.Replace('\\', '/');
        if (normalized.StartsWith("/", StringComparison.Ordinal))
        {
            return false;
        }
        if (normalized.Length >= 2 && normalized[1] == ':')
        {
            return false;
        }
        foreach (string segment in normalized.Split('/'))
        {
            if (segment.Length == 0 || segment == "." || segment == "..")
            {
                return false;
            }
        }
        return true;
    }

    private static void VerifyCrc(ZipEntryInfo entry, byte[] data)
    {
        uint actual = ComputeCrc32(data);
        if (actual != entry.Crc32)
        {
            throw new InvalidDataException($"CRC32 inválido en {entry.Name}: esperado 0x{entry.Crc32:X8}, real 0x{actual:X8}");
        }
    }

    private static uint ComputeCrc32(byte[] data)
    {
        uint crc = 0xFFFFFFFFu;
        for (int i = 0; i < data.Length; i++)
        {
            crc = Crc32Table[(crc ^ data[i]) & 0xFF] ^ (crc >> 8);
        }
        return ~crc;
    }

    private static uint[] BuildCrc32Table()
    {
        var table = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            uint value = i;
            for (int bit = 0; bit < 8; bit++)
            {
                value = (value & 1) != 0 ? 0xEDB88320u ^ (value >> 1) : value >> 1;
            }
            table[i] = value;
        }
        return table;
    }

    private void ReadCentralDirectory()
    {
        long length = stream.Length;
        if (length < 22)
        {
            throw new InvalidDataException($"archivo ZIP demasiado corto: {path}");
        }

        int tailLength = (int)Math.Min(length, 65557);
        byte[] tail = new byte[tailLength];
        stream.Position = length - tailLength;
        ReadExact(stream, tail, 0, tail.Length);
        int eocdInTail = -1;
        for (int i = tail.Length - 22; i >= 0; i--)
        {
            if (BinaryPrimitives.ReadUInt32LittleEndian(tail.AsSpan(i)) == EndOfCentralDirectorySignature)
            {
                eocdInTail = i;
                break;
            }
        }
        if (eocdInTail < 0)
        {
            throw new InvalidDataException($"no se encontró el directorio central ZIP: {path}");
        }

        ReadOnlySpan<byte> eocd = tail.AsSpan(eocdInTail);
        int diskNumber = BinaryPrimitives.ReadUInt16LittleEndian(eocd.Slice(4));
        int centralDisk = BinaryPrimitives.ReadUInt16LittleEndian(eocd.Slice(6));
        int diskEntries = BinaryPrimitives.ReadUInt16LittleEndian(eocd.Slice(8));
        int totalEntries = BinaryPrimitives.ReadUInt16LittleEndian(eocd.Slice(10));
        uint centralSize = BinaryPrimitives.ReadUInt32LittleEndian(eocd.Slice(12));
        uint centralOffset = BinaryPrimitives.ReadUInt32LittleEndian(eocd.Slice(16));
        if (diskNumber != 0 || centralDisk != 0 || diskEntries != totalEntries || totalEntries == 0xFFFF || centralSize == 0xFFFFFFFF || centralOffset == 0xFFFFFFFF)
        {
            throw new NotSupportedException($"ZIP64 o multivolumen no soportado: {path}");
        }

        stream.Position = centralOffset;
        byte[] fixedHeader = new byte[46];
        for (int index = 0; index < totalEntries; index++)
        {
            ReadExact(stream, fixedHeader, 0, fixedHeader.Length);
            if (BinaryPrimitives.ReadUInt32LittleEndian(fixedHeader) != CentralDirectorySignature)
            {
                throw new InvalidDataException($"entrada de directorio central inválida en {path}");
            }

            int flags = BinaryPrimitives.ReadUInt16LittleEndian(fixedHeader.AsSpan(8));
            int method = BinaryPrimitives.ReadUInt16LittleEndian(fixedHeader.AsSpan(10));
            uint crc = BinaryPrimitives.ReadUInt32LittleEndian(fixedHeader.AsSpan(16));
            uint compressedSize = BinaryPrimitives.ReadUInt32LittleEndian(fixedHeader.AsSpan(20));
            uint uncompressedSize = BinaryPrimitives.ReadUInt32LittleEndian(fixedHeader.AsSpan(24));
            int nameLength = BinaryPrimitives.ReadUInt16LittleEndian(fixedHeader.AsSpan(28));
            int extraLength = BinaryPrimitives.ReadUInt16LittleEndian(fixedHeader.AsSpan(30));
            int commentLength = BinaryPrimitives.ReadUInt16LittleEndian(fixedHeader.AsSpan(32));
            uint localOffset = BinaryPrimitives.ReadUInt32LittleEndian(fixedHeader.AsSpan(42));
            byte[] nameBytes = new byte[nameLength];
            ReadExact(stream, nameBytes, 0, nameLength);
            byte[] extraBytes = new byte[extraLength];
            if (extraLength > 0)
            {
                ReadExact(stream, extraBytes, 0, extraLength);
            }
            if (commentLength > 0)
            {
                stream.Position += commentLength;
            }

            string name = Encoding.UTF8.GetString(nameBytes).Replace('\\', '/');
            string safeCandidate = name.EndsWith("/", StringComparison.Ordinal) ? name[..^1] : name;
            if (!IsSafeRelativePath(safeCandidate))
            {
                throw new InvalidDataException($"ruta ZIP insegura en {path}: '{name}'");
            }
            long compSize = compressedSize;
            long uncompSize = uncompressedSize;
            long localHeader = localOffset;
            ApplyZip64Extra(extraBytes, ref uncompSize, ref compSize, ref localHeader);
            entries.Add(new ZipEntryInfo
            {
                Name = name,
                Method = method,
                Flags = flags,
                Crc32 = crc,
                CompressedSize = compSize,
                UncompressedSize = uncompSize,
                LocalHeaderOffset = localHeader
            });
        }
    }

    private static void ApplyZip64Extra(byte[] extra, ref long uncompressedSize, ref long compressedSize, ref long localHeaderOffset)
    {
        int position = 0;
        while (position + 4 <= extra.Length)
        {
            ushort id = BinaryPrimitives.ReadUInt16LittleEndian(extra.AsSpan(position));
            ushort size = BinaryPrimitives.ReadUInt16LittleEndian(extra.AsSpan(position + 2));
            position += 4;
            if (position + size > extra.Length)
            {
                return;
            }
            if (id == 0x0001)
            {
                int cursor = position;
                int end = position + size;
                if (uncompressedSize == 0xFFFFFFFF && cursor + 8 <= end)
                {
                    uncompressedSize = BinaryPrimitives.ReadInt64LittleEndian(extra.AsSpan(cursor));
                    cursor += 8;
                }
                if (compressedSize == 0xFFFFFFFF && cursor + 8 <= end)
                {
                    compressedSize = BinaryPrimitives.ReadInt64LittleEndian(extra.AsSpan(cursor));
                    cursor += 8;
                }
                if (localHeaderOffset == 0xFFFFFFFF && cursor + 8 <= end)
                {
                    localHeaderOffset = BinaryPrimitives.ReadInt64LittleEndian(extra.AsSpan(cursor));
                }
                return;
            }
            position += size;
        }
    }

    private static void ReadExact(Stream source, byte[] buffer, int offset, int count)
    {
        int read = 0;
        while (read < count)
        {
            int chunk = source.Read(buffer, offset + read, count - read);
            if (chunk <= 0)
            {
                throw new EndOfStreamException();
            }
            read += chunk;
        }
    }
}
