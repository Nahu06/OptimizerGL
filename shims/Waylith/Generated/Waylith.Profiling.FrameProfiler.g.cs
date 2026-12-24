namespace Waylith.Profiling
{
    public unsafe static class FrameProfiler
    {
        public static global::System.Boolean AllocationTrackingSupported;
        public static global::System.Boolean RuntimePausesSupported;
        public static global::System.Boolean get_AllocationTracking() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.FrameProfiler.get_AllocationTracking"); return default; }
        public static global::System.String GetLabel(global::Waylith.Profiling.ProfilerLabelId id) { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.FrameProfiler.GetLabel"); return default; }
        public static void CollectChunks(global::Waylith.Profiling.FrameProfiler.FrameSnapshot frame, global::System.Int32 threadId, global::System.Int64 startNs, global::System.Int64 endNs, global::System.Collections.Generic.List<global::Waylith.Profiling.ZoneChunk> into) { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.FrameProfiler.CollectChunks"); }
        public static global::Waylith.Profiling.ProfilerLabelId get_RootLabelId() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.FrameProfiler.get_RootLabelId"); return default; }
        public static global::Waylith.Profiling.ProfilerLabelId PathLabel(global::System.Int32 pathId) { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.FrameProfiler.PathLabel"); return default; }
        public static global::Waylith.Profiling.ProfilerLabelId GetPauseLabelId(global::Waylith.Profiling.RuntimePauseReason reason, global::System.Int32 condemnedGeneration) { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.FrameProfiler.GetPauseLabelId"); return default; }
        public static global::Waylith.Profiling.FrameProfiler.CaptureGap GetCaptureGap(global::System.Int32 index) { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.FrameProfiler.GetCaptureGap"); return default; }
        public static global::System.Int32 get_CaptureGapCount() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.FrameProfiler.get_CaptureGapCount"); return default; }
        public static global::System.String DescribePause(global::Waylith.Profiling.RuntimePauseReason reason, global::System.Int32 condemnedGeneration) { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.FrameProfiler.DescribePause"); return default; }
        public static global::System.Int32 get_SpikeCount() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.FrameProfiler.get_SpikeCount"); return default; }
        public static global::System.Int32 get_HistoryCount() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.FrameProfiler.get_HistoryCount"); return default; }
        public static global::System.Boolean TryGetSpikeSnapshot(global::System.Int32 newestOffset, out global::Waylith.Profiling.FrameProfiler.FrameSnapshot snapshot) { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.FrameProfiler.TryGetSpikeSnapshot"); snapshot = default; return default; }
        public static global::System.Boolean TryGetHistorySnapshot(global::System.Int32 newestOffset, out global::Waylith.Profiling.FrameProfiler.FrameSnapshot snapshot) { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.FrameProfiler.TryGetHistorySnapshot"); snapshot = default; return default; }
        public static global::System.Int32 get_HistoryCapacity() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.FrameProfiler.get_HistoryCapacity"); return default; }
        public static global::System.Int32 get_CompletedFrameCount() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.FrameProfiler.get_CompletedFrameCount"); return default; }
        public static global::System.Boolean IsPauseLabel(global::Waylith.Profiling.ProfilerLabelId id) { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.FrameProfiler.IsPauseLabel"); return default; }
        public static void SetHistoryCapacity(global::System.Int32 capacity) { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.FrameProfiler.SetHistoryCapacity"); }
        public static void SetAllocationTracking(global::System.Boolean value) { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.FrameProfiler.SetAllocationTracking"); }
        public static void SetMainThreadOnly(global::System.Boolean value) { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.FrameProfiler.SetMainThreadOnly"); }
        public static global::System.Boolean get_MainThreadOnly() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.FrameProfiler.get_MainThreadOnly"); return default; }
        public static void set_IgnoreThrottle(global::System.Boolean value) { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.FrameProfiler.set_IgnoreThrottle"); }
        public static void set_AutoMuteTrivialLabels(global::System.Boolean value) { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.FrameProfiler.set_AutoMuteTrivialLabels"); }
        public static void SetEnabled(global::System.Boolean value) { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.FrameProfiler.SetEnabled"); }
        public static global::System.Boolean get_Paused() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.FrameProfiler.get_Paused"); return default; }
        public static global::Waylith.Profiling.FrameProfiler.ReadScope BeginRead() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.FrameProfiler.BeginRead"); return default; }
        public static void SetPaused(global::System.Boolean value) { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.FrameProfiler.SetPaused"); }
        public static void ClearSpikes() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.FrameProfiler.ClearSpikes"); }
        public static void ClearHistory() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.FrameProfiler.ClearHistory"); }
        public static void ClearMutedLabels() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.FrameProfiler.ClearMutedLabels"); }
        public static void CollectTimelines(global::System.Collections.Generic.List<global::Waylith.Profiling.ThreadTimeline> into) { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.FrameProfiler.CollectTimelines"); }
        public static global::System.Boolean HasChunks(global::Waylith.Profiling.ThreadTimeline timeline, global::System.Int64 startNs, global::System.Int64 endNs) { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.FrameProfiler.HasChunks"); return default; }
        public static global::System.Boolean HasChunks(global::Waylith.Profiling.FrameProfiler.FrameSnapshot frame, global::System.Int32 threadId, global::System.Int64 startNs, global::System.Int64 endNs) { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.FrameProfiler.HasChunks"); return default; }
        public static global::System.Single get_ScopeOverheadNanoseconds() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.FrameProfiler.get_ScopeOverheadNanoseconds"); return default; }
        public static global::System.Single get_TimerResolutionNanoseconds() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.FrameProfiler.get_TimerResolutionNanoseconds"); return default; }
        public unsafe struct PauseSpan
        {
            public global::System.Int32 startMicroseconds;
            public global::System.Int32 suspendedMicroseconds;
            public global::System.Int32 endMicroseconds;
            public global::Waylith.Profiling.RuntimePauseReason reason;
            public global::System.Int32 condemnedGeneration;
            public global::System.Int32 triggeringThreadId;
            public global::System.Int64 promotedBytes;
            public global::System.Int64 collectedBytes;
        }
        public unsafe struct TypeAllocStat
        {
            public global::System.Type type;
            public global::Waylith.Profiling.ProfilerLabelId labelId;
            public global::System.Int32 threadId;
            public global::System.Int32 count;
            public global::System.Int64 bytes;
        }
        public unsafe struct ThreadSection
        {
            public global::System.Int32 threadId;
            public global::Waylith.Profiling.ProfilerLabelId nameLabelId;
            public global::System.Int32 recordedScopes;
            public global::System.Int64 busyNanoseconds;
            public global::System.Int64 startNanoseconds;
            public global::System.Int64 endNanoseconds;
            public global::System.Int32 firstPathEntry;
            public global::System.Int32 pathEntryCount;
        }
        public unsafe struct NodeAllocStat
        {
            public global::System.Int32 totalBytes;
            public global::System.Int32 selfBytes;
            public global::System.Int32 count;
        }
        public unsafe struct PathEntry
        {
            public global::System.Int32 pathId;
            public global::System.Single totalMicroseconds;
            public global::System.Single selfMicroseconds;
            public global::System.Int32 calls;
            public global::System.Int32 allocBytes;
            public global::System.Int32 selfAllocBytes;
        }
        public unsafe sealed class FrameSnapshot
        {
            public global::Waylith.Profiling.FrameProfiler.PauseSpan[] pauses;
            public global::Waylith.Profiling.FrameProfiler.TypeAllocStat[] topAllocTypes;
            public global::Waylith.Profiling.FrameProfiler.ThreadSection[] sections;
            public global::Waylith.Profiling.FrameProfiler.PathEntry[] pathEntries;
            public global::System.Int32 pathEntryCount;
            public global::System.Int32 sectionCount;
            public global::System.Int32 topAllocTypeCount;
            public global::System.Int32 pauseCount;
            public global::System.Single pauseMs;
            public global::System.Boolean valid;
            public global::System.Boolean isSpike;
            public global::System.Int32 captureOrdinal;
            public global::System.Int32 frameIndex;
            public global::System.Int64 beginTimeNanoseconds;
            public global::System.Int64 endTimeNanoseconds;
            public global::System.Int64 boundaryTimeNanoseconds;
            public global::System.Int32 publishedNodeCount;
            public global::System.Int32 tickStart;
            public global::System.Int32 tickEnd;
            public global::System.Int32 tickDelta;
            public global::System.Int32 overflowedScopes;
            public global::System.Int32 recordedScopes;
            public global::System.Int32 unbalancedEnds;
            public global::System.Int64 droppedEvents;
            public global::System.Single totalMs;
            public global::System.Int64 allocatedBytes;
            public global::System.Int64 mainThreadAllocatedBytes;
            public global::System.Int64 mainThreadTrackedAllocBytes;
            public global::System.Int64 trackedAllocBytes;
            public global::System.Int32 allocatedObjectCount;
            public global::System.Int32 allocOverflowCount;
            public global::System.Int64 allocOverflowBytes;
            public global::System.Boolean allocationTracked;
            public global::System.Int32 gen0Collections;
            public global::System.Int32 gen1Collections;
            public global::System.Int32 gen2Collections;
            public global::System.Int64 promotedBytes;
            public FrameSnapshot() { }
            public void Release() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.FrameProfiler/FrameSnapshot.Release"); }
            public void Retain() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.FrameProfiler/FrameSnapshot.Retain"); }
            public global::System.Int64 get_nodesEndNanoseconds() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.FrameProfiler/FrameSnapshot.get_nodesEndNanoseconds"); return default; }
            public global::System.Int64 get_DisplayAllocBytes() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.FrameProfiler/FrameSnapshot.get_DisplayAllocBytes"); return default; }
            public void RetainZones() { global::RimWorld.Engine.Missing.Method("Waylith.Profiling.FrameProfiler/FrameSnapshot.RetainZones"); }
        }
        public unsafe struct CaptureGap
        {
            public global::System.Int64 beginTimeNanoseconds;
            public global::System.Int64 endTimeNanoseconds;
        }
        public unsafe struct ReadScope
        {
        }
    }
}
