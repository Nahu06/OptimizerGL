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
    public bool PlantBatching { get; set; }
    public bool CutoutBatching { get; set; } = true;
    public bool TerrainBatching { get; set; } = true;
    public bool PlantAlpha0 { get; set; }
    public bool StarsAlphaDiscard { get; set; }
    public bool StarsMip { get; set; }
    public bool TerrainLandEarly { get; set; }
    public bool AdditiveAlpha { get; set; }
    public bool ShaderFamilyMap { get; set; }
    public string MeshBufferMode { get; set; } = "subdata";
    public bool RenderThread { get; set; } = true;
    public bool TerrainBake { get; set; }
    public bool LightOverlayBake { get; set; } = true;
    public bool BakeTiles { get; set; } = true;
    public bool WorldBatch { get; set; } = true;
    public bool TerrainCellCulling { get; set; } = true;
    public bool PlantQuadOnly { get; set; } = true;
    public bool ShadowOrder { get; set; } = true;
    public bool SkipClouds { get; set; } = true;
    public bool SkipStars { get; set; } = true;
    public bool DeferSkybox { get; set; } = true;
    public bool WorldCull { get; set; } = true;
    public bool WorldShaderFast { get; set; } = true;
    public bool WorldShaderSpecialized { get; set; } = true;
    public bool MapShaderSpecialization { get; set; } = true;
    public bool FogBake { get; set; }
    public bool BakeTileLegacyBlend { get; set; }
    public int BakeTileSize { get; set; } = 512;
    public int BakeTileWorld { get; set; } = 51;
    public string BakeTileMips { get; set; } = "before";
    public string WorldCullFront { get; set; } = "cw";
    public bool ShaderCache { get; set; } = true;
    public bool DdsTextures { get; set; } = true;
    public bool TextLayoutCache { get; set; } = true;
    public bool GenericTextureCompression { get; set; }
    public bool MultisampleRasterization { get; set; }
    public bool Anisotropy { get; set; } = true;

    public void NormalizeOptimizations()
    {
        if (!AtlasCompression)
        {
            Bc7AtlasEncode = false;
        }

        if (BakeTiles && !TerrainBake && !LightOverlayBake)
        {
            BakeTiles = false;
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

        BakeTileSize = Math.Clamp(BakeTileSize, 128, 2048);
        BakeTileWorld = Math.Clamp(BakeTileWorld, 8, 256);
        if (BakeTileMips is not ("before" or "off" or "after"))
        {
            BakeTileMips = "before";
        }

        WorldCullFront = string.Equals(WorldCullFront, "ccw", StringComparison.OrdinalIgnoreCase) ? "ccw" : "cw";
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
            ["RIMWORLD_OPENGL_BATCH_CUTOUTS"] = CutoutBatching ? "on" : "off",
            ["RIMWORLD_OPENGL_BATCH_TERRAIN"] = TerrainBatching ? "on" : "off",
            ["RIMWORLD_OPENGL_PLANT_ALPHA0"] = PlantAlpha0 ? "on" : "off",
            ["RIMWORLD_OPENGL_STARS_ALPHA_DISCARD"] = StarsAlphaDiscard ? "on" : "off",
            ["RIMWORLD_OPENGL_STARS_MIP"] = StarsMip ? "on" : "off",
            ["RIMWORLD_OPENGL_TERRAIN_LAND_EARLY"] = TerrainLandEarly ? "on" : "off",
            ["RIMWORLD_OPENGL_ADDITIVE_ALPHA"] = AdditiveAlpha ? "on" : "off",
            ["RIMWORLD_OPENGL_SHADER_FAMILY_MAP"] = ShaderFamilyMap ? "on" : "off",
            ["RIMWORLD_OPENGL_MESH_BUFFER_MODE"] = MeshBufferMode,
            ["RIMWORLD_OPENGL_RENDER_THREAD"] = RenderThread ? "1" : "0",
            ["RIMWORLD_OPENGL_BAKE_TERRAIN"] = TerrainBake ? "on" : "off",
            ["RIMWORLD_OPENGL_BAKE_LIGHTOVERLAY"] = LightOverlayBake ? "on" : "off",
            ["RIMWORLD_OPENGL_BAKE_TILES"] = BakeTiles ? "on" : "off",
            ["RIMWORLD_OPENGL_BATCH_WORLD"] = WorldBatch ? "on" : "off",
            ["RIMWORLD_OPENGL_TERRAIN_CELL_CULLING"] = TerrainCellCulling ? "1" : "0",
            ["RIMWORLD_OPENGL_PLANT_QUAD_ONLY"] = PlantQuadOnly ? "1" : "0",
            ["RIMWORLD_OPENGL_SHADOW_ORDER"] = ShadowOrder ? "on" : "off",
            ["RIMWORLD_OPENGL_SKIP_CLOUDS"] = SkipClouds ? "on" : "off",
            ["RIMWORLD_OPENGL_SKIP_STARS"] = SkipStars ? "1" : "0",
            ["RIMWORLD_OPENGL_DEFER_SKYBOX"] = DeferSkybox ? "on" : "off",
            ["RIMWORLD_OPENGL_WORLD_CULL"] = WorldCull ? "on" : "off",
            ["RIMWORLD_OPENGL_WORLD_SHADER_FAST"] = WorldShaderFast ? "on" : "off",
            ["RIMWORLD_OPENGL_WORLD_SHADER_SPECIALIZED"] = WorldShaderSpecialized ? "on" : "off",
            ["RIMWORLD_OPENGL_TERRAIN_MODE21_SHADER"] = MapShaderSpecialization ? "on" : "off",
            ["RIMWORLD_OPENGL_TERRAIN_MODE25_SHADER"] = MapShaderSpecialization ? "on" : "off",
            ["RIMWORLD_OPENGL_TERRAIN_MODE26_SHADER"] = MapShaderSpecialization ? "on" : "off",
            ["RIMWORLD_OPENGL_TERRAIN_MODE29_SHADER"] = MapShaderSpecialization ? "on" : "off",
            ["RIMWORLD_OPENGL_TERRAIN_MODE32_SHADER"] = MapShaderSpecialization ? "on" : "off",
            ["RIMWORLD_OPENGL_CUTOUTPLANT_SHADER"] = MapShaderSpecialization ? "on" : "off",
            ["RIMWORLD_OPENGL_CUTOUTPLANT_NOFALL_SHADER"] = MapShaderSpecialization ? "on" : "off",
            ["RIMWORLD_OPENGL_BAKE_FOG"] = FogBake ? "on" : "off",
            ["RIMWORLD_OPENGL_BAKE_TILE_BLEND"] = BakeTileLegacyBlend ? "legacy" : "off",
            ["RIMWORLD_OPENGL_BAKE_TILE_SIZE"] = BakeTileSize.ToString(),
            ["RIMWORLD_OPENGL_BAKE_TILE_WORLD"] = BakeTileWorld.ToString(),
            ["RIMWORLD_OPENGL_BAKE_TILE_MIPS"] = BakeTileMips,
            ["RIMWORLD_OPENGL_WORLD_CULL_FRONT"] = WorldCullFront,
            ["RIMWORLD_OPENGL_SHADER_CACHE"] = ShaderCache ? "on" : "off",
            ["RIMWORLD_OPENGL_DDS_TEXTURES"] = DdsTextures ? "on" : "off",
            ["RIMWORLD_OPENGL_TEXT_LAYOUT_CACHE"] = TextLayoutCache ? "on" : "off",
            ["RIMWORLD_OPENGL_ENABLE_GENERIC_TEXTURE_COMPRESSION"] = GenericTextureCompression ? "1" : "0",
            ["RIMWORLD_OPENGL_ENABLE_MULTISAMPLE_RASTERIZATION"] = MultisampleRasterization ? "1" : "0",
            ["RIMWORLD_OPENGL_DISABLE_ANISOTROPY"] = Anisotropy ? "0" : "1"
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
