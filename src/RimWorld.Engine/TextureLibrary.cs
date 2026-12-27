using SkiaSharp;

namespace RimWorld.Engine;

public static class TextureLibrary
{
    private static readonly object Gate = new();
    private static Dictionary<string, string> fullIndex;
    private static Dictionary<string, string> baseIndex;
    private static Dictionary<string, string> displayIndex;
    private static string indexedRoot;
    private static readonly Dictionary<string, (int Width, int Height, byte[] Rgba)> Cache = new(StringComparer.Ordinal);
    private static Dictionary<string, string> ddsIndex;
    private static Dictionary<string, string> ddsBaseIndex;
    private static string ddsIndexedRoot;
    private static readonly Dictionary<string, (int Width, int Height, byte[] Data, int Format, int MipLevels, int Swizzle)> DdsCache = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, (long Size, long Ticks, bool Differs, string DdsPath, long DdsSize, long DdsTicks)> OverlayStamps = new(StringComparer.Ordinal);

    public const int CompressedFormatBc7Unorm = unchecked((int)0x8E8C);
    public const int CompressedFormatBc4Unorm = unchecked((int)0x8DBB);
    public const int CompressedFormatRgba8Unorm = unchecked((int)0x8058);
    public const int CompressedFormatBc3Unorm = unchecked((int)0x83F3);

    public static string Root { get; set; }

    public static bool TryLoad(string resourcePath, out int width, out int height, out byte[] rgba)
    {
        width = 0;
        height = 0;
        rgba = null;
        if (string.IsNullOrEmpty(Root) || string.IsNullOrEmpty(resourcePath))
        {
            return false;
        }

        string normalized = resourcePath.Replace('\\', '/').Trim('/');
        if (normalized.StartsWith("Textures/", StringComparison.OrdinalIgnoreCase))
        {
            normalized = normalized["Textures/".Length..];
        }

        normalized = StripImageSuffixes(normalized);

        string fullKey = normalized.ToLowerInvariant();
        string baseKey = fullKey;
        int slash = fullKey.LastIndexOf('/');
        if (slash >= 0)
        {
            baseKey = fullKey[(slash + 1)..];
        }

        lock (Gate)
        {
            EnsureIndex();
            string path = null;
            if (fullIndex.TryGetValue(fullKey, out string fullPath))
            {
                path = fullPath;
            }
            else if (baseIndex.TryGetValue(baseKey, out string basePath))
            {
                path = basePath;
            }

            if (path is null)
            {
                return false;
            }

            string cacheKey = path;
            if (Cache.TryGetValue(cacheKey, out var cached))
            {
                width = cached.Width;
                height = cached.Height;
                rgba = cached.Rgba;
                return true;
            }

            using var decoded = SKBitmap.Decode(path);
            if (decoded is null)
            {
                return false;
            }

            using var bitmap = decoded.Copy(SKColorType.Rgba8888);
            if (bitmap is null)
            {
                return false;
            }

            width = bitmap.Width;
            height = bitmap.Height;
            rgba = new byte[bitmap.BytesPerPixel * width * height];
            IntPtr pixels = bitmap.GetPixels();
            if (pixels != IntPtr.Zero)
            {
                System.Runtime.InteropServices.Marshal.Copy(pixels, rgba, 0, rgba.Length);
            }

            if (bitmap.AlphaType == SKAlphaType.Premul)
            {
                for (int i = 0; i + 3 < rgba.Length; i += 4)
                {
                    int alpha = rgba[i + 3];
                    if (alpha == 0)
                    {
                        rgba[i] = 0;
                        rgba[i + 1] = 0;
                        rgba[i + 2] = 0;
                    }
                    else if (alpha < 255)
                    {
                        rgba[i] = (byte)Math.Min(255, rgba[i] * 255 / alpha);
                        rgba[i + 1] = (byte)Math.Min(255, rgba[i + 1] * 255 / alpha);
                        rgba[i + 2] = (byte)Math.Min(255, rgba[i + 2] * 255 / alpha);
                    }
                }
            }

            Cache[cacheKey] = (width, height, rgba);
            return true;
        }
    }

