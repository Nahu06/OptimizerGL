namespace OptimizerGL.Compat;

public static class PortablePaths
{
    public const string LegacyDataFolderName = "RimWorld OpenGL 1.7";

    public static string LegacyDataDir()
    {
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".config", "unity3d", "Ludeon Studios", LegacyDataFolderName);
    }

    public static string ResolvePortableRoot(string explicitRoot, string exeDir, string cwd, bool preferCwdWhenNoMarker = false)
    {
        if (!string.IsNullOrWhiteSpace(explicitRoot))
        {
            return FullPath(explicitRoot, cwd);
        }

        string start = FullPath(string.IsNullOrWhiteSpace(exeDir) ? AppContext.BaseDirectory : exeDir, cwd);
        DirectoryInfo dir = new(start);
        if (string.Equals(dir.Name, "engine", StringComparison.OrdinalIgnoreCase) && dir.Parent is not null)
        {
            return dir.Parent.FullName;
        }

        for (int level = 0; level < 8 && dir is not null; level++)
        {
            if (IsRepoRoot(dir.FullName) || IsPackagedRoot(dir.FullName))
            {
                return dir.FullName;
            }

            if (string.Equals(dir.Name, "engine", StringComparison.OrdinalIgnoreCase) && dir.Parent is not null)
            {
                return dir.Parent.FullName;
            }

            dir = dir.Parent;
        }

        string cwdFull = FullPath(string.IsNullOrWhiteSpace(cwd) ? Directory.GetCurrentDirectory() : cwd, cwd ?? Directory.GetCurrentDirectory());
        if (IsRepoRoot(cwdFull) || IsPackagedRoot(cwdFull))
        {
            return cwdFull;
        }

        return preferCwdWhenNoMarker ? cwdFull : start;
    }

    public static string ResolveAssetsDir(bool portable, string portableRoot, string explicitAssets, string cwd, string legacyDefault = null)
    {
        if (!string.IsNullOrWhiteSpace(explicitAssets))
        {
            return FullPath(explicitAssets, cwd);
        }

        if (portable && !string.IsNullOrWhiteSpace(portableRoot))
        {
            return Path.Combine(FullPath(portableRoot, cwd), "assets");
        }

        string fallback = string.IsNullOrWhiteSpace(legacyDefault) ? Path.Combine(cwd ?? Directory.GetCurrentDirectory(), "assets") : legacyDefault;
        return FullPath(fallback, cwd);
    }

    public static string ResolveDataDir(bool portable, string portableRoot, string explicitData, string cwd)
    {
        if (!string.IsNullOrWhiteSpace(explicitData))
        {
            return FullPath(explicitData, cwd);
        }

        if (portable && !string.IsNullOrWhiteSpace(portableRoot))
        {
            return Path.Combine(FullPath(portableRoot, cwd), "data");
        }

        return LegacyDataDir();
    }

    public static string ResolveLogsDir(bool portable, string dataDir, string explicitLogs, string cwd, bool useDataLogs = false)
    {
        if (!string.IsNullOrWhiteSpace(explicitLogs))
        {
            return FullPath(explicitLogs, cwd);
        }

        if ((portable || useDataLogs) && !string.IsNullOrWhiteSpace(dataDir))
        {
            return Path.Combine(FullPath(dataDir, cwd), "logs");
        }

        return Path.Combine(cwd ?? Directory.GetCurrentDirectory(), "artifacts");
    }

    public static string FullPath(string value, string baseDir)
    {
        string combined = Path.IsPathRooted(value) ? value : Path.Combine(baseDir ?? Directory.GetCurrentDirectory(), value);
        return Path.GetFullPath(combined);
    }

    public static bool IsRepoRoot(string path)
    {
        return File.Exists(Path.Combine(path, "src", "RimWorld.Host", "RimWorld.Host.csproj"))
            && File.Exists(Path.Combine(path, "tools", "AssetExtractor", "AssetExtractor.csproj"));
    }

    public static bool IsPackagedRoot(string path)
    {
        return Directory.Exists(Path.Combine(path, "engine")) && Directory.Exists(Path.Combine(path, "assets"));
    }

    public static string TrimDirectorySeparator(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return path;
        }

        string root = Path.GetPathRoot(path) ?? "";
        string trimmed = path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return trimmed.Length < root.Length ? root : trimmed;
    }
}
