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
    private static string ddsIndexedRoot;
    private static readonly Dictionary<string, (int Width, int Height, byte[] Data, int Format, int MipLevels, int Swizzle)> DdsCache = new(StringComparer.Ordinal);

    public const int CompressedFormatBc7Unorm = unchecked((int)0x8E8C);
    public const int CompressedFormatBc4Unorm = unchecked((int)0x8DBB);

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
            if (ddsIndex is null || !ddsIndex.TryGetValue(fullKey, out string path))
            {
                return false;
            }

            if (DdsCache.TryGetValue(path, out var cached))
            {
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

            if (PngOverlayDiffers(fullKey, baseKey, width, height))
            {
                return false;
            }

            DdsCache[path] = (width, height, data, format, mipLevels, swizzle);
            return true;
        }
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
            return false;
        }

        width = ddsWidth;
        height = ddsHeight;
        data = blocks;
        swizzle = BitConverter.ToInt32(fileBytes, 32);
        return true;
    }

    private static bool PngOverlayDiffers(string fullKey, string baseKey, int ddsWidth, int ddsHeight)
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

        try
        {
            using var stream = new FileStream(pngPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 32);
            Span<byte> header = stackalloc byte[24];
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

            if (read < 24 || header[0] != 0x89 || header[1] != 0x50 || header[2] != 0x4E || header[3] != 0x47)
            {
                return false;
            }

            int pngWidth = (header[16] << 24) | (header[17] << 16) | (header[18] << 8) | header[19];
            int pngHeight = (header[20] << 24) | (header[21] << 16) | (header[22] << 8) | header[23];
            return pngWidth != ddsWidth || pngHeight != ddsHeight;
        }
        catch
        {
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
        ddsIndexedRoot = ddsRoot;
        if (!Directory.Exists(ddsRoot))
        {
            return;
        }

        var ddsFiles = new List<string>(Directory.EnumerateFiles(ddsRoot, "*.dds.split", SearchOption.AllDirectories));
        ddsFiles.Sort(StringComparer.Ordinal);
        foreach (string path in ddsFiles)
        {
            string relative = Path.GetRelativePath(ddsRoot, path).Replace('\\', '/');
            string key = StripImageSuffixes(relative).ToLowerInvariant();
            if (!ddsIndex.ContainsKey(key))
            {
                ddsIndex[key] = path;
            }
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
