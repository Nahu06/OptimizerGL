namespace Waylith
{
    public class EngineApplication
    {
        private static readonly EngineApplication instance = new EngineApplication();

        public static EngineApplication Instance => instance;

        public bool Headless => false;

        public string FrameRateCapDescription => "";

        public Rendering.FrameRenderer FrameRenderer => null;

        public Windowing.IWindow Window => null;

        public Windowing.IPlatform WindowSystem => null;

        public event System.Action<EngineApplication> PrePollEvents
        {
            add
            {
            }
            remove
            {
            }
        }
    }
}
