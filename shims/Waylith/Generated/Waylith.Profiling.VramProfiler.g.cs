namespace Waylith.Profiling
{
    public unsafe static class VramProfiler
    {
        public static global::System.String FormatBytes(global::System.Int64 bytes) { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.VramProfiler.FormatBytes"); return default; }
        public static global::System.Boolean get_HasBaseline() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.VramProfiler.get_HasBaseline"); return default; }
        public static void CaptureBaseline() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.VramProfiler.CaptureBaseline"); }
        public static void ClearBaseline() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.VramProfiler.ClearBaseline"); }
        public static void Capture(global::System.Boolean sortByDeltaMagnitude) { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.VramProfiler.Capture"); }
        public static global::Waylith.Profiling.VramProfiler.Node get_Root() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.VramProfiler.get_Root"); return default; }
        public static void CollectIndividuals(global::System.String label, global::System.Boolean sortByDeltaMagnitude, global::System.Collections.Generic.List<global::Waylith.Profiling.VramProfiler.IndividualAllocation> into) { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.VramProfiler.CollectIndividuals"); }
        public unsafe sealed class Node
        {
            public global::System.Collections.Generic.List<global::Waylith.Profiling.VramProfiler.Node> Children;
            public Node() { }
            public global::System.String get_FullPath() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.VramProfiler/Node.get_FullPath"); return default; }
            public global::System.String get_Segment() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.VramProfiler/Node.get_Segment"); return default; }
            public global::System.Int64 get_TotalBytes() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.VramProfiler/Node.get_TotalBytes"); return default; }
            public global::System.Boolean get_HasChildren() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.VramProfiler/Node.get_HasChildren"); return default; }
            public global::System.Int64 get_DirectBytes() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.VramProfiler/Node.get_DirectBytes"); return default; }
            public global::System.Int64 get_DirectBaselineBytes() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.VramProfiler/Node.get_DirectBaselineBytes"); return default; }
            public global::System.Int64 get_DirectCount() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.VramProfiler/Node.get_DirectCount"); return default; }
            public global::System.Int64 get_DirectDeltaBytes() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.VramProfiler/Node.get_DirectDeltaBytes"); return default; }
            public global::System.Int64 get_DeltaBytes() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.VramProfiler/Node.get_DeltaBytes"); return default; }
            public global::System.Int64 get_TotalCount() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.VramProfiler/Node.get_TotalCount"); return default; }
            public global::System.String get_SoleDetail() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.VramProfiler/Node.get_SoleDetail"); return default; }
        }
        public unsafe struct IndividualAllocation
        {
            public global::System.Boolean get_Freed() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.VramProfiler/IndividualAllocation.get_Freed"); return default; }
            public global::System.String get_Name() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.VramProfiler/IndividualAllocation.get_Name"); return default; }
            public global::System.Int64 get_Bytes() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.VramProfiler/IndividualAllocation.get_Bytes"); return default; }
            public global::System.Int64 get_DeltaBytes() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.VramProfiler/IndividualAllocation.get_DeltaBytes"); return default; }
            public global::System.String get_Detail() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.VramProfiler/IndividualAllocation.get_Detail"); return default; }
        }
    }
}
