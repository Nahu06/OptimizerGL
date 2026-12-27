namespace UnityEngine.Jobs
{
    public unsafe static class IJobParallelForTransformExtensions
    {
        public static global::Unity.Jobs.JobHandle Schedule<M0>(M0 jobData, TransformAccessArray transforms, global::Unity.Jobs.JobHandle dependsOn)
            where M0 : struct, IJobParallelForTransform
        {
            return TransformJobRuntime.Schedule(jobData, transforms, dependsOn);
        }

        public static void EarlyJobInit<M0>()
            where M0 : struct, IJobParallelForTransform
        {
        }
    }
}
