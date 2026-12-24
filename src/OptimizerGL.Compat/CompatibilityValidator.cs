using System.Text;

namespace OptimizerGL.Compat;

public sealed class CompatibilityValidationOptions
{
    public bool RequireCatalogFingerprint { get; set; } = true;
    public bool VerifyAssetCounts { get; set; } = true;
    public bool ComputeFingerprint { get; set; } = true;
    public string DevRoot { get; set; }
    public bool? FingerprintCheckEnabledOverride { get; set; }
}

public sealed class CompatibilityCheckResult
{
    public bool Ok { get; set; }
    public string Code { get; set; } = "";
    public string Message { get; set; } = "";
    public string GameVersion { get; set; } = "";
    public string Fingerprint { get; set; } = "";
    public string ManifestFingerprint { get; set; } = "";
    public string ExtractorVersion { get; set; } = "";
    public string MatchedConfiguration { get; set; } = "";
    public bool FingerprintCataloged { get; set; }
    public bool FingerprintCheckEnabled { get; set; } = true;
    public bool FingerprintCheckDisabled { get; set; }
    public string DevFile { get; set; } = "";
    public string CacheNamespace { get; set; } = "";
    public List<string> Warnings { get; set; } = new();
    public List<string> Problems { get; set; } = new();
    public GameLayout Layout { get; set; }
}

public static class CompatibilityValidator
{
    public static CompatibilityCheckResult Validate(string gameDir, string assetsDir, CompatibilityValidationOptions options = null)
    {
        options ??= new CompatibilityValidationOptions();
        var result = new CompatibilityCheckResult();
        bool fingerprintCheckEnabled;
        if (options.FingerprintCheckEnabledOverride.HasValue)
        {
            fingerprintCheckEnabled = options.FingerprintCheckEnabledOverride.Value;
        }
        else
        {
            DevModeState dev = DevSettings.Read(options.DevRoot);
            fingerprintCheckEnabled = dev.FingerprintCheckEnabled;
            result.DevFile = dev.DevFilePath;
            if (!string.IsNullOrWhiteSpace(dev.Warning))
            {
                result.Warnings.Add(dev.Warning);
            }
        }
        result.FingerprintCheckEnabled = fingerprintCheckEnabled;
        result.FingerprintCheckDisabled = !fingerprintCheckEnabled;
        if (!GameLayout.TryInspect(gameDir, false, out GameLayout layout, out string layoutCode, out string layoutError))
        {
            return Fail(result, "compat." + layoutCode, layoutError, null);
        }
        result.Layout = layout;
        result.GameVersion = layout.Version;
        result.Warnings.AddRange(layout.Warnings);
        if (!CompatibilityCatalog.IsSupportedVersion(layout.Version))
        {
            return Fail(result, "compat.unsupported_version", $"Versión de RimWorld no soportada: '{layout.Version}'. OptimizerGL solo admite '{CompatibilityCatalog.SupportedGameVersion}'.", layout);
        }
        if (string.IsNullOrWhiteSpace(assetsDir))
        {
            return Fail(result, "compat.assets_dir_missing", "No hay carpeta de assets configurada.", layout);
        }
        string manifestPath = Path.Combine(assetsDir, "manifest.json");
        if (!File.Exists(manifestPath))
        {
            return Fail(result, "compat.manifest_missing", "No hay assets extraídos (falta assets/manifest.json). Usá «Extraer / actualizar assets».", layout);
        }
        CompatibilityManifest manifest = CompatibilityManifest.Load(manifestPath, out string manifestError);
        if (manifest is null)
        {
            return Fail(result, "compat.manifest_invalid", $"No se pudo leer assets/manifest.json: {manifestError}.", layout);
        }
        result.ExtractorVersion = manifest.ExtractorVersion ?? "";
        result.ManifestFingerprint = CompatibilityCatalog.NormalizeFingerprint(manifest.GameFingerprint);
        if (manifest.Schema != CompatibilityCatalog.ManifestSchema)
        {
            return Fail(result, "compat.manifest_schema", $"El manifiesto usa schema {manifest.Schema} y OptimizerGL espera schema {CompatibilityCatalog.ManifestSchema}; hay que re-extraer los assets.", layout);
        }
        if (!string.Equals(manifest.ExtractorVersion, CompatibilityCatalog.ExtractorVersion, StringComparison.Ordinal))
        {
            return Fail(result, "compat.extractor_outdated", $"Los assets se generaron con extractor '{manifest.ExtractorVersion}' y se requiere '{CompatibilityCatalog.ExtractorVersion}'; hay que re-extraerlos.", layout);
        }
        if (!string.Equals(manifest.GameVersion, layout.Version, StringComparison.Ordinal))
        {
            return Fail(result, "compat.manifest_game_version", $"Los assets corresponden a RimWorld '{manifest.GameVersion}' y tu copia es '{layout.Version}'; hay que re-extraerlos.", layout);
        }
        if (!CompatibilityCatalog.IsValidFingerprint(result.ManifestFingerprint))
        {
            return Fail(result, "compat.manifest_fingerprint_invalid", "assets/manifest.json no contiene una huella SHA-256 válida; hay que re-extraer los assets.", layout);
        }
        string dlcMismatch = CompareDlcSets(manifest, layout);
        if (dlcMismatch is not null)
        {
            return Fail(result, "compat.manifest_dlc_mismatch", dlcMismatch, layout);
        }
        if (options.ComputeFingerprint && fingerprintCheckEnabled)
        {
            string currentFingerprint;
            try
            {
                currentFingerprint = "sha256:" + layout.ComputeFingerprint();
            }
            catch (Exception exception)
            {
                return Fail(result, "compat.fingerprint_error", $"No se pudo calcular la huella de la copia de RimWorld: {exception.Message}", layout);
            }
            result.Fingerprint = currentFingerprint;
            if (!string.Equals(currentFingerprint, result.ManifestFingerprint, StringComparison.OrdinalIgnoreCase))
            {
                return Fail(result, "compat.fingerprint_mismatch", $"La huella de tu copia de RimWorld ({ShortHash(currentFingerprint)}) no coincide con la de los assets ({ShortHash(result.ManifestFingerprint)}); la copia cambió o los assets son de otra instalación. Hay que re-extraerlos.", layout);
            }
        }
        else if (fingerprintCheckEnabled)
        {
            result.Fingerprint = result.ManifestFingerprint;
        }
        if (options.RequireCatalogFingerprint && fingerprintCheckEnabled)
        {
            SupportedGameFingerprint known = CompatibilityCatalog.FindFingerprint(layout.Version, result.ManifestFingerprint);
            if (known is null)
            {
                string dlcList = layout.Dlcs.Count > 0 ? string.Join(", ", layout.Dlcs) : "ninguno";
                return Fail(result, "compat.fingerprint_unverified", $"La huella {ShortHash(result.ManifestFingerprint)} de RimWorld {layout.Version} (DLC: {dlcList}) no está verificada en el catálogo de compatibilidad. Por seguridad no se inicia con una copia modificada o una combinación de DLC no probada.", layout);
            }
            result.FingerprintCataloged = true;
            result.MatchedConfiguration = known.Label;
        }
        if (options.VerifyAssetCounts)
        {
            Dictionary<string, AssetInventoryStats> actual = AssetInventory.Compute(assetsDir);
            string mismatch = AssetInventory.DescribeMismatch(manifest.Assets, actual);
            if (!string.IsNullOrEmpty(mismatch))
            {
                return Fail(result, "compat.assets_incomplete", $"Los assets están incompletos o fueron modificados ({mismatch}); hay que re-extraerlos.", layout);
            }
        }
        result.CacheNamespace = BuildCacheNamespace(layout.Version, result.ManifestFingerprint, manifest.ExtractorVersion, CompatibilityCatalog.EngineVersion, manifest.Schema);
        result.Ok = true;
        result.Code = "compat.ok";
        if (fingerprintCheckEnabled)
        {
            string config = string.IsNullOrWhiteSpace(result.MatchedConfiguration) ? layout.Version : $"{layout.Version} ({result.MatchedConfiguration})";
            result.Message = $"Copia compatible: {config}, huella {ShortHash(result.ManifestFingerprint)}.";
        }
        else
        {
            result.Message = $"Copia compatible: {layout.Version}.";
        }
        return result;
    }

