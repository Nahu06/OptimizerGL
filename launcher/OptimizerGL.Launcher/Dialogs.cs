using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace OptimizerGL.Launcher;

public enum UpdateDecision
{
    Update,
    Ignore,
    Later
}

public static class Dialogs
{
    public static async Task<bool> ConfirmAsync(Window owner, string title, string message, string acceptText = "Aceptar", string cancelText = "Cancelar")
    {
        bool accepted = false;
        var dialog = new Window
        {
            Title = title,
            Width = 500,
            Height = 230,
            MinWidth = 420,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = Ui.Brush(Ui.BackgroundHex)
        };
        var messageBlock = new TextBlock
        {
            Text = message,
            TextWrapping = TextWrapping.Wrap,
            Foreground = Ui.Brush(Ui.TextHex),
            FontSize = 14
        };
        var acceptButton = Ui.Button(acceptText, true);
        var cancelButton = Ui.Button(cancelText);
        acceptButton.Click += (_, _) =>
        {
            accepted = true;
            dialog.Close();
        };
        cancelButton.Click += (_, _) => dialog.Close();
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        buttons.Children.Add(cancelButton);
        buttons.Children.Add(acceptButton);
        var panel = new StackPanel
        {
            Margin = new Avalonia.Thickness(20),
            Spacing = 18
        };
        panel.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 18,
            FontWeight = FontWeight.SemiBold,
            Foreground = Ui.Brush(Ui.TextHex),
            TextWrapping = TextWrapping.Wrap
        });
        panel.Children.Add(messageBlock);
        panel.Children.Add(buttons);
        dialog.Content = panel;
        await dialog.ShowDialog(owner);
        return accepted;
    }

    public static async Task<UpdateDecision> AskUpdateAsync(Window owner, string title, string message, string details, string updateText = "Actualizar", string ignoreText = "Ignorar", string laterText = "Más tarde")
    {
        UpdateDecision decision = UpdateDecision.Later;
        var dialog = new Window
        {
            Title = title,
            Width = 600,
            Height = 430,
            MinWidth = 480,
            MinHeight = 360,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = Ui.Brush(Ui.BackgroundHex)
        };
        var panel = new StackPanel
        {
            Margin = new Avalonia.Thickness(20),
            Spacing = 14
        };
        panel.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 18,
            FontWeight = FontWeight.SemiBold,
            Foreground = Ui.Brush(Ui.TextHex),
            TextWrapping = TextWrapping.Wrap
        });
        panel.Children.Add(new TextBlock
        {
            Text = message,
            TextWrapping = TextWrapping.Wrap,
            Foreground = Ui.Brush(Ui.TextHex),
            FontSize = 14
        });
        if (!string.IsNullOrWhiteSpace(details))
        {
            var detailsBox = new TextBlock
            {
                Text = details,
                TextWrapping = TextWrapping.Wrap,
                Foreground = Ui.Brush(Ui.MutedHex),
                FontSize = 13
            };
            panel.Children.Add(new ScrollViewer
            {
                Content = detailsBox,
                MaxHeight = 170,
                VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto
            });
        }
        var laterButton = Ui.Button(laterText);
        var ignoreButton = Ui.Button(ignoreText);
        var updateButton = Ui.Button(updateText, true);
        laterButton.Click += (_, _) =>
        {
            decision = UpdateDecision.Later;
            dialog.Close();
        };
        ignoreButton.Click += (_, _) =>
        {
            decision = UpdateDecision.Ignore;
            dialog.Close();
        };
        updateButton.Click += (_, _) =>
        {
            decision = UpdateDecision.Update;
            dialog.Close();
        };
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        buttons.Children.Add(laterButton);
        buttons.Children.Add(ignoreButton);
        buttons.Children.Add(updateButton);
        panel.Children.Add(buttons);
        dialog.Content = panel;
        await dialog.ShowDialog(owner);
        return decision;
    }
}
