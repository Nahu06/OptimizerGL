namespace Waylith.Logging
{
    public unsafe static class VerboseLog
    {
        public static global::Brutal.Logging.LogCategory Category;
        public static void Log(global::System.String message) { global::RimWorld.Engine.Engine.Log?.Message(message); }
    }
}
