using System.Diagnostics;

namespace OptimizerGL.Launcher;

public static class ExtractorRunner
{
    public static async Task<int> RunAsync(string gameDir, string assetsDir, Action<string> log, CancellationToken cancellationToken = default)
    {
        string appHost = LauncherPaths.FindExtractorAppHost();
        string dll = LauncherPaths.FindExtractorDll();
        if (appHost is null && dll is null)
        {
            throw new FileNotFoundException("No se encontró el extractor (AssetExtractor). Ejecutá ./scripts/build.sh \"<RimWorld>\".");
        }
        var info = new ProcessStartInfo
        {
            FileName = appHost ?? LauncherPaths.FindDotnet(),
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            WorkingDirectory = LauncherPaths.Root
        };
        if (appHost is null)
        {
            info.ArgumentList.Add(dll);
        }
        info.ArgumentList.Add("--game-dir");
        info.ArgumentList.Add(gameDir);
        info.ArgumentList.Add("--assets-dir");
        info.ArgumentList.Add(assetsDir);
        using var process = new Process { StartInfo = info };
        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is not null)
            {
                log(e.Data);
            }
        };
        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is not null)
            {
                log(e.Data);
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
        return process.ExitCode;
    }
}
