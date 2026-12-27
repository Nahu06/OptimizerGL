using System.Reflection;
using System.Text.Json;

namespace OptimizerGL.Launcher;

public sealed class VersionEntry
{
    public string Version { get; set; } = "";
    public string Status { get; set; } = "";
    public string Label { get; set; } = "";
    public string Notes { get; set; } = "";
    public string Fingerprint { get; set; } = "";
}

public sealed class VersionCatalogFile
{
    public string SupportedVersion { get; set; } = "";
    public List<VersionEntry> Entries { get; set; } = new();
}

public sealed class VersionDisplay
{
    public string Version { get; set; } = "";
    public string Status { get; set; } = VersionStatus.InDevelopment;
    public string Label { get; set; } = "";
    public string Notes { get; set; } = "";
    public string Fingerprint { get; set; } = "";
    public string ColorHex { get; set; } = "#8B949E";
}

public static class VersionStatus
{
    public const string Verified = "verified";
    public const string Untested = "untested";
    public const string Incompatible = "incompatible";
    public const string InDevelopment = "in_development";

    public static string ColorFor(string status)
    {
        return status switch
        {
            Verified => "#3FB950",
            Untested => "#D29922",
            Incompatible => "#F85149",
            _ => "#8B949E"
        };
    }
}

public static class VersionCatalog
{
    public static string SupportedVersion { get; private set; } = "1.7.5041 rev1065";
    public static List<VersionEntry> Entries { get; private set; } = new();

    static VersionCatalog()
    {
        Load();
    }

    public static void Load()
    {
        try
        {
            using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("versions.json");
            if (stream is not null)
            {
                using var reader = new StreamReader(stream);
                string json = reader.ReadToEnd();
                VersionCatalogFile file = JsonSerializer.Deserialize<VersionCatalogFile>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (file is not null && file.Entries is not null && file.Entries.Count > 0)
                {
                    SupportedVersion = string.IsNullOrWhiteSpace(file.SupportedVersion) ? "1.7.5041 rev1065" : file.SupportedVersion.Trim();
                    Entries = file.Entries;
                    return;
                }
            }
        }
        catch
        {
        }
        Entries = new List<VersionEntry>
        {
            new() { Version = "1.7.5041 rev1065", Status = VersionStatus.Verified, Label = "Catalogada / pendiente validación", Notes = "Versión principal; huella catalogada, pendiente de validación visual y de rendimiento.", Fingerprint = "sha256:57af756efd13916a0c9fb9a90e7af39e3613f43717ea5af73ba20e65880588ba" },
            new() { Version = "1.7.x (otras builds)", Status = VersionStatus.Untested, Label = "Nueva / sin probar", Notes = "Cualquier otra build de la línea 1.7 se detecta en amarillo hasta verificarla." },
            new() { Version = "1.6.4871 rev586", Status = VersionStatus.Incompatible, Label = "No compatible", Notes = "Versión anterior: el motor está acoplado a los internals de 1.7." },
            new() { Version = "1.8+ (futuras versiones)", Status = VersionStatus.InDevelopment, Label = "En desarrollo", Notes = "Sin soporte todavía; pendiente de adaptación." }
        };
    }

    public static string NormalizeVersion(string version)
    {
        return (version ?? "").Trim().Trim('\uFEFF');
    }

    public static VersionDisplay Classify(string rawVersion)
    {
        string version = NormalizeVersion(rawVersion);
        VersionEntry exact = Entries.FirstOrDefault(e => string.Equals(NormalizeVersion(e.Version), version, StringComparison.OrdinalIgnoreCase));
        if (exact is not null && !string.Equals(version, SupportedVersion, StringComparison.Ordinal))
        {
            VersionDisplay exactDisplay = Build(version, exact.Status, exact.Label, exact.Notes);
            exactDisplay.Fingerprint = exact.Fingerprint ?? "";
            return exactDisplay;
        }
        if (string.Equals(version, SupportedVersion, StringComparison.Ordinal))
        {
            VersionEntry supported = exact ?? Entries.FirstOrDefault(e => e.Status == VersionStatus.Verified);
            VersionDisplay supportedDisplay = Build(version, VersionStatus.Verified, supported?.Label ?? "Verificada / jugable", supported?.Notes ?? "Versión soportada por OptimizerGL.");
            supportedDisplay.Fingerprint = supported?.Fingerprint ?? "";
            return supportedDisplay;
        }
        if (string.IsNullOrWhiteSpace(version))
        {
            return Build(version, VersionStatus.InDevelopment, "Sin versión detectada", "Elegí la carpeta de RimWorld para detectar la versión.");
        }
        TryParseMajorMinor(version, out int major, out int minor);
        string lower = version.ToLowerInvariant();
        bool devWord = lower.Contains("alpha") || lower.Contains("beta") || lower.Contains("preview") || lower.Contains("dev") || lower.Contains("unstable") || lower.Contains("experimental") || lower.Contains("rc");
        if (devWord || major > 1 || (major == 1 && minor > 7))
        {
            return Build(version, VersionStatus.InDevelopment, "En desarrollo", "Esta versión parece nueva o en desarrollo; todavía no hay soporte validado para ella.");
        }
        if (major == 1 && minor == 7)
        {
            return Build(version, VersionStatus.Untested, "Nueva / sin probar", $"Build nueva detectada ({version}) en la línea 1.7; todavía no fue probada con OptimizerGL. El extractor y el motor actuales exigen {SupportedVersion}.");
        }
        return Build(version, VersionStatus.Incompatible, "No compatible", $"La versión {version} no es compatible con OptimizerGL: el motor está acoplado a los internals de RimWorld 1.7.");
    }

    private static VersionDisplay Build(string version, string status, string label, string notes)
    {
        return new VersionDisplay
        {
            Version = version,
            Status = status,
            Label = label,
            Notes = notes,
            ColorHex = VersionStatus.ColorFor(status)
        };
    }

    private static void TryParseMajorMinor(string version, out int major, out int minor)
    {
        major = 0;
        minor = 0;
        string first = version.Split(' ', 2)[0];
        string[] parts = first.Split('.');
        if (parts.Length >= 2)
        {
            int.TryParse(parts[0], out major);
            int.TryParse(parts[1], out minor);
        }
    }
}
