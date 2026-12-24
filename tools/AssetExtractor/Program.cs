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
            Console.Error.WriteLine(parseError);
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
                Console.Error.WriteLine(parseMessage);
            }
            return 2;
        }

        try
        {
            return Execute(options);
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"[extract][error] {exception.Message}");
            Console.Error.WriteLine(exception.ToString());
            return 1;
        }
    }

    private static int Execute(ExtractOptions options)
    {
        Stopwatch totalWatch = Stopwatch.StartNew();
        if (!TryLoadGameCopy(options.GameDir, out GameCopy game, out string error))
        {
            Console.Error.WriteLine($"[extract][error] {error}");
            return 2;
        }
        foreach (string warning in game.Warnings)
        {
            Console.WriteLine($"[extract][warn] {warning}");
        }
        Console.WriteLine($"[extract] juego={game.GameDir}");
        Console.WriteLine($"[extract] versión={game.Version} DLC={string.Join(",", game.Dlcs)} faltantes={string.Join(",", game.MissingDlcs)}");
        Console.WriteLine("[extract] calculando huella de la copia...");
        game.Fingerprint = ComputeFingerprint(game);
        Console.WriteLine($"[extract] huella=sha256:{game.Fingerprint}");

        string assetsDir = options.AssetsDir;
        string manifestPath = Path.Combine(assetsDir, "manifest.json");
        ExtractionManifest existing = ExtractionManifest.Load(manifestPath);
        bool upToDate = existing is not null
            && existing.Schema == CompatibilityCatalog.ManifestSchema
            && existing.ExtractorVersion == ExtractorVersion
            && existing.GameVersion == game.Version
            && existing.GameFingerprint == "sha256:" + game.Fingerprint
            && existing.MatchesCounts(ComputeAssetStats(assetsDir));
        if (options.Verify)
        {
            if (upToDate)
            {
                Console.WriteLine($"[extract] verificación OK: {manifestPath} coincide con la copia de RimWorld");
                return 0;
            }
            Console.WriteLine($"[extract] verificación FALLÓ: {manifestPath} no coincide o está incompleto");
            return 1;
        }
        if (upToDate && !options.Force)
        {
            Console.WriteLine($"[extract] assets al día en {assetsDir}; no se re-extrae (usá --force para forzar)");
            return 0;
        }
        if (existing is not null && !options.Force)
        {
            string reason = existing.GameFingerprint != "sha256:" + game.Fingerprint ? "huella distinta" : existing.MatchesCounts(ComputeAssetStats(assetsDir)) ? "versión de extractor distinta" : "assets incompletos o modificados";
            Console.WriteLine($"[extract] se re-extrae: {reason}");
        }

        PrepareAssetsDirectory(assetsDir);
        Console.WriteLine($"[extract] destino={assetsDir}");
        Stopwatch watch = Stopwatch.StartNew();
        var stats = new ExtractionRunStats();
        foreach (ArchiveSource archive in game.Archives)
        {
            ExtractArchive(archive, assetsDir, stats);
        }
        CopyBundledFont(assetsDir, stats);
        stats.ZipSeconds = watch.Elapsed.TotalSeconds;
        Console.WriteLine($"[extract] zips listos en {stats.ZipSeconds:F1}s: texturas={stats.TexturesDecoded} fallos={stats.TextureFailures} sonidos={stats.SoundsWritten} textos={stats.TextsWritten} fuentes={stats.FontsWritten}");
        watch.Restart();
        ExtractUnityOverlay(game, assetsDir, stats);
        stats.UnitySeconds = watch.Elapsed.TotalSeconds;
        Console.WriteLine($"[extract] recursos Unity listos en {stats.UnitySeconds:F1}s: overlays={stats.UnityOverlays} extras={stats.UnityExtras} fallos={stats.UnityFailures}");
        watch.Restart();
        ExtractBundleExtras(game, assetsDir, stats);
        stats.BundleSeconds = watch.Elapsed.TotalSeconds;
        Console.WriteLine($"[extract] bundles listos en {stats.BundleSeconds:F1}s: extras={stats.BundleExtras} fallos={stats.BundleFailures}");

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
            Assets = ComputeAssetStats(assetsDir)
        };
        manifest.Save(manifestPath);
        totalWatch.Stop();
        Console.WriteLine($"[extract] manifiesto escrito: {manifestPath}");
        foreach (var pair in manifest.Assets)
        {
            Console.WriteLine($"[extract] {pair.Key}: {pair.Value.Count} archivos, {pair.Value.Bytes} bytes");
        }
        Console.WriteLine($"[extract] terminado en {totalWatch.Elapsed.TotalSeconds:F1}s");
        if (stats.TextureFailures > 0 || stats.UnityFailures > 0)
        {
            Console.WriteLine($"[extract][warn] hubo fallos: texturas={stats.TextureFailures} unity={stats.UnityFailures} bundles={stats.BundleFailures}");
        }
        return 0;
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
        if (!string.Equals(version, SupportedVersion, StringComparison.Ordinal))
        {
            error = $"versión de RimWorld no soportada: '{version}'. OptimizerGL soporta '{SupportedVersion}'";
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
            game.Warnings.Add($"no se encontraron resources.assets/.resS en {game.DataDir}; se omiten overlays Core y extras");
            game.ResourcesAssetsPath = null;
            game.ResourcesResSPath = null;
        }
        else
        {
            string dataRel = Path.GetFileName(game.DataDir);
            string recordsDir = Path.Combine(fullGameDir, dataRel, "Resources");
            if (!Directory.Exists(recordsDir))
            {
                game.Warnings.Add($"no existe {recordsDir}");
            }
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
            if (ExtraBundleTextures.ContainsKey(dlc) && !File.Exists(bundle))
            {
                game.Warnings.Add($"no se encontró bundle de {dlc}: {bundle}");
            }
        }
        return true;
    }

    private static string ComputeFingerprint(GameCopy game)
    {
        IEnumerable<KeyValuePair<string, string>> dlcZips = game.Archives
            .Where(archive => archive.Dlc is not null)
            .Select(archive => new KeyValuePair<string, string>(archive.Dlc, archive.ZipPath));
        return GameFingerprint.Compute(game.Version, game.AssemblyPath, game.CoreZipPath, dlcZips, game.ResourcesAssetsPath);
    }

    private static void PrepareAssetsDirectory(string assetsDir)
    {
        Directory.CreateDirectory(assetsDir);
        string manifestPath = Path.Combine(assetsDir, "manifest.json");
        if (File.Exists(manifestPath))
        {
            File.Delete(manifestPath);
        }
        foreach (string dir in new[] { "textures", "dds-originals", "sounds", "sounds-dlc", "texts", "fonts" })
        {
            string target = Path.Combine(assetsDir, dir);
            if (Directory.Exists(target))
            {
                Directory.Delete(target, true);
            }
            Directory.CreateDirectory(target);
        }
        string meta = Path.Combine(assetsDir, ".texture-meta.tsv");
        if (File.Exists(meta))
        {
            File.Delete(meta);
        }
    }

    private static void ExtractArchive(ArchiveSource archive, string assetsDir, ExtractionRunStats stats)
    {
        string label = archive.Dlc ?? "Core";
        using var zip = new ZipReader(archive.ZipPath);
        Console.WriteLine($"[extract] {label}: {zip.Entries.Count} entradas");
        int processed = 0;
        foreach (ZipEntryInfo entry in zip.Entries)
        {
            if (entry.Name.EndsWith("/", StringComparison.Ordinal))
            {
                continue;
            }
            string name = entry.Name;
            bool isTexture = name.EndsWith(".dds.split", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".dds", StringComparison.OrdinalIgnoreCase);
            if (isTexture && ExtractTextureEntry(archive.Dlc, name, entry, zip, assetsDir, stats))
            {
                processed++;
                if (processed % 500 == 0)
                {
                    Console.WriteLine($"[extract] {label}: {processed} texturas procesadas (png={stats.TexturesDecoded}, fallos={stats.TextureFailures})");
                }
                continue;
            }
            if (archive.Dlc is null)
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
        }
    }

    private static bool ExtractTextureEntry(string dlc, string entryName, ZipEntryInfo entry, ZipReader zip, string assetsDir, ExtractionRunStats stats)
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
        string ddsPath = Path.Combine(assetsDir, "dds-originals", relative.Replace('/', Path.DirectorySeparatorChar));
        string ddsDir = Path.GetDirectoryName(ddsPath);
        if (!string.IsNullOrEmpty(ddsDir))
        {
            Directory.CreateDirectory(ddsDir);
        }
        File.WriteAllBytes(ddsPath, ddsBytes);
        string outputRelative = TextureOutputRelative(relative);
        string outputPath = Path.Combine(assetsDir, "textures", outputRelative.Replace('/', Path.DirectorySeparatorChar));
        if (!DdsDecoder.TryDecodeDds(ddsBytes, out DecodedImage image, out string decodeError))
        {
            stats.TextureFailures++;
            if (stats.TextureFailures <= 20)
            {
                Console.WriteLine($"[extract][warn] {entryName}: {decodeError}");
            }
            return true;
        }
        string outputDir = Path.GetDirectoryName(outputPath) ?? assetsDir;
        Directory.CreateDirectory(outputDir);
        byte[] png = DdsDecoder.EncodePng(image.Rgba, image.Width, image.Height);
        File.WriteAllBytes(outputPath, png);
        stats.TexturesDecoded++;
        return true;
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
            Console.WriteLine("[extract][warn] no se encontró la fuente incluida LiberationSans.ttf");
            return;
        }
        string destination = Path.Combine(assetsDir, "fonts", "LiberationSans.ttf");
        Directory.CreateDirectory(Path.GetDirectoryName(destination) ?? assetsDir);
        using var output = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None);
        embedded.CopyTo(output);
        stats.FontsWritten++;
    }

    private static void ExtractUnityOverlay(GameCopy game, string assetsDir, ExtractionRunStats stats)
    {
        if (string.IsNullOrEmpty(game.ResourcesAssetsPath) || !File.Exists(game.ResourcesAssetsPath))
        {
            Console.WriteLine("[extract][warn] sin resources.assets: se omite overlay de texturas Core");
            return;
        }
        string texturesDir = Path.Combine(assetsDir, "textures");
        var byBasename = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (string file in Directory.EnumerateFiles(texturesDir, "*", SearchOption.AllDirectories))
        {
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
        foreach (UnityTextureInfo info in textures)
        {
            index++;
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
    }

    private static void ExtractBundleExtras(GameCopy game, string assetsDir, ExtractionRunStats stats)
    {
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
                Console.WriteLine($"[extract][warn] falta bundle de {dlc}: {bundlePath}");
                continue;
            }
            try
            {
                UnityBundleReader bundle = UnityBundleReader.Open(bundlePath);
                var textures = new List<UnityTextureInfo>();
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
                        continue;
                    }
                    if (!UnityTextureReader.TryDecode(found, ReadBundleStream, out byte[] rgba, out string decodeError))
                    {
                        stats.BundleFailures++;
                        Console.WriteLine($"[extract][warn] bundle {dlc}/{mapping.Key}: {decodeError}");
                        continue;
                    }
                    FlipVertical(rgba, found.Width, found.Height);
                    string target = Path.Combine(assetsDir, "textures", mapping.Value.Replace('/', Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(Path.GetDirectoryName(target) ?? assetsDir);
                    File.WriteAllBytes(target, DdsDecoder.EncodePng(rgba, found.Width, found.Height));
                    stats.BundleExtras++;
                }
            }
            catch (Exception exception)
            {
                stats.BundleFailures += dlcPair.Value.Count;
                Console.WriteLine($"[extract][warn] bundle {dlc}: {exception.Message}");
            }
        }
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

    private static Dictionary<string, AssetStats> ComputeAssetStats(string assetsDir)
    {
        var result = new Dictionary<string, AssetStats>(StringComparer.Ordinal)
        {
            ["textures"] = StatDirectory(Path.Combine(assetsDir, "textures")),
            ["ddsOriginals"] = StatDirectory(Path.Combine(assetsDir, "dds-originals")),
            ["sounds"] = StatDirectory(Path.Combine(assetsDir, "sounds")),
            ["soundsDlc"] = StatDirectory(Path.Combine(assetsDir, "sounds-dlc")),
            ["texts"] = StatDirectory(Path.Combine(assetsDir, "texts")),
            ["fonts"] = StatDirectory(Path.Combine(assetsDir, "fonts"))
        };
        return result;
    }

    private static AssetStats StatDirectory(string path)
    {
        var stats = new AssetStats();
        if (!Directory.Exists(path))
        {
            return stats;
        }
        foreach (string file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
        {
            stats.Count++;
            stats.Bytes += new FileInfo(file).Length;
        }
        return stats;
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
            string rootValue = FirstNonEmpty(optPortableRoot, Environment.GetEnvironmentVariable("OPTIMIZERGL_PORTABLE_ROOT"), DetectPortableRoot());
            portableRoot = FullPath(rootValue, cwd);
            options.PortableRoot = portableRoot;
        }
        string assetsValue = FirstNonEmpty(optAssetsDir, Environment.GetEnvironmentVariable("OPTIMIZERGL_ASSETS_DIR"));
        if (string.IsNullOrWhiteSpace(assetsValue))
        {
            assetsValue = portableRoot is not null ? Path.Combine(portableRoot, "assets") : Path.Combine(cwd, "assets");
            options.AssetsDir = Path.GetFullPath(assetsValue);
        }
        else
        {
            options.AssetsDir = Path.IsPathRooted(assetsValue) ? Path.GetFullPath(assetsValue) : Path.GetFullPath(Path.Combine(cwd, assetsValue));
        }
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

    private static string DetectPortableRoot()
    {
        string exeDir = Path.GetFullPath(AppContext.BaseDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        DirectoryInfo dir = new(exeDir);
        if (string.Equals(dir.Name, "engine", StringComparison.OrdinalIgnoreCase) && dir.Parent is not null)
        {
            return dir.Parent.FullName;
        }
        for (int i = 0; i < 4 && dir.Parent is not null; i++)
        {
            dir = dir.Parent;
            if (string.Equals(dir.Name, "engine", StringComparison.OrdinalIgnoreCase) && dir.Parent is not null)
            {
                return dir.Parent.FullName;
            }
        }
        return Directory.GetCurrentDirectory();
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

    private sealed class ExtractionRunStats
    {
        public int TexturesDecoded;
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
