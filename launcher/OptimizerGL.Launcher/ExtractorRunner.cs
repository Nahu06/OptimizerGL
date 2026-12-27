using System.Diagnostics;
using System.Text.Json;

namespace OptimizerGL.Launcher;

public sealed class ExtractorProgress
{
    public string Phase { get; set; } = "";
    public long Current { get; set; }
    public long Total { get; set; }
    public string Message { get; set; } = "";
}

public sealed class ExtractorRunResult
{
    public int ExitCode { get; set; }
    public List<string> Errors { get; } = new();
}

public static class ExtractorRunner
{
    private const string ProgressPrefix = "[extract-progress] ";
    private const string ErrorPrefix = "[extract][error] ";

    public static async Task<ExtractorRunResult> RunAsync(
        string gameDir,
        string assetsDir,
        Action<string> log,
        Action<ExtractorProgress> progress = null,
        CancellationToken cancellationToken = default)
    {
        string appHost = LauncherPaths.FindExtractorAppHost();
        string dll = LauncherPaths.FindExtractorDll();
        if (appHost is null && dll is null)
        {
            throw new FileNotFoundException("No se encontró el extractor (AssetExtractor). Ejecutá ./scripts/build.sh \"<RimWorld>\".");
        }
        string dotnet = HostRuntime.Dotnet;
        // En desarrollo/use local preferimos el runtime configurado. El apphost
        // queda como fallback para el paquete autocontenido sin .NET del sistema.
        bool useDotnet = HostRuntime.ShouldUseDotnet(appHost, dll);
        var info = new ProcessStartInfo
        {
            FileName = useDotnet ? dotnet : appHost,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            WorkingDirectory = LauncherPaths.Root
        };
        if (useDotnet)
        {
            info.ArgumentList.Add(dll);
        }
        info.ArgumentList.Add("--game-dir");
        info.ArgumentList.Add(gameDir);
        info.ArgumentList.Add("--assets-dir");
        info.ArgumentList.Add(assetsDir);

        var result = new ExtractorRunResult();
        var errorGate = new object();
        using var process = new Process { StartInfo = info };
        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is null || string.IsNullOrWhiteSpace(e.Data))
            {
                return;
            }
            if (TryParseProgress(e.Data, out ExtractorProgress update))
            {
                progress?.Invoke(update);
                return;
            }

            log(e.Data);
            if (e.Data.StartsWith(ErrorPrefix, StringComparison.Ordinal))
            {
                lock (errorGate)
                {
                    result.Errors.Add(e.Data[ErrorPrefix.Length..]);
                }
            }
        };
        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is null || string.IsNullOrWhiteSpace(e.Data))
            {
                return;
            }

            log(e.Data);
            string error = e.Data.StartsWith(ErrorPrefix, StringComparison.Ordinal)
                ? e.Data[ErrorPrefix.Length..]
                : e.Data;
            lock (errorGate)
            {
                result.Errors.Add(error);
            }
        };
        if (!process.Start())
        {
            throw new InvalidOperationException("No se pudo iniciar el extractor.");
        }
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        using CancellationTokenRegistration registration = cancellationToken.Register(() =>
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
        await process.WaitForExitAsync(CancellationToken.None);
        process.WaitForExit();
        result.ExitCode = process.ExitCode;
        if (result.ExitCode != 0 && result.Errors.Count == 0)
        {
            result.Errors.Add($"El extractor terminó con código {result.ExitCode}. Revisá la salida del Registro.");
        }
        return result;
    }

    public static bool TryParseProgress(string line, out ExtractorProgress progress)
    {
        progress = null;
        if (line is null || !line.StartsWith(ProgressPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        try
        {
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            progress = JsonSerializer.Deserialize<ExtractorProgress>(line[ProgressPrefix.Length..], options);
            return progress is not null && !string.IsNullOrWhiteSpace(progress.Phase);
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
