namespace Waylith.Profiling
{
    public enum RuntimePauseReason : int
    {
        Other = 0,
        GC = 1,
        AppDomainShutdown = 2,
        ReJit = 3,
        Shutdown = 4,
        Debugger = 5,
        GCPrep = 6,
        DebuggerSweep = 7,
        Profiler = 8
    }
}
