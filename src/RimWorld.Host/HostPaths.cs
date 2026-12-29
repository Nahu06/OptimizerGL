using OptimizerGL.Compat;

namespace RimWorld.Host;

public sealed class HostPaths
{
    public string GameDir { get; private set; }
    public string ManagedDir { get; private set; }
    public string TargetAssembly { get; private set; }
    public string DataPath { get; private set; }
    public string AssetsDir { get; private set; }
    public string TexturesDir { get; private set; }
    public string TextsDir { get; private set; }
    public string SoundsDir { get; private set; }
    public string FontsDir { get; private set; }
    public string DdsDir { get; private set; }
    public string DlcSoundsDir { get; private set; }
    public string DataDir { get; private set; }
    public string CacheDir { get; private set; }
    public string LogsDir { get; private set; }
    public string TempDir { get; private set; }
    public string PortableRoot { get; private set; }
    public bool Portable { get; private set; }
    public bool Headless { get; private set; }
    public bool BakeCache { get; private set; }
    public bool Help { get; private set; }
    public bool CompatCheck { get; private set; }
    public double StopAfterPlaySeconds { get; private set; }
    public string ScreenshotPath { get; private set; }
    public int Frames { get; private set; } = 1200;
    public List<string> Warnings { get; } = new();

    public static bool TryParse(string[] args, out HostPaths paths, out string error)
    {
        paths = new HostPaths();
        error = null;
        string optGameDir = null;
        string optAssetsDir = null;
        string optDataDir = null;
        string optLogsDir = null;
        string optPortableRoot = null;
        string optTextures = null;
        bool optPortable = false;
        bool optHeadless = false;
        bool dumpMode = false;
        var positional = new List<string>();
        for (int i = 0; i < args.Length; i++)
        {
            string raw = args[i] ?? "";
            string key = raw;
            string inlineValue = null;
            int eq = raw.IndexOf('=');
            if (eq > 0 && raw.StartsWith("--", StringComparison.Ordinal))
            {
                key = raw[..eq];
                inlineValue = raw[(eq + 1)..];
            }

            switch (key)
            {
                case "--help":
                case "-h":
                    paths.Help = true;
                    break;
                case "--portable":
                    optPortable = true;
                    break;
                case "--headless":
                    optHeadless = true;
                    break;
                case "--bake-cache":
                    paths.BakeCache = true;
                    break;
                case "--compat-check":
                    paths.CompatCheck = true;
                    break;
                case "--dump":
                    dumpMode = true;
                    break;
                case "--difftest":
                case "--gltest":
                    break;
                case "--game-dir":
                    if (!ReadValue(args, ref i, inlineValue, out optGameDir, out error))
                    {
                        return false;
                    }
                    break;
                case "--assets-dir":
                    if (!ReadValue(args, ref i, inlineValue, out optAssetsDir, out error))
                    {
                        return false;
                    }
                    break;
                case "--data-dir":
                    if (!ReadValue(args, ref i, inlineValue, out optDataDir, out error))
                    {
                        return false;
                    }
                    break;
                case "--logs-dir":
                    if (!ReadValue(args, ref i, inlineValue, out optLogsDir, out error))
                    {
                        return false;
                    }
                    break;
                case "--portable-root":
                    if (!ReadValue(args, ref i, inlineValue, out optPortableRoot, out error))
                    {
                        return false;
                    }
                    break;
                case "--textures":
                    if (!ReadValue(args, ref i, inlineValue, out optTextures, out error))
                    {
                        return false;
                    }
                    break;
                case "--frames":
                    string framesValue = null;
                    if (!ReadValue(args, ref i, inlineValue, out framesValue, out error))
                    {
                        return false;
                    }
                    if (!int.TryParse(framesValue, out int parsedFrames) || parsedFrames < 1)
                    {
                        error = $"valor inválido para --frames: {framesValue}";
                        return false;
                    }
                    paths.Frames = parsedFrames;
                    break;
                case "--stop-after-play":
                    string stopValue = null;
                    if (!ReadValue(args, ref i, inlineValue, out stopValue, out error))
                    {
                        return false;
                    }
                    if (!double.TryParse(stopValue, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double stopSeconds) || stopSeconds <= 0)
                    {
                        error = $"valor inválido para --stop-after-play: {stopValue}";
                        return false;
                    }
                    paths.StopAfterPlaySeconds = stopSeconds;
                    break;
                case "--screenshot":
                    if (!ReadValue(args, ref i, inlineValue, out string screenshotPath, out error))
                    {
                        return false;
                    }
                    paths.ScreenshotPath = screenshotPath;
                    break;
                default:
                    if (raw.StartsWith("-", StringComparison.Ordinal))
                    {
                        break;
                    }
                    if (!dumpMode)
                    {
                        positional.Add(raw);
                    }
                    break;
            }
        }

        if (paths.Help)
        {
            return true;
        }

        string cwd = Path.GetFullPath(Directory.GetCurrentDirectory());
        string exeDir = TrimDirectorySeparator(Path.GetFullPath(AppContext.BaseDirectory));
        string cliGameDir = FirstNonEmpty(optGameDir, Environment.GetEnvironmentVariable("OPTIMIZERGL_GAME_DIR"), positional.Count > 0 ? positional[0] : null);
        if (string.IsNullOrWhiteSpace(cliGameDir))
        {
            error = "falta la carpeta de RimWorld: usá --game-dir <ruta> o pasala como primer argumento";
            return false;
        }

        if (!TryFullPath(cliGameDir, cwd, out string gameDir, out error, "carpeta de RimWorld"))
        {
            return false;
        }

        paths.GameDir = gameDir;
        if (!Directory.Exists(gameDir))
        {
            error = $"no existe la carpeta de RimWorld: {gameDir}";
            return false;
        }
        if (!paths.ResolveManaged(out error))
        {
            return false;
        }

        paths.Portable = optPortable || IsEnabled(Environment.GetEnvironmentVariable("OPTIMIZERGL_PORTABLE"));
        if (paths.Portable)
        {
            string rootValue = PortablePaths.ResolvePortableRoot(
                FirstNonEmpty(optPortableRoot, Environment.GetEnvironmentVariable("OPTIMIZERGL_PORTABLE_ROOT")),
                exeDir, cwd, preferCwdWhenNoMarker: false);
            if (!TryFullPath(rootValue, cwd, out string portableRoot, out error, "raíz portable"))
            {
                return false;
            }
            paths.PortableRoot = portableRoot;
        }

        string envAssets = Environment.GetEnvironmentVariable("OPTIMIZERGL_ASSETS_DIR");
        string envData = Environment.GetEnvironmentVariable("OPTIMIZERGL_DATA_DIR");
        string envLogs = Environment.GetEnvironmentVariable("OPTIMIZERGL_LOGS_DIR");
        string legacyAssets = Path.Combine(cwd, "build");
        if (!Directory.Exists(Path.Combine(legacyAssets, "textures")) && Directory.Exists(Path.Combine(exeDir, "textures")))
        {
            legacyAssets = exeDir;
        }
        string assetsValue = PortablePaths.ResolveAssetsDir(paths.Portable, paths.PortableRoot,
            FirstNonEmpty(optAssetsDir, envAssets), cwd, legacyAssets);

        if (string.IsNullOrWhiteSpace(optAssetsDir) && !string.IsNullOrWhiteSpace(optTextures))
        {
            if (TryFullPath(optTextures, cwd, out string texturesOnly, out error, "carpeta de texturas"))
            {
                string parent = Path.GetDirectoryName(texturesOnly.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                if (!string.IsNullOrEmpty(parent))
                {
                    assetsValue = parent;
                }
            }
        }

        if (!TryFullPath(assetsValue, cwd, out string assetsDir, out error, "carpeta de assets"))
        {
            return false;
        }

        paths.AssetsDir = assetsDir;
        if (!string.IsNullOrWhiteSpace(optTextures))
        {
            if (!TryFullPath(optTextures, cwd, out string texturesDir, out error, "carpeta de texturas"))
            {
                return false;
            }
            paths.TexturesDir = texturesDir;
        }
        else
        {
            paths.TexturesDir = Path.Combine(paths.AssetsDir, "textures");
        }

        paths.TextsDir = Path.Combine(paths.AssetsDir, "texts");
        paths.SoundsDir = Path.Combine(paths.AssetsDir, "sounds");
        paths.FontsDir = Path.Combine(paths.AssetsDir, "fonts");
        paths.DdsDir = Path.Combine(paths.AssetsDir, "dds-originals");
        paths.DlcSoundsDir = Path.Combine(paths.AssetsDir, "sounds-dlc");

        string dataValue = FirstNonEmpty(optDataDir, envData);
        bool explicitData = !string.IsNullOrWhiteSpace(dataValue);
        string dataDir = PortablePaths.ResolveDataDir(paths.Portable, paths.PortableRoot, dataValue, cwd);
        if (!TryFullPath(dataDir, cwd, out dataDir, out error, "carpeta de datos"))
        {
            return false;
        }
        paths.DataDir = dataDir;
        paths.CacheDir = Path.Combine(paths.DataDir, "cache");
        paths.TempDir = Path.Combine(paths.DataDir, "temp");

        string logsDir = PortablePaths.ResolveLogsDir(paths.Portable, paths.DataDir,
            FirstNonEmpty(optLogsDir, envLogs), cwd, useDataLogs: explicitData);
        if (!TryFullPath(logsDir, cwd, out logsDir, out error, "carpeta de logs"))
        {
            return false;
        }
        paths.LogsDir = logsDir;
        paths.Headless = optHeadless;

        return paths.Validate(out error);
    }

    public static string Usage()
    {
        return string.Join(Environment.NewLine, new[]
        {
            "uso: OptimizerGL [<gameDir>] [opciones]",
            "  --game-dir <ruta>       carpeta de la copia legítima de RimWorld",
            "  --assets-dir <ruta>     carpeta con textures/, texts/, sounds/, fonts/ y dds-originals/",
            "  --data-dir <ruta>       carpeta de datos (Config/Prefs.xml, Saves/, logs, cachés)",
            "  --logs-dir <ruta>       carpeta de logs y diagnósticos",
            "  --portable              usa <raíz>/assets y <raíz>/data junto al motor",
            "  --portable-root <ruta>  fija la raíz portable (por defecto se detecta desde engine/)",
            "  --frames <N>            cantidad de frames a ejecutar",
            "  --stop-after-play <s>   sale automáticamente tras <s> segundos en la escena Play",
            "  --screenshot <ruta>     guarda una captura PNG al salir por --stop-after-play",
            "  --headless              modo sin ventana OpenGL",
            "  --compat-check          valida versión, manifiesto y huella sin iniciar el juego",
            "  --textures <ruta>       override legado de la carpeta de texturas",
            "  --dump <tipo...>        volcado de metadatos de un tipo del juego",
            "  --difftest              prueba interna de parseo XML",
            "  --gltest                prueba interna de OpenGL",
            "  --modtest               diagnóstico de rutas y catálogo de mods",
            "  --modasm                carga solo assemblies y clases de mods",
            "  --modload               ejecuta PlayDataLoader.DoPlayLoad en un evento largo; devuelve 5 si hay errores",
            "Variables: OPTIMIZERGL_GAME_DIR, OPTIMIZERGL_ASSETS_DIR, OPTIMIZERGL_DATA_DIR, OPTIMIZERGL_LOGS_DIR, OPTIMIZERGL_PORTABLE_ROOT, OPTIMIZERGL_PORTABLE"
        });
    }

    public bool PrepareDirectories(out string error)
    {
        error = null;
        try
        {
            Directory.CreateDirectory(DataDir);
            Directory.CreateDirectory(LogsDir);
            Directory.CreateDirectory(CacheDir);
            Directory.CreateDirectory(TempDir);
            return true;
        }
        catch (Exception exception)
        {
            error = $"no se pudieron crear las carpetas de datos en {DataDir}: {exception.Message}";
            return false;
        }
    }

    public void Print()
    {
        Console.WriteLine($"[paths] modo={(Portable ? "portable" : "legacy")}");
        if (!string.IsNullOrEmpty(PortableRoot))
        {
            Console.WriteLine($"[paths] portable-root={PortableRoot}");
        }
        Console.WriteLine($"[paths] juego={GameDir}");
        Console.WriteLine($"[paths] managed={ManagedDir}");
        Console.WriteLine($"[paths] assets={AssetsDir}");
        Console.WriteLine($"[paths] texturas={TexturesDir}");
        Console.WriteLine($"[paths] textos={TextsDir}");
        Console.WriteLine($"[paths] sonidos={SoundsDir}");
        Console.WriteLine($"[paths] fuentes={FontsDir}");
        Console.WriteLine($"[paths] datos={DataDir}");
        Console.WriteLine($"[paths] cache={CacheDir}");
        Console.WriteLine($"[paths] logs={LogsDir}");
        Console.WriteLine($"[paths] temp={TempDir}");
        foreach (string warning in Warnings)
        {
            Console.WriteLine($"[paths][warn] {warning}");
        }
    }

    private bool ResolveManaged(out string error)
    {
        error = null;
        string rootAssembly = Path.Combine(GameDir, "Assembly-CSharp.dll");
        if (File.Exists(rootAssembly))
        {
            ManagedDir = GameDir;
            TargetAssembly = rootAssembly;
        }
        else
        {
            string[] candidates = { "RimWorldLinux_Data/Managed", "RimWorldWin_Data/Managed", "RimWorldMac_Data/Managed" };
            ManagedDir = null;
            foreach (string candidate in candidates)
            {
                string managed = Path.Combine(GameDir, candidate.Replace('/', Path.DirectorySeparatorChar));
                string assembly = Path.Combine(managed, "Assembly-CSharp.dll");
                if (File.Exists(assembly))
                {
                    ManagedDir = managed;
                    TargetAssembly = assembly;
                    break;
                }
            }
        }

        if (ManagedDir is null || !File.Exists(TargetAssembly))
        {
            error = $"no se encontró Assembly-CSharp.dll en la copia de RimWorld: {GameDir}";
            return false;
        }

        string[] dataCandidates = { "RimWorldLinux_Data", "RimWorldWin_Data", "RimWorldMac_Data" };
        DataPath = null;
        foreach (string candidate in dataCandidates)
        {
            string dir = Path.Combine(GameDir, candidate);
            if (Directory.Exists(dir))
            {
                DataPath = dir;
                break;
            }
        }
        if (DataPath is null)
        {
            DataPath = Path.Combine(GameDir, "RimWorldWin_Data");
            Warnings.Add($"no se encontró carpeta RimWorld*_Data en {GameDir}");
        }
        return true;
    }

    private bool Validate(out string error)
    {
        error = null;
        if (BakeCache && Headless)
        {
            error = "--bake-cache requiere modo ventana (no --headless): el bake de atlas necesita OpenGL real";
            return false;
        }
        if (CompatCheck)
        {
            return true;
        }
        if (!Directory.Exists(TexturesDir))
        {
            Warnings.Add($"no existe la carpeta de texturas: {TexturesDir}; la validación de compatibilidad la exigirá mediante assets/manifest.json");
        }

        if (!Directory.Exists(DdsDir))
        {
            Warnings.Add($"no existe {DdsDir}; las texturas comprimidas DDS no estarán disponibles");
        }
        if (!Directory.Exists(TextsDir))
        {
            Warnings.Add($"no existe {TextsDir}; se usarán textos de respaldo del juego");
        }
        if (!Directory.Exists(SoundsDir))
        {
            Warnings.Add($"no existe {SoundsDir}; no se encontrarán sonidos extraídos");
        }
        if (!Directory.Exists(FontsDir))
        {
            Warnings.Add($"no existe {FontsDir}; se usarán fuentes del sistema");
        }
        if (!Directory.Exists(DlcSoundsDir))
        {
            Warnings.Add($"no existe {DlcSoundsDir}; los sonidos de DLC no estarán disponibles");
        }
        return true;
    }

    private static bool ReadValue(string[] args, ref int index, string inlineValue, out string value, out string error)
    {
        error = null;
        if (inlineValue is not null)
        {
            value = inlineValue;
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

    private static bool TryFullPath(string value, string baseDir, out string fullPath, out string error, string label)
    {
        fullPath = null;
        error = null;
        try
        {
            string candidate = Path.IsPathRooted(value) ? value : Path.Combine(baseDir, value);
            fullPath = Path.GetFullPath(candidate);
            return true;
        }
        catch (Exception exception)
        {
            error = $"ruta inválida para {label}: {value} ({exception.Message})";
            return false;
        }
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

    private static string TrimDirectorySeparator(string path)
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
