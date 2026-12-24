using System.Buffers.Binary;
using System.Text;
using BCnEncoder.Decoder;
using BCnEncoder.Shared;

namespace OptimizerGL.AssetExtractor;

public sealed class UnityTextureInfo
{
    public string Name;
    public int Width;
    public int Height;
    public int Format;
    public int MipCount;
    public long StreamOffset;
    public int StreamSize;
    public string StreamPath;
    public byte[] InlineData;
    public int Order;
}

public static class UnityTextureReader
{
    private static readonly BcDecoder Decoder = new();

    public static List<UnityTextureInfo> ReadTextures(byte[] fileBytes, out bool hasTypeTrees)
    {
        hasTypeTrees = false;
        var textures = new List<UnityTextureInfo>();
        if (fileBytes is null || fileBytes.Length < 48)
        {
            throw new InvalidDataException("archivo serializado Unity demasiado corto");
        }
        uint version = BinaryPrimitives.ReadUInt32BigEndian(fileBytes.AsSpan(8));
        bool bigEndian = fileBytes[16] != 0;
        if (version < 22)
        {
            throw new NotSupportedException($"versión de SerializedFile Unity no soportada: {version}");
        }
        long dataOffset = BinaryPrimitives.ReadInt64BigEndian(fileBytes.AsSpan(32));
        int position = 48;
        ReadCString(fileBytes, ref position);
        position += 4;
        bool enableTypeTree = fileBytes[position] != 0;
        position++;
        hasTypeTrees = enableTypeTree;
        int typeCount = ReadInt32(fileBytes, ref position, bigEndian);
        int[] classIds = new int[typeCount];
        for (int i = 0; i < typeCount; i++)
        {
            int classId = ReadInt32(fileBytes, ref position, bigEndian);
            classIds[i] = classId;
            position++;
            position += 2;
            if (classId == 114)
            {
                position += 16;
            }
            position += 16;
            if (enableTypeTree)
            {
                position = SkipTypeTreeBlob(fileBytes, position, version);
                if (version >= 21)
                {
                    int dependencyCount = ReadInt32(fileBytes, ref position, bigEndian);
                    if (dependencyCount < 0 || dependencyCount > 1000000)
                    {
                        throw new InvalidDataException("dependencias de tipo inválidas");
                    }
                    position += dependencyCount * 4;
                }
            }
        }
        int objectCount = ReadInt32(fileBytes, ref position, bigEndian);
        var objectRefs = new List<(long Offset, int Size)>();
        for (int i = 0; i < objectCount; i++)
        {
            position = Align(position, 4);
            long pathId = ReadInt64(fileBytes, ref position, bigEndian);
            long byteStart = ReadInt64(fileBytes, ref position, bigEndian);
            uint byteSize = ReadUInt32(fileBytes, ref position, bigEndian);
            int typeIndex = ReadInt32(fileBytes, ref position, bigEndian);
            int classId = typeIndex >= 0 && typeIndex < classIds.Length ? classIds[typeIndex] : -1;
            if (classId == 28 && byteSize > 0 && byteSize < int.MaxValue)
            {
                objectRefs.Add((dataOffset + byteStart, (int)byteSize));
            }
        }
        int order = 0;
        foreach (var reference in objectRefs)
        {
            if (reference.Offset < 0 || reference.Offset + reference.Size > fileBytes.Length)
            {
                continue;
            }
            UnityTextureInfo info = ParseTexture2D(fileBytes, (int)reference.Offset, reference.Size, order++);
            if (info is not null)
            {
                textures.Add(info);
            }
        }
        return textures;
    }

