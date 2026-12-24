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
