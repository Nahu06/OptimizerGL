namespace OptimizerGL.Compat;

public sealed class DlcArchive
{
    public string Name { get; set; } = "";
    public string ZipPath { get; set; } = "";
}

public sealed class GameLayout
{
    public string GameDir { get; set; } = "";
    public string Version { get; set; } = "";
    public string ManagedDir { get; set; } = "";
    public string AssemblyPath { get; set; } = "";
    public string DataPath { get; set; } = "";
    public string CoreZipPath { get; set; } = "";
    public string ResourcesAssetsPath { get; set; } = "";
    public string ResourcesResSPath { get; set; } = "";
    public List<string> Dlcs { get; } = new();
    public List<string> MissingDlcs { get; } = new();
    public List<DlcArchive> DlcArchives { get; } = new();
    public List<string> Warnings { get; } = new();

    public static bool TryInspect(string gameDir, bool requireSupportedVersion, out GameLayout layout, out string errorCode, out string errorMessage)
    {
        layout = new GameLayout();
        errorCode = null;
        errorMessage = null;
        if (string.IsNullOrWhiteSpace(gameDir))
        {
            errorCode = "game_missing";
            errorMessage = "Falta la carpeta de RimWorld.";
            return false;
        }
        string full;
        try
        {
            full = Path.GetFullPath(gameDir);
        }
        catch (Exception exception)
        {
            errorCode = "game_invalid_path";
            errorMessage = $"Ruta de juego inválida: {exception.Message}";
            return false;
        }
        if (!Directory.Exists(full))
        {
            errorCode = "game_missing";
            errorMessage = $"No existe la carpeta de RimWorld: {full}";
            return false;
        }
        layout.GameDir = full;
        string versionFile = Path.Combine(full, "Version.txt");
        if (!File.Exists(versionFile))
        {
            errorCode = "version_missing";
            errorMessage = $"Falta Version.txt en la copia de RimWorld: {full}";
            return false;
        }
        string version;
        try
        {
            version = File.ReadAllText(versionFile).Trim().Trim('\uFEFF');
        }
        catch (Exception exception)
        {
            errorCode = "version_unreadable";
            errorMessage = $"No se pudo leer Version.txt: {exception.Message}";
            return false;
        }
        layout.Version = version;
        if (requireSupportedVersion && !CompatibilityCatalog.IsSupportedVersion(version))
        {
            errorCode = "unsupported_version";
            errorMessage = $"Versión de RimWorld no soportada: '{version}'. OptimizerGL admite: '{CompatibilityCatalog.SupportedVersionsLabel}'.";
            return false;
        }
        string managed = null;
        if (File.Exists(Path.Combine(full, "Assembly-CSharp.dll")))
        {
            managed = full;
        }
        else
        {
            foreach (string candidate in new[] { "RimWorldLinux_Data/Managed", "RimWorldWin_Data/Managed", "RimWorldMac_Data/Managed" })
            {
                string dir = Path.Combine(full, candidate.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(Path.Combine(dir, "Assembly-CSharp.dll")))
                {
                    managed = dir;
                    break;
                }
            }
        }
        if (managed is null)
        {
            errorCode = "assembly_missing";
            errorMessage = $"No se encontró Assembly-CSharp.dll en la copia de RimWorld: {full}";
            return false;
        }
        layout.ManagedDir = managed;
        layout.AssemblyPath = Path.Combine(managed, "Assembly-CSharp.dll");
        string coreZip = Path.Combine(full, "Assets.zip");
        if (!File.Exists(coreZip))
        {
            errorCode = "core_zip_missing";
            errorMessage = $"Falta Assets.zip en la copia de RimWorld: {full}";
            return false;
        }
        layout.CoreZipPath = coreZip;
        string dataCore = Path.Combine(full, "Data", "Core");
        if (!Directory.Exists(dataCore))
        {
            errorCode = "core_data_missing";
            errorMessage = $"Falta Data/Core en la copia de RimWorld: {full}";
            return false;
        }
        foreach (string candidate in new[] { "RimWorldWin_Data", "RimWorldLinux_Data", "RimWorldMac_Data" })
        {
            string dir = Path.Combine(full, candidate);
            if (Directory.Exists(dir))
            {
                layout.DataPath = dir;
                break;
            }
        }
        if (string.IsNullOrEmpty(layout.DataPath))
        {
            layout.DataPath = Path.Combine(full, "RimWorldWin_Data");
            layout.Warnings.Add($"No se encontró carpeta RimWorld*_Data en {full}");
        }
        string resourcesAssets = Path.Combine(layout.DataPath, "resources.assets");
        string resourcesResS = Path.Combine(layout.DataPath, "resources.assets.resS");
        if (!File.Exists(resourcesAssets) || !File.Exists(resourcesResS))
        {
            errorCode = "resources_missing";
            errorMessage = $"Faltan resources.assets y/o resources.assets.resS en {layout.DataPath}; la copia está incompleta.";
            return false;
        }
        layout.ResourcesAssetsPath = resourcesAssets;
        layout.ResourcesResSPath = resourcesResS;
        foreach (string dlc in CompatibilityCatalog.KnownDlc)
        {
            string dlcZip = Path.Combine(full, "Data", dlc, "Assets.zip");
            if (File.Exists(dlcZip))
            {
                layout.Dlcs.Add(dlc);
                layout.DlcArchives.Add(new DlcArchive { Name = dlc, ZipPath = dlcZip });
            }
            else
            {
                layout.MissingDlcs.Add(dlc);
            }
        }
        return true;
    }

    public string ComputeFingerprint()
    {
        return GameFingerprint.Compute(this);
    }
}
