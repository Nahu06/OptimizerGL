using System.Collections.Concurrent;

namespace RimWorld.Engine;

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
    private static readonly object TextureGate = new();
    private static readonly ConcurrentQueue<int> PendingTextureEvictions = new();
    private static readonly ConcurrentDictionary<int, byte> PendingTextureEvictionIds = new();

    public sealed class TextureInfo
    {
        public int Width;
        public int Height;
        public byte[] Rgba;
        public byte[] CompressedData;
        public int CompressedFormat;
        public int MipLevels;
        public int CompressedSwizzle;
        public int AliasId = -1;
        public float[] RgFloat;
        public int GlId = -1;
        public string LazyPath;
        public bool LazyCompressed;
        public string SourceKey;
        public bool Repeat;
        public bool Linear = true;
        public bool Mipmapped = true;
        public bool AtlasBaseOnly;
        public bool Dirty = true;
        public bool SamplingDirty;
    }

    public static void RegisterTexture(int id, int width, int height, byte[] rgba, bool repeat = false, bool linear = true, bool mipmapped = true)
    {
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
                info.Rgba = rgba;
                info.CompressedData = null;
                info.AliasId = -1;
                info.RgFloat = null;
                info.LazyPath = null;
                info.LazyCompressed = false;
                info.Repeat = repeat;
                info.Linear = linear;
                info.Mipmapped = mipmapped;
                info.Dirty = true;
                info.SamplingDirty = true;
            }
            else
            {
                Textures[id] = new TextureInfo { Width = width, Height = height, Rgba = rgba, Repeat = repeat, Linear = linear, Mipmapped = mipmapped };
            }
        }
    }

    public static void RegisterRgFloatTexture(int id, int width, int height, byte[] rgba, float[] rgFloat, bool repeat = false, bool linear = true, bool mipmapped = true)
    {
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
                info.Rgba = rgba;
                info.CompressedData = null;
                info.RgFloat = rgFloat;
                info.LazyPath = null;
                info.LazyCompressed = false;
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
                    Repeat = repeat,
                    Linear = linear,
                    Mipmapped = mipmapped
                };
            }
        }
    }

    public static void RegisterTextureCompressed(int id, int width, int height, byte[] data, int format, int mipLevels, int swizzle, bool repeat = false, bool linear = true, bool mipmapped = true)
    {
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
                info.CompressedSwizzle = swizzle;
                info.AliasId = -1;
                info.RgFloat = null;
                info.LazyPath = null;
                info.LazyCompressed = false;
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
                    CompressedSwizzle = swizzle,
                    Repeat = repeat,
                    Linear = linear,
                    Mipmapped = mipmapped
                };
            }
        }
    }

    public static void RegisterTextureAlias(int id, int width, int height, int sourceId, bool repeat = false, bool linear = true, bool mipmapped = true)
    {
        lock (TextureGate)
        {
            if (Textures.TryGetValue(id, out var info))
            {
                if (info.Width != width || info.Height != height || info.AliasId != sourceId)
                {
                    info.GlId = -1;
                }

                info.Width = width;
                info.Height = height;
                info.Rgba = null;
                info.CompressedData = null;
                info.AliasId = sourceId;
                info.RgFloat = null;
                info.LazyPath = null;
                info.LazyCompressed = false;
                info.Repeat = repeat;
                info.Linear = linear;
                info.Mipmapped = mipmapped;
                info.Dirty = false;
                info.SamplingDirty = true;
            }
            else
            {
                Textures[id] = new TextureInfo
                {
                    Width = width,
                    Height = height,
                    AliasId = sourceId,
                    Repeat = repeat,
                    Linear = linear,
                    Mipmapped = mipmapped,
                    Dirty = false,
                    SamplingDirty = true
                };
            }
        }
    }

    public static void RegisterLazyTexture(int id, int width, int height, string path, bool compressed, int format, int mipLevels, int swizzle, bool repeat = false, bool linear = true, bool mipmapped = true)
    {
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
                info.CompressedData = null;
                info.CompressedFormat = format;
                info.MipLevels = mipLevels;
                info.CompressedSwizzle = swizzle;
                info.AliasId = -1;
                info.RgFloat = null;
                info.LazyPath = path;
                info.LazyCompressed = compressed;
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
                    CompressedFormat = format,
                    MipLevels = mipLevels,
                    CompressedSwizzle = swizzle,
                    LazyPath = path,
                    LazyCompressed = compressed,
                    Repeat = repeat,
                    Linear = linear,
                    Mipmapped = mipmapped
                };
            }
        }
    }

    public static void SetTextureSourceKey(int id, string key)
    {
        if (string.IsNullOrEmpty(key))
        {
            return;
        }

        lock (TextureGate)
        {
            if (Textures.TryGetValue(id, out var info))
            {
                info.SourceKey = key;
            }
        }
    }

    public static void MarkAliasesSamplingDirty(int sourceId)
    {
        lock (TextureGate)
        {
            foreach (var pair in Textures)
            {
                if (pair.Value.AliasId == sourceId)
                {
                    pair.Value.SamplingDirty = true;
                }
            }
        }
    }

    public static void ReleaseTextureCpuData(int id)
    {
        lock (TextureGate)
        {
            if (Textures.TryGetValue(id, out var info))
            {
                info.Rgba = null;
                info.RgFloat = null;
            }
        }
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
