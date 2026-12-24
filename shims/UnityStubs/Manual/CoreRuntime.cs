using System.Diagnostics;
using System.Runtime.Loader;
using RimWorld.Engine;

namespace UnityEngine
{
    public class Object
    {
        private static int nextId = 1;
        private string objectName = "";
        private bool destroyed;
        private HideFlags flags;

        public string name
        {
            get => objectName;
            set => objectName = value;
        }

        public HideFlags hideFlags
        {
            get => flags;
            set => flags = value;
        }

        public int GetInstanceID()
        {
            return nextId++;
        }

        internal bool IsDestroyedFlag => destroyed;

        public static void Destroy(Object obj)
        {
            if (obj is not null)
            {
                obj.destroyed = true;
                obj.OnDestroyed();
            }
        }

        internal virtual void OnDestroyed()
        {
        }

        public static void DestroyImmediate(Object obj)
        {
            Destroy(obj);
        }

        public static void DontDestroyOnLoad(Object target)
        {
        }

        public static T Instantiate<T>(T original) where T : Object
        {
            if (original is null)
            {
                return null;
            }

            if (original is GameObject go)
            {
                return (T)(object)go.CloneForInstantiate();
            }

            return (T)original.MemberwiseClone();
        }

        public static T[] FindObjectsOfType<T>() where T : Object
        {
            return Array.Empty<T>();
        }

        public static implicit operator bool(Object exists)
        {
            return !IsNull(exists);
        }

        public static bool operator ==(Object x, Object y)
        {
            return IsNull(x) ? IsNull(y) : ReferenceEquals(x, y) || x.Equals(y);
        }

        public static bool operator !=(Object x, Object y)
        {
            return !(x == y);
        }

        public override bool Equals(object other)
        {
            return other is Object obj && ReferenceEquals(this, obj);
        }

        public override int GetHashCode()
        {
            return base.GetHashCode();
        }

        public override string ToString()
        {
            return objectName;
        }

        private static bool IsNull(Object value)
        {
            return value is null || value.destroyed;
        }
    }

    public class Time
    {
        public static float deltaTime
        {
            get => Engine.DeltaTime;
            set => Engine.DeltaTime = value;
        }

        public static float unscaledDeltaTime
        {
            get => Engine.UnscaledDeltaTime;
            set => Engine.UnscaledDeltaTime = value;
        }

        public static float fixedDeltaTime { get; set; } = 0.02f;
        public static float realtimeSinceStartup
        {
            get => Engine.RealtimeSinceStartup;
            set => Engine.RealtimeSinceStartup = value;
        }

        public static float time
        {
            get => Engine.TimeValue;
            set => Engine.TimeValue = value;
        }

        public static float timeSinceLevelLoad
        {
            get => Engine.TimeSinceLevelLoad;
            set => Engine.TimeSinceLevelLoad = value;
        }

        public static int frameCount
        {
            get => Engine.FrameCount;
            set => Engine.FrameCount = value;
        }

        public static float timeScale
        {
            get => Engine.TimeScale;
            set => Engine.TimeScale = value;
        }

        public static float maximumDeltaTime => 0.3333333f;
        public static int captureFramerate { get; set; }
    }

    public sealed class Application
    {
        public delegate void LogCallback(string condition, string stackTrace, LogType type);

        private static event LogCallback LogReceived;

        public static bool isEditor => false;
        public static bool isPlaying => true;
        public static bool isBatchMode => false;
        public static bool isFocused => true;
        public static string dataPath
        {
            get => Engine.DataPath;
            set => Engine.DataPath = value;
        }

        public static string persistentDataPath
        {
            get => Engine.PersistentDataPath;
            set => Engine.PersistentDataPath = value;
        }

        public static string temporaryCachePath
        {
            get => Engine.TemporaryCachePath;
            set => Engine.TemporaryCachePath = value;
        }

        public static string consoleLogPath
        {
            get => Engine.ConsoleLogPath;
            set => Engine.ConsoleLogPath = value;
        }

        public static RuntimePlatform platform => RuntimePlatform.LinuxPlayer;
        public static SystemLanguage systemLanguage => SystemLanguage.English;
        public static int targetFrameRate
        {
            get => Engine.TargetFrameRate;
            set => Engine.TargetFrameRate = value;
        }

        public static bool runInBackground
        {
            get => Engine.RunInBackground;
            set => Engine.RunInBackground = value;
        }

