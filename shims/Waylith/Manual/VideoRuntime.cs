namespace Waylith
{
    public struct MonitorInfo
    {
        public string Id { get; set; }
        public string Name { get; set; }
    }

    public static class EngineWindow
    {
        private static readonly MonitorInfo[] monitors =
        {
            new MonitorInfo { Id = "0", Name = "Primary" }
        };

        public static void SetPreferredMonitor(string id)
        {
        }

        public static void SetResolution(int width, int height)
        {
            if (width > 0 && height > 0)
            {
                RimWorld.Engine.Engine.ScreenWidth = width;
                RimWorld.Engine.Engine.ScreenHeight = height;
            }
        }

        // rev1065 distinguish logical and physical sizes in this overload.  The
        // headless backend has no window or DPI transform yet; keep the same
        // screen-size contract and implement the window transform in phase 5.
        public static void SetResolution(int width, int height, bool inPixels)
        {
            SetResolution(width, height);
        }

        public static int TargetFrameRate => RimWorld.Engine.Engine.TargetFrameRate;

        public static MonitorInfo[] Monitors => monitors;
    }
}

namespace Waylith.Graphics
{
    public sealed class GpuDescription
    {
        public string Name { get; set; } = "OpenGL";
        public bool IsActive { get; set; } = true;
        public string Uuid { get; set; } = "00000000-0000-0000-0000-000000000000";
        public bool Usable { get; set; } = true;
        public bool IsAutomaticChoice { get; set; } = true;
    }

    public sealed class GraphicsDevice
    {
        private static readonly IReadOnlyList<GpuDescription> gpus = new[]
        {
            new GpuDescription()
        };

        public static IReadOnlyList<GpuDescription> EnumeratedGpus => gpus;
    }
}