    public static string BuildCacheNamespace(string gameVersion, string fingerprint, string extractorVersion, string engineVersion, int schema)
    {
        string normalizedFingerprint = CompatibilityCatalog.NormalizeFingerprint(fingerprint);
        string hex = normalizedFingerprint.StartsWith("sha256:", StringComparison.Ordinal) ? normalizedFingerprint[7..] : normalizedFingerprint;
        string hashPart = hex.Length > 16 ? hex[..16] : hex;
        return $"{Sanitize(gameVersion)}-{Sanitize(hashPart)}-x{Sanitize(extractorVersion)}-e{Sanitize(engineVersion)}-s{schema}";
    }

    public static string ShortHash(string fingerprint)
    {
        string normalized = CompatibilityCatalog.NormalizeFingerprint(fingerprint);
        string hex = normalized.StartsWith("sha256:", StringComparison.Ordinal) ? normalized[7..] : normalized;
        return hex.Length <= 16 ? hex : hex[..16] + "...";
    }

    private static CompatibilityCheckResult Fail(CompatibilityCheckResult result, string code, string message, GameLayout layout)
    {
        result.Ok = false;
        result.Code = code;
        result.Message = message;
        result.Problems.Add(message);
        result.Layout = layout;
        return result;
    }

    private static string CompareDlcSets(CompatibilityManifest manifest, GameLayout layout)
    {
        List<string> manifestDlc = (manifest.Dlc ?? new List<string>()).OrderBy(v => v, StringComparer.Ordinal).ToList();
        List<string> currentDlc = layout.Dlcs.OrderBy(v => v, StringComparer.Ordinal).ToList();
        if (!manifestDlc.SequenceEqual(currentDlc, StringComparer.Ordinal))
        {
            return $"Los DLC de los assets ({string.Join(", ", manifestDlc)}) no coinciden con los de tu copia ({string.Join(", ", currentDlc)}); hay que re-extraerlos.";
        }
        List<string> manifestMissing = (manifest.MissingDlc ?? new List<string>()).OrderBy(v => v, StringComparer.Ordinal).ToList();
        List<string> currentMissing = layout.MissingDlcs.OrderBy(v => v, StringComparer.Ordinal).ToList();
        if (!manifestMissing.SequenceEqual(currentMissing, StringComparer.Ordinal))
        {
            return $"Los DLC faltantes registrados en los assets ({string.Join(", ", manifestMissing)}) no coinciden con los de tu copia ({string.Join(", ", currentMissing)}); hay que re-extraerlos.";
        }
        return null;
    }

    private static string Sanitize(string value)
    {
        string input = string.IsNullOrWhiteSpace(value) ? "none" : value.Trim();
        var builder = new StringBuilder(input.Length);
        foreach (char c in input)
        {
            builder.Append(char.IsLetterOrDigit(c) || c == '.' || c == '_' ? c : '-');
        }
        string result = builder.ToString().Trim('-');
        return string.IsNullOrEmpty(result) ? "none" : result;
    }
}
