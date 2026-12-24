namespace Waylith.Windowing
{
    public enum Backend : int
    {
        Auto = 0,
        Win32 = 1,
        MacOS = 2,
        Wayland = 3,
        X11 = 4,
        Headless = 5,
        Offscreen = 6,
        Android = 7,
        IOS = 8
    }
}
