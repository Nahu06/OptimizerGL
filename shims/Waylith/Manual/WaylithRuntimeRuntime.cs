using System;
using System.IO;

namespace Waylith.Runtime
{
    // Superficie de estado usada por mods que consultan las rutas de Waylith.
    // No implementa la inyección CLR ni el renderer Vulkan del original.
    public sealed class WaylithRuntime
    {
        private static WaylithRuntime current;

        public static WaylithRuntime Current => current ??= new WaylithRuntime();

        public WaylithAppState App { get; } = new WaylithAppState();

        public WaylithRuntime()
        {
            current = this;
            App.InitializeDefaults();
        }

        public void ConfigurePaths(string dataPath, string persistentDataPath, string temporaryCachePath, string logDataPath, string cacheDataPath)
        {
            App.DataPath = dataPath;
            App.PersistentDataPath = persistentDataPath;
            App.TemporaryCachePath = temporaryCachePath;
            App.LogDataPath = logDataPath;
            App.CacheDataPath = cacheDataPath;
        }
    }

    public sealed class WaylithAppState
    {
        public int MainThreadId { get; set; }
        public string ProductName { get; set; }
        public string Version { get; set; }
        public string DataPath { get; set; }
        public string PersistentDataPath { get; set; }
        public string LogDataPath { get; set; }
        public string CacheDataPath { get; set; }
        public string TemporaryCachePath { get; set; }

        public void InitializeDefaults()
        {
            MainThreadId = Environment.CurrentManagedThreadId;
            DataPath = global::RimWorld.Engine.Engine.DataPath;
            PersistentDataPath = global::RimWorld.Engine.Engine.PersistentDataPath;
            TemporaryCachePath = global::RimWorld.Engine.Engine.TemporaryCachePath;
            CacheDataPath = global::RimWorld.Engine.Engine.CachePath;
            LogDataPath = Path.GetDirectoryName(global::RimWorld.Engine.Engine.ConsoleLogPath)
                ?? global::RimWorld.Engine.Engine.PersistentDataPath;
        }
    }
}
