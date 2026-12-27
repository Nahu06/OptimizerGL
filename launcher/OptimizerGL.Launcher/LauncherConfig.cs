using System.Text.Json;

namespace OptimizerGL.Launcher;

public sealed class LauncherConfig
{
    public string GameDir { get; set; } = "";
    public string ModsDir { get; set; } = "";
    public string SteamCmdPath { get; set; } = "";
    public string SteamApiKey { get; set; } = "";
    public bool AcceptedDisclaimer { get; set; }
    public bool ModsFolderConfirmed { get; set; }
    public bool CheckModUpdatesOnStartup { get; set; } = true;
    public bool CheckLauncherUpdatesOnStartup { get; set; } = true;
    public string IgnoredLauncherVersion { get; set; } = "";
    public Dictionary<string, long> ModUpdateSeen { get; set; } = new();
    public Dictionary<string, long> ModUpdateIgnored { get; set; } = new();
    public bool AtlasCompression { get; set; } = true;
    public bool Bc7AtlasEncode { get; set; } = true;
    public bool GpuAtlasBlits { get; set; } = true;
    public bool AsyncJobs { get; set; }
    public int JobWorkers { get; set; } = 2;
    public bool PlantBatching { get; set; } = true;
    public bool PlantAlpha0 { get; set; }
    public bool StarsAlphaDiscard { get; set; }
    public bool StarsMip { get; set; }
    public bool TerrainLandEarly { get; set; }
    public bool AdditiveAlpha { get; set; }
    public bool ShaderFamilyMap { get; set; }
    public bool MeshContentHash { get; set; } = true;
    public string MeshBufferMode { get; set; } = "subdata";
    public bool RenderThread { get; set; } = true;

    public void NormalizeOptimizations()
    {
        if (!AtlasCompression)
        {
            Bc7AtlasEncode = false;
        }

        if (JobWorkers is 1 or 2 or 4 or 8)
        {
        }
        else if (JobWorkers <= 1)
        {
            JobWorkers = 1;
        }
        else if (JobWorkers <= 2)
        {
            JobWorkers = 2;
        }
        else if (JobWorkers <= 4)
        {
            JobWorkers = 4;
        }
        else
        {
            JobWorkers = 8;
        }
        if (MeshBufferMode is not ("subdata" or "orphan" or "bufferdata"))
        {
            MeshBufferMode = "subdata";
        }
    }

    public Dictionary<string, string> OptimizationEnvironment()
    {
        NormalizeOptimizations();
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["RIMWORLD_OPENGL_ASYNC_JOBS"] = AsyncJobs ? "on" : "off",
            ["RIMWORLD_OPENGL_JOB_WORKERS"] = JobWorkers.ToString(),
            ["RIMWORLD_OPENGL_BC7_ATLAS_ENCODE"] = Bc7AtlasEncode ? "on" : "off",
            ["RIMWORLD_OPENGL_GPU_ATLAS"] = GpuAtlasBlits ? "on" : "off",
            ["RIMWORLD_OPENGL_BATCH_PLANTS"] = PlantBatching ? "on" : "off",
            ["RIMWORLD_OPENGL_PLANT_ALPHA0"] = PlantAlpha0 ? "on" : "off",
            ["RIMWORLD_OPENGL_STARS_ALPHA_DISCARD"] = StarsAlphaDiscard ? "on" : "off",
            ["RIMWORLD_OPENGL_STARS_MIP"] = StarsMip ? "on" : "off",
            ["RIMWORLD_OPENGL_TERRAIN_LAND_EARLY"] = TerrainLandEarly ? "on" : "off",
            ["RIMWORLD_OPENGL_ADDITIVE_ALPHA"] = AdditiveAlpha ? "on" : "off",
            ["RIMWORLD_OPENGL_SHADER_FAMILY_MAP"] = ShaderFamilyMap ? "on" : "off",
            ["RIMWORLD_OPENGL_MESH_CONTENT_HASH"] = MeshContentHash ? "on" : "off",
            ["RIMWORLD_OPENGL_MESH_BUFFER_MODE"] = MeshBufferMode,
            ["RIMWORLD_OPENGL_RENDER_THREAD"] = RenderThread ? "1" : "0"
        };
    }

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    public static LauncherConfig Load()
    {
        try
        {
            if (File.Exists(LauncherPaths.ConfigFile))
            {
                string json = File.ReadAllText(LauncherPaths.ConfigFile);
                LauncherConfig loaded = JsonSerializer.Deserialize<LauncherConfig>(json, SerializerOptions);
                if (loaded is not null)
                {
                    loaded.ModUpdateSeen ??= new Dictionary<string, long>();
                    loaded.ModUpdateIgnored ??= new Dictionary<string, long>();
                    loaded.IgnoredLauncherVersion ??= "";
                    loaded.MeshBufferMode ??= "subdata";
                    loaded.NormalizeOptimizations();
                    return loaded;
                }
            }
        }
        catch
        {
        }
        return new LauncherConfig();
    }

    public void Save()
    {
        Directory.CreateDirectory(LauncherPaths.ConfigDir);
        string json = JsonSerializer.Serialize(this, SerializerOptions);
        string temp = LauncherPaths.ConfigFile + ".tmp";
        File.WriteAllText(temp, json + Environment.NewLine);
        File.Move(temp, LauncherPaths.ConfigFile, true);
    }
}
