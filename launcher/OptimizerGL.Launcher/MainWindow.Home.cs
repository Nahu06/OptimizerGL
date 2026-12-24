using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;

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
        bool busy = extractorBusy || modsBusy;
        extractButton.IsEnabled = !busy && status.Exists;
        playButton.IsEnabled = !busy && status.IsSupported && status.AssemblyExists && status.CoreDataExists && status.AssetsZipExists && status.AssetsReady;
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
        extractorBusy = true;
        UpdateHomeStatus();
        homeStatusText.Text = "Extrayendo assets (puede tardar ~3 minutos)...";
        AppendLog("[launcher] iniciando extracción de assets");
        try
        {
            int exitCode = await ExtractorRunner.RunAsync(gameDir, LauncherPaths.AssetsDir, AppendLog);
            AppendLog($"[launcher] extractor finalizó con código {exitCode}");
            homeStatusText.Text = exitCode == 0 ? "Assets extraídos correctamente." : $"El extractor terminó con código {exitCode}; revisá Registro.";
        }
        catch (Exception exception)
        {
            AppendLog($"[extractor][error] {exception.Message}");
            homeStatusText.Text = $"No se pudo extraer: {exception.Message}";
        }
        finally
        {
            extractorBusy = false;
            RefreshAllStatus();
        }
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
            (bool ok, string error, int pid) = await EngineLauncher.LaunchAsync(LauncherPaths.Root, gameDir, LauncherPaths.AssetsDir, LauncherPaths.DataDir);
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
}
