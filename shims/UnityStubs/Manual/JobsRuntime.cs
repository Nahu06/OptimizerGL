using System.Collections.Concurrent;
using System.Threading.Tasks;
using RimWorld.Engine;

namespace Unity.Jobs
{
    public struct JobHandle
    {
        public void Complete()
        {
        }

        public static void ScheduleBatchedJobs()
        {
        }

        public bool Equals(JobHandle other)
        {
            return true;
        }

        public static void CompleteAll(Unity.Collections.NativeArray<JobHandle> jobs)
        {
        }
    }

    internal static class JobParallelExecutor
    {
        private static readonly ParallelOptions Options = new()
        {
            MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1)
        };

        public static void ExecuteFor<T>(T jobData, int arrayLength, int batchSize)
            where T : struct, IJobParallelFor
        {
            Parallel.ForEach(Partitioner.Create(0, arrayLength, batchSize), Options,
                () => jobData,
                (range, _, job) =>
                {
                    for (int index = range.Item1; index < range.Item2; index++)
                    {
                        job.Execute(index);
                    }

                    return job;
                },
                static _ => { });
        }

        public static void ExecuteParallel<T>(T jobData, int arrayLength, int batchSize)
            where T : struct, IJobFor
        {
            Parallel.ForEach(Partitioner.Create(0, arrayLength, batchSize), Options,
                () => jobData,
                (range, _, job) =>
                {
                    for (int index = range.Item1; index < range.Item2; index++)
                    {
                        job.Execute(index);
                    }

                    return job;
                },
                static _ => { });
        }
    }

    public static class IJobExtensions
    {
        public static JobHandle Schedule<T>(T jobData, JobHandle dependsOn)
            where T : struct, IJob
        {
            long timer = PerformanceDiagnostics.BeginTimedOperation();
            jobData.Execute();
            PerformanceDiagnostics.RecordJobs(1, timer);
            return default;
        }

        public static void Run<T>(T jobData)
            where T : struct, IJob
        {
            long timer = PerformanceDiagnostics.BeginTimedOperation();
            jobData.Execute();
            PerformanceDiagnostics.RecordJobs(1, timer);
        }

        public static void EarlyJobInit<T>()
        {
        }
    }

    public static class IJobParallelForExtensions
    {
        private const int ParallelThreshold = 128;

        public static JobHandle Schedule<T>(T jobData, int arrayLength, int innerloopBatchCount, JobHandle dependsOn)
            where T : struct, IJobParallelFor
        {
            long timer = PerformanceDiagnostics.BeginTimedOperation();
            if (arrayLength > 0)
            {
                if (arrayLength >= ParallelThreshold && Environment.ProcessorCount > 1)
                {
                    JobParallelExecutor.ExecuteFor(jobData, arrayLength, Math.Clamp(innerloopBatchCount, 1, arrayLength));
                }
                else
                {
                    for (int index = 0; index < arrayLength; index++)
                    {
                        jobData.Execute(index);
                    }
                }
            }

            PerformanceDiagnostics.RecordJobs(arrayLength, timer);
            return default;
        }

        public static void Run<T>(T jobData, int arrayLength)
            where T : struct, IJobParallelFor
        {
            long timer = PerformanceDiagnostics.BeginTimedOperation();
            for (int index = 0; index < arrayLength; index++)
            {
                jobData.Execute(index);
            }

            PerformanceDiagnostics.RecordJobs(arrayLength, timer);
        }

        public static void EarlyJobInit<T>()
        {
        }
    }

    public static class IJobForExtensions
    {
        private const int ParallelThreshold = 128;

        public static JobHandle Schedule<T>(T jobData, int arrayLength, JobHandle dependency)
            where T : struct, IJobFor
        {
            long timer = PerformanceDiagnostics.BeginTimedOperation();
            for (int index = 0; index < arrayLength; index++)
            {
                jobData.Execute(index);
            }

            PerformanceDiagnostics.RecordJobs(arrayLength, timer);
            return default;
        }

        public static JobHandle ScheduleParallel<T>(T jobData, int arrayLength, int innerloopBatchCount, JobHandle dependency)
            where T : struct, IJobFor
        {
            long timer = PerformanceDiagnostics.BeginTimedOperation();
            if (arrayLength > 0)
            {
                if (arrayLength >= ParallelThreshold && Environment.ProcessorCount > 1)
                {
                    JobParallelExecutor.ExecuteParallel(jobData, arrayLength, Math.Clamp(innerloopBatchCount, 1, arrayLength));
                }
                else
                {
                    for (int index = 0; index < arrayLength; index++)
                    {
                        jobData.Execute(index);
                    }
                }
            }

            PerformanceDiagnostics.RecordJobs(arrayLength, timer);
            return default;
        }

        public static void Run<T>(T jobData, int arrayLength)
            where T : struct, IJobFor
        {
            long timer = PerformanceDiagnostics.BeginTimedOperation();
            for (int index = 0; index < arrayLength; index++)
            {
                jobData.Execute(index);
            }

            PerformanceDiagnostics.RecordJobs(arrayLength, timer);
        }

        public static void EarlyJobInit<T>()
        {
        }
    }
}