        public static string version => "1.6";

        public static event LogCallback logMessageReceivedThreaded
        {
            add => LogReceived += value;
            remove => LogReceived -= value;
        }

        public static void Quit()
        {
            Engine.Running = false;
        }

        public static void OpenURL(string url)
        {
        }

        public static void NotifyLog(string condition, string stackTrace, LogType type)
        {
            LogReceived?.Invoke(condition, stackTrace, type);
        }
    }

    public sealed class Screen
    {
        public static int width
        {
            get => Engine.ScreenWidth;
            set => Engine.ScreenWidth = value;
        }

        public static int height
        {
            get => Engine.ScreenHeight;
            set => Engine.ScreenHeight = value;
        }

        private static FullScreenMode fullScreenModeValue = Engine.Graphics.IsFullscreen
            ? FullScreenMode.FullScreenWindow
            : FullScreenMode.Windowed;

        public static bool fullScreen
        {
            get => Engine.Graphics.IsFullscreen;
            set
            {
                fullScreenModeValue = value ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
                Engine.Graphics.SetResolution(width, height, ToDisplayWindowMode(fullScreenModeValue));
            }
        }

        public static FullScreenMode fullScreenMode
        {
            get => fullScreenModeValue;
            set
            {
                fullScreenModeValue = value;
                Engine.Graphics.SetResolution(width, height, ToDisplayWindowMode(value));
            }
        }

        public static float dpi => 96f;

        public static int windowWidth
        {
            get => width;
            set => width = value;
        }

        public static int windowHeight
        {
            get => height;
            set => height = value;
        }

        public static void SetResolution(int width, int height, FullScreenMode mode)
        {
            fullScreenModeValue = mode;
            Engine.Graphics.SetResolution(width, height, ToDisplayWindowMode(mode));
        }

        public static void SetResolution(int width, int height, FullScreenMode mode, int preferredRefreshRate)
        {
            fullScreenModeValue = mode;
            Engine.Graphics.SetResolution(width, height, ToDisplayWindowMode(mode), preferredRefreshRate);
        }

        public static Resolution currentResolution => new Resolution
        {
            width = Engine.ScreenWidth,
            height = Engine.ScreenHeight,
            refreshRateRatio = new RefreshRate { numerator = 60, denominator = 1 }
        };
        public static Resolution[] resolutions
        {
            get
            {
                IReadOnlyList<DisplayResolution> available = Engine.Graphics.AvailableResolutions;
                var result = new List<Resolution>(available.Count + 1);
                foreach (DisplayResolution display in available)
                {
                    if (display.Width <= 0 || display.Height <= 0)
                    {
                        continue;
                    }

                    result.Add(new Resolution
                    {
                        width = display.Width,
                        height = display.Height,
                        refreshRateRatio = new RefreshRate
                        {
                            numerator = (uint)Math.Max(0, display.RefreshRate),
                            denominator = 1
                        }
                    });
                }

                if (!result.Any(resolution => resolution.width == currentResolution.width
                    && resolution.height == currentResolution.height))
                {
                    result.Add(currentResolution);
                }

                return result.ToArray();
            }
        }

        public static void SetResolution(int width, int height, bool fullscreen)
        {
            fullScreenModeValue = fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            Engine.Graphics.SetResolution(width, height, ToDisplayWindowMode(fullScreenModeValue));
        }

        public static void SetResolution(int width, int height, bool fullscreen, int preferredRefreshRate)
        {
            fullScreenModeValue = fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            Engine.Graphics.SetResolution(width, height, ToDisplayWindowMode(fullScreenModeValue), preferredRefreshRate);
        }

        private static DisplayWindowMode ToDisplayWindowMode(FullScreenMode mode)
        {
            return mode switch
            {
                FullScreenMode.Windowed => DisplayWindowMode.Windowed,
                FullScreenMode.MaximizedWindow => DisplayWindowMode.Maximized,
                _ => DisplayWindowMode.Fullscreen
            };
        }
    }

    public class Debug
    {
        public static ILogger unityLogger => null;
        public static bool developerConsoleVisible { get; set; }

        public static void Log(object message)
        {
            Engine.Log.Message(message?.ToString() ?? "");
        }

        public static void LogWarning(object message)
        {
            Engine.Log.Warning(message?.ToString() ?? "");
        }

