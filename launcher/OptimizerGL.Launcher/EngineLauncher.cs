using System.Diagnostics;

namespace OptimizerGL.Launcher;

public sealed class LaunchCommand
{
    public string FileName { get; set; } = "";
    public List<string> Arguments { get; set; } = new();
    public Dictionary<string, string> Environment { get; set; } = new(StringComparer.Ordinal);
    public string WorkingDirectory { get; set; } = "";
}

public static class EngineLauncher
{
    public static LaunchCommand BuildCommand(string root, string gameDir, string assetsDir, string dataDir, string appHostOverride = null, string dllOverride = null, LauncherConfig config = null)
    {
        string appHost = appHostOverride ?? LauncherPaths.FindEngineAppHost();
        string dll = dllOverride ?? LauncherPaths.FindEngineDll();
        if (appHost is null && dll is null)
        {
            throw new FileNotFoundException("No se encontró el motor compilado (OptimizerGL). Ejecutá ./scripts/build.sh \"<RimWorld>\".");
        }
        var command = new LaunchCommand
        {
            WorkingDirectory = root
        };
        if (HostRuntime.ShouldUseDotnet(appHost, dll))
        {
            command.FileName = HostRuntime.Dotnet;
            command.Arguments.Add(dll);
        }
        else
        {
            command.FileName = appHost;
        }
        command.Arguments.Add("--portable");
        command.Arguments.Add("--portable-root");
        command.Arguments.Add(root);
        command.Arguments.Add("--game-dir");
        command.Arguments.Add(gameDir);
        command.Arguments.Add("--frames");
        command.Arguments.Add("2147483647");
        string defaultAssets = Path.Combine(root, "assets");
        if (!string.Equals(Path.GetFullPath(assetsDir), Path.GetFullPath(defaultAssets), StringComparison.Ordinal))
        {
            command.Arguments.Add("--assets-dir");
            command.Arguments.Add(assetsDir);
        }
        string defaultData = Path.Combine(root, "data");
        if (!string.Equals(Path.GetFullPath(dataDir), Path.GetFullPath(defaultData), StringComparison.Ordinal))
        {
            command.Arguments.Add("--data-dir");
            command.Arguments.Add(dataDir);
        }
        if (config is not null)
        {
            config.NormalizeOptimizations();
            command.Environment = config.OptimizationEnvironment();
            if (!config.AtlasCompression)
            {
                command.Arguments.Add("-noCompressAtlases");
            }
        }
        return command;
    }

    public static bool PrepareRuntimeEngine(out string appHost, out string dll, out string error)
    {
        appHost = LauncherPaths.FindEngineAppHost();
        dll = LauncherPaths.FindEngineDll();
        error = null;
        if (appHost is null && dll is null)
        {
            return true;
        }
        string appRootFull = Path.GetFullPath(LauncherPaths.AppRoot);
        string rootFull = Path.GetFullPath(LauncherPaths.Root);
        bool insideAppRoot = (appHost is not null && LauncherPaths.IsInside(appRootFull, appHost))
            || (dll is not null && LauncherPaths.IsInside(appRootFull, dll));
        if (string.Equals(appRootFull, rootFull, StringComparison.Ordinal) || !insideAppRoot)
        {
            return true;
        }
        try
        {
            string sourceDir = Path.GetDirectoryName(Path.GetFullPath(appHost ?? dll));
            if (string.IsNullOrWhiteSpace(sourceDir) || !Directory.Exists(sourceDir))
            {
                error = "No se encontró la carpeta del motor empaquetado.";
                return false;
            }
            string runtimeDir = Path.Combine(LauncherPaths.DataDir, "runtime", "engine");
            string markerPath = Path.Combine(runtimeDir, ".engine-source");
            string marker = BuildEngineMarker(sourceDir, appHost, dll);
            string targetAppHost = appHost is null ? null : Path.Combine(runtimeDir, Path.GetFileName(appHost));
            string targetDll = dll is null ? null : Path.Combine(runtimeDir, Path.GetFileName(dll));
            bool targetReady = targetAppHost is not null ? File.Exists(targetAppHost) : File.Exists(targetDll);
            if (Directory.Exists(runtimeDir) && File.Exists(markerPath) && targetReady
                && string.Equals(File.ReadAllText(markerPath).Trim(), marker, StringComparison.Ordinal))
            {
                appHost = targetAppHost;
                dll = targetDll;
                return true;
            }
            if (Directory.Exists(runtimeDir))
            {
                Directory.Delete(runtimeDir, true);
            }
            CopyDirectoryPreserve(sourceDir, runtimeDir);
            File.WriteAllText(markerPath, marker);
            appHost = targetAppHost;
            dll = targetDll;
            return true;
        }
        catch (Exception exception)
        {
            error = $"No se pudo preparar el motor fuera del paquete: {exception.Message}";
            return false;
        }
    }

