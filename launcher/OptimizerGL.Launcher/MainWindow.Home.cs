using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Threading;

namespace OptimizerGL.Launcher;

public sealed partial class MainWindow
{
    private Control BuildHomeTab()
    {
        var panel = new StackPanel
        {
            Margin = new Thickness(20),
            Spacing = 14
        };
        panel.Children.Add(Ui.Heading("Inicio"));
        panel.Children.Add(Ui.Muted("Elegí tu copia legítima de RimWorld 1.7, extraé los assets y lanzá el juego. El launcher se cierra automáticamente al iniciar el motor."));

        var gameCard = new StackPanel { Spacing = 10 };
        gameCard.Children.Add(Ui.Text("Copia de RimWorld", 16, Ui.TextHex, true));
        var gameRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto") };
        gameDirBox = new TextBox { Watermark = "/ruta/a/RimWorld" };
        chooseGameButton = Ui.Button("Elegir carpeta...");
        refreshHomeButton = Ui.Button("Comprobar");
        chooseGameButton.Click += ChooseGameClick;
        refreshHomeButton.Click += RefreshHomeClick;
        Grid.SetColumn(gameDirBox, 0);
        Grid.SetColumn(chooseGameButton, 1);
        Grid.SetColumn(refreshHomeButton, 2);
        gameRow.Children.Add(gameDirBox);
        gameRow.Children.Add(chooseGameButton);
        gameRow.Children.Add(refreshHomeButton);
        gameCard.Children.Add(gameRow);
        homeVersionDot = Ui.Dot(Ui.GrayHex);
        homeVersionText = Ui.Text("Sin copia seleccionada", 14, Ui.TextHex, true);
        gameCard.Children.Add(Ui.Row(8, homeVersionDot, homeVersionText));
        homeVersionNotes = Ui.Muted("");
        gameCard.Children.Add(homeVersionNotes);
        panel.Children.Add(Ui.Card(gameCard));

        var assetsCard = new StackPanel { Spacing = 10 };
        assetsCard.Children.Add(Ui.Text("Assets locales", 16, Ui.TextHex, true));
        homeAssetsText = Ui.Muted("");
        assetsCard.Children.Add(homeAssetsText);
        extractionProgressBar = new ProgressBar
        {
            Minimum = 0,
            Maximum = 1,
            Value = 0,
            Height = 10,
            IsVisible = false
        };
        assetsCard.Children.Add(extractionProgressBar);
        extractionProgressText = Ui.Muted("");
        extractionProgressText.IsVisible = false;
        assetsCard.Children.Add(extractionProgressText);
        extractionErrorText = Ui.Text("", 13, Ui.DangerHex);
        extractionErrorText.IsVisible = false;
        assetsCard.Children.Add(extractionErrorText);
        extractButton = Ui.Button("Extraer / actualizar assets");
        extractButton.Click += ExtractAssetsClick;
        assetsCard.Children.Add(extractButton);
        panel.Children.Add(Ui.Card(assetsCard));

        var playCard = new StackPanel { Spacing = 10 };
        playCard.Children.Add(Ui.Text("Jugar", 16, Ui.TextHex, true));
        playCard.Children.Add(Ui.Muted("Se abre OptimizerGL con la copia seleccionada y el launcher se cierra. Los logs del motor quedan en data/logs/."));
        playButton = Ui.Button("Jugar", true);
        playButton.FontSize = 16;
        playButton.MinWidth = 170;
        playButton.Click += PlayClick;
        playCard.Children.Add(playButton);
        bakeCacheButton = Ui.Button("Preparar caché de atlas (sin jugar)");
        bakeCacheButton.Click += BakeCacheClick;
        playCard.Children.Add(bakeCacheButton);
        playCard.Children.Add(Ui.Muted("Hornea las hojas de atlas y escribe la caché keyed en data/cache; la ventana se abre unos segundos/minutos y el motor cierra solo al terminar.", 12));
        panel.Children.Add(Ui.Card(playCard));

        homeStatusText = Ui.Text("", 13, Ui.MutedHex);
        panel.Children.Add(homeStatusText);

        return new ScrollViewer { Content = panel };
    }

