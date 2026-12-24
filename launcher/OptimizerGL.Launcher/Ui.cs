using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;

namespace OptimizerGL.Launcher;

public static class Ui
{
    public const string BackgroundHex = "#0F141A";
    public const string CardHex = "#171E27";
    public const string CardAltHex = "#1C2530";
    public const string BorderHex = "#2B3644";
    public const string TextHex = "#E6EDF3";
    public const string MutedHex = "#9DA7B3";
    public const string AccentHex = "#2F81F7";
    public const string SuccessHex = "#3FB950";
    public const string WarningHex = "#D29922";
    public const string DangerHex = "#F85149";
    public const string GrayHex = "#8B949E";

    public static IBrush Brush(string hex)
    {
        return new SolidColorBrush(Color.Parse(hex));
    }

    public static TextBlock Text(string text, double size = 14, string colorHex = TextHex, bool bold = false)
    {
        return new TextBlock
        {
            Text = text ?? "",
            FontSize = size,
            Foreground = Brush(colorHex),
            FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal,
            TextWrapping = TextWrapping.Wrap
        };
    }

    public static TextBlock Heading(string text)
    {
        return Text(text, 22, TextHex, true);
    }

    public static TextBlock Muted(string text, double size = 13)
    {
        return Text(text, size, MutedHex);
    }

    public static Ellipse Dot(string colorHex, double size = 11)
    {
        return new Ellipse
        {
            Width = size,
            Height = size,
            Fill = Brush(colorHex),
            VerticalAlignment = VerticalAlignment.Center
        };
    }

    public static Border Card(Control child, string backgroundHex = CardHex)
    {
        return new Border
        {
            Background = Brush(backgroundHex),
            BorderBrush = Brush(BorderHex),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(14),
            Child = child
        };
    }

    public static StackPanel Row(double spacing, params Control[] children)
    {
        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = spacing,
            VerticalAlignment = VerticalAlignment.Center
        };
        foreach (Control child in children)
        {
            panel.Children.Add(child);
        }
        return panel;
    }

    public static Button Button(string text, bool accent = false)
    {
        var button = new Button
        {
            Content = text,
            Padding = new Thickness(14, 7),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        if (accent)
        {
            button.Background = Brush(AccentHex);
            button.Foreground = Brush("#FFFFFF");
        }
        return button;
    }
}
