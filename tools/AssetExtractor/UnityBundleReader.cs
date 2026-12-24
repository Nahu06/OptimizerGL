using System.Buffers.Binary;
using System.Text;

namespace OptimizerGL.AssetExtractor;

public sealed class BundleEntryInfo
{
    public string Name;
    public long Offset;
    public long Size;
    public uint Flags;
}

public sealed class UnityBundleReader
{
    private readonly byte[] data;
    private readonly List<BundleEntryInfo> entries = new();

    public IReadOnlyList<BundleEntryInfo> Entries => entries;

    private UnityBundleReader(byte[] data, List<BundleEntryInfo> entries)
    {
        this.data = data;
        this.entries = entries;
    }

    public static UnityBundleReader Open(string path)
    {
        byte[] file = File.ReadAllBytes(path);
        int position = 0;
        string signature = ReadCString(file, ref position);
        if (!string.Equals(signature, "UnityFS", StringComparison.Ordinal))
        {
            throw new InvalidDataException($"firma de bundle no soportada: {signature}");
        }
        int version = ReadInt32BigEndian(file, ref position);
        ReadCString(file, ref position);
        ReadCString(file, ref position);
        ReadInt64BigEndian(file, ref position);
        uint compressedInfoSize = ReadUInt32BigEndian(file, ref position);
        uint uncompressedInfoSize = ReadUInt32BigEndian(file, ref position);
        uint flags = ReadUInt32BigEndian(file, ref position);
        if (version >= 7)
        {
            position = Align(position, 16);
        }
        int infoStart = position;
        byte[] compressedInfo;
        if ((flags & 0x80u) != 0)
        {
            position = file.Length - (int)compressedInfoSize;
            compressedInfo = Slice(file, position, (int)compressedInfoSize);
            position = infoStart;
        }
        else
        {
            compressedInfo = Slice(file, position, (int)compressedInfoSize);
            position += (int)compressedInfoSize;
        }
        byte[] info = DecompressBlock(compressedInfo, (int)uncompressedInfoSize, (int)(flags & 0x3Fu));
        int infoPosition = 0;
        infoPosition += 16;
        int blockCount = ReadInt32BigEndian(info, ref infoPosition);
        var blocks = new (int Uncompressed, int Compressed, int Flags)[blockCount];
        for (int i = 0; i < blockCount; i++)
        {
            int uncompressed = (int)ReadUInt32BigEndian(info, ref infoPosition);
            int compressed = (int)ReadUInt32BigEndian(info, ref infoPosition);
            int blockFlags = BinaryPrimitives.ReadUInt16BigEndian(info.AsSpan(infoPosition));
            infoPosition += 2;
            blocks[i] = (uncompressed, compressed, blockFlags);
        }
        int nodeCount = ReadInt32BigEndian(info, ref infoPosition);
        var parsedEntries = new List<BundleEntryInfo>(nodeCount);
        for (int i = 0; i < nodeCount; i++)
        {
            long offset = ReadInt64BigEndian(info, ref infoPosition);
            long size = ReadInt64BigEndian(info, ref infoPosition);
            uint nodeFlags = ReadUInt32BigEndian(info, ref infoPosition);
            string name = ReadCString(info, ref infoPosition);
            parsedEntries.Add(new BundleEntryInfo { Name = name, Offset = offset, Size = size, Flags = nodeFlags });
        }
        if ((flags & 0x200u) != 0)
        {
            position = Align(position, 16);
        }
        long totalSize = 0;
        foreach (var block in blocks)
        {
            totalSize += block.Uncompressed;
        }
        if (totalSize > int.MaxValue)
        {
            throw new InvalidDataException("bundle descomprimido demasiado grande");
        }
        byte[] data = new byte[totalSize];
        int dataPosition = 0;
        foreach (var block in blocks)
        {
            if (position + block.Compressed > file.Length)
            {
                throw new InvalidDataException("bloque de bundle truncado");
            }
            byte[] compressedBlock = Slice(file, position, block.Compressed);
            position += block.Compressed;
            byte[] uncompressedBlock = DecompressBlock(compressedBlock, block.Uncompressed, block.Flags & 0x3F);
            Buffer.BlockCopy(uncompressedBlock, 0, data, dataPosition, uncompressedBlock.Length);
            dataPosition += uncompressedBlock.Length;
        }
        return new UnityBundleReader(data, parsedEntries);
    }

    public BundleEntryInfo FindByBasename(string name)
    {
        foreach (BundleEntryInfo entry in entries)
        {
            string entryName = entry.Name.Replace('\\', '/');
            int slash = entryName.LastIndexOf('/');
            string baseName = slash >= 0 ? entryName[(slash + 1)..] : entryName;
            if (string.Equals(baseName, name, StringComparison.OrdinalIgnoreCase))
            {
                return entry;
            }
        }
        return null;
    }

    public byte[] ReadEntryBytes(BundleEntryInfo entry)
    {
        if (entry.Offset < 0 || entry.Size < 0 || entry.Offset + entry.Size > data.Length)
        {
            throw new InvalidDataException($"rango inválido en bundle: {entry.Name}");
        }
        return Slice(data, (int)entry.Offset, (int)entry.Size);
    }

    public byte[] ReadEntryRange(BundleEntryInfo entry, long offset, int count)
    {
        if (offset < 0 || count < 0 || offset + count > entry.Size || entry.Offset + offset + count > data.Length)
        {
            throw new InvalidDataException($"rango inválido en bundle: {entry.Name}");
        }
        return Slice(data, (int)(entry.Offset + offset), count);
    }

    private static byte[] DecompressBlock(byte[] compressed, int uncompressedSize, int compressionType)
    {
        if (compressionType == 0)
        {
            if (compressed.Length != uncompressedSize)
            {
                return Slice(compressed, 0, uncompressedSize);
            }
            return compressed;
        }
        if (compressionType == 2 || compressionType == 3)
        {
            return Lz4Block.Decompress(compressed, 0, compressed.Length, uncompressedSize);
        }
        throw new NotSupportedException($"compresión de bundle no soportada: {compressionType}");
    }

    private static string ReadCString(byte[] buffer, ref int position)
    {
        int start = position;
        while (position < buffer.Length && buffer[position] != 0)
        {
            position++;
        }
        if (position >= buffer.Length)
        {
            throw new InvalidDataException("cadena sin terminador en bundle");
        }
        string result = Encoding.UTF8.GetString(buffer, start, position - start);
        position++;
        return result;
    }

    private static int ReadInt32BigEndian(byte[] buffer, ref int position)
    {
        int value = BinaryPrimitives.ReadInt32BigEndian(buffer.AsSpan(position));
        position += 4;
        return value;
    }

    private static uint ReadUInt32BigEndian(byte[] buffer, ref int position)
    {
        uint value = BinaryPrimitives.ReadUInt32BigEndian(buffer.AsSpan(position));
        position += 4;
        return value;
    }

    private static long ReadInt64BigEndian(byte[] buffer, ref int position)
    {
        long value = BinaryPrimitives.ReadInt64BigEndian(buffer.AsSpan(position));
        position += 8;
        return value;
    }

    private static int Align(int value, int alignment)
    {
        int remainder = value % alignment;
        return remainder == 0 ? value : value + alignment - remainder;
    }

    private static byte[] Slice(byte[] source, int offset, int count)
    {
        byte[] result = new byte[count];
        Buffer.BlockCopy(source, offset, result, 0, count);
        return result;
    }
}
