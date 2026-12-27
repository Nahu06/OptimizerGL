using System;
using Waylith.Runtime;

namespace Waylith.UnityCompat
{
    // Estado de compatibilidad usado por el Assembly-CSharp de rev1065.
    // No implementa UnityWorld ni el renderer Vulkan original.
    public sealed class UnityRuntime
    {
        private static UnityRuntime current;

        public static UnityRuntime Current
        {
            get => current;
            private set => current = value;
        }

        public UnityAppState App { get; }
        public WaylithRuntime Core { get; }

        public UnityRuntime() : this(WaylithRuntime.Current)
        {
        }

        public UnityRuntime(WaylithRuntime core)
        {
            Core = core ?? throw new ArgumentNullException(nameof(core));
            App = new UnityAppState();
            Current = this;
        }

        public void ConfigurePaths(string dataPath, string persistentDataPath, string temporaryCachePath, string logDataPath, string cacheDataPath)
        {
            Core.ConfigurePaths(dataPath, persistentDataPath, temporaryCachePath, logDataPath, cacheDataPath);
        }
    }

    public sealed class UnityAppState
    {
        private static WaylithAppState CoreApp => WaylithRuntime.Current?.App
            ?? throw new InvalidOperationException("Waylith runtime has not been initialized.");

        public int MainThreadId => CoreApp.MainThreadId;
        public string DataPath => CoreApp.DataPath;
        public string PersistentDataPath => CoreApp.PersistentDataPath;
        public string CacheDataPath => CoreApp.CacheDataPath;
        public string TemporaryCachePath => CoreApp.TemporaryCachePath;

        public string ProductName
        {
            get => CoreApp.ProductName;
            set => CoreApp.ProductName = value;
        }

        public string Version
        {
            get => CoreApp.Version;
            set => CoreApp.Version = value;
        }

        public bool IsBatchMode { get; set; }
        public bool IsEditor { get; set; } = true;
        public bool IsPlaying { get; set; } = true;
        public int ExitCode { get; set; }
        public bool IsFocused { get; set; } = true;
        public string UnityVersion { get; set; } = "Waylith";

        public bool RunInBackground
        {
            get => global::RimWorld.Engine.Engine.RunInBackground;
            set => global::RimWorld.Engine.Engine.RunInBackground = value;
        }

        public int TargetFrameRate
        {
            get => global::RimWorld.Engine.Engine.TargetFrameRate;
            set => global::RimWorld.Engine.Engine.TargetFrameRate = value;
        }
    }
}
