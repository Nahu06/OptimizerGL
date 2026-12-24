namespace Waylith.Profiling
{
    public unsafe sealed class ProfilerWindowResult
    {
        public global::Waylith.Profiling.ProfilerWindowRequest request;
        public global::System.Int32 newestOrdinal;
        public global::System.Int32 oldestOrdinal;
        public global::Waylith.Profiling.PathAccumulator[] byPathId;
        public global::System.Int32[] touchedPathIds;
        public global::System.Int32 touchedCount;
        public global::System.Boolean hasBaseline;
        public global::System.Single[] baselineTotalByPathId;
        public global::System.Single[] baselineSelfByPathId;
        public ProfilerWindowResult() { }
        public global::System.Int32 get_FramesIncluded() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.ProfilerWindowResult.get_FramesIncluded"); return default; }
        public global::System.Boolean IsListed(global::System.Int32 pathId) { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.ProfilerWindowResult.IsListed"); return default; }
    }
}
