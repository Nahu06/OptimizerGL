namespace OptimizerGL.Launcher;

public static class HostRuntime
{
    public static string Dotnet => LauncherPaths.FindDotnet();

    public static bool IsPackagedApp()
    {
        string appImageFile = LauncherPaths.AppImageFile;
        if (!string.IsNullOrWhiteSpace(appImageFile)
            && Path.GetFileName(appImageFile).Contains("OptimizerGL", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        string appRoot = Path.GetFullPath(LauncherPaths.AppRoot);
        string root = Path.GetFullPath(LauncherPaths.Root);
        StringComparison comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        if (!string.Equals(appRoot, root, comparison))
        {
            return true;
        }

        // Layout del AppImage, incluso si se ejecuta extraído y APPIMAGE no está definido.
        return File.Exists(Path.Combine(appRoot, "AppRun"))
            || File.Exists(Path.Combine(appRoot, "engine", "OptimizerGL.dll"));
    }

    public static bool ShouldUseDotnet(string appHost, string dll)
    {
        if (dll is null)
        {
            return false;
        }
        // En el paquete autocontenido preferimos su apphost. Si falta, se permite
        // el fallback al runtime de sistema para dar un error claro en lugar de un null.
        if (IsPackagedApp() && appHost is not null)
        {
            return false;
        }

        string dotnet = Dotnet;
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        bool dotnetAvailable = File.Exists(dotnet)
            || !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DOTNET"))
            || File.Exists(Path.Combine(home, ".dotnet", "dotnet"));
        return dotnetAvailable || appHost is null;
    }
}