    public static bool TryDecode(UnityTextureInfo info, Func<string, long, int, byte[]> readStream, out byte[] rgba, out string error)
    {
        rgba = null;
        error = null;
        if (info is null || info.Width <= 0 || info.Height <= 0)
        {
            error = "textura Unity inválida";
            return false;
        }
        int baseSize = BaseDataSize(info.Width, info.Height, info.Format);
        if (baseSize <= 0)
        {
            error = $"formato Unity no soportado: {info.Format}";
            return false;
        }
        byte[] raw;
        if (info.InlineData is not null && info.InlineData.Length >= baseSize)
        {
            raw = new byte[baseSize];
            Buffer.BlockCopy(info.InlineData, 0, raw, 0, baseSize);
        }
        else if (!string.IsNullOrEmpty(info.StreamPath) && info.StreamSize >= baseSize && readStream is not null)
        {
            try
            {
                raw = readStream(info.StreamPath, info.StreamOffset, baseSize);
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
            if (raw is null || raw.Length < baseSize)
            {
                error = "datos de textura Unity incompletos";
                return false;
            }
        }
        else
        {
            error = "datos de textura Unity ausentes";
            return false;
        }

        try
        {
            if (info.Format == 12)
            {
                rgba = DdsDecoder.ToRgba(Decoder.DecodeRaw(raw, info.Width, info.Height, CompressionFormat.Bc3));
                return true;
            }
            if (info.Format == 10)
            {
                rgba = DdsDecoder.ToRgba(Decoder.DecodeRaw(raw, info.Width, info.Height, CompressionFormat.Bc1));
                return true;
            }
            if (info.Format == 25)
            {
                rgba = DdsDecoder.ToRgba(Decoder.DecodeRaw(raw, info.Width, info.Height, CompressionFormat.Bc7));
                return true;
            }
            if (info.Format == 4)
            {
                rgba = new byte[info.Width * info.Height * 4];
                Buffer.BlockCopy(raw, 0, rgba, 0, rgba.Length);
                return true;
            }
            if (info.Format == 3)
            {
                int pixelCount = info.Width * info.Height;
                rgba = new byte[pixelCount * 4];
                for (int i = 0; i < pixelCount; i++)
                {
                    rgba[i * 4] = raw[i * 3];
                    rgba[i * 4 + 1] = raw[i * 3 + 1];
                    rgba[i * 4 + 2] = raw[i * 3 + 2];
                    rgba[i * 4 + 3] = 255;
                }
                return true;
            }
            if (info.Format == 1)
            {
                int pixelCount = info.Width * info.Height;
                rgba = new byte[pixelCount * 4];
                for (int i = 0; i < pixelCount; i++)
                {
                    byte alpha = raw[i];
                    rgba[i * 4] = alpha;
                    rgba[i * 4 + 1] = alpha;
                    rgba[i * 4 + 2] = alpha;
                    rgba[i * 4 + 3] = 255;
                }
                return true;
            }
            error = $"formato Unity no soportado: {info.Format}";
            return false;
        }
        catch (Exception exception)
        {
            error = exception.Message;
            return false;
        }
    }

    private static int SkipTypeTreeBlob(byte[] data, int position, uint version)
    {
        if (version >= 23)
        {
            if (position + 8 > data.Length)
            {
                throw new InvalidDataException("type tree blob truncado");
            }
            position += 8;
        }
        if (position + 8 > data.Length)
        {
            throw new InvalidDataException("type tree blob truncado");
        }
        int nodeCount = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(position));
        int stringBufferSize = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(position + 4));
        position += 8;
        if (nodeCount < 0 || stringBufferSize < 0)
        {
            throw new InvalidDataException("type tree blob inválido");
        }
        int nodeSize = version >= 19 ? 32 : 24;
        long total = (long)nodeCount * nodeSize + stringBufferSize;
        if (position + total > data.Length)
        {
            throw new InvalidDataException("type tree blob fuera de rango");
        }
        return position + (int)total;
    }

    private static int BaseDataSize(int width, int height, int format)
    {
        if (format == 10 || format == 12 || format == 25)
        {
            int blocksX = Math.Max(1, (width + 3) / 4);
            int blocksY = Math.Max(1, (height + 3) / 4);
            return blocksX * blocksY * (format == 10 ? 8 : 16);
        }
        if (format == 1)
        {
            return width * height;
        }
        if (format == 3)
        {
            return width * height * 3;
        }
        if (format == 4)
        {
            return width * height * 4;
        }
        return -1;
    }

    private static UnityTextureInfo ParseTexture2D(byte[] data, int start, int length, int order)
    {
        int position = start;
        int end = start + length;
        string name = ReadAlignedString(data, ref position, end);
        if (name is null)
        {
            return null;
        }
        position += 4;
        if (position + 2 > end)
        {
            return null;
        }
        position += 2;
        position = Align(position, 4);
        int width = ReadInt32(data, ref position, false);
        int height = ReadInt32(data, ref position, false);
        uint completeSize = ReadUInt32(data, ref position, false);
        ReadInt32(data, ref position, false);
        int format = ReadInt32(data, ref position, false);
        int mipCount = ReadInt32(data, ref position, false);
        if (position + 3 > end)
        {
            return null;
        }
        position += 3;
        position = Align(position, 4);
        string mipmapGroup = ReadAlignedString(data, ref position, end);
        if (mipmapGroup is null || position + 1 > end)
        {
            return null;
        }
        position += 1;
        position = Align(position, 4);
        position += 4;
        ReadInt32(data, ref position, false);
        ReadInt32(data, ref position, false);
        position += 24;
        position += 8;
        if (position + 4 > end)
        {
            return null;
        }
        int platformBlobLength = ReadInt32(data, ref position, false);
        if (platformBlobLength < 0 || position + platformBlobLength > end)
        {
            return null;
        }
        position += platformBlobLength;
        position = Align(position, 4);
        if (position + 4 > end)
        {
            return null;
        }
        int inlineLength = ReadInt32(data, ref position, false);
        if (inlineLength < 0 || position + inlineLength > end)
        {
            return null;
        }
        byte[] inlineData = null;
        if (inlineLength > 0)
        {
            inlineData = new byte[inlineLength];
            Buffer.BlockCopy(data, position, inlineData, 0, inlineLength);
        }
        position += inlineLength;
        position = Align(position, 4);
        if (position + 12 > end)
        {
            return null;
        }
        long streamOffset = ReadInt64(data, ref position, false);
        uint streamSize = ReadUInt32(data, ref position, false);
        string streamPath = ReadAlignedString(data, ref position, end);
        if (streamPath is null)
        {
            return null;
        }
        return new UnityTextureInfo
        {
            Name = name,
            Width = width,
            Height = height,
            Format = format,
            MipCount = mipCount,
            StreamOffset = streamOffset,
            StreamSize = streamSize > int.MaxValue ? int.MaxValue : (int)streamSize,
            StreamPath = streamPath,
            InlineData = inlineData,
            Order = order
        };
    }

    private static string ReadAlignedString(byte[] data, ref int position, int end)
    {
        if (position + 4 > end)
        {
            return null;
        }
        int length = ReadInt32(data, ref position, false);
        if (length < 0 || position + length > end)
        {
            return null;
        }
        string value = length == 0 ? "" : Encoding.UTF8.GetString(data, position, length);
        position += length;
        position = Align(position, 4);
        return value;
    }

    private static void ReadCString(byte[] data, ref int position)
    {
        while (position < data.Length && data[position] != 0)
        {
            position++;
        }
        if (position < data.Length)
        {
            position++;
        }
    }

    private static int ReadInt32(byte[] data, ref int position, bool bigEndian)
    {
        int value = bigEndian
            ? BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(position))
            : BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(position));
        position += 4;
        return value;
    }

    private static uint ReadUInt32(byte[] data, ref int position, bool bigEndian)
    {
        uint value = bigEndian
            ? BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(position))
            : BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(position));
        position += 4;
        return value;
    }

    private static long ReadInt64(byte[] data, ref int position, bool bigEndian)
    {
        long value = bigEndian
            ? BinaryPrimitives.ReadInt64BigEndian(data.AsSpan(position))
            : BinaryPrimitives.ReadInt64LittleEndian(data.AsSpan(position));
        position += 8;
        return value;
    }

    private static int Align(int value, int alignment)
    {
        int remainder = value % alignment;
        return remainder == 0 ? value : value + alignment - remainder;
    }
}
