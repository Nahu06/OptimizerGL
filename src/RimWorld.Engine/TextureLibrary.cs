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
    private static Dictionary<string, string> ddsBaseIndex;
    private static string ddsIndexedRoot;
    private static readonly Dictionary<string, (int Width, int Height, byte[] Data, int Format, int MipLevels, int Swizzle)> DdsCache = new(StringComparer.Ordinal);
    private static Dictionary<string, TextureMeta> metaCache;
    private static string metaRoot;
    private static StreamWriter metaWriter;

    public struct TextureMeta
    {
        public bool Valid;
        public bool Compressed;
        public string SourcePath;
        public string SourceKey;
        public int Width;
        public int Height;
        public int Format;
        public int MipLevels;
        public int Swizzle;
        public long Stamp;
    }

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
            if (ddsBaseIndex is null || !ddsBaseIndex.TryGetValue(baseKey, out string path))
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

    public static bool TryGetTextureInfo(string resourcePath, out TextureMeta meta)
    {
        meta = default;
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
            EnsureMetaCache();
            if (metaCache.TryGetValue(fullKey, out TextureMeta cached) && cached.Valid && File.Exists(cached.SourcePath) && FileStamp(cached.SourcePath) == cached.Stamp)
            {
                if (string.IsNullOrEmpty(cached.SourceKey))
                {
                    cached.SourceKey = MakeSourceKey(cached.SourcePath, cached.Stamp);
                }
                meta = cached;
                return true;
            }

            if (!TryBuildTextureMeta(fullKey, baseKey, out TextureMeta built))
            {
                return false;
            }

            metaCache[fullKey] = built;
            AppendTextureMeta(fullKey, built);
            meta = built;
            return true;
        }
    }

    public static bool TryLoadCompressedPayload(string filePath, out int width, out int height, out byte[] data, out int format, out int mipLevels, out int swizzle)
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

        try
        {
            byte[] fileBytes = File.ReadAllBytes(filePath);
            return TryParseDds(fileBytes, out width, out height, out data, out format, out mipLevels, out swizzle);
        }
        catch
        {
            return false;
        }
    }

    public static bool TryLoadRgbaFile(string filePath, out int width, out int height, out byte[] rgba)
    {
        width = 0;
        height = 0;
        rgba = null;
        if (string.IsNullOrEmpty(filePath))
        {
            return false;
        }

        try
        {
            byte[] bytes = File.ReadAllBytes(filePath);
            return TryDecodeBytes(bytes, out width, out height, out rgba);
        }
        catch
        {
            return false;
        }
    }

    private static void EnsureMetaCache()
    {
        string rootKey = Root;
        if (metaCache is not null && string.Equals(metaRoot, rootKey, StringComparison.Ordinal))
        {
            return;
        }

        if (metaWriter is not null)
        {
            try
            {
                metaWriter.Dispose();
            }
            catch
            {
            }

            metaWriter = null;
        }

        metaCache = new Dictionary<string, TextureMeta>(StringComparer.Ordinal);
        metaRoot = rootKey;
        string metaPath = MetaPath();
        if (metaPath is null || !File.Exists(metaPath))
        {
            return;
        }

        bool needsRewrite = false;
        try
        {
            foreach (string line in File.ReadLines(metaPath))
            {
                string[] parts = line.Split('\t');
                if (parts.Length < 9 || !bool.TryParse(parts[1], out bool compressed)
                    || !int.TryParse(parts[3], out int width) || !int.TryParse(parts[4], out int height)
                    || !int.TryParse(parts[5], out int format) || !int.TryParse(parts[6], out int mipLevels)
                    || !int.TryParse(parts[7], out int swizzle) || !long.TryParse(parts[8], out long stamp))
                {
                    needsRewrite = true;
                    continue;
                }

                string stored = parts[2];
                if (Path.IsPathRooted(stored))
                {
                    string portableStored = ToStoredSourcePath(stored);
                    if (Path.IsPathRooted(portableStored))
                    {
                        needsRewrite = true;
                        continue;
                    }
                    needsRewrite = true;
                    stored = portableStored;
                }

                string sourcePath = ResolveStoredSourcePath(stored);
                metaCache[parts[0]] = new TextureMeta
                {
                    Valid = true,
                    Compressed = compressed,
                    SourcePath = sourcePath,
                    SourceKey = MakeSourceKey(sourcePath, stamp),
                    Width = width,
                    Height = height,
                    Format = format,
                    MipLevels = mipLevels,
                    Swizzle = swizzle,
                    Stamp = stamp
                };
            }
        }
        catch
        {
        }

        if (needsRewrite)
        {
            RewriteMetaCache(metaPath);
        }
    }

    private static void RewriteMetaCache(string metaPath)
    {
        try
        {
            string temp = metaPath + ".tmp";
            using (var writer = new StreamWriter(new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.Read), new System.Text.UTF8Encoding(false)))
            {
                foreach (var pair in metaCache)
                {
                    TextureMeta meta = pair.Value;
                    writer.WriteLine($"{pair.Key}\t{meta.Compressed}\t{ToStoredSourcePath(meta.SourcePath)}\t{meta.Width}\t{meta.Height}\t{meta.Format}\t{meta.MipLevels}\t{meta.Swizzle}\t{meta.Stamp}");
                }
            }
            File.Move(temp, metaPath, true);
        }
        catch
        {
        }
    }

    private static string AssetsRoot()
    {
        if (string.IsNullOrEmpty(Root))
        {
            return null;
        }

        try
        {
            string full = Path.GetFullPath(Root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return Path.GetDirectoryName(full);
        }
        catch
        {
            return null;
        }
    }

    private static string MetaPath()
    {
        string parent = AssetsRoot();
        return parent is null ? null : Path.Combine(parent, ".texture-meta.tsv");
    }

    private static string ToStoredSourcePath(string sourcePath)
    {
        if (string.IsNullOrEmpty(sourcePath))
        {
            return "";
        }

        string assets = AssetsRoot();
        if (!string.IsNullOrEmpty(assets))
        {
            try
            {
                string full = Path.GetFullPath(sourcePath);
                string prefix = assets.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
                StringComparison comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
                if (full.StartsWith(prefix, comparison))
                {
                    return full[prefix.Length..].Replace('\\', '/');
                }
            }
            catch
            {
            }
        }

        return sourcePath.Replace('\\', '/');
    }

    private static string ResolveStoredSourcePath(string stored)
    {
        if (string.IsNullOrEmpty(stored) || Path.IsPathRooted(stored))
        {
            return stored;
        }

        string assets = AssetsRoot();
        if (string.IsNullOrEmpty(assets))
        {
            return stored;
        }

        try
        {
            return Path.GetFullPath(Path.Combine(assets, stored.Replace('/', Path.DirectorySeparatorChar)));
        }
        catch
        {
            return stored;
        }
    }

    private static string MakeSourceKey(string sourcePath, long stamp)
    {
        return ToStoredSourcePath(sourcePath) + "|" + stamp;
    }

    private static TextureMeta CreateTextureMeta(bool compressed, string sourcePath, int width, int height, int format, int mipLevels, int swizzle)
    {
        long stamp = FileStamp(sourcePath);
        return new TextureMeta
        {
            Valid = true,
            Compressed = compressed,
            SourcePath = sourcePath,
            SourceKey = MakeSourceKey(sourcePath, stamp),
            Width = width,
            Height = height,
            Format = format,
            MipLevels = mipLevels,
            Swizzle = swizzle,
            Stamp = stamp
        };
    }

    private static void AppendTextureMeta(string key, TextureMeta meta)
    {
        string path = MetaPath();
        if (path is null)
        {
            return;
        }

        try
        {
            metaWriter ??= new StreamWriter(new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite), new System.Text.UTF8Encoding(false))
            {
                AutoFlush = true
            };
            metaWriter.WriteLine($"{key}\t{meta.Compressed}\t{ToStoredSourcePath(meta.SourcePath)}\t{meta.Width}\t{meta.Height}\t{meta.Format}\t{meta.MipLevels}\t{meta.Swizzle}\t{meta.Stamp}");
        }
        catch
        {
            metaWriter = null;
        }
    }

    private static bool TryBuildTextureMeta(string fullKey, string baseKey, out TextureMeta meta)
    {
        meta = default;
        string ddsPath = null;
        if (ddsBaseIndex is not null)
        {
            ddsBaseIndex.TryGetValue(baseKey, out ddsPath);
        }

        EnsureIndex();
        string pngPath = ResolveIndexedPath(fullKey, baseKey);
        if (ddsPath is not null && TryReadDdsHeader(ddsPath, out int dw, out int dh, out int format, out int mips, out int swizzle))
        {
            bool overlayDiffers = pngPath is not null && TryReadPngDimensions(pngPath, out int pw, out int ph) && (pw != dw || ph != dh);
            if (!overlayDiffers)
            {
                meta = CreateTextureMeta(true, ddsPath, dw, dh, format, mips, swizzle);
                return true;
            }

            if (pngPath is not null && TryReadPngDimensions(pngPath, out pw, out ph))
            {
                meta = CreateTextureMeta(false, pngPath, pw, ph, 0, 0, 0);
                return true;
            }
        }

        if (pngPath is not null && TryReadPngDimensions(pngPath, out int width, out int height))
        {
            meta = CreateTextureMeta(false, pngPath, width, height, 0, 0, 0);
            return true;
        }

        return false;
    }

    private static string ResolveIndexedPath(string fullKey, string baseKey)
    {
        if (fullIndex is not null && fullIndex.TryGetValue(fullKey, out string fullPath))
        {
            return fullPath;
        }

        if (baseIndex is not null && baseIndex.TryGetValue(baseKey, out string basePath))
        {
            return basePath;
        }

        return null;
    }

    private static long FileStamp(string path)
    {
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists)
            {
                return 0;
            }

            return unchecked(info.Length * 31 + info.LastWriteTimeUtc.Ticks);
        }
        catch
        {
            return 0;
        }
    }

    private static bool TryReadDdsHeader(string path, out int width, out int height, out int format, out int mipLevels, out int swizzle)
    {
        width = 0;
        height = 0;
        format = 0;
        mipLevels = 0;
        swizzle = 0;
        try
        {
            Span<byte> header = stackalloc byte[148];
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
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

            if (read < header.Length || header[0] != (byte)'D' || header[1] != (byte)'D' || header[2] != (byte)'S' || header[3] != (byte)' ')
            {
                return false;
            }

            int headerSize = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(header[4..]);
            int ddsHeight = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(header[12..]);
            int ddsWidth = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(header[16..]);
            int declaredMips = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(header[28..]);
            if (headerSize != 124 || ddsWidth <= 0 || ddsHeight <= 0 || header[84] != (byte)'D' || header[85] != (byte)'X' || header[86] != (byte)'1' || header[87] != (byte)'0')
            {
                return false;
            }

            int dxgiFormat = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(header[128..]);
            if (dxgiFormat == 98)
            {
                format = CompressedFormatBc7Unorm;
            }
            else if (dxgiFormat == 80)
            {
                format = CompressedFormatBc4Unorm;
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

            width = ddsWidth;
            height = ddsHeight;
            mipLevels = declaredMips < 1 ? 1 : Math.Min(declaredMips, expectedLevels);
            swizzle = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(header[32..]);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool TryReadPngDimensions(string path, out int width, out int height)
    {
        width = 0;
        height = 0;
        try
        {
            Span<byte> header = stackalloc byte[24];
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 32);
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

            width = (header[16] << 24) | (header[17] << 16) | (header[18] << 8) | header[19];
            height = (header[20] << 24) | (header[21] << 16) | (header[22] << 8) | header[23];
            return width > 0 && height > 0;
        }
        catch
        {
            return false;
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
        long profileStart = StartupProfiler.Begin();
        string ddsRoot;
        try
        {
            ddsRoot = Path.GetFullPath(Path.Combine(Root, "..", "dds-originals"));
        }
        catch
        {
            return;
        }

        if (ddsBaseIndex is not null && string.Equals(ddsIndexedRoot, ddsRoot, StringComparison.Ordinal))
        {
            return;
        }

        ddsBaseIndex = new Dictionary<string, string>(StringComparer.Ordinal);
        ddsIndexedRoot = ddsRoot;
        if (!Directory.Exists(ddsRoot))
        {
            return;
        }

        foreach (string path in Directory.EnumerateFiles(ddsRoot, "*.dds.split", SearchOption.AllDirectories))
        {
            string key = StripImageSuffixes(Path.GetFileName(path)).ToLowerInvariant();
            if (!ddsBaseIndex.ContainsKey(key))
            {
                ddsBaseIndex[key] = path;
            }
        }

        StartupProfiler.End("TextureLibrary.EnsureDdsIndex", profileStart);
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
        long profileStart = StartupProfiler.Begin();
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

        foreach (string path in Directory.EnumerateFiles(Root, "*.png", SearchOption.TopDirectoryOnly))
        {
            AddToIndex(path, StripImageSuffixes(Path.GetFileName(path)).ToLowerInvariant());
        }

        foreach (string path in Directory.EnumerateFiles(Root, "*.png", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(Root, path).Replace('\\', '/');
            relative = StripImageSuffixes(relative);
            AddToIndex(path, relative.ToLowerInvariant());
        }

        StartupProfiler.End("TextureLibrary.EnsureIndex", profileStart);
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
