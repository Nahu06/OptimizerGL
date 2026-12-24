using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;

namespace OptimizerGL.Launcher;

public sealed partial class MainWindow
{
    private Control BuildSettingsTab()
    {
        var panel = new StackPanel
        {
            Margin = new Thickness(20),
            Spacing = 14
        };
        panel.Children.Add(Ui.Heading("Ajustes"));
        panel.Children.Add(Ui.Muted("Los ajustes se guardan en config/launcher.json dentro de la raíz portable."));
        var form = new StackPanel { Spacing = 10 };
        form.Children.Add(Ui.Text("Carpeta de RimWorld", 13, Ui.MutedHex, true));
        settingsGameDirBox = new TextBox { Watermark = "/ruta/a/RimWorld" };
        form.Children.Add(settingsGameDirBox);
        form.Children.Add(Ui.Text("Carpeta Mods (por defecto la de RimWorld)", 13, Ui.MutedHex, true));
        settingsModsDirBox = new TextBox { Watermark = "Se usa <RimWorld>/Mods si queda vacío" };
        form.Children.Add(settingsModsDirBox);
        form.Children.Add(Ui.Text("Ruta de SteamCMD (opcional)", 13, Ui.MutedHex, true));
        settingsSteamCmdBox = new TextBox { Watermark = "Vacío = detectar en PATH o instalar en data/tools/steamcmd" };
        form.Children.Add(settingsSteamCmdBox);
        form.Children.Add(Ui.Text("Steam Web API key (opcional, para buscar en Workshop)", 13, Ui.MutedHex, true));
        settingsSteamKeyBox = new TextBox { Watermark = "Se guarda localmente en config/launcher.json", PasswordChar = '•' };
        form.Children.Add(settingsSteamKeyBox);
        panel.Children.Add(Ui.Card(form));

        saveSettingsButton = Ui.Button("Guardar ajustes", true);
        saveSettingsButton.Click += SaveSettingsClick;
        panel.Children.Add(saveSettingsButton);
        settingsStatusText = Ui.Text("", 13, Ui.MutedHex);
        panel.Children.Add(settingsStatusText);

        var pathsCard = new StackPanel { Spacing = 8 };
        pathsCard.Children.Add(Ui.Text("Rutas y diagnóstico", 16, Ui.TextHex, true));
        pathsCard.Children.Add(Ui.Muted($"Raíz portable: {LauncherPaths.Root}"));
        pathsCard.Children.Add(Ui.Muted($"Datos: {LauncherPaths.DataDir}"));
        pathsCard.Children.Add(Ui.Muted($"Logs: {LauncherPaths.LogsDir}"));
        pathsCard.Children.Add(Ui.Muted($"Configuración: {LauncherPaths.ConfigFile}"));
        Button clearCachesButton = Ui.Button("Borrar cachés");
        clearCachesButton.Click += ClearCachesClick;
        var buttons = Ui.Row(10,
            MakeOpenButton("Abrir configuración", () => OpenPath(LauncherPaths.ConfigDir)),
            MakeOpenButton("Abrir logs", () => OpenPath(LauncherPaths.LogsDir)),
            MakeOpenButton("Abrir carpeta de datos", () => OpenPath(LauncherPaths.DataDir)),
            clearCachesButton);
        pathsCard.Children.Add(buttons);
        panel.Children.Add(Ui.Card(pathsCard));
        panel.Children.Add(Ui.Card(BuildLauncherUpdatesSettings()));

        var legal = new StackPanel { Spacing = 6 };
        legal.Children.Add(Ui.Text("Aviso legal", 16, Ui.TextHex, true));
        legal.Children.Add(Ui.Muted("OptimizerGL es un proyecto no oficial, no afiliado ni respaldado por Ludeon Studios Inc. Requiere una copia legítima de RimWorld. No incluye assets, DLLs ni contenido del juego. Las descargas de mods se hacen desde Steam Workshop a pedido del usuario; OptimizerGL no redistribuye mods.", 12));
        panel.Children.Add(Ui.Card(legal));
        return new ScrollViewer { Content = panel };
    }

    private Button MakeOpenButton(string text, Action action)
    {
        Button button = Ui.Button(text);
        button.Click += (_, _) => action();
        return button;
    }

    private void SaveSettingsClick(object sender, RoutedEventArgs e)
    {
        string game = (settingsGameDirBox.Text ?? "").Trim();
        string mods = (settingsModsDirBox.Text ?? "").Trim();
        string steamCmd = (settingsSteamCmdBox.Text ?? "").Trim();
        string key = (settingsSteamKeyBox.Text ?? "").Trim();
        config.GameDir = game;
        config.ModsDir = mods;
        config.SteamCmdPath = steamCmd;
        config.SteamApiKey = key;
        config.CheckModUpdatesOnStartup = autoCheckModsBox?.IsChecked == true;
        config.CheckLauncherUpdatesOnStartup = autoCheckLauncherBox?.IsChecked == true;
        config.Save();
        gameDirBox.Text = game;
        modsDirBox.Text = string.IsNullOrWhiteSpace(mods) ? LauncherPaths.DefaultModsDir(game) : mods;
        settingsStatusText.Text = "Ajustes guardados.";
        AppendLog("[launcher] ajustes guardados");
        RefreshAllStatus();
        RefreshSteamCmdStatus();
    }
}
