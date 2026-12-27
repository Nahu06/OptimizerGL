namespace Unity.Jobs.LowLevel.Unsafe
{
    public static class JobsUtility
    {
        public static int ThreadIndexCount => global::Unity.Jobs.JobDispatcher.WorkerBudget + 1;
        public static int JobWorkerCount => global::Unity.Jobs.JobDispatcher.WorkerBudget;
    }
}
