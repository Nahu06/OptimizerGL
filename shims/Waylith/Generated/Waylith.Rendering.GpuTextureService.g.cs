using System.IO.Compression;
using System.Security.Cryptography;

namespace Waylith.Rendering
{
    public unsafe static class GpuTextureService
    {
        public static global::System.Int32 PackTextureHits;
        public static global::System.Int32 PackTextureMisses;

        public static global::System.Boolean TryLoadKeyedTextureCache(global::System.String cacheKey, out global::Waylith.Rendering.LoadedTextureData loadedTexture)
        {
            loadedTexture = default;
            if (string.IsNullOrEmpty(cacheKey))
            {
                return false;
            }

            if (KeyedCacheIO.TryReadBc7(
                    GetBc7CacheFilePath(cacheKey),
                    out int bc7Width,
                    out int bc7Height,
                    out int bc7Mips,
                    out byte[][] bc7Levels,
                    out int bc7Swizzle))
            {
                loadedTexture = new global::Waylith.Rendering.LoadedTextureData(
                    bc7Width,
                    bc7Height,
                    bc7Mips,
                    global::Waylith.Rendering.LoadedTextureFormat.Bc7,
                    bc7Levels,
                    true,
                    null,
                    default);
                PackTextureHits++;
                global::RimWorld.Engine.Engine.Log.Message($"[keyedcache] hit BC7 {ShortKey(cacheKey)} {bc7Width}x{bc7Height}");
                return true;
            }

            if (KeyedCacheIO.TryReadBc3(
                    GetBc3CacheFilePath(cacheKey),
                    out int bc3Width,
                    out int bc3Height,
                    out int bc3Mips,
                    out byte[][] bc3Levels,
                    out int bc3Swizzle))
            {
                loadedTexture = new global::Waylith.Rendering.LoadedTextureData(
                    bc3Width,
                    bc3Height,
                    bc3Mips,
                    global::Waylith.Rendering.LoadedTextureFormat.Dxt5,
                    bc3Levels,
                    true,
                    null,
                    default);
                PackTextureHits++;
                global::RimWorld.Engine.Engine.Log.Message($"[keyedcache] hit BC3 {ShortKey(cacheKey)} {bc3Width}x{bc3Height}");
                return true;
            }

            string path = GetCacheFilePath(cacheKey);
            if (!KeyedCacheIO.TryRead(path, out int w, out int h, out int mips, out byte[] rgba))
            {
                PackTextureMisses++;
                global::RimWorld.Engine.Engine.Log.Message($"[keyedcache] miss {ShortKey(cacheKey)}");
                return false;
            }

            loadedTexture = new global::Waylith.Rendering.LoadedTextureData(
                w, h, mips, global::Waylith.Rendering.LoadedTextureFormat.Rgba32, new[] { rgba }, true, null, default);
            PackTextureHits++;
            global::RimWorld.Engine.Engine.Log.Message($"[keyedcache] hit {ShortKey(cacheKey)} {w}x{h}");
            return true;
        }