        public static void LogError(object message)
        {
            Engine.Log.Error(message?.ToString() ?? "");
        }

        public static void LogWarning(object message, Object context)
        {
            LogWarning(message);
        }

        public static void LogError(object message, Object context)
        {
            LogError(message);
        }
    }

    public struct Resolution
    {
        public int width { get; set; }
        public int height { get; set; }
        public RefreshRate refreshRateRatio { get; set; }
    }

    public struct RefreshRate
    {
        public uint numerator;
        public uint denominator;
        public double value => denominator == 0 ? 0 : (double)numerator / denominator;
    }

    public sealed class Resources
    {
        private static readonly Dictionary<string, Texture2D> textureCache = new(StringComparer.Ordinal);
        private static readonly Dictionary<string, AudioClip> audioClipCache = new(StringComparer.OrdinalIgnoreCase);
        private static GameObject worldTextPrefab;

        private static GameObject GetWorldTextPrefab()
        {
            if (worldTextPrefab is not null)
            {
                return worldTextPrefab;
            }

            var prefab = new GameObject("WorldText");
            prefab.layer = LayerMask.NameToLayer("WorldText");
            prefab.AddComponent<MeshFilter>();
            prefab.AddComponent<MeshRenderer>();
            var tmp = prefab.AddComponent<TMPro.TextMeshPro>();
            tmp.font = TMPro.TMP_FontAsset.Default;
            tmp.EnsureRenderObjects();
            prefab.SetActive(false);
            worldTextPrefab = prefab;
            return prefab;
        }

        public static T Load<T>(string path) where T : Object
        {
            if (string.Equals(path, "Prefabs/WorldText", StringComparison.OrdinalIgnoreCase) && typeof(T).IsAssignableFrom(typeof(GameObject)))
            {
                return (T)(object)GetWorldTextPrefab();
            }

            if (typeof(T) == typeof(TextAsset))
            {
                return (T)(object)LoadTextAsset(path);
            }

            if (typeof(T) == typeof(Texture2D))
            {
                return (T)(object)LoadTexture(path);
            }

            if (typeof(T) == typeof(Shader))
            {
                return (T)(object)Shader.Find(path);
            }

            if (typeof(T) == typeof(AudioClip))
            {
                return (T)(object)LoadAudioClip(path);
            }

            if (typeof(T).Name == "Font" && typeof(T).Namespace == "UnityEngine")
            {
                return (T)DummyFont(path);
            }

            return (T)DummyInstance(path, typeof(T));
        }

        public static Object Load(string path)
        {
            if (path is not null && path.StartsWith("Fonts/", StringComparison.Ordinal))
            {
                return DummyFont(path);
            }

            if (path is not null && path.StartsWith("Text/", StringComparison.Ordinal))
            {
                return LoadTextAsset(path);
            }

            return LoadTexture(path, allowFallback: false);
        }

        private static readonly Dictionary<string, TextAsset> textAssetCache = new(StringComparer.Ordinal);

        private static TextAsset LoadTextAsset(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return null;
            }

            if (textAssetCache.TryGetValue(path, out var cached))
            {
                return cached;
            }

            string relative = path.StartsWith("Text/", StringComparison.Ordinal) ? path["Text/".Length..] : path;
            byte[] bytes = null;
            if (!RimWorld.Engine.TextLibrary.TryLoad(relative, out bytes))
            {
                string gameData = RimWorld.Engine.Engine.GameDataPath;
                if (!string.IsNullOrEmpty(gameData))
                {
                    string candidate = Path.Combine(gameData, "Core", "Languages", "English", "Strings", relative.Replace('/', Path.DirectorySeparatorChar) + ".txt");
                    if (File.Exists(candidate))
                    {
                        bytes = File.ReadAllBytes(candidate);
                    }
                }
            }

            if (bytes is null)
            {
                return null;
            }

            var asset = new TextAsset { bytes = bytes };
            string name = relative;
            int slash = name.LastIndexOf('/');
            if (slash >= 0)
            {
                name = name[(slash + 1)..];
            }

            asset.name = name;
            textAssetCache[path] = asset;
            return asset;
        }

