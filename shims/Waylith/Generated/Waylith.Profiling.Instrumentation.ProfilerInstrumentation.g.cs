namespace Waylith.Profiling.Instrumentation
{
    public unsafe static class ProfilerInstrumentation
    {
        public static global::System.Boolean IsSupported;
        private static global::System.String[] excludedAssemblies = global::System.Array.Empty<global::System.String>();
        public static void set_ExcludedAssemblies(global::System.String[] value) { excludedAssemblies = value ?? global::System.Array.Empty<global::System.String>(); }
        public static void SetTargets(global::System.Collections.Generic.IEnumerable<global::System.String> patterns) { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.Instrumentation.ProfilerInstrumentation.SetTargets"); }
        public static global::System.Collections.Generic.IReadOnlyList<global::System.String> get_Targets() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.Instrumentation.ProfilerInstrumentation.get_Targets"); return default; }
        public static void SetEnabled(global::System.Boolean value) { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.Instrumentation.ProfilerInstrumentation.SetEnabled"); }
        public static global::System.Boolean get_IsEnabled() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.Instrumentation.ProfilerInstrumentation.get_IsEnabled"); return default; }
        public static global::System.Int32 get_MutedMethodCount() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.Instrumentation.ProfilerInstrumentation.get_MutedMethodCount"); return default; }
        public static global::System.Int32 get_MatchedMethodCount() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.Instrumentation.ProfilerInstrumentation.get_MatchedMethodCount"); return default; }
        public static global::System.Int32 get_InstrumentedMethodCount() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.Instrumentation.ProfilerInstrumentation.get_InstrumentedMethodCount"); return default; }
        public static global::System.Int32[] CountMatches(global::System.Collections.Generic.IReadOnlyList<global::System.String> patterns, out global::System.Int32 total) { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.Instrumentation.ProfilerInstrumentation.CountMatches"); total = default; return default; }
    }
}