    public static string ResolveTextureFilePath(string resourcePath)
    {
        if (string.IsNullOrEmpty(Root) || string.IsNullOrEmpty(resourcePath))
        {
            return null;
        }

        string normalized = resourcePath.Replace('\\', '/').Trim('/');
        if (normalized.StartsWith("Textures/", StringComparison.OrdinalIgnoreCase))
        {
            normalized = normalized["Textures/".Length..];
        }

        normalized = StripImageSuffixes(normalized);
        string fullKey = normalized.ToLowerInvariant();
        string baseKey = fullKey;
        int slash = fullKey.LastIndexOf('/');
        if (slash >= 0)
        {
            baseKey = fullKey[(slash + 1)..];
        }

        lock (Gate)
        {
            EnsureDdsIndex();
            if (TryResolveDdsPath(fullKey, baseKey, out string ddsPath))
            {
                return ddsPath;
            }

            EnsureIndex();
            if (fullIndex is not null && fullIndex.TryGetValue(fullKey, out string fullPath))
            {
                return fullPath;
            }

            if (baseIndex is not null && baseIndex.TryGetValue(baseKey, out string basePath))
            {
                return basePath;
            }
        }

        return null;
    }

    public static bool TryLoadCompressed(string resourcePath, out int width, out int height, out byte[] data, out int format, out int mipLevels, out int swizzle)
    {
        width = 0;
        height = 0;
        data = null;
        format = 0;
        mipLevels = 0;
        swizzle = 0;
        if (string.IsNullOrEmpty(Root) || string.IsNullOrEmpty(resourcePath))
        {
            return false;
        }

        string normalized = resourcePath.Replace('\\', '/').Trim('/');
        if (normalized.StartsWith("Textures/", StringComparison.OrdinalIgnoreCase))
        {
            normalized = normalized["Textures/".Length..];
        }

        normalized = StripImageSuffixes(normalized);
        string fullKey = normalized.ToLowerInvariant();
        string baseKey = fullKey;
        int slash = fullKey.LastIndexOf('/');
        if (slash >= 0)
        {
            baseKey = fullKey[(slash + 1)..];
        }

        lock (Gate)
        {
            EnsureDdsIndex();
            if (!TryResolveDdsPath(fullKey, baseKey, out string path))
            {
                return false;
            }

            if (DdsCache.TryGetValue(path, out var cached))
            {
                if (PngOverlayDiffers(fullKey, baseKey, path, cached.Width, cached.Height, cached.Data, cached.Format, cached.MipLevels))
                {
                    DdsCache.Remove(path);
                    return false;
                }

                width = cached.Width;
                height = cached.Height;
                data = cached.Data;
                format = cached.Format;
                mipLevels = cached.MipLevels;
                swizzle = cached.Swizzle;
                return true;
            }

            byte[] fileBytes;
            try
            {
                fileBytes = File.ReadAllBytes(path);
            }
            catch
            {
                return false;
            }

            if (!TryParseDds(fileBytes, out width, out height, out data, out format, out mipLevels, out swizzle))
            {
                return false;
            }

            if (PngOverlayDiffers(fullKey, baseKey, path, width, height, data, format, mipLevels))
            {
                return false;
            }

            DdsCache[path] = (width, height, data, format, mipLevels, swizzle);
            return true;
        }
    }

    public static bool HasCompressedTexture(string resourcePath)
    {
        if (string.IsNullOrEmpty(Root) || string.IsNullOrEmpty(resourcePath))
        {
            return false;
        }

        string normalized = resourcePath.Replace('\\', '/').Trim('/');
        if (normalized.StartsWith("Textures/", StringComparison.OrdinalIgnoreCase))
        {
            normalized = normalized["Textures/".Length..];
        }

        normalized = StripImageSuffixes(normalized);
        string fullKey = normalized.ToLowerInvariant();
        string baseKey = fullKey;
        int slash = fullKey.LastIndexOf('/');
        if (slash >= 0)
        {
            baseKey = fullKey[(slash + 1)..];
        }

        lock (Gate)
        {
            EnsureDdsIndex();
            return TryResolveDdsPath(fullKey, baseKey, out _);
        }
    }