        private static Object DummyFont(string path)
        {
            string key = "Font|" + path;
            if (dummyCache.TryGetValue(key, out var existing))
            {
                return existing;
            }

            Object font = null;
            try
            {
                Type fontType = null;
                var context = AssemblyLoadContext.GetLoadContext(typeof(Object).Assembly);
                if (context is not null)
                {
                    foreach (var candidate in context.Assemblies)
                    {
                        fontType = candidate.GetType("UnityEngine.Font");
                        if (fontType is not null)
                        {
                            break;
                        }
                    }
                }

                if (fontType is not null)
                {
                    font = (Object)Activator.CreateInstance(fontType);
                    string name = path[(path.LastIndexOf('/') + 1)..];
                    font.name = name;
                }
            }
            catch
            {
                font = null;
            }

            dummyCache[key] = font;
            return font;
        }

        public static Object Load(string path, Type systemTypeInstance)
        {
            if (string.Equals(path, "Prefabs/WorldText", StringComparison.OrdinalIgnoreCase) && (systemTypeInstance is null || systemTypeInstance.IsAssignableFrom(typeof(GameObject))))
            {
                return GetWorldTextPrefab();
            }

            if (systemTypeInstance == typeof(TextAsset))
            {
                return LoadTextAsset(path);
            }

            if (systemTypeInstance == typeof(Texture2D) || systemTypeInstance == typeof(Texture))
            {
                return LoadTexture(path);
            }

            if (systemTypeInstance == typeof(Shader))
            {
                return Shader.Find(path);
            }

            if (systemTypeInstance == typeof(AudioClip))
            {
                return LoadAudioClip(path);
            }

            if (systemTypeInstance is not null && systemTypeInstance.Name == "Font" && systemTypeInstance.Namespace == "UnityEngine")
            {
                return DummyFont(path);
            }

            return DummyInstance(path, systemTypeInstance);
        }

        public static AsyncOperation UnloadUnusedAssets()
        {
            return new AsyncOperation();
        }

        public static T[] LoadAll<T>(string path) where T : Object
        {
            if (typeof(T) == typeof(Texture2D))
            {
                return (T[])(object)LoadAllTextures(path);
            }

            if (typeof(T) == typeof(TextAsset))
            {
                return (T[])(object)LoadAllTextAssets(path);
            }

            if (typeof(T) == typeof(AudioClip))
            {
                return (T[])(object)LoadAllAudioClips(path);
            }

            return Array.Empty<T>();
        }

        private static TextAsset[] LoadAllTextAssets(string folder)
        {
            var result = new List<TextAsset>();
            foreach (string key in RimWorld.Engine.TextLibrary.FindFiles(folder))
            {
                if (!RimWorld.Engine.TextLibrary.TryLoad(key, out byte[] bytes) || bytes is null)
                {
                    continue;
                }

                string name = key;
                int slash = name.LastIndexOf('/');
                if (slash >= 0)
                {
                    name = name[(slash + 1)..];
                }

                if (name.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
                {
                    name = name[..^4];
                }

                result.Add(new TextAsset { bytes = bytes, name = name });
            }

            return result.ToArray();
        }

        public static Object[] LoadAll(string path, Type systemTypeInstance)
        {
            if (systemTypeInstance == typeof(Texture2D) || systemTypeInstance == typeof(Texture))
            {
                return LoadAllTextures(path);
            }

            if (systemTypeInstance == typeof(AudioClip))
            {
                return LoadAllAudioClips(path);
            }

            return Array.Empty<Object>();
        }

        private static AudioClip LoadAudioClip(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return null;
            }

            if (audioClipCache.TryGetValue(path, out var cached))
            {
                return cached;
            }

            if (!RimWorld.Engine.SoundLibrary.TryFindFile(path, out string fullPath))
            {
                return null;
            }

            var clip = AudioClip.LoadFromFile(fullPath);
            audioClipCache[path] = clip;
            return clip;
        }

        private static AudioClip[] LoadAllAudioClips(string folder)
        {
            var files = RimWorld.Engine.SoundLibrary.FindAllInFolderOrFile(folder);
            if (files.Count == 0)
            {
                return Array.Empty<AudioClip>();
            }

            var clips = new List<AudioClip>(files.Count);
            for (int i = 0; i < files.Count; i++)
            {
                clips.Add(AudioClip.LoadFromFile(files[i]));
            }

            return clips.ToArray();
        }

        private static Texture2D[] LoadAllTextures(string folder)
        {
            var keys = RimWorld.Engine.TextureLibrary.FindByFolder(folder);
            var textures = new List<Texture2D>();
            foreach (string key in keys)
            {
                var texture = LoadTexture(key);
                if (texture is not null)
                {
                    textures.Add(texture);
                }

                if (textures.Count >= 256)
                {
                    break;
                }
            }

            return textures.ToArray();
        }

