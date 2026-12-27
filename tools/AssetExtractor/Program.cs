using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OptimizerGL.Compat;

namespace OptimizerGL.AssetExtractor;

public sealed class ExtractOptions
{
    public string GameDir;
    public string AssetsDir;
    public string PortableRoot;
    public bool Portable;
    public bool Force;
    public bool Verify;
    public bool Help;
    public List<string> Errors { get; } = new();
}

public sealed class ArchiveSource
{
    public string Dlc;
    public string ZipPath;
}

public sealed class GameCopy
{
    public string GameDir;
    public string Version;
    public string ManagedDir;
    public string AssemblyPath;
    public string DataDir;
    public string ResourcesAssetsPath;
    public string ResourcesResSPath;
    public string CoreZipPath;
    public string Fingerprint;
    public List<ArchiveSource> Archives { get; } = new();
    public List<string> Dlcs { get; } = new();
    public List<string> MissingDlcs { get; } = new();
    public Dictionary<string, string> BundlePaths { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> Warnings { get; } = new();
}

public static class Program
{
    public const string SupportedVersion = CompatibilityCatalog.SupportedGameVersion;
    public const string ExtractorVersion = CompatibilityCatalog.ExtractorVersion;
    public const string EngineVersion = CompatibilityCatalog.EngineVersion;
    private static readonly string[] KnownDlc = CompatibilityCatalog.KnownDlc;
    private static readonly Dictionary<string, string> ExtraCoreTextures = new(StringComparer.Ordinal)
    {
        ["ArrowRight"] = "UI/Widgets/ArrowRight.png",
        ["SoftSand"] = "Terrain/Surfaces/SoftSand.png",
        ["Cloudy_C"] = "Things/Mote/Cloudy_C.png",
        ["FoodBitMeat"] = "Things/Mote/FoodBitMeat.png",
        ["PsycastSkipFlash"] = "Things/Mote/PsycastSkipFlash.png",
        ["SparkSlaveRebellion"] = "Things/Mote/SpeechSymbols/SparkSlaveRebellion.png",
        ["SelectionBracketGUI"] = "UI/Overlays/SelectionBracketGUI.png"
    };
    private static readonly Dictionary<string, Dictionary<string, string>> ExtraBundleTextures = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Odyssey"] = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["BridgeSpaceProps_Right"] = "Terrain/Misc/BridgeSpaceProps_Right.png",
            ["HeavyBridgeSpaceProps_Right"] = "Terrain/Misc/HeavyBridgeSpaceProps_Right.png"
        },
        ["Anomaly"] = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["TwistingMonolithLights"] = "Things/Mote/TwistingMonolithLights.png"
        }
    };

    public static int Main(string[] args)
    {
        if (!TryParseOptions(args, out ExtractOptions options, out string parseError))
        {
            WriteError(parseError);
            Console.Error.WriteLine(Usage());
            return 2;
        }
        if (options.Help)
        {
            Console.WriteLine(Usage());
            return 0;
        }
        if (options.Errors.Count > 0)
        {
            foreach (string parseMessage in options.Errors)
            {
                WriteError(parseMessage);
            }
            return 2;
        }

        try
        {
            return Execute(options);
        }
        catch (Exception exception)
        {
            WriteError(exception.Message);
            Console.Error.WriteLine(exception.ToString());
            return 1;
        }
    }

    private static int Execute(ExtractOptions options)
    {
        Stopwatch totalWatch = Stopwatch.StartNew();
        WriteProgress("prepare", 0, 1, "Validando la copia de RimWorld");
        if (!TryLoadGameCopy(options.GameDir, out GameCopy game, out string error))
        {
            WriteError(error);
            return 2;
        }
        foreach (string warning in game.Warnings)
        {
            Console.WriteLine($"[extract][warn] {warning}");
        }
        Console.WriteLine($"[extract] juego={game.GameDir}");
        Console.WriteLine($"[extract] versión={game.Version} DLC={string.Join(",", game.Dlcs)} faltantes={string.Join(",", game.MissingDlcs)}");
        Console.WriteLine("[extract] calculando huella de la copia...");
        WriteProgress("prepare", 0, 1, "Calculando la huella de la copia");
        game.Fingerprint = ComputeFingerprint(game);
        Console.WriteLine($"[extract] huella=sha256:{game.Fingerprint}");
        WriteProgress("prepare", 1, 1, "Copia validada");

        string assetsDir = options.AssetsDir;
        if (!ValidateAssetsDestination(assetsDir, options, out string destinationError))
        {
            WriteError(destinationError);
            return 2;
        }
        string manifestPath = Path.Combine(assetsDir, "manifest.json");
        ExtractionManifest existing = ExtractionManifest.Load(manifestPath);
        bool metadataMatches = existing is not null
            && existing.Schema == CompatibilityCatalog.ManifestSchema
            && existing.ExtractorVersion == ExtractorVersion
            && existing.GameVersion == game.Version
            && existing.GameFingerprint == "sha256:" + game.Fingerprint;
        bool upToDate = metadataMatches && existing.Matches(ComputeAssetStats(assetsDir));
        if (options.Verify)
        {
            if (upToDate)
            {
                Console.WriteLine($"[extract] verificación OK: {manifestPath} coincide con la copia de RimWorld");
                WriteProgress("done", 1, 1, "Verificación completada");
                return 0;
            }
            WriteError($"verificación FALLÓ: {manifestPath} no coincide o está incompleto");
            return 1;
        }
        if (upToDate && !options.Force)
        {
            Console.WriteLine($"[extract] assets al día en {assetsDir}; no se re-extrae (usá --force para forzar)");
            WriteProgress("done", 1, 1, "Assets al día; no se re-extrae");
            return 0;
        }
        if (existing is not null && !options.Force)
        {
            string reason = existing.GameFingerprint != "sha256:" + game.Fingerprint
                ? "huella distinta"
                : existing.Schema != CompatibilityCatalog.ManifestSchema || existing.ExtractorVersion != ExtractorVersion
                    ? "versión de extractor distinta"
                    : "assets incompletos o modificados";
            Console.WriteLine($"[extract] se re-extrae: {reason}");
        }

        string stagingDir = assetsDir + ".staging-" + Guid.NewGuid().ToString("N");
        bool committed = false;
        try
        {
            PrepareStagingDirectory(stagingDir);
            Console.WriteLine($"[extract] destino={assetsDir}");
            Console.WriteLine($"[extract] staging={stagingDir}");
            Stopwatch watch = Stopwatch.StartNew();
            var stats = new ExtractionRunStats();
            var textureOwners = new Dictionary<string, TextureRecord>(StringComparer.OrdinalIgnoreCase);
            var collisions = new List<AssetCollision>();
            WriteProgress("archives", 0, 0, "Leyendo directorios de archivos ZIP");
            long archiveEntryTotal = CountArchiveEntries(game.Archives);
            long archiveEntriesProcessed = 0;
            WriteProgress("archives", 0, archiveEntryTotal, $"Preparando {archiveEntryTotal} entradas de {game.Archives.Count} archivos");
            int archiveIndex = 0;
            foreach (ArchiveSource archive in game.Archives)
            {
                archiveIndex++;
                WriteProgress("archives", archiveEntriesProcessed, archiveEntryTotal, $"Leyendo {archive.Dlc ?? "Core"} ({archiveIndex}/{game.Archives.Count})");
                int processed = ExtractArchive(archive, stagingDir, stats, textureOwners, collisions, archiveIndex, game.Archives.Count, archiveEntriesProcessed, archiveEntryTotal);
                archiveEntriesProcessed += processed;
                WriteProgress("archives", archiveEntriesProcessed, archiveEntryTotal, $"Archivo {archive.Dlc ?? "Core"} procesado ({archiveIndex}/{game.Archives.Count})");
            }
            if (archiveEntriesProcessed != archiveEntryTotal)
            {
                throw new InvalidOperationException($"conteo de archivos inconsistente: procesadas={archiveEntriesProcessed}, total={archiveEntryTotal}");
            }
            CopyBundledFont(stagingDir, stats);
            stats.ZipSeconds = watch.Elapsed.TotalSeconds;
            Console.WriteLine($"[extract] zips listos en {stats.ZipSeconds:F1}s: texturas={stats.TexturesDecoded} fallos={stats.TextureFailures} sonidos={stats.SoundsWritten} textos={stats.TextsWritten} fuentes={stats.FontsWritten}");
            watch.Restart();
            ExtractUnityOverlay(game, stagingDir, stats, textureOwners);
            stats.UnitySeconds = watch.Elapsed.TotalSeconds;
            Console.WriteLine($"[extract] recursos Unity listos en {stats.UnitySeconds:F1}s: overlays={stats.UnityOverlays} extras={stats.UnityExtras} fallos={stats.UnityFailures}");
            watch.Restart();
            ExtractBundleExtras(game, stagingDir, stats);
            stats.BundleSeconds = watch.Elapsed.TotalSeconds;
            Console.WriteLine($"[extract] bundles listos en {stats.BundleSeconds:F1}s: extras={stats.BundleExtras} fallos={stats.BundleFailures}");
            WriteProgress("finalize", 0, 4, "Validando archivos extraídos");

            if (stats.TextureFailures > 0 || stats.UnityFailures > 0 || stats.BundleFailures > 0)
            {
                WriteError($"extracción con fallos: texturas={stats.TextureFailures} unity={stats.UnityFailures} bundles={stats.BundleFailures}; no se reemplazan los assets existentes");
                return 1;
            }
            Dictionary<string, AssetInventoryStats> assetsStats = ComputeAssetStats(stagingDir);
            WriteProgress("finalize", 1, 4, "Inventario de assets completado; validando requisitos");
            if (!ValidateRequiredAssets(assetsStats, out string missingError))
            {
                WriteError(missingError);
                return 1;
            }
            WriteProgress("finalize", 2, 4, "Validación completada; escribiendo manifiesto");
            var manifest = new ExtractionManifest
            {
                Schema = CompatibilityCatalog.ManifestSchema,
                EngineVersion = EngineVersion,
                ExtractorVersion = ExtractorVersion,
                GameVersion = game.Version,
                GameFingerprint = "sha256:" + game.Fingerprint,
                SourceGameDir = game.GameDir,
                ExtractedAt = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                Dlc = new List<string>(game.Dlcs),
                MissingDlc = new List<string>(game.MissingDlcs),
                Assets = assetsStats,
                Collisions = collisions
            };
            manifest.Save(Path.Combine(stagingDir, "manifest.json"));
            WriteProgress("finalize", 3, 4, "Manifiesto escrito; preparando reemplazo atómico");
            if (!CommitAssetsDirectory(assetsDir, stagingDir, out string commitError))
            {
                WriteError(commitError);
                return 1;
            }
            committed = true;
            WriteProgress("finalize", 4, 4, "Reemplazo atómico completado");
            WriteProgress("done", 1, 1, "Extracción completada");
            totalWatch.Stop();
            Console.WriteLine($"[extract] manifiesto escrito: {manifestPath}");
            foreach (var pair in manifest.Assets)
            {
                Console.WriteLine($"[extract] {pair.Key}: {pair.Value.Count} archivos, {pair.Value.Bytes} bytes");
            }
            if (collisions.Count > 0)
            {
                Console.WriteLine($"[extract] colisiones resueltas: {collisions.Count} (detalle en manifest.collisions)");
            }
            Console.WriteLine($"[extract] terminado en {totalWatch.Elapsed.TotalSeconds:F1}s");
            return 0;
        }
        catch (Exception exception)
        {
            WriteError(exception.Message);
            Console.Error.WriteLine(exception.ToString());
            return 1;
        }
        finally
        {
            if (!committed)
            {
                TryDeleteDirectory(stagingDir);
            }
        }
    }

    private static void WriteProgress(string phase, long current, long total, string message)
    {
        string json = JsonSerializer.Serialize(new
        {
            phase,
            current,
            total,
            message
        });
        Console.WriteLine("[extract-progress] " + json);
    }

    private static void WriteError(string message)
    {
        Console.Error.WriteLine($"[extract][error] {message}");
    }

    private static bool TryLoadGameCopy(string gameDir, out GameCopy game, out string error)
    {
        game = null;
        error = null;
        if (string.IsNullOrWhiteSpace(gameDir))
        {
            error = "falta la carpeta de RimWorld";
            return false;
        }
        string fullGameDir;
        try
        {
            fullGameDir = Path.GetFullPath(gameDir);
        }
        catch (Exception exception)
        {
            error = $"ruta de juego inválida: {exception.Message}";
            return false;
        }
        if (!Directory.Exists(fullGameDir))
        {
            error = $"no existe la carpeta de RimWorld: {fullGameDir}";
            return false;
        }
        string versionFile = Path.Combine(fullGameDir, "Version.txt");
        if (!File.Exists(versionFile))
        {
            error = $"no existe Version.txt en {fullGameDir}";
            return false;
        }
        string version = File.ReadAllText(versionFile).Trim().Trim('\uFEFF');
        if (!CompatibilityCatalog.IsSupportedVersion(version))
        {
            error = $"versión de RimWorld no soportada: '{version}'. OptimizerGL admite: '{CompatibilityCatalog.SupportedVersionsLabel}'";
            return false;
        }
        string coreZip = Path.Combine(fullGameDir, "Assets.zip");
        if (!File.Exists(coreZip))
        {
            error = $"no existe Assets.zip en {fullGameDir}";
            return false;
        }
        string dataCore = Path.Combine(fullGameDir, "Data", "Core");
        if (!Directory.Exists(dataCore))
        {
            error = $"no existe Data/Core en {fullGameDir}";
            return false;
        }
        string managed = null;
        if (File.Exists(Path.Combine(fullGameDir, "Assembly-CSharp.dll")))
        {
            managed = fullGameDir;
        }
        else
        {
            foreach (string candidate in new[] { "RimWorldLinux_Data/Managed", "RimWorldWin_Data/Managed", "RimWorldMac_Data/Managed" })
            {
                string dir = Path.Combine(fullGameDir, candidate.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(Path.Combine(dir, "Assembly-CSharp.dll")))
                {
                    managed = dir;
                    break;
                }
            }
        }
        if (managed is null)
        {
            error = $"no se encontró Assembly-CSharp.dll en {fullGameDir}";
            return false;
        }
        game = new GameCopy
        {
            GameDir = fullGameDir,
            Version = version,
            ManagedDir = managed,
            AssemblyPath = Path.Combine(managed, "Assembly-CSharp.dll"),
            CoreZipPath = coreZip
        };
        foreach (string candidate in new[] { "RimWorldWin_Data", "RimWorldLinux_Data", "RimWorldMac_Data" })
        {
            string dir = Path.Combine(fullGameDir, candidate);
            if (Directory.Exists(dir))
            {
                game.DataDir = dir;
                break;
            }
        }
        if (game.DataDir is null)
        {
            game.DataDir = Path.Combine(fullGameDir, "RimWorldWin_Data");
            game.Warnings.Add($"no se encontró carpeta RimWorld*_Data en {fullGameDir}");
        }
        game.ResourcesAssetsPath = Path.Combine(game.DataDir, "resources.assets");
        game.ResourcesResSPath = Path.Combine(game.DataDir, "resources.assets.resS");
        if (!File.Exists(game.ResourcesAssetsPath) || !File.Exists(game.ResourcesResSPath))
        {
            error = $"faltan resources.assets y/o resources.assets.resS en {game.DataDir}";
            return false;
        }
        game.Archives.Add(new ArchiveSource { Dlc = null, ZipPath = coreZip });
        foreach (string dlc in KnownDlc)
        {
            string dlcDir = Path.Combine(fullGameDir, "Data", dlc);
            string dlcZip = Path.Combine(dlcDir, "Assets.zip");
            if (!File.Exists(dlcZip))
            {
                game.MissingDlcs.Add(dlc);
                continue;
            }
            game.Dlcs.Add(dlc);
            game.Archives.Add(new ArchiveSource { Dlc = dlc, ZipPath = dlcZip });
            string bundle = Path.Combine(dlcDir, "AssetBundles", "resources_" + dlc.ToLowerInvariant());
            if (File.Exists(bundle))
            {
                game.BundlePaths[dlc] = bundle;
            }
            else if (ExtraBundleTextures.ContainsKey(dlc))
            {
                error = $"falta el bundle requerido de {dlc}: {bundle}";
                return false;
            }
        }
        if (game.MissingDlcs.Count > 0)
        {
            error = $"faltan DLC oficiales requeridos: {string.Join(", ", game.MissingDlcs)}";
            return false;
        }
        return true;
    }

    private static string ComputeFingerprint(GameCopy game)
    {
        IEnumerable<KeyValuePair<string, string>> dlcZips = game.Archives
            .Where(archive => archive.Dlc is not null)
            .Select(archive => new KeyValuePair<string, string>(archive.Dlc, archive.ZipPath));
        return GameFingerprint.Compute(game.Version, game.AssemblyPath, game.CoreZipPath, dlcZips, game.ResourcesAssetsPath, game.ResourcesResSPath);
    }

    private static bool ValidateAssetsDestination(string assetsDir, ExtractOptions options, out string error)
    {
        error = null;
        string full;
        try
        {
            full = Path.GetFullPath(assetsDir);
        }
        catch (Exception exception)
        {
            error = $"ruta de assets inválida: {exception.Message}";
            return false;
        }

        string trimmed = PortablePaths.TrimDirectorySeparator(full);
        string root = PortablePaths.TrimDirectorySeparator(Path.GetPathRoot(trimmed) ?? "");
        if (string.IsNullOrEmpty(trimmed) || string.Equals(trimmed, root, StringComparison.Ordinal))
        {
            error = "destino de assets inválido: no puede ser la raíz del sistema de archivos";
            return false;
        }

        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrWhiteSpace(home)
            && string.Equals(trimmed, PortablePaths.TrimDirectorySeparator(Path.GetFullPath(home)), StringComparison.Ordinal))
        {
            error = "destino de assets inválido: no puede ser la carpeta personal del usuario";
            return false;
        }

        string cwd = PortablePaths.TrimDirectorySeparator(Path.GetFullPath(Directory.GetCurrentDirectory()));
        if (string.Equals(trimmed, cwd, StringComparison.Ordinal))
        {
            error = "destino de assets inválido: no puede ser la carpeta actual de trabajo";
            return false;
        }

        if (!string.IsNullOrWhiteSpace(options.GameDir))
        {
            string game = PortablePaths.TrimDirectorySeparator(Path.GetFullPath(options.GameDir));
            if (string.Equals(trimmed, game, StringComparison.Ordinal) || IsInside(trimmed, game) || IsInside(game, trimmed))
            {
                error = "destino de assets inválido: no puede ser la carpeta del juego ni contenerla";
                return false;
            }
        }

        if (!string.IsNullOrWhiteSpace(options.PortableRoot))
        {
            string portableRoot = PortablePaths.TrimDirectorySeparator(Path.GetFullPath(options.PortableRoot));
            if (string.Equals(trimmed, portableRoot, StringComparison.Ordinal) || IsInside(trimmed, portableRoot))
            {
                error = "destino de assets inválido: no puede ser la raíz portable ni contenerla";
                return false;
            }
        }

        if (File.Exists(full) && !Directory.Exists(full))
        {
            error = $"destino de assets inválido: existe un archivo en {full}";
            return false;
        }

        return true;
    }

    private static bool IsInside(string root, string candidate)
    {
        string rootFull = PortablePaths.TrimDirectorySeparator(Path.GetFullPath(root)) + Path.DirectorySeparatorChar;
        string candidateFull = Path.GetFullPath(candidate);
        return candidateFull.StartsWith(rootFull, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }

    private static void PrepareStagingDirectory(string stagingDir)
    {
        TryDeleteDirectory(stagingDir);
        Directory.CreateDirectory(stagingDir);
        foreach (string dir in new[] { "textures", "dds-originals", "sounds", "sounds-dlc", "texts", "fonts" })
        {
            Directory.CreateDirectory(Path.Combine(stagingDir, dir));
        }
    }

    private static bool CommitAssetsDirectory(string assetsDir, string stagingDir, out string error)
    {
        error = null;
        string fullAssets = Path.GetFullPath(assetsDir);
        string parent = Path.GetDirectoryName(fullAssets.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        if (string.IsNullOrEmpty(parent))
        {
            error = $"no se pudo resolver el directorio padre de {assetsDir}";
            return false;
        }

        Directory.CreateDirectory(parent);
        string backup = fullAssets + ".backup-" + Guid.NewGuid().ToString("N");
        bool hadExisting = Directory.Exists(fullAssets);
        try
        {
            if (hadExisting)
            {
                Directory.Move(fullAssets, backup);
            }

            Directory.Move(stagingDir, fullAssets);
        }
        catch (Exception exception)
        {
            if (!Directory.Exists(fullAssets) && Directory.Exists(backup))
            {
                try
                {
                    Directory.Move(backup, fullAssets);
                }
                catch
                {
                }
            }

            error = $"no se pudo reemplazar el directorio de assets de forma atómica: {exception.Message}";
            return false;
        }

        if (hadExisting)
        {
            try
            {
                Directory.Delete(backup, true);
            }
            catch (Exception exception)
            {
                Console.WriteLine($"[extract][warn] no se pudo borrar el respaldo {backup}: {exception.Message}");
            }
        }

        return true;
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, true);
            }
        }
        catch
        {
        }
    }

    private static bool ValidateRequiredAssets(Dictionary<string, AssetInventoryStats> stats, out string error)
    {
        error = null;
        var missing = new List<string>();
        foreach (string category in new[] { "textures", "ddsOriginals", "sounds", "soundsDlc", "texts", "fonts" })
        {
            if (!stats.TryGetValue(category, out AssetInventoryStats value) || value.Count <= 0)
            {
                missing.Add(category);
            }
        }

        if (missing.Count > 0)
        {
            error = $"faltan assets requeridos: {string.Join(", ", missing)}";
            return false;
        }

        return true;
    }

    private static long CountArchiveEntries(IEnumerable<ArchiveSource> archives)
    {
        long total = 0;
        foreach (ArchiveSource archive in archives)
        {
            using var zip = new ZipReader(archive.ZipPath);
            total += zip.Entries.Count(entry => !entry.Name.EndsWith("/", StringComparison.Ordinal));
        }
        return total;
    }

    private static int ExtractArchive(ArchiveSource archive, string assetsDir, ExtractionRunStats stats, Dictionary<string, TextureRecord> textureOwners, List<AssetCollision> collisions, int archiveIndex, int archiveCount, long archiveOffset, long archiveEntryTotal)
    {
        string label = archive.Dlc ?? "Core";
        using var zip = new ZipReader(archive.ZipPath);
        Console.WriteLine($"[extract] {label}: {zip.Entries.Count} entradas");
        int textureProcessed = 0;
        int entryProcessed = 0;
        int entryTotal = zip.Entries.Count(entry => !entry.Name.EndsWith("/", StringComparison.Ordinal));
        WriteProgress("archives", archiveOffset, archiveEntryTotal, $"{label} ({archiveIndex}/{archiveCount}): 0/{entryTotal} entradas de este archivo");
        foreach (ZipEntryInfo entry in zip.Entries)
        {
            if (entry.Name.EndsWith("/", StringComparison.Ordinal))
            {
                continue;
            }
            entryProcessed++;
            string name = entry.Name;
            bool isTexture = name.EndsWith(".dds.split", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".dds", StringComparison.OrdinalIgnoreCase);
            if (isTexture && ExtractTextureEntry(archive.Dlc, name, entry, zip, assetsDir, stats, textureOwners, collisions))
            {
                textureProcessed++;
                if (textureProcessed % 500 == 0)
                {
                    Console.WriteLine($"[extract] {label}: {textureProcessed} texturas procesadas (png={stats.TexturesDecoded}, fallos={stats.TextureFailures})");
                }
            }
            else if (archive.Dlc is null)
            {
                if (name.StartsWith("Resources/Sounds/", StringComparison.Ordinal) && (name.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase)))
                {
                    WriteArchiveFile(zip, entry, assetsDir, "sounds", name["Resources/Sounds/".Length..], "sounds", stats);
                }
                else if (name.StartsWith("Resources/Text/", StringComparison.Ordinal))
                {
                    WriteArchiveFile(zip, entry, assetsDir, "texts", name["Resources/Text/".Length..], "texts", stats);
                }
                else if (name.StartsWith("Resources/Backstories/", StringComparison.Ordinal))
                {
                    WriteArchiveFile(zip, entry, assetsDir, "texts", name["Resources/".Length..], "texts", stats);
                }
                else if (name.StartsWith("Resources/Fonts/", StringComparison.Ordinal))
                {
                    WriteArchiveFile(zip, entry, assetsDir, "fonts", name["Resources/Fonts/".Length..], "fonts", stats);
                }
            }
            else if (name.StartsWith("Sounds/", StringComparison.Ordinal) && (name.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase)))
            {
                WriteArchiveFile(zip, entry, assetsDir, Path.Combine("sounds-dlc", archive.Dlc), name["Sounds/".Length..], "soundsDlc", stats);
            }

            if (entryProcessed == 1 || entryProcessed % 100 == 0 || entryProcessed == entryTotal)
            {
                WriteProgress("archives", archiveOffset + entryProcessed, archiveEntryTotal, $"{label} ({archiveIndex}/{archiveCount}): {entryProcessed}/{entryTotal} entradas de este archivo");
            }
        }
        return entryProcessed;
    }

    private static bool ExtractTextureEntry(string dlc, string entryName, ZipEntryInfo entry, ZipReader zip, string assetsDir, ExtractionRunStats stats, Dictionary<string, TextureRecord> textureOwners, List<AssetCollision> collisions)
    {
        string relative = entryName;
        if (relative.StartsWith("Resources/Textures/", StringComparison.Ordinal))
        {
            relative = relative["Resources/Textures/".Length..];
        }
        else if (relative.StartsWith("Textures/", StringComparison.Ordinal))
        {
            relative = relative["Textures/".Length..];
        }
        else
        {
            return false;
        }
        if (!ZipReader.IsSafeRelativePath(relative))
        {
            stats.TextureFailures++;
            Console.WriteLine($"[extract][warn] ruta de textura insegura omitida: {entryName}");
            return true;
        }
        byte[] ddsBytes;
        try
        {
            ddsBytes = zip.ReadEntry(entry);
        }
        catch (Exception exception)
        {
            stats.TextureFailures++;
            Console.WriteLine($"[extract][warn] no se pudo leer {entryName}: {exception.Message}");
            return true;
        }
        if (!DdsDecoder.TryDecodeDds(ddsBytes, out DecodedImage image, out string decodeError))
        {
            stats.TextureFailures++;
            if (stats.TextureFailures <= 20)
            {
                Console.WriteLine($"[extract][warn] {entryName}: {decodeError}");
            }
            return true;
        }

        string archiveLabel = dlc ?? "Core";
        string hash = Convert.ToHexString(SHA256.HashData(ddsBytes)).ToLowerInvariant();
        string outputRelative = TextureOutputRelative(relative);
        if (textureOwners.TryGetValue(outputRelative, out TextureRecord previous))
        {
            if (string.Equals(previous.Hash, hash, StringComparison.OrdinalIgnoreCase))
            {
                stats.TextureDuplicates++;
                return true;
            }

            string displacedRoot = Path.Combine("dlc", previous.Archive);
            string previousDds = Path.Combine(assetsDir, "dds-originals", previous.Relative.Replace('/', Path.DirectorySeparatorChar));
            string previousPng = Path.Combine(assetsDir, "textures", previous.OutputRelative.Replace('/', Path.DirectorySeparatorChar));
            string displacedDds = Path.Combine(assetsDir, "dds-originals", displacedRoot, previous.Relative.Replace('/', Path.DirectorySeparatorChar));
            string displacedPng = Path.Combine(assetsDir, "textures", displacedRoot, previous.OutputRelative.Replace('/', Path.DirectorySeparatorChar));
            MoveFileIfExists(previousDds, displacedDds);
            MoveFileIfExists(previousPng, displacedPng);
            string displacedPath = "dlc/" + previous.Archive + "/" + outputRelative;
            collisions.Add(new AssetCollision
            {
                Path = outputRelative,
                KeptArchive = archiveLabel,
                DisplacedArchive = previous.Archive,
                DisplacedPath = displacedPath,
                KeptHash = hash,
                DisplacedHash = previous.Hash
            });
            Console.WriteLine($"[extract][collision] {outputRelative}: {previous.Archive} desplazado a {displacedPath}; conserva {archiveLabel}");
        }

        string ddsPath = Path.Combine(assetsDir, "dds-originals", relative.Replace('/', Path.DirectorySeparatorChar));
        string ddsDir = Path.GetDirectoryName(ddsPath);
        if (!string.IsNullOrEmpty(ddsDir))
        {
            Directory.CreateDirectory(ddsDir);
        }
        File.WriteAllBytes(ddsPath, ddsBytes);
        string outputPath = Path.Combine(assetsDir, "textures", outputRelative.Replace('/', Path.DirectorySeparatorChar));
        string outputDir = Path.GetDirectoryName(outputPath) ?? assetsDir;
        Directory.CreateDirectory(outputDir);
        byte[] png = DdsDecoder.EncodePng(image.Rgba, image.Width, image.Height);
        File.WriteAllBytes(outputPath, png);
        textureOwners[outputRelative] = new TextureRecord
        {
            Archive = archiveLabel,
            Relative = relative,
            OutputRelative = outputRelative,
            Hash = hash
        };
        stats.TexturesDecoded++;
        return true;
    }

    private static void MoveFileIfExists(string source, string destination)
    {
        if (!File.Exists(source))
        {
            return;
        }
        string dir = Path.GetDirectoryName(destination);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }
        File.Move(source, destination, true);
    }

    private static string TextureOutputRelative(string relative)
    {
        string value = relative;
        if (value.EndsWith(".dds.split", StringComparison.OrdinalIgnoreCase))
        {
            value = value[..^".dds.split".Length];
        }
        else if (value.EndsWith(".dds", StringComparison.OrdinalIgnoreCase))
        {
            value = value[..^".dds".Length];
        }
        if (value.EndsWith(".psd", StringComparison.OrdinalIgnoreCase))
        {
            value = value[..^".psd".Length] + ".png";
        }
        else if (!value.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
        {
            value += ".png";
        }
        return value;
    }

    private static void WriteArchiveFile(ZipReader zip, ZipEntryInfo entry, string assetsDir, string subDir, string relative, string statKey, ExtractionRunStats stats)
    {
        if (!ZipReader.IsSafeRelativePath(relative))
        {
            Console.WriteLine($"[extract][warn] ruta insegura omitida: {entry.Name}");
            return;
        }
        byte[] bytes = zip.ReadEntry(entry);
        string destination = Path.Combine(assetsDir, subDir, relative.Replace('/', Path.DirectorySeparatorChar));
        string dir = Path.GetDirectoryName(destination);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }
        File.WriteAllBytes(destination, bytes);
        if (statKey == "sounds") stats.SoundsWritten++;
        else if (statKey == "texts") stats.TextsWritten++;
        else if (statKey == "fonts") stats.FontsWritten++;
    }

    private static void CopyBundledFont(string assetsDir, ExtractionRunStats stats)
    {
        using Stream embedded = Assembly.GetExecutingAssembly().GetManifestResourceStream("LiberationSans.ttf");
        if (embedded is null)
        {
            throw new InvalidOperationException("no se encontró la fuente incluida LiberationSans.ttf");
        }
        string destination = Path.Combine(assetsDir, "fonts", "LiberationSans.ttf");
        Directory.CreateDirectory(Path.GetDirectoryName(destination) ?? assetsDir);
        using var output = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None);
        embedded.CopyTo(output);
        stats.FontsWritten++;
    }

    private static void ExtractUnityOverlay(GameCopy game, string assetsDir, ExtractionRunStats stats, Dictionary<string, TextureRecord> textureOwners)
    {
        if (string.IsNullOrEmpty(game.ResourcesAssetsPath) || !File.Exists(game.ResourcesAssetsPath) || string.IsNullOrEmpty(game.ResourcesResSPath) || !File.Exists(game.ResourcesResSPath))
        {
            stats.UnityFailures++;
            Console.WriteLine("[extract][warn] faltan resources.assets/.resS: no se pueden aplicar overlays Core");
            WriteProgress("unity", 1, 1, $"Overlays Unity no disponibles; fallos={stats.UnityFailures}");
            return;
        }
        string texturesDir = Path.Combine(assetsDir, "textures");
        var byBasename = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (TextureRecord record in textureOwners.Values)
        {
            if (!string.Equals(record.Archive, "Core", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string file = Path.Combine(texturesDir, record.OutputRelative.Replace('/', Path.DirectorySeparatorChar));
            string baseName = Path.GetFileName(file);
            if (!byBasename.TryGetValue(baseName, out List<string> list))
            {
                list = new List<string>();
                byBasename[baseName] = list;
            }
            list.Add(file);
        }
        List<UnityTextureInfo> textures;
        try
        {
            byte[] fileBytes = File.ReadAllBytes(game.ResourcesAssetsPath);
            textures = UnityTextureReader.ReadTextures(fileBytes, out bool hasTypeTrees);
            if (hasTypeTrees)
            {
                Console.WriteLine("[extract][warn] resources.assets tiene type trees; se intentó el layout Texture2D conocido");
            }
        }
        catch (Exception exception)
        {
            stats.UnityFailures++;
            Console.WriteLine($"[extract][warn] no se pudo leer resources.assets: {exception.Message}");
            WriteProgress("unity", 1, 1, $"Overlays Unity con error de lectura; fallos={stats.UnityFailures}");
            return;
        }
        Console.WriteLine($"[extract] resources.assets: {textures.Count} Texture2D");
        using FileStream resS = new FileStream(game.ResourcesResSPath, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 1024);
        byte[] ReadResS(string streamPath, long offset, int count)
        {
            string baseName = Path.GetFileName(streamPath.Replace('\\', '/'));
            if (!string.Equals(baseName, Path.GetFileName(game.ResourcesResSPath), StringComparison.OrdinalIgnoreCase))
            {
                throw new FileNotFoundException($"stream externo no soportado: {streamPath}");
            }
            if (offset < 0 || offset + count > resS.Length)
            {
                throw new InvalidDataException($"rango fuera de resources.assets.resS: offset={offset} count={count}");
            }
            byte[] buffer = new byte[count];
            resS.Position = offset;
            int read = 0;
            while (read < count)
            {
                int chunk = resS.Read(buffer, read, count - read);
                if (chunk <= 0)
                {
                    throw new EndOfStreamException();
                }
                read += chunk;
            }
            return buffer;
        }
        var seen = new HashSet<string>(StringComparer.Ordinal);
        int index = 0;
        WriteProgress("unity", 0, textures.Count, $"Revisando {textures.Count} texturas Unity");
        foreach (UnityTextureInfo info in textures)
        {
            index++;
            try
            {
                if (info.Width <= 0 || info.Height <= 0)
                {
                    continue;
                }
                if (!seen.Add(info.Name))
                {
                    continue;
                }
                var targets = new List<string>();
                if (byBasename.TryGetValue(info.Name + ".png", out List<string> matches))
                {
                    targets.AddRange(matches);
                }
                if (ExtraCoreTextures.TryGetValue(info.Name, out string extraRelative))
                {
                    string extraPath = Path.Combine(texturesDir, extraRelative.Replace('/', Path.DirectorySeparatorChar));
                    if (!targets.Contains(extraPath))
                    {
                        targets.Add(extraPath);
                    }
                }
                if (targets.Count == 0)
                {
                    continue;
                }
                if (!UnityTextureReader.TryDecode(info, ReadResS, out byte[] rgba, out string decodeError))
                {
                    stats.UnityFailures++;
                    if (stats.UnityFailures <= 20)
                    {
                        Console.WriteLine($"[extract][warn] Unity {info.Name}: {decodeError}");
                    }
                    continue;
                }
                FlipVertical(rgba, info.Width, info.Height);
                byte[] png = DdsDecoder.EncodePng(rgba, info.Width, info.Height);
                foreach (string target in targets)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(target) ?? texturesDir);
                    File.WriteAllBytes(target, png);
                }
                stats.UnityOverlays++;
                if (ExtraCoreTextures.ContainsKey(info.Name))
                {
                    stats.UnityExtras++;
                }
                if (index % 500 == 0)
                {
                    Console.WriteLine($"[extract] Unity: {index}/{textures.Count} revisadas, overlays={stats.UnityOverlays}");
                }
            }
            finally
            {
                if (index == 1 || index % 100 == 0 || index == textures.Count)
                {
                    WriteProgress("unity", index, textures.Count, $"Unity: {index}/{textures.Count} revisadas; overlays={stats.UnityOverlays}");
                }
            }
        }
        if (textures.Count == 0)
        {
            WriteProgress("unity", 0, 0, $"Unity revisado: 0 texturas; overlays={stats.UnityOverlays}");
        }
    }

    private static void ExtractBundleExtras(GameCopy game, string assetsDir, ExtractionRunStats stats)
    {
        int bundleTotal = ExtraBundleTextures
            .Where(pair => game.Dlcs.Contains(pair.Key, StringComparer.OrdinalIgnoreCase))
            .Sum(pair => pair.Value.Count);
        int bundleProcessed = 0;
        WriteProgress("bundles", 0, bundleTotal, $"Preparando {bundleTotal} texturas extra de bundles");
        foreach (var dlcPair in ExtraBundleTextures)
        {
            string dlc = dlcPair.Key;
            if (!game.Dlcs.Contains(dlc, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }
            if (!game.BundlePaths.TryGetValue(dlc, out string bundlePath) || !File.Exists(bundlePath))
            {
                stats.BundleFailures += dlcPair.Value.Count;
                bundleProcessed += dlcPair.Value.Count;
                Console.WriteLine($"[extract][warn] falta bundle de {dlc}: {bundlePath}");
                WriteProgress("bundles", bundleProcessed, bundleTotal, $"Bundle {dlc}: falta el archivo requerido");
                continue;
            }

            UnityBundleReader bundle = null;
            var textures = new List<UnityTextureInfo>();
            try
            {
                bundle = UnityBundleReader.Open(bundlePath);
                foreach (BundleEntryInfo entry in bundle.Entries)
                {
                    string entryName = entry.Name.Replace('\\', '/');
                    if (entryName.EndsWith(".resS", StringComparison.OrdinalIgnoreCase) || entryName.EndsWith(".resource", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    try
                    {
                        byte[] serializedBytes = bundle.ReadEntryBytes(entry);
                        if (serializedBytes.Length < 48)
                        {
                            continue;
                        }
                        textures.AddRange(UnityTextureReader.ReadTextures(serializedBytes, out _));
                    }
                    catch
                    {
                    }
                }
            }
            catch (Exception exception)
            {
                stats.BundleFailures += dlcPair.Value.Count;
                bundleProcessed += dlcPair.Value.Count;
                Console.WriteLine($"[extract][warn] bundle {dlc}: {exception.Message}");
                WriteProgress("bundles", bundleProcessed, bundleTotal, $"Bundle {dlc}: error de lectura");
                continue;
            }

            byte[] ReadBundleStream(string streamPath, long offset, int count)
            {
                string baseName = Path.GetFileName(streamPath.Replace('\\', '/'));
                BundleEntryInfo streamEntry = bundle.FindByBasename(baseName);
                if (streamEntry is null)
                {
                    throw new FileNotFoundException($"stream de bundle no encontrado: {streamPath}");
                }
                return bundle.ReadEntryRange(streamEntry, offset, count);
            }

            foreach (var mapping in dlcPair.Value)
            {
                // Cada mapping se cuenta exactamente una vez, incluso si falla.
                bundleProcessed++;
                try
                {
                    UnityTextureInfo found = null;
                    foreach (UnityTextureInfo candidate in textures)
                    {
                        if (string.Equals(candidate.Name, mapping.Key, StringComparison.Ordinal) && candidate.Width > 0 && candidate.Height > 0)
                        {
                            found = candidate;
                            break;
                        }
                    }
                    if (found is null)
                    {
                        stats.BundleFailures++;
                        Console.WriteLine($"[extract][warn] textura de bundle no encontrada: {dlc}/{mapping.Key}");
                    }
                    else if (!UnityTextureReader.TryDecode(found, ReadBundleStream, out byte[] rgba, out string decodeError))
                    {
                        stats.BundleFailures++;
                        Console.WriteLine($"[extract][warn] bundle {dlc}/{mapping.Key}: {decodeError}");
                    }
                    else
                    {
                        FlipVertical(rgba, found.Width, found.Height);
                        string target = Path.Combine(assetsDir, "textures", mapping.Value.Replace('/', Path.DirectorySeparatorChar));
                        Directory.CreateDirectory(Path.GetDirectoryName(target) ?? assetsDir);
                        File.WriteAllBytes(target, DdsDecoder.EncodePng(rgba, found.Width, found.Height));
                        stats.BundleExtras++;
                    }
                }
                catch (Exception exception)
                {
                    stats.BundleFailures++;
                    Console.WriteLine($"[extract][warn] bundle {dlc}/{mapping.Key}: {exception.Message}");
                }
                WriteProgress("bundles", bundleProcessed, bundleTotal, $"Bundle {dlc}: {mapping.Key} procesada ({bundleProcessed}/{bundleTotal})");
            }
        }
        if (bundleProcessed != bundleTotal)
        {
            throw new InvalidOperationException($"conteo de bundles inconsistente: procesadas={bundleProcessed}, total={bundleTotal}");
        }
        WriteProgress("bundles", bundleTotal, bundleTotal, $"Bundles revisados: {bundleTotal}/{bundleTotal}");
    }

    private static void FlipVertical(byte[] rgba, int width, int height)
    {
        int rowBytes = width * 4;
        byte[] row = new byte[rowBytes];
        for (int top = 0, bottom = height - 1; top < bottom; top++, bottom--)
        {
            int topOffset = top * rowBytes;
            int bottomOffset = bottom * rowBytes;
            Buffer.BlockCopy(rgba, topOffset, row, 0, rowBytes);
            Buffer.BlockCopy(rgba, bottomOffset, rgba, topOffset, rowBytes);
            Buffer.BlockCopy(row, 0, rgba, bottomOffset, rowBytes);
        }
    }

    private static Dictionary<string, AssetInventoryStats> ComputeAssetStats(string assetsDir)
    {
        return AssetInventory.Compute(assetsDir);
    }

    private static bool TryParseOptions(string[] args, out ExtractOptions options, out string error)
    {
        options = new ExtractOptions();
        error = null;
        string optGameDir = null;
        string optAssetsDir = null;
        string optPortableRoot = null;
        bool optPortable = false;
        bool optForce = false;
        bool optVerify = false;
        bool optHelp = false;
        var positional = new List<string>();
        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i] ?? "";
            string key = arg;
            string inline = null;
            int equals = arg.IndexOf('=');
            if (equals > 0 && arg.StartsWith("--", StringComparison.Ordinal))
            {
                key = arg[..equals];
                inline = arg[(equals + 1)..];
            }
            switch (key)
            {
                case "--help":
                case "-h":
                    optHelp = true;
                    break;
                case "--force":
                    optForce = true;
                    break;
                case "--verify":
                    optVerify = true;
                    break;
                case "--portable":
                    optPortable = true;
                    break;
                case "--game-dir":
                    if (!ReadOptionValue(args, ref i, inline, out optGameDir, out error))
                    {
                        return false;
                    }
                    break;
                case "--assets-dir":
                    if (!ReadOptionValue(args, ref i, inline, out optAssetsDir, out error))
                    {
                        return false;
                    }
                    break;
                case "--portable-root":
                    if (!ReadOptionValue(args, ref i, inline, out optPortableRoot, out error))
                    {
                        return false;
                    }
                    break;
                default:
                    if (arg.StartsWith("-", StringComparison.Ordinal))
                    {
                        error = $"opción desconocida: {arg}";
                        return false;
                    }
                    positional.Add(arg);
                    break;
            }
        }
        options.Help = optHelp;
        options.Force = optForce;
        options.Verify = optVerify;
        options.Portable = optPortable;
        if (optHelp)
        {
            return true;
        }
        string cwd = Path.GetFullPath(Directory.GetCurrentDirectory());
        string gameValue = FirstNonEmpty(optGameDir, Environment.GetEnvironmentVariable("OPTIMIZERGL_GAME_DIR"), positional.Count > 0 ? positional[0] : null);
        if (string.IsNullOrWhiteSpace(gameValue))
        {
            error = "falta la carpeta de RimWorld: pasala como primer argumento o con --game-dir";
            return false;
        }
        options.GameDir = FullPath(gameValue, cwd);
        bool portable = optPortable || IsEnabled(Environment.GetEnvironmentVariable("OPTIMIZERGL_PORTABLE"));
        string portableRoot = null;
        if (portable || !string.IsNullOrWhiteSpace(optPortableRoot))
        {
            string explicitRoot = FirstNonEmpty(optPortableRoot, Environment.GetEnvironmentVariable("OPTIMIZERGL_PORTABLE_ROOT"));
            string rootValue = PortablePaths.ResolvePortableRoot(explicitRoot, AppContext.BaseDirectory, cwd, preferCwdWhenNoMarker: true);
            portableRoot = FullPath(rootValue, cwd);
            options.PortableRoot = portableRoot;
        }
        string assetsValue = FirstNonEmpty(optAssetsDir, Environment.GetEnvironmentVariable("OPTIMIZERGL_ASSETS_DIR"));
        options.AssetsDir = PortablePaths.ResolveAssetsDir(portable || portableRoot is not null, portableRoot, assetsValue, cwd);
        return true;
    }

    private static bool ReadOptionValue(string[] args, ref int index, string inline, out string value, out string error)
    {
        error = null;
        if (inline is not null)
        {
            value = inline;
            return true;
        }
        if (index + 1 >= args.Length)
        {
            value = null;
            error = $"falta el valor para {args[index]}";
            return false;
        }
        value = args[++index];
        return true;
    }

    private static string FirstNonEmpty(params string[] values)
    {
        foreach (string value in values)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }
        return null;
    }

    private static bool IsEnabled(string value)
    {
        return value is not null && (value.Equals("1", StringComparison.Ordinal) || value.Equals("on", StringComparison.OrdinalIgnoreCase) || value.Equals("true", StringComparison.OrdinalIgnoreCase) || value.Equals("yes", StringComparison.OrdinalIgnoreCase));
    }

    private static string FullPath(string value, string baseDir)
    {
        string combined = Path.IsPathRooted(value) ? value : Path.Combine(baseDir, value);
        return Path.GetFullPath(combined);
    }

    private static string Usage()
    {
        return string.Join(Environment.NewLine, new[]
        {
            "uso: AssetExtractor <carpeta-de-RimWorld> [opciones]",
            "  --game-dir <ruta>       carpeta de la copia legítima de RimWorld",
            "  --assets-dir <ruta>     carpeta de salida de assets (por defecto ./assets)",
            "  --portable              usa <raíz>/assets",
            "  --portable-root <ruta>  raíz portable (o variable OPTIMIZERGL_PORTABLE_ROOT)",
            "  --force                 re-extrae aunque el manifiesto esté al día",
            "  --verify                valida el manifiesto y los assets sin extraer",
            "  --help                  muestra esta ayuda",
            "Variables: OPTIMIZERGL_GAME_DIR, OPTIMIZERGL_ASSETS_DIR, OPTIMIZERGL_PORTABLE_ROOT, OPTIMIZERGL_PORTABLE"
        });
    }

    private sealed class TextureRecord
    {
        public string Archive;
        public string Relative;
        public string OutputRelative;
        public string Hash;
    }

    private sealed class ExtractionRunStats
    {
        public int TexturesDecoded;
        public int TextureDuplicates;
        public int TextureFailures;
        public int SoundsWritten;
        public int TextsWritten;
        public int FontsWritten;
        public int UnityOverlays;
        public int UnityExtras;
        public int UnityFailures;
        public int BundleExtras;
        public int BundleFailures;
        public double ZipSeconds;
        public double UnitySeconds;
        public double BundleSeconds;
    }
}
