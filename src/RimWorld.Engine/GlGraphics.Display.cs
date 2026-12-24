using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;

namespace RimWorld.Engine;

public sealed partial class GlGraphics
{
    private DisplayResolution[] supportedResolutions = Array.Empty<DisplayResolution>();

    public bool IsFullscreen => window.WindowState == WindowState.Fullscreen;

    public IReadOnlyList<DisplayResolution> AvailableResolutions => supportedResolutions;

    private void InitializeSupportedResolutions()
    {
        MonitorInfo monitor = Monitors.GetPrimaryMonitor();
        supportedResolutions = monitor.SupportedVideoModes
            .Select(mode => new DisplayResolution(mode.Width, mode.Height, mode.RefreshRate))
            .Where(mode => mode.Width > 0 && mode.Height > 0)
            .Distinct()
            .OrderBy(mode => mode.Width)
            .ThenBy(mode => mode.Height)
            .ThenBy(mode => mode.RefreshRate)
            .ToArray();
    }

    public void SetResolution(int width, int height, DisplayWindowMode mode, int refreshRate = 0)
    {
        if (width <= 0 || height <= 0)
        {
            return;
        }

        switch (mode)
        {
            case DisplayWindowMode.Fullscreen:
                MonitorInfo monitor = Monitors.GetPrimaryMonitor();
                window.MakeFullscreen(monitor.Handle, width, height, refreshRate > 0 ? refreshRate : null);
                FullscreenEnabled = true;
                break;
            case DisplayWindowMode.Maximized:
                if (window.WindowState == WindowState.Fullscreen)
                {
                    window.WindowState = WindowState.Normal;
                }

                window.ClientSize = new Vector2i(width, height);
                window.WindowState = WindowState.Maximized;
                FullscreenEnabled = false;
                break;
            default:
                if (window.WindowState != WindowState.Normal)
                {
                    window.WindowState = WindowState.Normal;
                }

                window.ClientSize = new Vector2i(width, height);
                window.CenterWindow(new Vector2i(width, height));
                FullscreenEnabled = false;
                break;
        }

        Engine.ScreenWidth = width;
        Engine.ScreenHeight = height;
        Engine.Log.Message($"[display] mode={mode.ToString().ToLowerInvariant()}; requested={width}x{height}; refresh={(refreshRate > 0 ? refreshRate : 0)}; actual={Width}x{Height}");
    }
}