    private void UpdateHomeStatus()
    {
        GameCopyStatus status = currentStatus ?? GameCopyValidator.Inspect(GetGameDir(), LauncherPaths.AssetsDir);
        homeVersionDot.Fill = Ui.Brush(status.StatusColor);
        string version = string.IsNullOrWhiteSpace(status.Version) ? "Sin versión detectada" : status.Version;
        homeVersionText.Text = string.IsNullOrWhiteSpace(status.Version) ? status.StatusLabel : $"{version} — {status.StatusLabel}";
        string details = status.StatusNotes;
        if (status.Problems.Count > 0)
        {
            details += "  ·  " + string.Join(" · ", status.Problems);
        }
        if (status.Exists)
        {
            details += $"  ·  DLC detectados: {status.Dlcs.Count}/5";
            if (status.MissingDlcs.Count > 0)
            {
                details += $" (faltan: {string.Join(", ", status.MissingDlcs)})";
            }
        }
        if (!status.FingerprintCheckDisabled && !string.IsNullOrWhiteSpace(status.Fingerprint))
        {
            details += $"  ·  Huella: {status.Fingerprint}";
            if (status.FingerprintCataloged)
            {
                details += $" ({status.MatchedConfiguration})";
            }
        }
        homeVersionNotes.Text = details;
        homeAssetsText.Text = status.AssetsMessage;
        bool busy = extractorBusy || modsBusy || bakeCacheBusy;
        extractButton.IsEnabled = !busy && status.Exists;
        playButton.IsEnabled = !busy && status.IsSupported && status.AssemblyExists && status.CoreDataExists && status.AssetsZipExists && status.AssetsReady;
        if (bakeCacheButton is not null)
        {
            bakeCacheButton.IsEnabled = !busy && status.IsSupported && status.AssemblyExists && status.CoreDataExists && status.AssetsZipExists && status.AssetsReady;
        }
    }

