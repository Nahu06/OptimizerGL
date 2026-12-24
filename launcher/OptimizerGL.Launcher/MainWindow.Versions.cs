using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace OptimizerGL.Launcher;

public sealed partial class MainWindow
{
    private Control BuildVersionsTab()
    {
        var panel = new StackPanel
        {
            Margin = new Thickness(20),
            Spacing = 14
        };
        panel.Children.Add(Ui.Heading("Versiones"));
        panel.Children.Add(Ui.Muted("Historial de compatibilidad de versiones de RimWorld con OptimizerGL."));
        var legend = Ui.Row(18,
            Ui.Row(6, Ui.Dot(VersionStatus.ColorFor(VersionStatus.Verified), 10), Ui.Muted("Verde: verificada / jugable", 12)),
            Ui.Row(6, Ui.Dot(VersionStatus.ColorFor(VersionStatus.Untested), 10), Ui.Muted("Amarillo: nueva / sin probar", 12)),
            Ui.Row(6, Ui.Dot(VersionStatus.ColorFor(VersionStatus.Incompatible), 10), Ui.Muted("Rojo: no compatible", 12)),
            Ui.Row(6, Ui.Dot(VersionStatus.ColorFor(VersionStatus.InDevelopment), 10), Ui.Muted("Gris: en desarrollo", 12)));
        panel.Children.Add(Ui.Card(legend, Ui.CardAltHex));

        var summaryCard = new StackPanel { Spacing = 8 };
        summaryCard.Children.Add(Ui.Text("Tu copia detectada", 16, Ui.TextHex, true));
        versionsSummaryDot = Ui.Dot(Ui.GrayHex);
        versionsSummaryText = Ui.Text("Sin copia seleccionada", 14, Ui.TextHex, true);
        summaryCard.Children.Add(Ui.Row(8, versionsSummaryDot, versionsSummaryText));
        versionsSummaryNotes = Ui.Muted("");
        summaryCard.Children.Add(versionsSummaryNotes);
        panel.Children.Add(Ui.Card(summaryCard));

        panel.Children.Add(Ui.Text("Historial", 16, Ui.TextHex, true));
        versionsListPanel = new StackPanel { Spacing = 8 };
        panel.Children.Add(versionsListPanel);
        panel.Children.Add(Ui.Muted("Solo la versión con punto verde está verificada y es aceptada por el extractor y el motor. Las build nuevas de la línea 1.7 aparecen en amarillo hasta probarlas; las incompatibles en rojo y las futuras/en desarrollo en gris.", 12));
        return new ScrollViewer { Content = panel };
    }

    private void RefreshVersions()
    {
        if (versionsListPanel is null)
        {
            return;
        }
        string version = currentStatus?.Version ?? "";
        VersionDisplay selected = VersionCatalog.Classify(version);
        bool hasVersion = !string.IsNullOrWhiteSpace(version);
        versionsSummaryDot.Fill = Ui.Brush(hasVersion ? selected.ColorHex : Ui.GrayHex);
        versionsSummaryText.Text = hasVersion ? $"{selected.Version} — {selected.Label}" : "Sin versión detectada — elegí la carpeta de RimWorld";
        string summaryNotes = hasVersion ? selected.Notes : "Seleccioná tu copia de RimWorld en Inicio o Ajustes para ver su estado de compatibilidad.";
        if (currentStatus?.FingerprintCheckDisabled != true)
        {
            if (!string.IsNullOrWhiteSpace(currentStatus?.Fingerprint))
            {
                summaryNotes += $"\nHuella de tu copia: {currentStatus.Fingerprint}";
                if (currentStatus.FingerprintCataloged)
                {
                    summaryNotes += $" ({currentStatus.MatchedConfiguration})";
                }
                else if (!currentStatus.CompatibilityOk)
                {
                    summaryNotes += $" · {currentStatus.CompatibilityCode}: {currentStatus.AssetsMessage}";
                }
            }
            else if (!string.IsNullOrWhiteSpace(currentStatus?.AssetsMessage))
            {
                summaryNotes += $"\n{currentStatus.AssetsMessage}";
            }
        }
        versionsSummaryNotes.Text = summaryNotes;
        versionsListPanel.Children.Clear();
        AddVersionRow("Tu copia", selected, true);
        foreach (VersionEntry entry in VersionCatalog.Entries)
        {
            VersionDisplay display = new()
            {
                Version = entry.Version,
                Status = entry.Status,
                Label = entry.Label,
                Notes = entry.Notes,
                Fingerprint = entry.Fingerprint ?? "",
                ColorHex = VersionStatus.ColorFor(entry.Status)
            };
            AddVersionRow(entry.Version, display, false);
        }
    }

    private void AddVersionRow(string title, VersionDisplay display, bool detected)
    {
        var content = new StackPanel { Spacing = 4 };
        var header = Ui.Row(10,
            Ui.Dot(display.ColorHex),
            Ui.Text(title, 14, Ui.TextHex, true),
            Ui.Text(display.Label, 12, display.ColorHex, true));
        content.Children.Add(header);
        string details = detected && !string.IsNullOrWhiteSpace(display.Version)
            ? $"{display.Version} · {display.Notes}"
            : display.Notes;
        if (!string.IsNullOrWhiteSpace(display.Fingerprint))
        {
            details += $" · Huella: {display.Fingerprint}";
        }
        content.Children.Add(Ui.Muted(details, 12));
        versionsListPanel.Children.Add(Ui.Card(content, detected ? Ui.CardAltHex : Ui.CardHex));
    }
}
