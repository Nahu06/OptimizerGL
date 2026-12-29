using System.Collections.Concurrent;

namespace RimWorld.Engine;

public enum EngineTextureFormat
{
    Unknown = -1,
    Rgba8 = 0,
    Bgra8 = 1,
    R8 = 2,
    Rg8 = 3,
    Rgba16 = 4,
    R16 = 5,
    Rg16 = 6,
    RFloat = 7,
    RgFloat = 8,
    RgbaFloat = 9,
    RgbaHalf = 10,
    RgHalf = 11,
    RHalf = 12
}

public static class Engine
{
    public static IGraphics Graphics { get; set; } = new HeadlessGraphics();
    public static IAudio Audio { get; set; } = new HeadlessAudio();
    public static ILog Log { get; set; } = new ConsoleLog();
    public static int ScreenWidth { get; set; } = 1920;
    public static int ScreenHeight { get; set; } = 1080;
    public static float DeltaTime { get; set; } = 0.0166667f;
    public static float UnscaledDeltaTime { get; set; } = 0.0166667f;
    public static float RealtimeSinceStartup { get; set; }
    public static float TimeValue { get; set; }
    public static float TimeSinceLevelLoad { get; set; }
    public static int FrameCount { get; set; }
    public static float TimeScale { get; set; } = 1f;
    private static volatile bool running = true;

    public static bool Running
    {
        get => running;
        set => running = value;
    }
    public static bool Headless { get; set; } = true;
    public static string DataPath { get; set; } = ".";
    public static string PersistentDataPath { get; set; } = ".";
    public static string CachePath { get; set; } = ".";
    public static string AssetsPath { get; set; } = ".";
    public static string TemporaryCachePath { get; set; } = "/tmp";
    public static string ConsoleLogPath { get; set; } = "Player.log";
    public static string ActiveSceneName { get; set; } = "Entry";
    public static int SceneLoadCounter;
    public static bool RunInBackground { get; set; } = true;
    public static int TargetFrameRate { get; set; } = 60;
    public static string LogPath { get; set; }
    public static string FontsPath { get; set; }
    public static string GameDataPath { get; set; }

    private static readonly Dictionary<int, TextureInfo> Textures = new();
    private static readonly Dictionary<int, HashSet<int>> AliasesBySource = new();
    private static readonly object TextureGate = new();
    private static readonly ConcurrentQueue<int> PendingTextureEvictions = new();
    private static readonly ConcurrentDictionary<int, byte> PendingTextureEvictionIds = new();
    public static long TextureRegistrationCount;
    public static Action<int> TextureCpuDataReleasedCallback;
    public static Action<int> TextureCompressedDataAdoptedCallback;

    public sealed class TextureInfo
    {
        public int Width;
        public int Height;
        public byte[] Rgba;
        public byte[] CompressedData;
        public int CompressedFormat;
        public int MipLevels;
        public int MipCount;
        public EngineTextureFormat Format = EngineTextureFormat.Rgba8;
        public int DepthBits;
        public int CompressedSwizzle;
        public int AliasId = -1;
        public float[] RgFloat;
        public int GlId = -1;
        public bool Repeat;
        public bool Linear = true;
        public bool Mipmapped = true;
        public string ReloadPath;
        public bool Dirty = true;
        public bool SamplingDirty;
    }

    public static void RegisterTexture(int id, int width, int height, byte[] rgba, bool repeat = false, bool linear = true, bool mipmapped = true, int mipCount = 0, EngineTextureFormat format = EngineTextureFormat.Rgba8, int depthBits = 0)
    {
        System.Threading.Interlocked.Increment(ref TextureRegistrationCount);
        int resolvedMipCount = ResolveMipCount(width, height, mipmapped, mipCount);
        lock (TextureGate)
        {
            if (Textures.TryGetValue(id, out var info))
            {
                if (info.Width != width || info.Height != height)
                {
                    info.GlId = -1;
                }
                UntrackAliasLocked(id, info);
                info.Width = width;
                info.Height = height;
                info.Rgba = rgba;
                info.ReloadPath = null;
                info.CompressedData = null;
                info.CompressedFormat = 0;
                info.MipLevels = 0;
                info.MipCount = resolvedMipCount;
                info.Format = format;
                info.DepthBits = depthBits;
                info.CompressedSwizzle = 0;
                info.AliasId = -1;
                info.RgFloat = null;
                info.Repeat = repeat;
                info.Linear = linear;
                info.Mipmapped = mipmapped;
                info.Dirty = true;
                info.SamplingDirty = true;
            }
            else
            {
                Textures[id] = new TextureInfo
                {
                    Width = width,
                    Height = height,
                    Rgba = rgba,
                    MipCount = resolvedMipCount,
                    Format = format,
                    DepthBits = depthBits,
                    Repeat = repeat,
                    Linear = linear,
                    Mipmapped = mipmapped
                };
            }
        }
    }