        public static global::System.Threading.Tasks.Task BeginWriteKeyedTextureCache(global::System.String cacheKey, global::Waylith.Rendering.Texture2D texture)
        {
            if (string.IsNullOrEmpty(cacheKey) || texture is null || texture.OwnerTextureId == 0)
            {
                return global::System.Threading.Tasks.Task.CompletedTask;
            }

            int ownerId = texture.OwnerTextureId;
            var info = global::RimWorld.Engine.Engine.GetTexture(ownerId);
            if (info?.CompressedData is not null
                && info.CompressedFormat == global::RimWorld.Engine.TextureLibrary.CompressedFormatBc7Unorm)
            {
                byte[][] levels = global::RimWorld.Engine.TextureCompression.SplitBc7Levels(
                    info.CompressedData,
                    info.Width,
                    info.Height,
                    Math.Max(1, info.MipLevels));
                if (levels is null)
                {
                    global::RimWorld.Engine.Engine.Log.Warning($"[keyedcache] blocks BC7 inválidos para {ShortKey(cacheKey)}");
                    return global::System.Threading.Tasks.Task.CompletedTask;
                }

                return BeginWriteKeyedTextureCache(cacheKey, new global::Waylith.Rendering.LoadedTextureData(
                    info.Width,
                    info.Height,
                    levels.Length,
                    global::Waylith.Rendering.LoadedTextureFormat.Bc7,
                    levels,
                    true,
                    null,
                    default));
            }

            if (info?.CompressedData is not null
                && info.CompressedFormat == global::RimWorld.Engine.TextureLibrary.CompressedFormatBc3Unorm)
            {
                byte[][] bc3Levels = global::RimWorld.Engine.TextureCompression.SplitBc3Levels(
                    info.CompressedData,
                    info.Width,
                    info.Height,
                    Math.Max(1, info.MipLevels));
                if (bc3Levels is null)
                {
                    global::RimWorld.Engine.Engine.Log.Warning($"[keyedcache] blocks BC3 inválidos para {ShortKey(cacheKey)}");
                    return global::System.Threading.Tasks.Task.CompletedTask;
                }

                return BeginWriteKeyedTextureCache(cacheKey, new global::Waylith.Rendering.LoadedTextureData(
                    info.Width,
                    info.Height,
                    bc3Levels.Length,
                    global::Waylith.Rendering.LoadedTextureFormat.Dxt5,
                    bc3Levels,
                    true,
                    null,
                    default));
            }

            global::System.Threading.Tasks.Task<byte[]> pixelsTask;
            try
            {
                pixelsTask = global::RimWorld.Engine.Engine.Graphics.ReadTexturePixelsAsync(ownerId);
            }
            catch (global::System.Exception exception)
            {
                global::RimWorld.Engine.Engine.Log.Warning($"[keyedcache] readback fallo: {exception.Message}");
                return global::System.Threading.Tasks.Task.CompletedTask;
            }

            string path = GetCacheFilePath(cacheKey);
            return pixelsTask.ContinueWith(completed =>
            {
                try
                {
                    if (completed.IsFaulted)
                    {
                        global::RimWorld.Engine.Engine.Log.Warning($"[keyedcache] escritura fallo: {completed.Exception?.GetBaseException().Message}");
                        return;
                    }

                    byte[] rgba = completed.Result;
                    var current = global::RimWorld.Engine.Engine.GetTexture(ownerId);
                    if (rgba is null || current is null || current.Width <= 0 || current.Height <= 0)
                    {
                        return;
                    }

                    int mipCount = current.MipCount > 0
                        ? current.MipCount
                        : current.Mipmapped
                            ? global::RimWorld.Engine.TextureCompression.GetFullMipCount(current.Width, current.Height)
                            : 1;
                    KeyedCacheIO.Write(path, current.Width, current.Height, mipCount, rgba);
                    global::RimWorld.Engine.Engine.Log.Message($"[keyedcache] write {ShortKey(cacheKey)} {current.Width}x{current.Height}");
                }
                catch (global::System.Exception exception)
                {
                    global::RimWorld.Engine.Engine.Log.Warning($"[keyedcache] escritura fallo: {exception.Message}");
                }
            }, global::System.Threading.Tasks.TaskScheduler.Default);
        }

