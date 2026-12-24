namespace Waylith.Profiling
{
    public unsafe sealed class ZoneChunk
    {
        public global::System.Int64 baseNs;
        public global::Waylith.Profiling.ZoneNode[] nodes;
        public global::Waylith.Profiling.FrameProfiler.NodeAllocStat[] allocStats;
        public global::System.Int32 count;
        public global::System.Int64 endNs;
        public ZoneChunk() { }
        public global::System.Int32 get_Count() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.ZoneChunk.get_Count"); return default; }
    }
}