    public static void RegisterRgFloatTexture(int id, int width, int height, byte[] rgba, float[] rgFloat, bool repeat = false, bool linear = true, bool mipmapped = true, int mipCount = 0, EngineTextureFormat format = EngineTextureFormat.RgFloat, int depthBits = 0)
    {
        System.Threading.Interlocked.Increment(ref TextureRegistrationCount);
        int resolvedMipCount = ResolveMipCount(width, height, mipmapped, mipCount);
        lock (TextureGate)
        {
            if (Textures.TryGetValue(id, out var info))
            {
                if (info.Width != width || info.Height != height)
                {
                    info.GlId = -1;
                }
                UntrackAliasLocked(id, info);
                info.Width = width;
                info.Height = height;
                info.Rgba = rgba;
                info.ReloadPath = null;
                info.CompressedData = null;
                info.CompressedFormat = 0;
                info.MipLevels = 0;
                info.MipCount = resolvedMipCount;
                info.Format = format;
                info.DepthBits = depthBits;
                info.CompressedSwizzle = 0;
                info.AliasId = -1;
                info.RgFloat = rgFloat;
                info.Repeat = repeat;
                info.Linear = linear;
                info.Mipmapped = mipmapped;
                info.Dirty = true;
                info.SamplingDirty = true;
            }
            else
            {
                Textures[id] = new TextureInfo
                {
                    Width = width,
                    Height = height,
                    Rgba = rgba,
                    RgFloat = rgFloat,
                    MipCount = resolvedMipCount,
                    Format = format,
                    DepthBits = depthBits,
                    Repeat = repeat,
                    Linear = linear,
                    Mipmapped = mipmapped
                };
            }
        }
    }

    public static void RegisterTextureCompressed(int id, int width, int height, byte[] data, int format, int mipLevels, int swizzle, bool repeat = false, bool linear = true, bool mipmapped = true)
    {
        System.Threading.Interlocked.Increment(ref TextureRegistrationCount);
        Action<int> adoptedCallback;
        lock (TextureGate)
        {
            if (Textures.TryGetValue(id, out var info))
            {
                if (info.Width != width || info.Height != height)
                {
                    info.GlId = -1;
                }

                info.Width = width;
                info.Height = height;
                info.Rgba = null;
                info.CompressedData = data;
                info.CompressedFormat = format;
                info.MipLevels = mipLevels;
                info.MipCount = Math.Max(1, mipLevels);
                info.CompressedSwizzle = swizzle;
                UntrackAliasLocked(id, info);
                info.AliasId = -1;
                info.RgFloat = null;
                info.Repeat = repeat;
                info.Linear = linear;
                info.Mipmapped = mipmapped;
                info.Dirty = true;
                info.SamplingDirty = true;
            }
            else
            {
                Textures[id] = new TextureInfo
                {
                    Width = width,
                    Height = height,
                    CompressedData = data,
                    CompressedFormat = format,
                    MipLevels = mipLevels,
                    MipCount = Math.Max(1, mipLevels),
                    CompressedSwizzle = swizzle,
                    Repeat = repeat,
                    Linear = linear,
                    Mipmapped = mipmapped
                };
            }

            adoptedCallback = TextureCompressedDataAdoptedCallback;
        }

        adoptedCallback?.Invoke(id);
    }