    public static async Task<(bool Ok, string Error, int Pid)> LaunchAsync(string root, string gameDir, string assetsDir, string dataDir, LauncherConfig config = null)
    {
        (bool prepared, string appHost, string dll, string prepareError) = await Task.Run(() =>
        {
            bool ok = PrepareRuntimeEngine(out string preparedAppHost, out string preparedDll, out string prepError);
            return (ok, preparedAppHost, preparedDll, prepError);
        });
        if (!prepared)
        {
            return (false, prepareError ?? "No se pudo preparar el motor.", 0);
        }
        LaunchCommand command = BuildCommand(root, gameDir, assetsDir, dataDir, appHost, dll, config);
        var info = new ProcessStartInfo
        {
            FileName = command.FileName,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = command.WorkingDirectory
        };
        foreach (string argument in command.Arguments)
        {
            info.ArgumentList.Add(argument);
        }
        foreach (var pair in command.Environment)
        {
            info.EnvironmentVariables[pair.Key] = pair.Value;
        }
        Process process = Process.Start(info);
        if (process is null)
        {
            return (false, "No se pudo iniciar el proceso del motor.", 0);
        }
        await Task.Delay(400);
        if (process.HasExited)
        {
            return (false, $"El motor se cerró al iniciar (código {process.ExitCode}). Revisá {Path.Combine(dataDir, "logs", "runtime.log")} y {Path.Combine(dataDir, "logs", "compatibility.log")}.", process.Id);
        }
        return (true, "", process.Id);
    }

    public static async Task<(bool Ok, int ExitCode)> BakeCacheAsync(
        string root,
        string gameDir,
        string assetsDir,
        string dataDir,
        LauncherConfig config,
        Action<string> log,
        CancellationToken cancellationToken = default)
    {
        (bool prepared, string appHost, string dll, string prepareError) = await Task.Run(() =>
        {
            bool ok = PrepareRuntimeEngine(out string preparedAppHost, out string preparedDll, out string prepError);
            return (ok, preparedAppHost, preparedDll, prepError);
        }, cancellationToken);
        if (!prepared)
        {
            log?.Invoke(prepareError ?? "No se pudo preparar el motor.");
            return (false, -1);
        }

        LaunchCommand command = BuildCommand(root, gameDir, assetsDir, dataDir, appHost, dll, config);
        command.Arguments.Add("--bake-cache");
        var info = new ProcessStartInfo
        {
            FileName = command.FileName,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            WorkingDirectory = command.WorkingDirectory
        };
        foreach (string argument in command.Arguments)
        {
            info.ArgumentList.Add(argument);
        }
        foreach (var pair in command.Environment)
        {
            info.EnvironmentVariables[pair.Key] = pair.Value;
        }

        bool sawDone = false;
        using var timeoutSource = new CancellationTokenSource(TimeSpan.FromMinutes(10));
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutSource.Token);
        using var process = new Process { StartInfo = info };
        process.OutputDataReceived += (_, e) =>
        {
            if (string.IsNullOrWhiteSpace(e.Data))
            {
                return;
            }
            if (e.Data.Contains("[bakecache] done", StringComparison.Ordinal))
            {
                sawDone = true;
            }
            log?.Invoke(e.Data);
        };
        process.ErrorDataReceived += (_, e) =>
        {
            if (!string.IsNullOrWhiteSpace(e.Data))
            {
                log?.Invoke(e.Data);
            }
        };
        if (!process.Start())
        {
            log?.Invoke("No se pudo iniciar el motor para preparar la caché.");
            return (false, -1);
        }
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        using CancellationTokenRegistration registration = linked.Token.Register(() =>
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(true);
                }
            }
            catch
            {
            }
        });
        try
        {
            await process.WaitForExitAsync(CancellationToken.None);
        }
        catch
        {
        }
        process.WaitForExit();
        return (process.ExitCode == 0 && sawDone, process.ExitCode);
    }

    private static string BuildEngineMarker(string sourceDir, string appHost, string dll)
    {
        var parts = new List<string>();
        var files = new List<string>(Directory.GetFiles(sourceDir, "*", SearchOption.AllDirectories));
        files.Sort(StringComparer.Ordinal);
        foreach (string path in files)
        {
            var info = new FileInfo(path);
            string relative = Path.GetRelativePath(sourceDir, path);
            parts.Add($"{relative}:{info.Length}:{info.LastWriteTimeUtc.Ticks}");
        }

        return string.Join("|", parts);
    }

    private static void CopyDirectoryPreserve(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (string directory in Directory.EnumerateDirectories(source, "*", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(source, directory);
            Directory.CreateDirectory(Path.Combine(destination, relative));
        }
        foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(source, file);
            string target = Path.Combine(destination, relative);
            string parent = Path.GetDirectoryName(target);
            if (!string.IsNullOrEmpty(parent))
            {
                Directory.CreateDirectory(parent);
            }
            File.Copy(file, target, true);
            if (!OperatingSystem.IsWindows())
            {
                try
                {
                    File.SetUnixFileMode(target, File.GetUnixFileMode(file));
                }
                catch
                {
                }
            }
        }
    }
}