    public static bool TryGetCompressedSize(string resourcePath, out int width, out int height)
    {
        width = 0;
        height = 0;
        if (string.IsNullOrEmpty(Root) || string.IsNullOrEmpty(resourcePath))
        {
            return false;
        }

        string normalized = resourcePath.Replace('\\', '/').Trim('/');
        if (normalized.StartsWith("Textures/", StringComparison.OrdinalIgnoreCase))
        {
            normalized = normalized["Textures/".Length..];
        }

        normalized = StripImageSuffixes(normalized);
        string fullKey = normalized.ToLowerInvariant();
        string baseKey = fullKey;
        int slash = fullKey.LastIndexOf('/');
        if (slash >= 0)
        {
            baseKey = fullKey[(slash + 1)..];
        }

        lock (Gate)
        {
            EnsureDdsIndex();
            if (!TryResolveDdsPath(fullKey, baseKey, out string path))
            {
                return false;
            }

            if (DdsCache.TryGetValue(path, out var cached))
            {
                width = cached.Width;
                height = cached.Height;
                return true;
            }

            try
            {
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 148);
                Span<byte> header = stackalloc byte[148];
                int read = 0;
                while (read < header.Length)
                {
                    int chunk = stream.Read(header[read..]);
                    if (chunk <= 0)
                    {
                        break;
                    }

                    read += chunk;
                }

                if (read < 148 || header[0] != (byte)'D' || header[1] != (byte)'D' || header[2] != (byte)'S' || header[3] != (byte)' ')
                {
                    return false;
                }

                height = BitConverter.ToInt32(header[12..]);
                width = BitConverter.ToInt32(header[16..]);
                return width > 0 && height > 0;
            }
            catch
            {
                width = 0;
                height = 0;
                return false;
            }
        }
    }

    public static bool TryLoadCompressedFile(string filePath, out int width, out int height, out byte[] data, out int format, out int mipLevels, out int swizzle)
    {
        width = 0;
        height = 0;
        data = null;
        format = 0;
        mipLevels = 0;
        swizzle = 0;
        if (string.IsNullOrEmpty(filePath))
        {
            return false;
        }

        byte[] fileBytes;
        try
        {
            fileBytes = File.ReadAllBytes(filePath);
        }
        catch
        {
            return false;
        }

        return TryParseDds(fileBytes, out width, out height, out data, out format, out mipLevels, out swizzle);
    }

    private static bool TryResolveDdsPath(string fullKey, string baseKey, out string path)
    {
        if (ddsIndex is not null && ddsIndex.TryGetValue(fullKey, out path))
        {
            return true;
        }

        if (ddsBaseIndex is not null && ddsBaseIndex.TryGetValue(baseKey, out path))
        {
            return true;
        }

        path = null;
        return false;
    }

    private static bool TryParseDds(byte[] fileBytes, out int width, out int height, out byte[] data, out int format, out int mipLevels, out int swizzle)
    {
        width = 0;
        height = 0;
        data = null;
        format = 0;
        mipLevels = 0;
        swizzle = 0;
        if (fileBytes is null || fileBytes.Length < 148)
        {
            return false;
        }

        if (fileBytes[0] != (byte)'D' || fileBytes[1] != (byte)'D' || fileBytes[2] != (byte)'S' || fileBytes[3] != (byte)' ')
        {
            return false;
        }

        int headerSize = BitConverter.ToInt32(fileBytes, 4);
        int ddsHeight = BitConverter.ToInt32(fileBytes, 12);
        int ddsWidth = BitConverter.ToInt32(fileBytes, 16);
        int declaredMips = BitConverter.ToInt32(fileBytes, 28);
        if (headerSize != 124 || ddsWidth <= 0 || ddsHeight <= 0)
        {
            return false;
        }

        if (fileBytes[84] != (byte)'D' || fileBytes[85] != (byte)'X' || fileBytes[86] != (byte)'1' || fileBytes[87] != (byte)'0')
        {
            return false;
        }

        int dxgiFormat = BitConverter.ToInt32(fileBytes, 128);
        if (dxgiFormat == 28 || dxgiFormat == 29)
        {
            int uncompressedLevels = 1;
            for (int w = ddsWidth, h = ddsHeight; w > 1 || h > 1; w = Math.Max(1, w / 2), h = Math.Max(1, h / 2))
            {
                uncompressedLevels++;
            }

            int levels = declaredMips < 1 ? 1 : Math.Min(declaredMips, uncompressedLevels);
            long uncompressedBytes = 0;
            for (int level = 0, w = ddsWidth, h = ddsHeight; level < levels; level++, w = Math.Max(1, w / 2), h = Math.Max(1, h / 2))
            {
                uncompressedBytes += (long)w * h * 4;
            }

            if (uncompressedBytes <= 0 || uncompressedBytes > int.MaxValue || fileBytes.Length < 148 + uncompressedBytes)
            {
                return false;
            }

            byte[] rgba = new byte[(int)uncompressedBytes];
            int srcOffset = 148;
            int dstOffset = 0;
            for (int level = 0, w = ddsWidth, h = ddsHeight; level < levels; level++, w = Math.Max(1, w / 2), h = Math.Max(1, h / 2))
            {
                int texels = w * h;
                for (int i = 0; i < texels; i++)
                {
                    int src = srcOffset + i * 4;
                    int dst = dstOffset + i * 4;
                    rgba[dst] = fileBytes[src + 2];
                    rgba[dst + 1] = fileBytes[src + 1];
                    rgba[dst + 2] = fileBytes[src];
                    rgba[dst + 3] = fileBytes[src + 3];
                }

                srcOffset += texels * 4;
                dstOffset += texels * 4;
            }

            width = ddsWidth;
            height = ddsHeight;
            data = rgba;
            format = CompressedFormatRgba8Unorm;
            mipLevels = levels;
            swizzle = 0;
            return true;
        }

        int blockBytes;
        if (dxgiFormat == 98)
        {
            format = CompressedFormatBc7Unorm;
            blockBytes = 16;
        }
        else if (dxgiFormat == 80)
        {
            format = CompressedFormatBc4Unorm;
            blockBytes = 8;
        }
        else
        {
            return false;
        }

        int expectedLevels = 1;
        for (int w = ddsWidth, h = ddsHeight; w > 1 || h > 1; w = Math.Max(1, w / 2), h = Math.Max(1, h / 2))
        {
            expectedLevels++;
        }

        mipLevels = declaredMips < 1 ? 1 : Math.Min(declaredMips, expectedLevels);
        long expectedBytes = 0;
        for (int level = 0, w = ddsWidth, h = ddsHeight; level < mipLevels; level++, w = Math.Max(1, w / 2), h = Math.Max(1, h / 2))
        {
            expectedBytes += (long)Math.Max(1, (w + 3) / 4) * Math.Max(1, (h + 3) / 4) * blockBytes;
        }

        if (expectedBytes <= 0 || expectedBytes > int.MaxValue - 148 || fileBytes.Length < 148)
        {
            return false;
        }

        byte[] blocks = new byte[expectedBytes];
        ReadOnlySpan<byte> payload = fileBytes.AsSpan(148);
        bool joined = dxgiFormat == 98
            ? DdsJoin.TryJoinBc7(payload, blocks)
            : DdsJoin.TryJoinBc4(payload, blocks);
        if (!joined)
        {
            if (dxgiFormat != 98 || payload.Length < expectedBytes)
            {
                return false;
            }

            payload.Slice(0, (int)expectedBytes).CopyTo(blocks);
        }

        width = ddsWidth;
        height = ddsHeight;
        data = blocks;
        swizzle = BitConverter.ToInt32(fileBytes, 32);
        return true;
    }

    private static bool PngOverlayDiffers(
        string fullKey,
        string baseKey,
        string ddsPath,
        int ddsWidth,
        int ddsHeight,
        byte[] ddsData,
        int ddsFormat,
        int ddsMipLevels)
    {
        EnsureIndex();
        string pngPath = null;
        if (fullIndex is not null && fullIndex.TryGetValue(fullKey, out string fullPath))
        {
            pngPath = fullPath;
        }
        else if (baseIndex is not null && baseIndex.TryGetValue(baseKey, out string basePath))
        {
            pngPath = basePath;
        }

        if (pngPath is null)
        {
            return false;
        }

        long pngSize = -1;
        long pngTicks = -1;
        long ddsSize = -1;
        long ddsTicks = -1;
        try
        {
            var pngStamp = new FileInfo(pngPath);
            pngSize = pngStamp.Length;
            pngTicks = pngStamp.LastWriteTimeUtc.Ticks;
            var ddsStamp = new FileInfo(ddsPath);
            ddsSize = ddsStamp.Length;
            ddsTicks = ddsStamp.LastWriteTimeUtc.Ticks;
        }
        catch
        {
        }

        string cacheKey = pngPath + "|" + ddsPath;
        if (pngSize >= 0 && pngTicks >= 0 && ddsSize >= 0 && ddsTicks >= 0
            && OverlayStamps.TryGetValue(cacheKey, out var cachedStamp)
            && cachedStamp.Size == pngSize
            && cachedStamp.Ticks == pngTicks
            && string.Equals(cachedStamp.DdsPath, ddsPath, StringComparison.Ordinal)
            && cachedStamp.DdsSize == ddsSize
            && cachedStamp.DdsTicks == ddsTicks)
        {
            return cachedStamp.Differs;
        }

        bool differs;
        try
        {
            if (!TryDecodeBytes(File.ReadAllBytes(pngPath), out int pngWidth, out int pngHeight, out byte[] pngRgba))
            {
                // Un PNG ilegible no debe convertir un DDS valido en un fallo
                // irreversible; el caller conserva el fallback existente.
                return false;
            }

            if (pngWidth != ddsWidth || pngHeight != ddsHeight)
            {
                differs = true;
            }
            else if (!TryDecodeCompressedMip0(ddsData, ddsFormat, ddsMipLevels, ddsWidth, ddsHeight, out byte[] ddsRgba))
            {
                // No podemos certificar que el overlay coincida: es mas seguro
                // rechazar el comprimido que descartar una edicion del PNG.
                differs = true;
            }
            else
            {
                differs = !RgbaEquals(pngRgba, ddsRgba);
            }
        }
        catch
        {
            return false;
        }

        if (pngSize >= 0 && pngTicks >= 0 && ddsSize >= 0 && ddsTicks >= 0)
        {
            OverlayStamps[cacheKey] = (pngSize, pngTicks, differs, ddsPath, ddsSize, ddsTicks);
        }

        return differs;
    }

    /// <summary>
    /// Decodifica una vez el raster loose y decide si debe sustituir al DDS.
    /// Si existe un PNG base se compara contra ese PNG; si no, se compara
    /// contra el mip 0 canónico del DDS seleccionado.
    /// </summary>
    public static bool TryPrepareLooseOverlay(
        string resourcePath,
        string looseTexturePath,
        byte[] compressedData,
        int compressedFormat,
        int compressedMipLevels,
        int compressedWidth,
        int compressedHeight,
        out int looseWidth,
        out int looseHeight,
        out byte[] looseRgba,
        out bool useLooseRaster)
    {
        looseWidth = 0;
        looseHeight = 0;
        looseRgba = null;
        useLooseRaster = false;
        if (string.IsNullOrEmpty(looseTexturePath))
        {
            return false;
        }

        try
        {
            if (!TryDecodeBytes(File.ReadAllBytes(looseTexturePath), out looseWidth, out looseHeight, out looseRgba))
            {
                return false;
            }
        }
        catch
        {
            return false;
        }

        if (compressedData is null)
        {
            useLooseRaster = true;
            return true;
        }

        string basePngPath = ResolvePngPath(resourcePath);
        if (basePngPath is not null)
        {
            if (PathsEqual(basePngPath, looseTexturePath))
            {
                // El overlay es el mismo archivo que el base: no hay edicion
                // que invalidar el comprimido.
                useLooseRaster = false;
                return true;
            }

            if (TryLoad(resourcePath, out int baseWidth, out int baseHeight, out byte[] baseRgba))
            {
                useLooseRaster = baseWidth != looseWidth
                    || baseHeight != looseHeight
                    || !RgbaEquals(baseRgba, looseRgba);
            }
            else
            {
                // Si no podemos leer la referencia, conservamos el loose.
                useLooseRaster = true;
            }

            return true;
        }

        if (TryDecodeCompressedMip0(compressedData, compressedFormat, compressedMipLevels,
                compressedWidth, compressedHeight, out byte[] compressedRgba))
        {
            useLooseRaster = compressedWidth != looseWidth
                || compressedHeight != looseHeight
                || !RgbaEquals(compressedRgba, looseRgba);
        }
        else
        {
            // Sin una decodificación comparable no hay evidencia de igualdad.
            useLooseRaster = true;
        }

        return true;
    }

    private static string ResolvePngPath(string resourcePath)
    {
        if (string.IsNullOrEmpty(Root) || string.IsNullOrEmpty(resourcePath))
        {
            return null;
        }

        string normalized = resourcePath.Replace('\\', '/').Trim('/');
        if (normalized.StartsWith("Textures/", StringComparison.OrdinalIgnoreCase))
        {
            normalized = normalized["Textures/".Length..];
        }

        normalized = StripImageSuffixes(normalized);
        string fullKey = normalized.ToLowerInvariant();
        string baseKey = fullKey;
        int slash = fullKey.LastIndexOf('/');
        if (slash >= 0)
        {
            baseKey = fullKey[(slash + 1)..];
        }

        lock (Gate)
        {
            EnsureIndex();
            if (fullIndex is not null && fullIndex.TryGetValue(fullKey, out string fullPath))
            {
                return fullPath;
            }

            if (baseIndex is not null && baseIndex.TryGetValue(baseKey, out string basePath))
            {
                return basePath;
            }
        }

        return null;
    }

    private static bool PathsEqual(string left, string right)
    {
        try
        {
            return string.Equals(Path.GetFullPath(left), Path.GetFullPath(right), StringComparison.Ordinal);
        }
        catch
        {
            return string.Equals(left, right, StringComparison.Ordinal);
        }
    }

    private static bool RgbaEquals(byte[] left, byte[] right)
    {
        return left is not null && right is not null && left.Length == right.Length
            && left.AsSpan().SequenceEqual(right);
    }

    private static bool TryDecodeCompressedMip0(
        byte[] compressedData,
        int format,
        int mipLevels,
        int width,
        int height,
        out byte[] rgba)
    {
        rgba = null;
        if (compressedData is null || width <= 0 || height <= 0)
        {
            return false;
        }

        if (format == CompressedFormatRgba8Unorm)
        {
            int byteCount = checked(width * height * 4);
            if (compressedData.Length < byteCount)
            {
                return false;
            }

            rgba = new byte[byteCount];
            Buffer.BlockCopy(compressedData, 0, rgba, 0, byteCount);
            return true;
        }

        if (format == CompressedFormatBc7Unorm)
        {
            return TextureCompression.TryDecodeBc7(compressedData, width, height, Math.Max(1, mipLevels), out rgba);
        }

        if (format == CompressedFormatBc4Unorm)
        {
            return TryDecodeBc4Mip0(compressedData, width, height, out rgba);
        }

        return false;
    }

    private static bool TryDecodeBc4Mip0(byte[] compressedData, int width, int height, out byte[] rgba)
    {
        rgba = null;
        long levelBytes = (long)Math.Max(1, (width + 3) / 4) * Math.Max(1, (height + 3) / 4) * 8;
        if (levelBytes <= 0 || levelBytes > int.MaxValue || compressedData.Length < levelBytes)
        {
            return false;
        }

        var level0 = new byte[(int)levelBytes];
        Buffer.BlockCopy(compressedData, 0, level0, 0, level0.Length);
        try
        {
            var decoder = new BCnEncoder.Decoder.BcDecoder();
            BCnEncoder.Shared.ColorRgba32[] pixels = decoder.DecodeRaw(
                level0, width, height, BCnEncoder.Shared.CompressionFormat.Bc4);
            if (pixels is null || pixels.Length != (long)width * height)
            {
                return false;
            }

            rgba = new byte[pixels.Length * 4];
            for (int i = 0; i < pixels.Length; i++)
            {
                byte value = pixels[i].r;
                rgba[i * 4] = value;
                rgba[i * 4 + 1] = value;
                rgba[i * 4 + 2] = value;
                rgba[i * 4 + 3] = 255;
            }

            return true;
        }
        catch
        {
            rgba = null;
            return false;
        }
    }

    private static void EnsureDdsIndex()
    {
        string ddsRoot;
        try
        {
            ddsRoot = Path.GetFullPath(Path.Combine(Root, "..", "dds-originals"));
        }
        catch
        {
            return;
        }

        if (ddsIndex is not null && string.Equals(ddsIndexedRoot, ddsRoot, StringComparison.Ordinal))
        {
            return;
        }

        ddsIndex = new Dictionary<string, string>(StringComparer.Ordinal);
        ddsBaseIndex = new Dictionary<string, string>(StringComparer.Ordinal);
        ddsIndexedRoot = ddsRoot;
        if (!Directory.Exists(ddsRoot))
        {
            return;
        }

        var splitFiles = new List<string>(Directory.EnumerateFiles(ddsRoot, "*.dds.split", SearchOption.AllDirectories));
        splitFiles.Sort(StringComparer.Ordinal);
        foreach (string path in splitFiles)
        {
            string relative = Path.GetRelativePath(ddsRoot, path).Replace('\\', '/');
            string key = StripImageSuffixes(relative).ToLowerInvariant();
            if (!ddsIndex.ContainsKey(key))
            {
                ddsIndex[key] = path;
            }
        }

        var plainFiles = new List<string>();
        foreach (string path in Directory.EnumerateFiles(ddsRoot, "*.dds", SearchOption.AllDirectories))
        {
            if (!path.EndsWith(".dds.split", StringComparison.OrdinalIgnoreCase))
            {
                plainFiles.Add(path);
            }
        }

        plainFiles.Sort(StringComparer.Ordinal);
        foreach (string path in plainFiles)
        {
            string relative = Path.GetRelativePath(ddsRoot, path).Replace('\\', '/');
            string key = StripImageSuffixes(relative).ToLowerInvariant();
            if (!ddsIndex.ContainsKey(key))
            {
                ddsIndex[key] = path;
            }
        }

        var ambiguousBase = new HashSet<string>(StringComparer.Ordinal);
        foreach (KeyValuePair<string, string> entry in ddsIndex)
        {
            string key = entry.Key;
            int slash = key.LastIndexOf('/');
            string baseKey = slash >= 0 ? key[(slash + 1)..] : key;
            if (ambiguousBase.Contains(baseKey))
            {
                continue;
            }

            if (ddsBaseIndex.TryGetValue(baseKey, out string existing) && !string.Equals(existing, entry.Value, StringComparison.Ordinal))
            {
                ddsBaseIndex.Remove(baseKey);
                ambiguousBase.Add(baseKey);
                continue;
            }

            ddsBaseIndex[baseKey] = entry.Value;
        }
    }

    public static List<string> FindByFolder(string folder)
    {
        var results = new List<string>();
        if (string.IsNullOrEmpty(Root) || string.IsNullOrEmpty(folder))
        {
            return results;
        }

        string normalized = folder.Replace('\\', '/').Trim('/');
        if (normalized.StartsWith("Textures/", StringComparison.OrdinalIgnoreCase))
        {
            normalized = normalized["Textures/".Length..];
        }

        string fullPrefix = normalized.ToLowerInvariant() + "/";
        string last = fullPrefix.TrimEnd('/');
        int slash = last.LastIndexOf('/');
        string basePrefix = slash >= 0 ? last[(slash + 1)..] : last;

        lock (Gate)
        {
            EnsureIndex();
            foreach (string key in fullIndex.Keys)
            {
                if (key.StartsWith(fullPrefix, StringComparison.Ordinal))
                {
                    results.Add(displayIndex.TryGetValue(key, out string shown) ? shown : key);
                }
            }

            if (results.Count == 0)
            {
                foreach (string key in fullIndex.Keys)
                {
                    string baseName = key;
                    int idx = key.LastIndexOf('/');
                    if (idx >= 0)
                    {
                        baseName = key[(idx + 1)..];
                    }

                    bool matches = baseName.StartsWith(basePrefix, StringComparison.Ordinal) ||
                                   (basePrefix.Length >= 6 && baseName.Contains(basePrefix, StringComparison.Ordinal));
                    if (matches)
                    {
                        results.Add(displayIndex.TryGetValue(key, out string shown) ? shown : key);
                    }
                }
            }
        }

        results.Sort(StringComparer.Ordinal);
        return results;
    }

    public static bool TryDecodeBytes(byte[] data, out int width, out int height, out byte[] rgba)
    {
        width = 0;
        height = 0;
        rgba = null;
        if (data is null || data.Length == 0)
        {
            return false;
        }

        using var decoded = SKBitmap.Decode(data);
        if (decoded is null)
        {
            return false;
        }

        using var bitmap = decoded.Copy(SKColorType.Rgba8888);
        if (bitmap is null)
        {
            return false;
        }

        width = bitmap.Width;
        height = bitmap.Height;
        rgba = new byte[bitmap.BytesPerPixel * width * height];
        IntPtr pixels = bitmap.GetPixels();
        if (pixels != IntPtr.Zero)
        {
            System.Runtime.InteropServices.Marshal.Copy(pixels, rgba, 0, rgba.Length);
        }

        if (bitmap.AlphaType == SKAlphaType.Premul)
        {
            Unpremultiply(rgba);
        }

        return true;
    }

    public static byte[] EncodePng(int width, int height, byte[] rgba)
    {
        if (width <= 0 || height <= 0 || rgba is null)
        {
            return null;
        }

        var info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        using var bitmap = new SKBitmap(info);
        IntPtr pixels = bitmap.GetPixels();
        if (pixels == IntPtr.Zero)
        {
            return null;
        }

        System.Runtime.InteropServices.Marshal.Copy(rgba, 0, pixels, Math.Min(rgba.Length, bitmap.BytesPerPixel * width * height));
        using var image = SKImage.FromBitmap(bitmap);
        using var encoded = image.Encode(SKEncodedImageFormat.Png, 100);
        return encoded?.ToArray();
    }

    private static void Unpremultiply(byte[] rgba)
    {
        for (int i = 0; i + 3 < rgba.Length; i += 4)
        {
            int alpha = rgba[i + 3];
            if (alpha == 0)
            {
                rgba[i] = 0;
                rgba[i + 1] = 0;
                rgba[i + 2] = 0;
            }
            else if (alpha < 255)
            {
                rgba[i] = (byte)Math.Min(255, rgba[i] * 255 / alpha);
                rgba[i + 1] = (byte)Math.Min(255, rgba[i + 1] * 255 / alpha);
                rgba[i + 2] = (byte)Math.Min(255, rgba[i + 2] * 255 / alpha);
            }
        }
    }

    private static string StripImageSuffixes(string value)
    {
        string result = value;
        string[] suffixes = { ".dds.split", ".split", ".png", ".jpg", ".jpeg", ".psd", ".dds" };
        bool changed = true;
        while (changed)
        {
            changed = false;
            foreach (string suffix in suffixes)
            {
                if (result.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                {
                    result = result[..^suffix.Length];
                    changed = true;
                }
            }
        }

        return result;
    }

    private static void EnsureIndex()
    {
        if (fullIndex is not null && string.Equals(indexedRoot, Root, StringComparison.Ordinal))
        {
            return;
        }

        if (string.IsNullOrEmpty(Root) || !Directory.Exists(Root))
        {
            fullIndex ??= new Dictionary<string, string>(StringComparer.Ordinal);
            baseIndex ??= new Dictionary<string, string>(StringComparer.Ordinal);
            displayIndex ??= new Dictionary<string, string>(StringComparer.Ordinal);
            return;
        }

        fullIndex = new Dictionary<string, string>(StringComparer.Ordinal);
        baseIndex = new Dictionary<string, string>(StringComparer.Ordinal);
        displayIndex = new Dictionary<string, string>(StringComparer.Ordinal);
        indexedRoot = Root;

        var topFiles = new List<string>(Directory.EnumerateFiles(Root, "*.png", SearchOption.TopDirectoryOnly));
        topFiles.Sort(StringComparer.Ordinal);
        foreach (string path in topFiles)
        {
            AddToIndex(path, StripImageSuffixes(Path.GetFileName(path)).ToLowerInvariant());
        }

        var allFiles = new List<string>(Directory.EnumerateFiles(Root, "*.png", SearchOption.AllDirectories));
        allFiles.Sort(StringComparer.Ordinal);
        foreach (string path in allFiles)
        {
            string relative = Path.GetRelativePath(Root, path).Replace('\\', '/');
            relative = StripImageSuffixes(relative);
            AddToIndex(path, relative.ToLowerInvariant());
        }
    }

    private static void AddToIndex(string path, string fullKey)
    {
        if (displayIndex is not null && !displayIndex.ContainsKey(fullKey))
        {
            string shown = path;
            if (!string.IsNullOrEmpty(Root))
            {
                string relative = Path.GetRelativePath(Root, path).Replace('\\', '/');
                relative = StripImageSuffixes(relative);
                shown = relative;
            }

            displayIndex[fullKey] = shown;
        }

        if (!fullIndex.ContainsKey(fullKey))
        {
            fullIndex[fullKey] = path;
        }

        string baseKey = fullKey;
        int slash = fullKey.LastIndexOf('/');
        if (slash >= 0)
        {
            baseKey = fullKey[(slash + 1)..];
        }

        if (!baseIndex.ContainsKey(baseKey))
        {
            baseIndex[baseKey] = path;
        }
    }
}