        public static Object[] FindObjectsOfTypeAll(Type type)
        {
            return Array.Empty<Object>();
        }

        private static Texture2D LoadTexture(string path, bool allowFallback = true)
        {
            if (string.IsNullOrEmpty(path))
            {
                return null;
            }

            if (textureCache.TryGetValue(path, out var cached))
            {
                return cached;
            }

            bool lazyEnabled = !string.Equals(Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_LAZY_TEXTURES"), "off", StringComparison.OrdinalIgnoreCase);
            bool ddsEnabled = !string.Equals(Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_DDS_TEXTURES"), "off", StringComparison.OrdinalIgnoreCase);
            if (lazyEnabled && RimWorld.Engine.TextureLibrary.TryGetTextureInfo(path, out RimWorld.Engine.TextureLibrary.TextureMeta meta) && meta.Valid)
            {
                var lazyTexture = new Texture2D(meta.Width, meta.Height);
                string lazyNormalized = path.Replace('\\', '/').Trim('/');
                if (lazyNormalized.StartsWith("Textures/", StringComparison.OrdinalIgnoreCase))
                {
                    lazyNormalized = lazyNormalized["Textures/".Length..];
                }

                lazyTexture.name = Path.GetFileNameWithoutExtension(lazyNormalized);
                lazyTexture.filterMode = FilterMode.Bilinear;
                bool lazyClamp = lazyNormalized.StartsWith("UI/", StringComparison.OrdinalIgnoreCase) ||
                                 lazyNormalized.StartsWith("Things/", StringComparison.OrdinalIgnoreCase) ||
                                 lazyNormalized.StartsWith("World/Hills/", StringComparison.OrdinalIgnoreCase) ||
                                 lazyNormalized.StartsWith("World/Landmarks/", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(lazyNormalized, "World/MouseTile", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(lazyNormalized, "World/SelectedTile", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(lazyNormalized, "World/CurrentMapTile", StringComparison.OrdinalIgnoreCase);
                lazyTexture.wrapMode = lazyClamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                lazyTexture.SetSourceKey(string.IsNullOrEmpty(meta.SourceKey) ? meta.SourcePath + "|" + meta.Stamp : meta.SourceKey);
                if (meta.Compressed)
                {
                    lazyTexture.SetLazyCompressed(meta.SourcePath, path, meta.Format, meta.MipLevels, meta.Swizzle);
                    lazyTexture.SetMipmapped(meta.MipLevels > 1);
                }
                else
                {
                    lazyTexture.SetLazyRgba(meta.SourcePath, path);
                    lazyTexture.SetMipmapped(true);
                }

                lazyTexture.Apply();
                textureCache[path] = lazyTexture;
                return lazyTexture;
            }

            if (ddsEnabled && RimWorld.Engine.TextureLibrary.TryLoadCompressed(path, out int compressedWidth, out int compressedHeight, out byte[] compressedData, out int compressedFormat, out int compressedMips, out int compressedSwizzle))
            {
                var compressedTexture = new Texture2D(compressedWidth, compressedHeight);
                string compressedNormalized = path.Replace('\\', '/').Trim('/');
                if (compressedNormalized.StartsWith("Textures/", StringComparison.OrdinalIgnoreCase))
                {
                    compressedNormalized = compressedNormalized["Textures/".Length..];
                }

                compressedTexture.name = Path.GetFileNameWithoutExtension(compressedNormalized);
                compressedTexture.filterMode = FilterMode.Bilinear;
                bool compressedClamp = compressedNormalized.StartsWith("UI/", StringComparison.OrdinalIgnoreCase) ||
                             compressedNormalized.StartsWith("Things/", StringComparison.OrdinalIgnoreCase) ||
                             compressedNormalized.StartsWith("World/Hills/", StringComparison.OrdinalIgnoreCase) ||
                             compressedNormalized.StartsWith("World/Landmarks/", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(compressedNormalized, "World/MouseTile", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(compressedNormalized, "World/SelectedTile", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(compressedNormalized, "World/CurrentMapTile", StringComparison.OrdinalIgnoreCase);
                compressedTexture.wrapMode = compressedClamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                compressedTexture.SetCompressedData(compressedData, compressedFormat, compressedMips, compressedSwizzle, path);
                compressedTexture.SetMipmapped(compressedMips > 1);
                compressedTexture.Apply();
                textureCache[path] = compressedTexture;
                return compressedTexture;
            }

            if (!RimWorld.Engine.TextureLibrary.TryLoad(path, out int width, out int height, out byte[] rgba))
            {
                return null;
            }


            var texture = new Texture2D(width, height);
            string normalized = path.Replace('\\', '/').Trim('/');
            if (normalized.StartsWith("Textures/", StringComparison.OrdinalIgnoreCase))
            {
                normalized = normalized["Textures/".Length..];
            }

            texture.name = Path.GetFileNameWithoutExtension(normalized);
            texture.filterMode = FilterMode.Bilinear;
            bool clamp = normalized.StartsWith("UI/", StringComparison.OrdinalIgnoreCase) ||
                         normalized.StartsWith("Things/", StringComparison.OrdinalIgnoreCase) ||
                         normalized.StartsWith("World/Hills/", StringComparison.OrdinalIgnoreCase) ||
                         normalized.StartsWith("World/Landmarks/", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(normalized, "World/MouseTile", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(normalized, "World/SelectedTile", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(normalized, "World/CurrentMapTile", StringComparison.OrdinalIgnoreCase);
            texture.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            texture.SetRgbaData(rgba, width, height, TextureFormat.RGBA32);
            texture.Apply();
            textureCache[path] = texture;
            return texture;
        }

        private static readonly Dictionary<string, Object> dummyCache = new(StringComparer.Ordinal);

        private static Object DummyInstance(string path, Type type)
        {
            string key = (path ?? "") + "|" + type.FullName;
            if (dummyCache.TryGetValue(key, out var existing))
            {
                return existing;
            }

            Object created = null;
            try
            {
                if (type is not null && !type.IsAbstract && type.GetConstructor(Type.EmptyTypes) is not null && typeof(Object).IsAssignableFrom(type))
                {
                    created = (Object)Activator.CreateInstance(type);
                    if (created is Material material && !string.IsNullOrEmpty(path))
                    {
                        string normalized = path.Replace('\\', '/');
                        int slash = normalized.LastIndexOf('/');
                        material.name = slash >= 0 ? normalized[(slash + 1)..] : normalized;
                        string shaderPath = normalized.StartsWith("Materials/", StringComparison.Ordinal)
                            ? normalized["Materials/".Length..]
                            : normalized;
                        material.shader = Shader.Find(shaderPath);
                    }
                }
            }
            catch
            {
                created = null;
            }

            dummyCache[key] = created;
            return created;
        }

        private static Object Create(Type type)
        {
            if (type == typeof(Shader))
            {
                return new Shader();
            }

            if (type == typeof(Material))
            {
                return new Material();
            }

            if (type == typeof(Texture2D) || type == typeof(Texture))
            {
                return new Texture2D(1, 1);
            }

            return null;
        }
    }

    public class AsyncOperation : YieldInstruction
    {
        public bool isDone { get; set; } = true;
        public float progress => 1f;
        public bool allowSceneActivation { get; set; } = true;
        public int priority { get; set; }
        public event Action<AsyncOperation> completed;
    }
}

namespace UnityEngine.SceneManagement
{
    public struct Scene
    {
        public string name { get; set; }
        public string path { get; set; }
        public int buildIndex { get; set; }
        public bool isLoaded => true;
        public int rootCount => 0;
        public bool IsValid() => !string.IsNullOrEmpty(name);
        public GameObject[] GetRootGameObjects() => Array.Empty<GameObject>();
    }

    public class SceneManager
    {
        public static string ActiveSceneName
        {
            get => Engine.ActiveSceneName;
            set => Engine.ActiveSceneName = value;
        }

        public static Scene GetActiveScene()
        {
            return new Scene { name = Engine.ActiveSceneName, path = Engine.ActiveSceneName, buildIndex = 0 };
        }

        public static void LoadScene(string sceneName)
        {
            Engine.ActiveSceneName = sceneName;
            Engine.SceneLoadCounter++;
        }

        public static AsyncOperation LoadSceneAsync(string sceneName)
        {
            Engine.ActiveSceneName = sceneName;
            Engine.SceneLoadCounter++;
            return new AsyncOperation();
        }
    }
}
