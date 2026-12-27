using BCnEncoder.Decoder;
using BCnEncoder.Encoder;
using BCnEncoder.Shared;

namespace RimWorld.Engine;

/// <summary>
/// Codificación BC7 en CPU para los shims de Waylith. Los bloques devueltos
/// son la representación persistente hasta que OpenGL los suba al GPU.
/// </summary>
public static class TextureCompression
{
    public static bool TryEncodeBc7(
        byte[] rgba,
        int width,
        int height,
        int mipCount,
        float quality,
        out byte[] data,
        out int mipLevels)
    {
        data = null;
        mipLevels = 0;
        if (!IsValidRgba(rgba, width, height))
        {
            return false;
        }

        mipCount = Math.Max(1, mipCount);
        try
        {
            var encoder = new BcEncoder(CompressionFormat.Bc7);
            encoder.OutputOptions.GenerateMipMaps = mipCount > 1;
            // BCnEncoder interpreta este valor como cantidad máxima de niveles;
            // 0 y -1 significan cadena completa.
            encoder.OutputOptions.MaxMipMapLevel = mipCount > 1 ? mipCount : 0;
            encoder.OutputOptions.Quality = ResolveQuality(quality);

            byte[][] levels = encoder.EncodeToRawBytes(rgba, width, height, PixelFormat.Rgba32);
            if (levels is null || levels.Length == 0 || !AreBc7LevelsValid(levels, width, height))
            {
                return false;
            }

            data = JoinLevels(levels);
            if (data is null)
            {
                return false;
            }

            mipLevels = levels.Length;
            return true;
        }
        catch (Exception exception)
        {
            Engine.Log?.Warning($"[bc7] codificación falló: {exception.Message}");
            data = null;
            mipLevels = 0;
            return false;
        }
    }

    public static bool TryEncodeBc3(
        byte[] rgba,
        int width,
        int height,
        int mipCount,
        float quality,
        out byte[] data,
        out int mipLevels)
    {
        data = null;
        mipLevels = 0;
        if (!IsValidRgba(rgba, width, height))
        {
            return false;
        }

        mipCount = Math.Max(1, mipCount);
        try
        {
            var encoder = new BcEncoder(CompressionFormat.Bc3);
            encoder.OutputOptions.GenerateMipMaps = mipCount > 1;
            encoder.OutputOptions.MaxMipMapLevel = mipCount > 1 ? mipCount : 0;
            encoder.OutputOptions.Quality = ResolveQuality(quality);

            byte[][] levels = encoder.EncodeToRawBytes(rgba, width, height, PixelFormat.Rgba32);
            if (levels is null || levels.Length == 0 || !AreBc7LevelsValid(levels, width, height))
            {
                return false;
            }

            data = JoinLevels(levels);
            if (data is null)
            {
                return false;
            }

            mipLevels = levels.Length;
            return true;
        }
        catch (Exception exception)
        {
            Engine.Log?.Warning($"[bc3] codificación falló: {exception.Message}");
            data = null;
            mipLevels = 0;
            return false;
        }
    }

    public static byte[][] SplitBc3Levels(byte[] data, int width, int height, int mipLevels)
    {
        return SplitBc7Levels(data, width, height, mipLevels);
    }

    public static bool TryDecodeBc7(
        byte[] compressed,
        int width,
        int height,
        int mipLevels,
        out byte[] rgba)
    {
        rgba = null;
        byte[][] levels = SplitBc7Levels(compressed, width, height, mipLevels);
        if (levels is null)
        {
            return false;
        }

        try
        {
            var decoder = new BcDecoder();
            ColorRgba32[] pixels = decoder.DecodeRaw(levels[0], width, height, CompressionFormat.Bc7);
            if (pixels is null || pixels.Length != (long)width * height)
            {
                return false;
            }

            rgba = new byte[pixels.Length * 4];
            for (int i = 0; i < pixels.Length; i++)
            {
                rgba[i * 4] = pixels[i].r;
                rgba[i * 4 + 1] = pixels[i].g;
                rgba[i * 4 + 2] = pixels[i].b;
                rgba[i * 4 + 3] = pixels[i].a;
            }

            return true;
        }
        catch (Exception exception)
        {
            Engine.Log?.Warning($"[bc7] decodificación falló: {exception.Message}");
            rgba = null;
            return false;
        }
    }

    public static int GetFullMipCount(int width, int height)
    {
        int count = 1;
        int w = Math.Max(1, width);
        int h = Math.Max(1, height);
        while (w > 1 || h > 1)
        {
            w = Math.Max(1, w / 2);
            h = Math.Max(1, h / 2);
            count++;
        }

        return count;
    }

    public static byte[] JoinLevels(byte[][] levels)
    {
        if (levels is null || levels.Length == 0)
        {
            return null;
        }

        long total = 0;
        foreach (byte[] level in levels)
        {
            if (level is null)
            {
                return null;
            }

            total += level.Length;
            if (total > int.MaxValue)
            {
                return null;
            }
        }

        var joined = new byte[total];
        int offset = 0;
        foreach (byte[] level in levels)
        {
            Buffer.BlockCopy(level, 0, joined, offset, level.Length);
            offset += level.Length;
        }

        return joined;
    }

    public static byte[][] SplitBc7Levels(byte[] data, int width, int height, int mipLevels)
    {
        if (data is null || width <= 0 || height <= 0)
        {
            return null;
        }

        mipLevels = Math.Max(1, mipLevels);
        if (mipLevels > 32)
        {
            return null;
        }

        var levels = new byte[mipLevels][];
        int levelWidth = width;
        int levelHeight = height;
        int offset = 0;
        for (int i = 0; i < mipLevels; i++)
        {
            long levelSize = GetBc7LevelSize(levelWidth, levelHeight);
            if (levelSize <= 0 || levelSize > int.MaxValue || offset + levelSize > data.Length)
            {
                return null;
            }

            int size = (int)levelSize;
            levels[i] = new byte[size];
            Buffer.BlockCopy(data, offset, levels[i], 0, size);
            offset += size;
            levelWidth = Math.Max(1, levelWidth / 2);
            levelHeight = Math.Max(1, levelHeight / 2);
        }

        return offset == data.Length ? levels : null;
    }

    public static bool AreBc7LevelsValid(byte[][] levels, int width, int height)
    {
        if (levels is null || levels.Length == 0 || levels.Length > 32 || width <= 0 || height <= 0)
        {
            return false;
        }

        int levelWidth = width;
        int levelHeight = height;
        foreach (byte[] level in levels)
        {
            long expected = GetBc7LevelSize(levelWidth, levelHeight);
            if (level is null || expected <= 0 || level.Length != expected)
            {
                return false;
            }

            levelWidth = Math.Max(1, levelWidth / 2);
            levelHeight = Math.Max(1, levelHeight / 2);
        }

        return true;
    }

    private static bool IsValidRgba(byte[] rgba, int width, int height)
    {
        return rgba is not null
            && width > 0
            && height > 0
            && (long)rgba.Length >= (long)width * height * 4;
    }

    private static long GetBc7LevelSize(int width, int height)
    {
        long blocksX = Math.Max(1, (width + 3) / 4);
        long blocksY = Math.Max(1, (height + 3) / 4);
        return blocksX * blocksY * 16;
    }

    private static CompressionQuality ResolveQuality(float quality)
    {
        if (float.IsNaN(quality) || quality <= 0f)
        {
            return CompressionQuality.Balanced;
        }

        if (quality >= 0.75f)
        {
            return CompressionQuality.BestQuality;
        }

        return quality >= 0.25f ? CompressionQuality.Balanced : CompressionQuality.Fast;
    }
}
