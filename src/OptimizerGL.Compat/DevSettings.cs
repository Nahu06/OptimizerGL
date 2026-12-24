namespace OptimizerGL.Compat;

public sealed class DevModeState
{
    public bool FingerprintCheckEnabled { get; set; } = true;
    public string DevFilePath { get; set; } = "";
    public string RawValue { get; set; } = "";
    public string Warning { get; set; } = "";
}

public static class DevSettings
{
    public const string FileName = "Dev";

    public static DevModeState Read(string rootDirectory = null)
    {
        string root = !string.IsNullOrWhiteSpace(rootDirectory) ? rootDirectory : Directory.GetCurrentDirectory();
        string path = Path.Combine(root, FileName);
        var state = new DevModeState { DevFilePath = path, FingerprintCheckEnabled = true };
        if (!File.Exists(path))
        {
            return state;
        }
        string raw;
        try
        {
            raw = File.ReadAllText(path).Trim().ToLowerInvariant();
        }
        catch
        {
            state.Warning = "No se pudo leer el archivo de configuración local; se mantiene la verificación de huella activada.";
            return state;
        }
        state.RawValue = raw;
        if (raw is "off" or "0" or "false" or "disabled" or "no")
        {
            state.FingerprintCheckEnabled = false;
        }
        else if (raw is "on" or "1" or "true" or "enabled" or "yes")
        {
            state.FingerprintCheckEnabled = true;
        }
        else if (!string.IsNullOrEmpty(raw))
        {
            state.Warning = "Valor no reconocido en el archivo de configuración local; se mantiene la verificación de huella activada.";
            state.FingerprintCheckEnabled = true;
        }
        return state;
    }
}
