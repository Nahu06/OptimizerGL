namespace UnityEngine.Jobs
{
    internal static class TransformJobRuntime
    {
        internal static global::Unity.Jobs.JobHandle Schedule<M0>(M0 jobData, TransformAccessArray transforms, global::Unity.Jobs.JobHandle dependsOn)
            where M0 : struct, IJobParallelForTransform
        {
            // Reutiliza el chunking y el modo inline/async del dispatcher. El
            // adaptador conserva el array por referencia y no ejecuta jobs
            // ficticios cuando la API no está implementada.
            var adapter = new TransformJobAdapter<M0>(jobData, transforms);
            return global::Unity.Jobs.IJobParallelForExtensions.Schedule(
                adapter,
                transforms.length,
                1,
                dependsOn);
        }

        private struct TransformJobAdapter<M0> : global::Unity.Jobs.IJobParallelFor
            where M0 : struct, IJobParallelForTransform
        {
            private M0 jobData;
            private TransformAccessArray transforms;

            internal TransformJobAdapter(M0 jobData, TransformAccessArray transforms)
            {
                this.jobData = jobData;
                this.transforms = transforms;
            }

            public void Execute(int index)
            {
                jobData.Execute(index, transforms[index]);
            }
        }
    }
}
