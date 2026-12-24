using System.Reflection;

namespace OptimizerGL.Launcher;

public static class LauncherPaths
{
    public static string Root { get; private set; } = ".";
    public static string AppRoot { get; private set; } = ".";
    public static string AppImageFile => Environment.GetEnvironmentVariable("APPIMAGE") ?? "";
    public static string AssetsDir => Path.Combine(Root, "assets");
    public static string DataDir => Path.Combine(Root, "data");
    public static string LogsDir => Path.Combine(DataDir, "logs");
    public static string CacheDir => Path.Combine(DataDir, "cache");
    public static string ConfigDir => Path.Combine(Root, "config");
    public static string ConfigFile => Path.Combine(ConfigDir, "launcher.json");
    public static string ToolsDir => Path.Combine(DataDir, "tools");
    public static string SteamCmdDir => Path.Combine(ToolsDir, "steamcmd");
    public static string SteamCmdPrefix => Path.Combine(DataDir, "steamcmd", "prefix");
    public static string SteamCmdHome => Path.Combine(DataDir, "steamcmd", "home");
    public static string UpdatesDir => Path.Combine(DataDir, "updates");
    public static string UpdateLogFile => Path.Combine(UpdatesDir, "apply.log");
    public static string ModBackupsDir => Path.Combine(DataDir, "mod-backups");

    public static string LauncherInstallDir
    {
        get
        {
            string dir = Path.GetFullPath(AppContext.BaseDirectory);
            string trimmed = dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return trimmed.Length == 0 ? dir : trimmed;
        }
    }

    public static void Initialize()
    {
        string envRoot = Environment.GetEnvironmentVariable("OPTIMIZERGL_PORTABLE_ROOT");
        if (!string.IsNullOrWhiteSpace(envRoot) && Directory.Exists(envRoot))
        {
            SetRoot(envRoot);
            return;
        }
        string start = Path.GetFullPath(AppContext.BaseDirectory);
        DirectoryInfo dir = new(start);
        for (int i = 0; i < 8 && dir is not null; i++)
        {
            if (IsRepoRoot(dir.FullName) || IsPackagedRoot(dir.FullName))
            {
                SetRoot(dir.FullName);
                return;
            }
            dir = dir.Parent;
        }
        string cwd = Directory.GetCurrentDirectory();
        if (IsRepoRoot(cwd) || IsPackagedRoot(cwd))
        {
            SetRoot(cwd);
            return;
        }
        SetRoot(start);
    }

    private static void SetRoot(string root)
    {
        Root = Path.GetFullPath(root);
        string envApp = Environment.GetEnvironmentVariable("OPTIMIZERGL_APP_DIR");
        if (!string.IsNullOrWhiteSpace(envApp) && Directory.Exists(envApp))
        {
            AppRoot = Path.GetFullPath(envApp);
        }
        else
        {
            AppRoot = Root;
        }
    }

    public static string FindDotnet()
    {
        string configured = Environment.GetEnvironmentVariable("DOTNET");
        if (!string.IsNullOrWhiteSpace(configured) && File.Exists(configured))
        {
            return configured;
        }
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string local = Path.Combine(home, ".dotnet", "dotnet");
        if (File.Exists(local))
        {
            return local;
        }
        return "dotnet";
    }

    public static string FindEngineDll()
    {
        string[] candidates =
        {
            Path.Combine(AppRoot, "engine", "OptimizerGL.dll"),
            Path.Combine(AppRoot, "src", "RimWorld.Host", "bin", "Release", "net10.0", "OptimizerGL.dll"),
            Path.Combine(Root, "engine", "OptimizerGL.dll"),
            Path.Combine(Root, "src", "RimWorld.Host", "bin", "Release", "net10.0", "OptimizerGL.dll")
        };
        return candidates.FirstOrDefault(File.Exists);
    }

    public static string FindEngineAppHost()
    {
        string[] candidates =
        {
            Path.Combine(AppRoot, "engine", "OptimizerGL"),
            Path.Combine(AppRoot, "src", "RimWorld.Host", "bin", "Release", "net10.0", "OptimizerGL"),
            Path.Combine(Root, "engine", "OptimizerGL"),
            Path.Combine(Root, "src", "RimWorld.Host", "bin", "Release", "net10.0", "OptimizerGL")
        };
        return candidates.FirstOrDefault(File.Exists);
    }

    public static string FindExtractorDll()
    {
        string[] candidates =
        {
            Path.Combine(AppRoot, "extractor", "AssetExtractor.dll"),
            Path.Combine(AppRoot, "tools", "AssetExtractor", "bin", "Release", "net10.0", "AssetExtractor.dll"),
            Path.Combine(Root, "extractor", "AssetExtractor.dll"),
            Path.Combine(Root, "tools", "AssetExtractor", "bin", "Release", "net10.0", "AssetExtractor.dll"),
            Path.Combine(Root, "engine", "AssetExtractor.dll")
        };
        return candidates.FirstOrDefault(File.Exists);
    }

    public static string FindExtractorAppHost()
    {
        string[] candidates =
        {
            Path.Combine(AppRoot, "extractor", "AssetExtractor"),
            Path.Combine(AppRoot, "tools", "AssetExtractor", "bin", "Release", "net10.0", "AssetExtractor"),
            Path.Combine(Root, "extractor", "AssetExtractor"),
            Path.Combine(Root, "tools", "AssetExtractor", "bin", "Release", "net10.0", "AssetExtractor"),
            Path.Combine(Root, "engine", "AssetExtractor")
        };
        return candidates.FirstOrDefault(File.Exists);
    }

    public static string DefaultModsDir(string gameDir)
    {
        if (string.IsNullOrWhiteSpace(gameDir))
        {
            return "";
        }
        return Path.Combine(gameDir, "Mods");
    }

    public static bool IsInside(string root, string candidate)
    {
        if (string.IsNullOrWhiteSpace(root) || string.IsNullOrWhiteSpace(candidate))
        {
            return false;
        }
        string rootFull = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        string candidateFull = Path.GetFullPath(candidate);
        return candidateFull.StartsWith(rootFull, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }

    private static bool IsRepoRoot(string path)
    {
        return File.Exists(Path.Combine(path, "src", "RimWorld.Host", "RimWorld.Host.csproj"))
            && File.Exists(Path.Combine(path, "tools", "AssetExtractor", "AssetExtractor.csproj"));
    }

    private static bool IsPackagedRoot(string path)
    {
        return Directory.Exists(Path.Combine(path, "engine")) && Directory.Exists(Path.Combine(path, "assets"));
    }
}