        public static global::System.Threading.Tasks.Task BeginWriteKeyedTextureCache(global::System.String cacheKey, global::Waylith.Rendering.LoadedTextureData loaded)
        {
            bool bc7 = loaded.Format == global::Waylith.Rendering.LoadedTextureFormat.Bc7;
            bool bc3 = loaded.Format == global::Waylith.Rendering.LoadedTextureFormat.Dxt5;
            if (string.IsNullOrEmpty(cacheKey)
                || loaded.Levels is null
                || loaded.Levels.Length == 0
                || loaded.Levels[0] is null
                || (!bc7 && !bc3 && loaded.Format != global::Waylith.Rendering.LoadedTextureFormat.Rgba32)
                || loaded.Width <= 0
                || loaded.Height <= 0
                || ((bc7 || bc3) && !global::RimWorld.Engine.TextureCompression.AreBc7LevelsValid(loaded.Levels, loaded.Width, loaded.Height)))
            {
                return global::System.Threading.Tasks.Task.CompletedTask;
            }

            string path = bc7 ? GetBc7CacheFilePath(cacheKey) : bc3 ? GetBc3CacheFilePath(cacheKey) : GetCacheFilePath(cacheKey);
            byte[] rgba = bc7 || bc3 ? null : loaded.Levels[0];
            int w = loaded.Width;
            int h = loaded.Height;
            int mips = bc7 || bc3 ? loaded.Levels.Length : Math.Max(1, loaded.MipCount);
            return global::System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    if (bc7)
                    {
                        KeyedCacheIO.WriteBc7(path, w, h, loaded);
                    }
                    else if (bc3)
                    {
                        KeyedCacheIO.WriteBc3(path, w, h, loaded);
                    }
                    else
                    {
                        KeyedCacheIO.Write(path, w, h, mips, rgba);
                    }

                    global::RimWorld.Engine.Engine.Log.Message($"[keyedcache] write {(bc7 ? "BC7 " : bc3 ? "BC3 " : "")}{ShortKey(cacheKey)} {w}x{h}");
                }
                catch (global::System.Exception exception)
                {
                    global::RimWorld.Engine.Engine.Log.Warning($"[keyedcache] escritura fallo: {exception.Message}");
                }
            });
        }

        public static global::Waylith.Rendering.GpuTextureAllocation CreateEmptyTexture2D(global::System.String label, global::System.Int32 width, global::System.Int32 height, global::System.Int32 mipCount, global::Brutal.VulkanApi.VkFormat format, global::Brutal.VulkanApi.VkImageUsageFlags additionalUsage, global::Waylith.Graphics.GpuMemoryCategory category) { return default; }

        public static void RetireDeferredDisposalsAfterIdle() { }

        public static global::System.Boolean TryOpenKeyedTextureCache(global::System.String cacheKey, out global::Waylith.Graphics.Textures.ITextureCacheSource source)
        {
            source = null;
            if (string.IsNullOrEmpty(cacheKey))
            {
                return false;
            }

            string bc7Path = GetBc7CacheFilePath(cacheKey);
            string bc3Path = GetBc3CacheFilePath(cacheKey);
            string path = File.Exists(bc7Path) ? bc7Path : File.Exists(bc3Path) ? bc3Path : GetCacheFilePath(cacheKey);
            if (!File.Exists(path))
            {
                PackTextureMisses++;
                global::RimWorld.Engine.Engine.Log.Message($"[keyedcache] miss {ShortKey(cacheKey)}");
                return false;
            }

            source = new global::Waylith.Rendering.KeyedCacheFileSource { FilePath = path };
            PackTextureHits++;
            global::RimWorld.Engine.Engine.Log.Message($"[keyedcache] hit {ShortKey(cacheKey)}");
            return true;
        }

        public static void FlushTextureCache() { }

        internal static string GetCacheFilePath(string cacheKey)
        {
            return GetCacheFilePath(cacheKey, ".bin");
        }

        internal static string GetBc7CacheFilePath(string cacheKey)
        {
            return GetCacheFilePath(cacheKey, ".bc7");
        }

        internal static string GetBc3CacheFilePath(string cacheKey)
        {
            return GetCacheFilePath(cacheKey, ".bc3");
        }

        private static string GetCacheFilePath(string cacheKey, string extension)
        {
            string root = global::RimWorld.Engine.Engine.CachePath;
            string dir;
            if (!string.IsNullOrWhiteSpace(root) && root != ".")
            {
                dir = Path.Combine(root, "keyedcache");
            }
            else
            {
                string persistent = global::RimWorld.Engine.Engine.PersistentDataPath;
                dir = !string.IsNullOrWhiteSpace(persistent) && persistent != "."
                    ? Path.Combine(persistent, "cache", "keyedcache")
                    : Path.Combine(Path.GetTempPath(), "rimworld-opengl", "keyedcache");
            }

            return Path.Combine(dir, SanitizeKey(cacheKey) + extension);
        }

        private static string SanitizeKey(string cacheKey)
        {
            var chars = new char[cacheKey.Length];
            for (int i = 0; i < cacheKey.Length; i++)
            {
                char c = cacheKey[i];
                chars[i] = char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '_';
            }

            string sanitized = new string(chars);
            if (sanitized.Length <= 100)
            {
                return sanitized;
            }

            byte[] hash = SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(cacheKey));
            return sanitized[..40] + "_" + Convert.ToHexString(hash)[..24];
        }

        private static string ShortKey(string cacheKey)
        {
            return cacheKey is null ? "" : cacheKey.Length <= 12 ? cacheKey : cacheKey[..12];
        }
    }

    internal sealed class KeyedCacheFileSource : global::Waylith.Graphics.Textures.ITextureCacheSource
    {
        public string FilePath;

        public void Dispose()
        {
        }
    }

    internal static class KeyedCacheIO
    {
        private static readonly byte[] Magic = { (byte)'O', (byte)'G', (byte)'K', (byte)'C', (byte)'1', 0, 0, 0 };
        private static readonly byte[] Bc7Magic = { (byte)'O', (byte)'G', (byte)'B', (byte)'C', (byte)'7', 1, 0, 0 };
        private static readonly byte[] Bc3Magic = { (byte)'O', (byte)'G', (byte)'B', (byte)'C', (byte)'3', 1, 0, 0 };

        internal static bool TryRead(string path, out int width, out int height, out int mips, out byte[] rgba)
        {
            width = 0;
            height = 0;
            mips = 0;
            rgba = null;
            try
            {
                if (!File.Exists(path))
                {
                    return false;
                }

                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                using var reader = new BinaryReader(stream);
                byte[] magic = reader.ReadBytes(Magic.Length);
                if (magic.Length != Magic.Length)
                {
                    return false;
                }

                for (int i = 0; i < Magic.Length; i++)
                {
                    if (magic[i] != Magic[i])
                    {
                        return false;
                    }
                }

                width = reader.ReadInt32();
                height = reader.ReadInt32();
                mips = reader.ReadInt32();
                int rawLength = reader.ReadInt32();
                if (width <= 0 || height <= 0 || rawLength != (long)width * height * 4)
                {
                    return false;
                }

                using var deflate = new DeflateStream(stream, CompressionMode.Decompress, leaveOpen: true);
                using var memory = new MemoryStream(rawLength);
                deflate.CopyTo(memory);
                rgba = memory.ToArray();
                return rgba.Length == rawLength;
            }
            catch
            {
                width = 0;
                height = 0;
                mips = 0;
                rgba = null;
                return false;
            }
        }

        internal static bool TryReadBc7(
            string path,
            out int width,
            out int height,
            out int mips,
            out byte[][] levels,
            out int swizzle)
        {
            width = 0;
            height = 0;
            mips = 0;
            levels = null;
            swizzle = 0;
            try
            {
                if (!File.Exists(path))
                {
                    return false;
                }

                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                using var reader = new BinaryReader(stream);
                byte[] magic = reader.ReadBytes(Bc7Magic.Length);
                if (magic.Length != Bc7Magic.Length)
                {
                    return false;
                }

                for (int i = 0; i < Bc7Magic.Length; i++)
                {
                    if (magic[i] != Bc7Magic[i])
                    {
                        return false;
                    }
                }

                width = reader.ReadInt32();
                height = reader.ReadInt32();
                mips = reader.ReadInt32();
                int format = reader.ReadInt32();
                swizzle = reader.ReadInt32();
                int levelCount = reader.ReadInt32();
                if (width <= 0
                    || height <= 0
                    || format != (int)global::Waylith.Rendering.LoadedTextureFormat.Bc7
                    || levelCount <= 0
                    || levelCount > 32
                    || levelCount != mips)
                {
                    return false;
                }

                var readLevels = new byte[levelCount][];
                int levelWidth = width;
                int levelHeight = height;
                for (int i = 0; i < levelCount; i++)
                {
                    long expected = GetBc7LevelSize(levelWidth, levelHeight);
                    int length = reader.ReadInt32();
                    if (expected <= 0
                        || expected > int.MaxValue
                        || length != expected
                        || length < 0
                        || length > stream.Length - stream.Position)
                    {
                        return false;
                    }

                    readLevels[i] = reader.ReadBytes(length);
                    if (readLevels[i].Length != length)
                    {
                        return false;
                    }

                    levelWidth = Math.Max(1, levelWidth / 2);
                    levelHeight = Math.Max(1, levelHeight / 2);
                }

                if (stream.Position != stream.Length
                    || !global::RimWorld.Engine.TextureCompression.AreBc7LevelsValid(readLevels, width, height))
                {
                    return false;
                }

                levels = readLevels;
                return true;
            }
            catch
            {
                width = 0;
                height = 0;
                mips = 0;
                levels = null;
                swizzle = 0;
                return false;
            }
        }

        internal static bool TryReadBc3(
            string path,
            out int width,
            out int height,
            out int mips,
            out byte[][] levels,
            out int swizzle)
        {
            width = 0;
            height = 0;
            mips = 0;
            levels = null;
            swizzle = 0;
            try
            {
                if (!File.Exists(path))
                {
                    return false;
                }

                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                using var reader = new BinaryReader(stream);
                byte[] magic = reader.ReadBytes(Bc3Magic.Length);
                if (magic.Length != Bc3Magic.Length)
                {
                    return false;
                }

                for (int i = 0; i < Bc3Magic.Length; i++)
                {
                    if (magic[i] != Bc3Magic[i])
                    {
                        return false;
                    }
                }

                width = reader.ReadInt32();
                height = reader.ReadInt32();
                mips = reader.ReadInt32();
                int format = reader.ReadInt32();
                swizzle = reader.ReadInt32();
                int levelCount = reader.ReadInt32();
                if (width <= 0
                    || height <= 0
                    || format != (int)global::Waylith.Rendering.LoadedTextureFormat.Dxt5
                    || levelCount <= 0
                    || levelCount > 32
                    || levelCount != mips)
                {
                    return false;
                }

                var readLevels = new byte[levelCount][];
                int levelWidth = width;
                int levelHeight = height;
                for (int i = 0; i < levelCount; i++)
                {
                    long expected = GetBc7LevelSize(levelWidth, levelHeight);
                    int length = reader.ReadInt32();
                    if (expected <= 0
                        || expected > int.MaxValue
                        || length != expected
                        || length < 0
                        || length > stream.Length - stream.Position)
                    {
                        return false;
                    }

                    readLevels[i] = reader.ReadBytes(length);
                    if (readLevels[i].Length != length)
                    {
                        return false;
                    }

                    levelWidth = Math.Max(1, levelWidth / 2);
                    levelHeight = Math.Max(1, levelHeight / 2);
                }

                if (stream.Position != stream.Length
                    || !global::RimWorld.Engine.TextureCompression.AreBc7LevelsValid(readLevels, width, height))
                {
                    return false;
                }

                levels = readLevels;
                return true;
            }
            catch
            {
                width = 0;
                height = 0;
                mips = 0;
                levels = null;
                swizzle = 0;
                return false;
            }
        }

        internal static void Write(string path, int width, int height, int mips, byte[] rgba)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp-" + Guid.NewGuid().ToString("N");
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
                {
                    writer.Write(Magic);
                    writer.Write(width);
                    writer.Write(height);
                    writer.Write(mips);
                    writer.Write(rgba.Length);
                }

                using (var deflate = new DeflateStream(stream, CompressionLevel.Fastest, leaveOpen: true))
                {
                    deflate.Write(rgba, 0, rgba.Length);
                }
            }

            File.Move(temp, path, true);
        }

        internal static void WriteBc7(string path, int width, int height, global::Waylith.Rendering.LoadedTextureData loaded)
        {
            if (loaded.Format != global::Waylith.Rendering.LoadedTextureFormat.Bc7
                || !global::RimWorld.Engine.TextureCompression.AreBc7LevelsValid(loaded.Levels, width, height))
            {
                throw new InvalidDataException("cadena BC7 inválida");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
                {
                    writer.Write(Bc7Magic);
                    writer.Write(width);
                    writer.Write(height);
                    writer.Write(loaded.Levels.Length);
                    writer.Write((int)global::Waylith.Rendering.LoadedTextureFormat.Bc7);
                    writer.Write(0);
                    writer.Write(loaded.Levels.Length);
                    foreach (byte[] level in loaded.Levels)
                    {
                        writer.Write(level.Length);
                        writer.Write(level);
                    }
                }

                File.Move(temp, path, true);
            }
            catch
            {
                if (File.Exists(temp))
                {
                    File.Delete(temp);
                }

                throw;
            }
        }

        internal static void WriteBc3(string path, int width, int height, global::Waylith.Rendering.LoadedTextureData loaded)
        {
            if (loaded.Format != global::Waylith.Rendering.LoadedTextureFormat.Dxt5
                || !global::RimWorld.Engine.TextureCompression.AreBc7LevelsValid(loaded.Levels, width, height))
            {
                throw new InvalidDataException("cadena BC3 inválida");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
                {
                    writer.Write(Bc3Magic);
                    writer.Write(width);
                    writer.Write(height);
                    writer.Write(loaded.Levels.Length);
                    writer.Write((int)global::Waylith.Rendering.LoadedTextureFormat.Dxt5);
                    writer.Write(0);
                    writer.Write(loaded.Levels.Length);
                    foreach (byte[] level in loaded.Levels)
                    {
                        writer.Write(level.Length);
                        writer.Write(level);
                    }
                }

                File.Move(temp, path, true);
            }
            catch
            {
                if (File.Exists(temp))
                {
                    File.Delete(temp);
                }

                throw;
            }
        }

        private static long GetBc7LevelSize(int width, int height)
        {
            long blocksX = Math.Max(1, (width + 3) / 4);
            long blocksY = Math.Max(1, (height + 3) / 4);
            return blocksX * blocksY * 16;
        }
    }
}
