namespace UnityEngine
{
    public interface ILogger : ILogHandler
    {
        bool logEnabled { get; set; }
    }

    public sealed class Logger : ILogger
    {
        public static readonly Logger Instance = new Logger();

        public bool logEnabled { get; set; } = true;

        public void Log(string tag, string message)
        {
            RimWorld.Engine.Engine.Log.Message(message);
        }

        public void LogWarning(string tag, string message)
        {
            RimWorld.Engine.Engine.Log.Warning(message);
        }

        public void LogError(string tag, string message)
        {
            RimWorld.Engine.Engine.Log.Error(message);
        }

        public void LogException(System.Exception exception)
        {
            RimWorld.Engine.Engine.Log.Exception(exception);
        }

        public void LogException(System.Exception exception, Object context)
        {
            RimWorld.Engine.Engine.Log.Exception(exception);
        }
    }

    public static class StackTraceUtility
    {
        public static string ExtractStackTrace()
        {
            return System.Environment.StackTrace;
        }
    }
}
