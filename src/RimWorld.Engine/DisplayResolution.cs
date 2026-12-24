namespace RimWorld.Engine;

public readonly record struct DisplayResolution(int Width, int Height, int RefreshRate);

public enum DisplayWindowMode
{
    Windowed,
    Fullscreen,
    Maximized
}
