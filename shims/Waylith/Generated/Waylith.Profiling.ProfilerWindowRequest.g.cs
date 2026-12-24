namespace Waylith.Profiling
{
    public unsafe sealed class ProfilerWindowRequest
    {
        public global::System.Boolean spikes;
        public global::System.Boolean followNewest;
        public global::System.Int32 newestOrdinal;
        public global::System.Int32 oldestOrdinal;
        public global::System.Int64 clipStartNs;
        public global::System.Int64 clipEndNs;
        public global::System.Int32[] selectedThreadIds;
        public global::System.Boolean foldRecursion;
        public global::Waylith.Profiling.FrameProfiler.FrameSnapshot fallbackSnapshot;
        public ProfilerWindowRequest() { }
        public global::System.Boolean SameWindowAs(global::Waylith.Profiling.ProfilerWindowRequest other) { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.ProfilerWindowRequest.SameWindowAs"); return default; }
        public global::Waylith.Profiling.ProfilerWindowRequest Clone() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.ProfilerWindowRequest.Clone"); return default; }
    }
}
