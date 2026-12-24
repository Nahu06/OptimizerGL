namespace Unity.Jobs.LowLevel.Unsafe
{
    public static class JobsUtility
    {
        public static int ThreadIndexCount => Math.Max(1, Environment.ProcessorCount);
        public static int JobWorkerCount => Math.Max(1, Environment.ProcessorCount - 1);
    }
}
