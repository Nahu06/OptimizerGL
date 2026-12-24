namespace Waylith.Profiling
{
    public unsafe static class ProfilerPathTable
    {
        public static global::Waylith.Profiling.ProfilerPathTable.Entry[] get_Entries() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.ProfilerPathTable.get_Entries"); return default; }
        public static global::System.Int32 get_Count() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.ProfilerPathTable.get_Count"); return default; }
        public unsafe struct Entry
        {
            public global::System.Int32 parentPathId;
            public global::Waylith.Profiling.ProfilerLabelId labelId;
            public global::System.Int32 foldedPathId;
            public global::System.Int32 firstChild;
            public global::System.Int32 nextSibling;
        }
    }
}