    public static void RegisterTextureAlias(int id, int width, int height, int sourceId, bool repeat = false, bool linear = true, bool mipmapped = true, int mipCount = 0)
    {
        System.Threading.Interlocked.Increment(ref TextureRegistrationCount);
        int resolvedMipCount = ResolveMipCount(width, height, mipmapped, mipCount);
        lock (TextureGate)
        {
            Textures.TryGetValue(sourceId, out var sourceInfo);
            EngineTextureFormat aliasFormat = sourceInfo?.Format ?? EngineTextureFormat.Rgba8;
            int aliasDepthBits = sourceInfo?.DepthBits ?? 0;
            if (Textures.TryGetValue(id, out var info))
            {
                if (info.Width != width || info.Height != height || info.AliasId != sourceId)
                {
                    info.GlId = -1;
                }

                if (info.AliasId >= 0 && info.AliasId != sourceId)
                {
                    UntrackAliasLocked(id, info);
                }

                info.Width = width;
                info.Height = height;
                info.Rgba = null;
                info.ReloadPath = null;
                info.CompressedData = null;
                info.CompressedFormat = 0;
                info.MipLevels = 0;
                info.MipCount = resolvedMipCount;
                info.Format = aliasFormat;
                info.DepthBits = aliasDepthBits;
                info.CompressedSwizzle = 0;
                info.AliasId = sourceId;
                info.RgFloat = null;
                info.Repeat = repeat;
                info.Linear = linear;
                info.Mipmapped = mipmapped;
                info.Dirty = false;
                info.SamplingDirty = true;
                TrackAliasLocked(id, sourceId);
            }
            else
            {
                Textures[id] = new TextureInfo
                {
                    Width = width,
                    Height = height,
                    MipCount = resolvedMipCount,
                    Format = aliasFormat,
                    DepthBits = aliasDepthBits,
                    AliasId = sourceId,
                    Repeat = repeat,
                    Linear = linear,
                    Mipmapped = mipmapped,
                    Dirty = false,
                    SamplingDirty = true
                };
                TrackAliasLocked(id, sourceId);
            }
        }
    }

    private static void TrackAliasLocked(int id, int sourceId)
    {
        if (!AliasesBySource.TryGetValue(sourceId, out HashSet<int> aliases))
        {
            aliases = new HashSet<int>();
            AliasesBySource[sourceId] = aliases;
        }

        aliases.Add(id);
    }

    private static void UntrackAliasLocked(int id, TextureInfo info)
    {
        if (info.AliasId < 0)
        {
            return;
        }

        if (AliasesBySource.TryGetValue(info.AliasId, out HashSet<int> aliases))
        {
            aliases.Remove(id);
            if (aliases.Count == 0)
            {
                AliasesBySource.Remove(info.AliasId);
            }
        }
    }

    public static void MarkAliasesSamplingDirty(int sourceId)
    {
        lock (TextureGate)
        {
            if (!AliasesBySource.TryGetValue(sourceId, out HashSet<int> aliases))
            {
                return;
            }

            foreach (int aliasId in aliases)
            {
                if (Textures.TryGetValue(aliasId, out var alias) && alias.AliasId == sourceId)
                {
                    alias.SamplingDirty = true;
                }
            }
        }
    }

    public static void ReleaseTextureCpuData(int id)
    {
        Action<int> callback;
        lock (TextureGate)
        {
            if (Textures.TryGetValue(id, out var info))
            {
                info.Rgba = null;
                info.RgFloat = null;
                // Los bloques comprimidos son la única representación CPU de BC7.
                // Se conservan hasta que el renderer los suba o se reemplacen;
                // borrarlos aquí pierde la textura antes del primer upload.
            }

            callback = TextureCpuDataReleasedCallback;
        }

        callback?.Invoke(id);
    }

    public static void SetTextureReloadPath(int id, string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return;
        }