    private async void ChooseGameClick(object sender, RoutedEventArgs e)
    {
        string path = await PickFolderAsync("Seleccioná la carpeta de RimWorld");
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }
        gameDirBox.Text = path;
        config.ModsDir = "";
        modsDirBox.Text = LauncherPaths.DefaultModsDir(path);
        SaveConfigFromUi();
        AppendLog($"[launcher] copia de RimWorld seleccionada: {path}");
        RefreshAllStatus();
    }

    private void RefreshHomeClick(object sender, RoutedEventArgs e)
    {
        SaveConfigFromUi();
        RefreshAllStatus();
        GameCopyStatus status = currentStatus;
        homeStatusText.Text = status.IsSupported
            ? "Copia compatible detectada."
            : "La copia seleccionada no es la versión soportada o está incompleta.";
        AppendLog($"[launcher] comprobación: versión='{status.Version}' estado={status.Status} assets={status.AssetsReady}");
    }

    private async void ExtractAssetsClick(object sender, RoutedEventArgs e)
    {
        if (extractorBusy)
        {
            return;
        }
        string gameDir = GetGameDir();
        if (string.IsNullOrWhiteSpace(gameDir))
        {
            homeStatusText.Text = "Elegí la carpeta de RimWorld primero.";
            return;
        }
        SaveConfigFromUi();
        int runId = ++extractionRunId;
        extractionCompleted = false;
        extractorBusy = true;
        UpdateHomeStatus();
        homeStatusText.Text = "Iniciando extracción de assets...";
        extractionProgressBar.IsVisible = true;
        extractionProgressBar.IsIndeterminate = true;
        extractionProgressBar.Value = 0;
        extractionProgressText.IsVisible = true;
        extractionProgressText.Text = "Progreso por fases con contadores reales; validando la copia de RimWorld...";
        extractionErrorText.IsVisible = false;
        extractionErrorText.Text = "";
        AppendLog("[launcher] iniciando extracción de assets");
        try
        {
            ExtractorRunResult result = await ExtractorRunner.RunAsync(
                gameDir,
                LauncherPaths.AssetsDir,
                AppendLog,
                update => OnExtractionProgress(runId, update));
            AppendLog($"[launcher] extractor finalizó con código {result.ExitCode}");
            bool failed = result.ExitCode != 0 || result.Errors.Count > 0;
            if (!failed)
            {
                extractionProgressBar.IsIndeterminate = false;
                extractionProgressBar.Minimum = 0;
                extractionProgressBar.Maximum = 1;
                extractionProgressBar.Value = 1;
                extractionProgressText.Text = "Extracción completada correctamente.";
                homeStatusText.Text = "Assets extraídos correctamente.";
                extractionErrorText.IsVisible = false;
            }
            else
            {
                string detail = result.Errors.Count > 0
                    ? string.Join(" | ", result.Errors.Take(4))
                    : $"El extractor terminó con código {result.ExitCode}.";
                extractionProgressBar.IsIndeterminate = false;
                extractionProgressText.Text = result.ExitCode == 0
                    ? "La extracción informó errores."
                    : $"La extracción falló (código {result.ExitCode}).";
                extractionErrorText.Text = detail;
                extractionErrorText.IsVisible = true;
                homeStatusText.Text = $"No se pudieron extraer los assets: {detail}";
                AppendLog($"[launcher][error] {detail}");
            }
        }
        catch (Exception exception)
        {
            extractionProgressBar.IsIndeterminate = false;
            extractionProgressText.Text = "No se pudo iniciar o completar la extracción.";
            extractionErrorText.Text = exception.Message;
            extractionErrorText.IsVisible = true;
            AppendLog($"[extractor][error] {exception.Message}");
            homeStatusText.Text = $"No se pudo extraer: {exception.Message}";
        }
        finally
        {
            extractionCompleted = true;
            extractorBusy = false;
            RefreshAllStatus();
        }
    }

    private void OnExtractionProgress(int runId, ExtractorProgress update)
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() => OnExtractionProgress(runId, update));
            return;
        }
        if (runId != extractionRunId || extractionCompleted)
        {
            return;
        }

        extractionProgressBar.IsVisible = true;
        extractionProgressText.IsVisible = true;
        if (update.Total > 0)
        {
            extractionProgressBar.IsIndeterminate = false;
            extractionProgressBar.Minimum = 0;
            extractionProgressBar.Maximum = update.Total;
            extractionProgressBar.Value = Math.Clamp(update.Current, 0, update.Total);
            extractionProgressText.Text = $"{PhaseLabel(update.Phase)}: {update.Current}/{update.Total} — {update.Message}";
        }
        else
        {
            extractionProgressBar.IsIndeterminate = true;
            extractionProgressText.Text = $"{PhaseLabel(update.Phase)} — {update.Message}";
        }
    }

    private static string PhaseLabel(string phase)
    {
        return phase switch
        {
            "prepare" => "Preparación",
            "archives" => "Archivos",
            "archive" => "Extracción de archivo",
            "unity" => "Overlays Unity",
            "bundles" => "Bundles DLC",
            "finalize" => "Finalización",
            "done" => "Listo",
            _ => phase
        };
    }

    private async void PlayClick(object sender, RoutedEventArgs e)
    {
        if (extractorBusy || modsBusy)
        {
            return;
        }
        string gameDir = GetGameDir();
        SaveConfigFromUi();
        RefreshAllStatus();
        GameCopyStatus status = currentStatus;
        if (!status.Exists || string.IsNullOrWhiteSpace(gameDir))
        {
            homeStatusText.Text = "Elegí una carpeta válida de RimWorld.";
            return;
        }
        if (!status.IsSupported)
        {
            homeStatusText.Text = $"Versión no soportada ({status.Version}). Se requiere {VersionCatalog.SupportedVersion}.";
            return;
        }
        if (!status.AssetsReady)
        {
            homeStatusText.Text = "Faltan assets. Usá «Extraer / actualizar assets» primero.";
            return;
        }
        playButton.IsEnabled = false;
        homeStatusText.Text = "Iniciando OptimizerGL...";
        AppendLog("[launcher] iniciando motor OptimizerGL");
        try
        {
            (bool ok, string error, int pid) = await EngineLauncher.LaunchAsync(LauncherPaths.Root, gameDir, LauncherPaths.AssetsDir, LauncherPaths.DataDir, config);
            if (ok)
            {
                AppendLog($"[launcher] motor iniciado (pid {pid}); cerrando el launcher");
                Close();
                return;
            }
            homeStatusText.Text = error;
            AppendLog($"[launcher][error] {error}");
        }
        catch (Exception exception)
        {
            homeStatusText.Text = exception.Message;
            AppendLog($"[launcher][error] {exception.Message}");
        }
        UpdateHomeStatus();
    }

    private async void BakeCacheClick(object sender, RoutedEventArgs e)
    {
        if (bakeCacheBusy)
        {
            return;
        }

        RefreshAllStatus();
        GameCopyStatus status = currentStatus;
        string gameDir = GetGameDir();
        if (status is null || !status.Exists || string.IsNullOrWhiteSpace(gameDir))
        {
            homeStatusText.Text = "Elegí una carpeta válida de RimWorld.";
            return;
        }
        if (!status.AssetsReady)
        {
            homeStatusText.Text = "Faltan assets. Usá «Extraer / actualizar assets» primero.";
            return;
        }

        bakeCacheBusy = true;
        UpdateHomeStatus();
        homeStatusText.Text = "Preparando caché de atlas... la ventana del motor se cierra sola al terminar.";
        AppendLog("[launcher] preparando caché de atlas (--bake-cache)");
        try
        {
            (bool ok, int exitCode) = await EngineLauncher.BakeCacheAsync(
                LauncherPaths.Root, gameDir, LauncherPaths.AssetsDir, LauncherPaths.DataDir, config,
                line => AppendLog(line));
            homeStatusText.Text = ok
                ? "Caché de atlas lista. El próximo inicio la adopta sin re-hornear."
                : $"No se pudo preparar la caché (código {exitCode}). Revisá el Registro y data/logs/runtime.log.";
            AppendLog(ok ? "[launcher] caché de atlas lista" : $"[launcher][error] bake de caché falló (código {exitCode})");
        }
        catch (Exception exception)
        {
            homeStatusText.Text = exception.Message;
            AppendLog($"[launcher][error] {exception.Message}");
        }
        finally
        {
            bakeCacheBusy = false;
            UpdateHomeStatus();
        }
    }
}
