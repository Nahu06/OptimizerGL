using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace OptimizerGL.Launcher;

public sealed partial class MainWindow
{
    private Control BuildLogTab()
    {
        var panel = new DockPanel { Margin = new Thickness(20) };
        var header = new StackPanel { Spacing = 8 };
        header.Children.Add(Ui.Heading("Registro"));
        header.Children.Add(Ui.Muted("Actividad del launcher, extracción y descargas de mods."));
        clearLogButton = Ui.Button("Limpiar");
        clearLogButton.Click += (_, _) =>
        {
            logLines.Clear();
            logBox.Text = "";
        };
        header.Children.Add(clearLogButton);
        DockPanel.SetDock(header, Dock.Top);
        panel.Children.Add(header);
        logBox = new TextBox
        {
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            FontFamily = new FontFamily("monospace"),
            Margin = new Thickness(0, 12, 0, 0)
        };
        panel.Children.Add(logBox);
        return panel;
    }
}