        lock (TextureGate)
        {
            if (Textures.TryGetValue(id, out var info))
            {
                info.ReloadPath = path;
            }
        }
    }

    private static int ResolveMipCount(int width, int height, bool mipmapped, int mipCount)
    {
        if (mipCount > 0)
        {
            return mipCount;
        }

        return mipmapped ? TextureCompression.GetFullMipCount(width, height) : 1;
    }

    private static bool TryLoadCompressedReload(
        string path,
        out int width,
        out int height,
        out byte[] data,
        out int format,
        out int mipLevels,
        out int swizzle)
    {
        if (!Path.IsPathRooted(path)
            && TextureLibrary.TryLoadCompressed(path, out width, out height, out data, out format, out mipLevels, out swizzle))
        {
            return true;
        }

        return TextureLibrary.TryLoadCompressedFile(path, out width, out height, out data, out format, out mipLevels, out swizzle);
    }

    private static bool TryLoadRasterReload(string path, out int width, out int height, out byte[] rgba)
    {
        if (Path.IsPathRooted(path))
        {
            return ImageDecode.TryDecodeFile(path, out width, out height, out rgba);
        }

        if (TextureLibrary.TryLoad(path, out width, out height, out rgba))
        {
            return true;
        }

        return ImageDecode.TryDecodeFile(path, out width, out height, out rgba);
    }

    public static bool TryReloadTextureData(TextureInfo info)
    {
        if (info is null || string.IsNullOrEmpty(info.ReloadPath))
        {
            return false;
        }

        if (info.Rgba is not null || info.CompressedData is not null || info.RgFloat is not null)
        {
            return true;
        }

        try
        {
            if (TryLoadCompressedReload(info.ReloadPath, out int compressedWidth, out int compressedHeight, out byte[] data, out int format, out int mipLevels, out int swizzle)
                && compressedWidth == info.Width
                && compressedHeight == info.Height
                && data is not null
                && mipLevels > 0)
            {
                info.Rgba = null;
                info.RgFloat = null;
                info.CompressedData = data;
                info.CompressedFormat = format;
                info.MipLevels = mipLevels;
                info.MipCount = Math.Max(1, mipLevels);
                info.CompressedSwizzle = swizzle;
                info.Dirty = true;
                info.SamplingDirty = true;
                return true;
            }

            if (TryLoadRasterReload(info.ReloadPath, out int width, out int height, out byte[] rgba)
                && width == info.Width
                && height == info.Height
                && rgba is not null
                && rgba.Length >= (long)width * height * 4)
            {
                info.Rgba = rgba;
                info.RgFloat = null;
                info.CompressedData = null;
                info.CompressedFormat = 0;
                info.MipLevels = 0;
                info.MipCount = ResolveMipCount(info.Width, info.Height, info.Mipmapped, 0);
                info.CompressedSwizzle = 0;
                info.Dirty = true;
                info.SamplingDirty = true;
                return true;
            }
        }
        catch
        {
        }

        return false;
    }

    public static void UpdateTextureSampling(int id, bool repeat, bool linear)
    {
        lock (TextureGate)
        {
            if (Textures.TryGetValue(id, out var info))
            {
                if (info.Repeat != repeat || info.Linear != linear)
                {
                    info.Repeat = repeat;
                    info.Linear = linear;
                    info.SamplingDirty = true;
                }
            }
        }
    }

    public static void EnqueueMesh(MeshDrawItem item)
    {
        EngineMeshQueue.Enqueue(item);
    }

    public static TextureInfo GetTexture(int id)
    {
        lock (TextureGate)
        {
            return Textures.TryGetValue(id, out var info) ? info : null;
        }
    }

    public static void QueueTextureEviction(int id)
    {
        if (id < 0)
        {
            return;
        }

        lock (TextureGate)
        {
            if (!Textures.TryGetValue(id, out var info) || info.GlId < 0)
            {
                return;
            }
        }

        if (PendingTextureEvictionIds.TryAdd(id, 0))
        {
            PendingTextureEvictions.Enqueue(id);
        }
    }

    public static bool TryDequeueTextureEviction(out int id)
    {
        if (PendingTextureEvictions.TryDequeue(out id))
        {
            PendingTextureEvictionIds.TryRemove(id, out _);
            return true;
        }

        id = -1;
        return false;
    }

    public static int MarkTextureEvicted(int id)
    {
        lock (TextureGate)
        {
            if (!Textures.TryGetValue(id, out var info))
            {
                return -1;
            }

            int glId = info.GlId;
            info.GlId = -1;
            info.Dirty = true;
            info.SamplingDirty = true;
            return glId;
        }
    }
}
