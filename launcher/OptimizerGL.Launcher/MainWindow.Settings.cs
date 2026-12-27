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
        panel.Children.Add(Ui.Card(BuildOptimizationsCard()));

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

    private Control BuildOptimizationsCard()
    {
        var card = new StackPanel { Spacing = 8 };
        card.Children.Add(Ui.Text("Optimizaciones", 16, Ui.TextHex, true));
        card.Children.Add(Ui.Muted("Se aplican al iniciar el juego (variables de entorno del motor). Las que dependen de otra se activan/desactivan solas.", 12));

        optAtlasCompressionBox = MakeCheck("Compresión y caché de atlas", "Adopta/escribe la caché keyed de páginas de atlas de Verse. Apagarla agrega -noCompressAtlases.");
        optBc7EncodeBox = MakeCheck("Compresión rápida de atlas (BC3)", "Codifica las hojas a BC3/DXT5 al hornearlas: mismo tamaño que BC7 pero ~100x más rápido. El BC7 exacto va por env RIMWORLD_OPENGL_BC7_ATLAS_ENCODE=bc7. Requiere compresión de atlas activada.");
        optGpuAtlasBox = MakeCheck("Blits GPU del bake de atlas", "Apagar usa el fallback CPU píxel a píxel al hornear atlas.");
        optAsyncJobsBox = MakeCheck("Jobs asíncronos (opt-in)", "Corre pathfinding/jobs de grilla en workers. Por defecto el motor va inline.");
        optJobWorkersBox = MakeCombo(new[] { "1", "2", "4", "8" });
        optPlantBatchingBox = MakeCheck("Batching de plantas", "Agrupa plantas CutoutPlant en pocos draws.");
        optPlantAlpha0Box = MakeCheck("Plantas alpha0 sin profundidad (experimental)", "Modo alpha0 sin depth-write; puede verse distinto. Por defecto alpha-test con profundidad.");
        optStarsDiscardBox = MakeCheck("Estrellas: descartar alpha ~0 (experimental)", "Descarta píxeles de cielo transparentes en el shader de estrellas.");
        optStarsMipBox = MakeCheck("Estrellas: muestreo con mips (experimental)", "Usa texture() con mips en estrellas en vez de textureLod 0.");
        optTerrainEarlyBox = MakeCheck("Terreno: salida temprana (experimental)", "Early-out en el shader de terreno/mundo cuando la máscara es opaca.");
        optAdditiveAlphaBox = MakeCheck("Blend aditivo con alpha (experimental)", "Aditivo SrcAlpha en vez de One en el bake de niebla/overlay.");
        optShaderFamilyBox = MakeCheck("Mapa de familias de shaders (experimental)", "Mapea familias nuevas (Mote*, additive, transparent) por registro de ShaderDefs.");
        optMeshContentHashBox = MakeCheck("Hash de contenido de mallas", "Valida UVs/colores/normales/índices además de MeshVersion. Apagar vuelve a solo versión+longitudes.");
        optMeshBufferModeBox = MakeCombo(new[] { "subdata", "orphan", "bufferdata" });
        optRenderThreadBox = MakeCheck("Hilo de render separado", "Apagar dibuja inline en el hilo principal (diagnóstico).");

        optAtlasCompressionBox.Checked += (_, _) => RefreshOptimizationDependencies();
        optAtlasCompressionBox.Unchecked += (_, _) => RefreshOptimizationDependencies();
        optAsyncJobsBox.Checked += (_, _) => RefreshOptimizationDependencies();
        optAsyncJobsBox.Unchecked += (_, _) => RefreshOptimizationDependencies();

        card.Children.Add(OptRow("Compresión de atlas (caché keyed)", "Adopta las hojas horneadas desde disco en vez de re-hornearlas cada arranque (y las guarda la primera vez).", optAtlasCompressionBox));
        card.Children.Add(OptRow("Compresión rápida de atlas (BC3)", "Comprime las hojas a BC3/DXT5 al hornearlas: 75% menos VRAM que RGBA y ~100x más rápido de codificar que BC7.", optBc7EncodeBox));
        card.Children.Add(OptRow("Blits GPU del bake", "Hornea las hojas copiando texturas en GPU. Apagar usa copia CPU píxel a píxel (más lento, mismo resultado).", optGpuAtlasBox));
        card.Children.Add(OptRow("Jobs asíncronos", "Corre pathfinding y jobs de grilla en hilos secundarios. Por defecto el motor va inline.", optAsyncJobsBox));
        card.Children.Add(OptRow("Workers", "Cantidad de hilos para los jobs asíncronos. Solo aplica con jobs asíncronos activados.", optJobWorkersBox));
        card.Children.Add(OptRow("Batching de plantas", "Dibuja plantas CutoutPlant agrupadas en pocos draws, con orden de profundidad preservado.", optPlantBatchingBox));
        card.Children.Add(OptRow("Plantas alpha0 (experimental)", "Recorta por alfa sin escribir profundidad. Puede verse distinto; por defecto alpha-test clásico.", optPlantAlpha0Box));
        card.Children.Add(OptRow("Estrellas: descarte alpha (experimental)", "No dibuja píxeles transparentes del cielo estrellado (menos overdraw).", optStarsDiscardBox));
        card.Children.Add(OptRow("Estrellas: mips (experimental)", "Muestrea el cielo con mips en vez de nivel fijo.", optStarsMipBox));
        card.Children.Add(OptRow("Terreno temprano (experimental)", "Corta el cálculo del shader de terreno/mundo cuando la máscara ya es opaca.", optTerrainEarlyBox));
        card.Children.Add(OptRow("Blend aditivo con alpha (experimental)", "Suma con peso alpha en vez de suma pura en brillos y overlays.", optAdditiveAlphaBox));
        card.Children.Add(OptRow("Familias de shaders (experimental)", "Clasifica shaders nuevos (motes, aditivos, transparentes) usando el registro de ShaderDefs.", optShaderFamilyBox));
        card.Children.Add(OptRow("Hash de contenido de mallas", "Detecta cambios de UVs, colores, normales e índices aunque el juego no actualice la versión de la malla.", optMeshContentHashBox));
        card.Children.Add(OptRow("Modo de upload de buffers de malla", "Estrategia al re-subir buffers que cambian de tamaño: subdata (actual), orphan o bufferdata (a medir).", optMeshBufferModeBox));
        card.Children.Add(OptRow("Hilo de render", "Dibuja en un hilo separado del de lógica (como Unity). Apagarlo es modo diagnóstico inline.", optRenderThreadBox));
        return card;
    }

    private static CheckBox MakeCheck(string label, string description)
    {
        var box = new CheckBox { Margin = new Thickness(0, 0, 10, 0) };
        ToolTip.SetTip(box, description);
        return box;
    }

    private static ComboBox MakeCombo(string[] items)
    {
        var combo = new ComboBox { MinWidth = 110 };
        foreach (string item in items)
        {
            combo.Items.Add(item);
        }
        if (items.Length > 0)
        {
            combo.SelectedIndex = 0;
        }
        return combo;
    }

    private static StackPanel OptRow(string label, string description, Control control)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var caption = new StackPanel { Spacing = 2, Width = 440 };
        caption.Children.Add(Ui.Text(label, 13, Ui.TextHex));
        var desc = Ui.Muted(description, 12);
        caption.Children.Add(desc);
        row.Children.Add(caption);
        row.Children.Add(control);
        return row;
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
        if (optAtlasCompressionBox is not null)
        {
            config.AtlasCompression = optAtlasCompressionBox.IsChecked == true;
            config.Bc7AtlasEncode = optBc7EncodeBox.IsChecked == true;
            config.GpuAtlasBlits = optGpuAtlasBox.IsChecked == true;
            config.AsyncJobs = optAsyncJobsBox.IsChecked == true;
            if (int.TryParse(optJobWorkersBox.SelectedItem?.ToString(), out int workers))
            {
                config.JobWorkers = workers;
            }
            config.PlantBatching = optPlantBatchingBox.IsChecked == true;
            config.PlantAlpha0 = optPlantAlpha0Box.IsChecked == true;
            config.StarsAlphaDiscard = optStarsDiscardBox.IsChecked == true;
            config.StarsMip = optStarsMipBox.IsChecked == true;
            config.TerrainLandEarly = optTerrainEarlyBox.IsChecked == true;
            config.AdditiveAlpha = optAdditiveAlphaBox.IsChecked == true;
            config.ShaderFamilyMap = optShaderFamilyBox.IsChecked == true;
            config.MeshContentHash = optMeshContentHashBox.IsChecked == true;
            config.MeshBufferMode = optMeshBufferModeBox.SelectedItem?.ToString() ?? "subdata";
            config.RenderThread = optRenderThreadBox.IsChecked == true;
            config.NormalizeOptimizations();
            optBc7EncodeBox.IsChecked = config.Bc7AtlasEncode;
            optAtlasCompressionBox.IsChecked = config.AtlasCompression;
            RefreshOptimizationDependencies();
        }
        config.Save();
        gameDirBox.Text = game;
        modsDirBox.Text = string.IsNullOrWhiteSpace(mods) ? LauncherPaths.DefaultModsDir(game) : mods;
        settingsStatusText.Text = "Ajustes guardados.";
        AppendLog("[launcher] ajustes guardados");
        RefreshAllStatus();
        RefreshSteamCmdStatus();
    }
}
