using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using RimWorld.Engine;

namespace Unity.Jobs
{
    public struct JobHandle
    {
        internal long id;

        internal JobHandle(long id)
        {
            this.id = id;
        }

        public bool IsCompleted => id == 0 || !JobDispatcher.IsRunning(id);

        public void Complete()
        {
            JobDispatcher.Complete(id);
        }

        public static void ScheduleBatchedJobs()
        {
        }

        public bool Equals(JobHandle other)
        {
            return id == other.id;
        }

        public override bool Equals(object obj)
        {
            return obj is JobHandle other && id == other.id;
        }

        public override int GetHashCode()
        {
            return id.GetHashCode();
        }

        public static bool operator ==(JobHandle left, JobHandle right)
        {
            return left.id == right.id;
        }

        public static bool operator !=(JobHandle left, JobHandle right)
        {
            return left.id != right.id;
        }

        public static void CompleteAll(Unity.Collections.NativeArray<JobHandle> jobs)
        {
            ExceptionDispatchInfo firstFailure = null;
            for (int i = 0; i < jobs.Length; i++)
            {
                try
                {
                    jobs[i].Complete();
                }
                catch (Exception exception)
                {
                    firstFailure ??= ExceptionDispatchInfo.Capture(exception);
                }
            }

            firstFailure?.Throw();
        }
    }

    public static class JobScheduler
    {
        public static void Shutdown() => JobDispatcher.Shutdown();
    }

    internal sealed class JobWorkerScheduler : TaskScheduler
    {
        private readonly BlockingCollection<Task> queue = new();
        private readonly Thread[] threads;

        public JobWorkerScheduler(int workerCount)
        {
            workerCount = Math.Max(1, workerCount);
            threads = new Thread[workerCount];
            for (int i = 0; i < workerCount; i++)
            {
                threads[i] = new Thread(WorkerLoop)
                {
                    IsBackground = true,
                    Name = "OptimizerGL Job " + i
                };
                threads[i].Start();
            }
        }

        private void WorkerLoop()
        {
            foreach (Task task in queue.GetConsumingEnumerable())
            {
                TryExecuteTask(task);
            }
        }

        public void Shutdown()
        {
            if (!queue.IsAddingCompleted)
            {
                queue.CompleteAdding();
            }

            // El dispatcher ya drenó los trabajos aceptados. Esperar a los
            // workers evita dejar hilos usando recursos durante el disposal.
            foreach (Thread thread in threads)
            {
                thread.Join();
            }
        }

        protected override void QueueTask(Task task)
        {
            if (queue.IsAddingCompleted)
            {
                // Una continuación ya creada puede llegar durante el drain.
                // Ejecutarla inline evita perder trabajo o lanzar en QueueTask.
                TryExecuteTask(task);
                return;
            }

            try
            {
                queue.Add(task);
            }
            catch (InvalidOperationException) when (queue.IsAddingCompleted)
            {
                TryExecuteTask(task);
            }
        }

        protected override bool TryExecuteTaskInline(Task task, bool taskWasPreviouslyQueued)
        {
            return false;
        }

        protected override IEnumerable<Task> GetScheduledTasks()
        {
            return queue.ToArray();
        }

        public override int MaximumConcurrencyLevel => threads.Length;

        internal bool IsWorkerThread => Array.IndexOf(threads, Thread.CurrentThread) >= 0;
    }

    internal static class JobDispatcher
    {
        private static readonly bool AsyncEnabled = ResolveAsyncEnabled();
        private static readonly int WorkerCount = ResolveWorkerCount();
        private static readonly JobWorkerScheduler Scheduler = AsyncEnabled
            ? new JobWorkerScheduler(WorkerCount)
            : null;

        private sealed class JobEntry
        {
            public Task Task;
        }

        private static readonly object Sync = new();
        private static readonly ConcurrentDictionary<long, JobEntry> Running = new();
        private static readonly ConcurrentDictionary<long, Exception> Faults = new();
        private static readonly ConcurrentDictionary<long, byte> FaultsConsumed = new();
        private static long nextId;
        private static volatile bool shutdownStarted;

        internal static bool IsAsyncEnabled => AsyncEnabled;

        internal static int WorkerBudget => WorkerCount;

        static JobDispatcher()
        {
            if (AsyncEnabled)
            {
                RimWorld.Engine.Engine.Log.Message($"[jobs] async scheduler on workers={WorkerCount}");
                AppDomain.CurrentDomain.ProcessExit += (_, _) => Shutdown();
            }
            else if (string.Equals(Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_ASYNC_JOBS"), "off", StringComparison.OrdinalIgnoreCase))
            {
                RimWorld.Engine.Engine.Log.Message("[jobs] async scheduler off (env)");
            }
            else
            {
                RimWorld.Engine.Engine.Log.Message("[jobs] async scheduler off (inline default, opt-in RIMWORLD_OPENGL_ASYNC_JOBS=on)");
            }
        }

        private static bool ResolveAsyncEnabled()
        {
            string configured = Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_ASYNC_JOBS");
            return string.Equals(configured, "on", StringComparison.OrdinalIgnoreCase)
                || string.Equals(configured, "1", StringComparison.Ordinal)
                || string.Equals(configured, "true", StringComparison.OrdinalIgnoreCase);
        }

        private static int ResolveWorkerCount()
        {
            string configured = Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_JOB_WORKERS");
            if (int.TryParse(configured, out int parsed))
            {
                return Math.Clamp(parsed, 1, 8);
            }

            return Math.Min(2, Math.Max(1, Environment.ProcessorCount - 1));
        }

        internal static void Shutdown()
        {
            if (Scheduler?.IsWorkerThread == true)
            {
                throw new InvalidOperationException("JobScheduler.Shutdown no puede ejecutarse desde un worker de jobs.");
            }

            lock (Sync)
            {
                if (shutdownStarted)
                {
                    return;
                }

                // La comprobación y el cambio de estado son atómicos con la
                // admisión de trabajos async en Schedule/ScheduleMany.
                shutdownStarted = true;
            }

            if (!AsyncEnabled)
            {
                return;
            }

            DrainAcceptedJobs();
            Scheduler?.Shutdown();
            ObserveUnconsumedFaults();
        }

        private static void DrainAcceptedJobs()
        {
            while (true)
            {
                Task[] tasks;
                lock (Sync)
                {
                    tasks = Running.Values
                        .Select(entry => entry.Task)
                        .Where(task => task is not null)
                        .ToArray();
                }

                if (tasks.Length == 0)
                {
                    if (Running.IsEmpty)
                    {
                        return;
                    }

                    // Las removals se publican en continuations; no hay que
                    // confundir una removal pendiente con un trabajo perdido.
                    Thread.Yield();
                    continue;
                }

                try
                {
                    // No hay timeout silencioso: un job aceptado debe terminar
                    // antes de disposing audio/gráficos o de terminar el proceso.
                    Task.WaitAll(tasks);
                }
                catch
                {
                    // RunJob registra los fallos en Faults; Complete sigue
                    // siendo el canal que los repropaga al caller.
                }
            }
        }

        private static void ObserveUnconsumedFaults()
        {
            foreach (var pair in Faults)
            {
                if (FaultsConsumed.ContainsKey(pair.Key))
                {
                    continue;
                }

                Exception failure = pair.Value.GetBaseException();
                RimWorld.Engine.Engine.Log.Warning($"[jobs] job {pair.Key} falló sin Complete: {failure.Message}");
            }
        }

        internal static bool IsRunning(long id)
        {
            if (!Running.TryGetValue(id, out JobEntry entry))
            {
                return false;
            }

            // La removal es una continuation asíncrona. El task puede estar
            // terminado antes de que Running se vacíe; IsCompleted no debe
            // exponer esa ventana como un job todavía ejecutándose.
            return entry.Task is not null && !entry.Task.IsCompleted;
        }

        internal static JobHandle Schedule(Action body, JobHandle dependsOn)
        {
            if (!AsyncEnabled)
            {
                body();
                return default;
            }

            lock (Sync)
            {
                if (!shutdownStarted)
                {
                    return ScheduleAsyncLocked(body, dependsOn);
                }
            }

            // Durante el shutdown no se admiten trabajos nuevos en workers.
            // Completar primero la dependencia evita ejecutar el body antes de
            // que termine el trabajo del que depende.
            EnsureShutdownDependencyCanWait(dependsOn);
            RunInline(body, dependsOn, honorDependency: true);
            return default;
        }

        private static JobHandle ScheduleAsyncLocked(Action body, JobHandle dependsOn)
        {
            long id = Interlocked.Increment(ref nextId);
            Task dependency = null;
            if (dependsOn.id != 0)
            {
                if (Running.TryGetValue(dependsOn.id, out JobEntry runningDependency))
                {
                    dependency = runningDependency.Task;
                }
                else if (Faults.TryGetValue(dependsOn.id, out Exception dependencyFailure))
                {
                    Faults[id] = dependencyFailure;
                    return new JobHandle(id);
                }
            }

            var entry = new JobEntry();
            Running[id] = entry;
            if (dependency is null)
            {
                entry.Task = Task.Factory.StartNew(
                    () => RunJob(id, 0, body, null),
                    CancellationToken.None,
                    TaskCreationOptions.DenyChildAttach,
                    Scheduler);
            }
            else
            {
                entry.Task = dependency.ContinueWith(
                    completed => RunJob(id, dependsOn.id, body, completed),
                    CancellationToken.None,
                    TaskContinuationOptions.DenyChildAttach,
                    Scheduler);
            }

            AttachRemoval(id, entry.Task);
            return new JobHandle(id);
        }

        internal static JobHandle ScheduleMany(List<Action> bodies, JobHandle dependsOn)
        {
            if (!AsyncEnabled)
            {
                RunInlineBodies(bodies, dependsOn, honorDependency: false);
                return default;
            }

            lock (Sync)
            {
                if (!shutdownStarted)
                {
                    return ScheduleManyAsyncLocked(bodies, dependsOn);
                }
            }

            EnsureShutdownDependencyCanWait(dependsOn);
            RunInlineBodies(bodies, dependsOn, honorDependency: true);
            return default;
        }

        private static JobHandle ScheduleManyAsyncLocked(List<Action> bodies, JobHandle dependsOn)
        {
            if (bodies is null || bodies.Count == 0)
            {
                return ScheduleAsyncLocked(static () => { }, dependsOn);
            }

            long parentId = Interlocked.Increment(ref nextId);
            Task dependency = null;
            if (dependsOn.id != 0)
            {
                if (Running.TryGetValue(dependsOn.id, out JobEntry runningDependency))
                {
                    dependency = runningDependency.Task;
                }
                else if (Faults.TryGetValue(dependsOn.id, out Exception dependencyFailure))
                {
                    Faults[parentId] = dependencyFailure;
                    return new JobHandle(parentId);
                }
            }

            var chunkIds = new List<long>(bodies.Count);
            var chunkTasks = new List<Task>(bodies.Count);
            foreach (Action chunkBody in bodies)
            {
                long chunkId = Interlocked.Increment(ref nextId);
                chunkIds.Add(chunkId);
                var chunkEntry = new JobEntry();
                Running[chunkId] = chunkEntry;
                if (dependency is null)
                {
                    chunkEntry.Task = Task.Factory.StartNew(
                        () => RunJob(chunkId, 0, chunkBody, null),
                        CancellationToken.None,
                        TaskCreationOptions.DenyChildAttach,
                        Scheduler);
                }
                else
                {
                    chunkEntry.Task = dependency.ContinueWith(
                        completed => RunJob(chunkId, dependsOn.id, chunkBody, completed),
                        CancellationToken.None,
                        TaskContinuationOptions.DenyChildAttach,
                        Scheduler);
                }

                chunkTasks.Add(chunkEntry.Task);
                AttachRemoval(chunkId, chunkEntry.Task);
            }

            var parentEntry = new JobEntry();
            Running[parentId] = parentEntry;
            parentEntry.Task = Task.WhenAll(chunkTasks).ContinueWith(
                completed =>
                {
                    Exception firstFailure = null;
                    foreach (long chunkId in chunkIds)
                    {
                        if (Faults.TryGetValue(chunkId, out Exception chunkFailure))
                        {
                            firstFailure = chunkFailure;
                            break;
                        }
                    }

                    firstFailure ??= completed.IsFaulted ? completed.Exception?.GetBaseException() : null;
                    if (firstFailure is not null)
                    {
                        Faults.TryAdd(parentId, firstFailure);
                    }
                },
                CancellationToken.None,
                TaskContinuationOptions.DenyChildAttach,
                TaskScheduler.Default);
            AttachRemoval(parentId, parentEntry.Task);
            return new JobHandle(parentId);
        }

        private static void EnsureShutdownDependencyCanWait(JobHandle dependsOn)
        {
            if (dependsOn.id != 0 && !dependsOn.IsCompleted && Scheduler?.IsWorkerThread == true)
            {
                // Esperar aquí bloquearía al único worker necesario para
                // completar esa dependencia. Falla de forma explícita en
                // lugar de deadlockear el drain o ejecutar el body prematuramente.
                throw new InvalidOperationException("Una dependencia pendiente no puede esperar inline desde un worker durante el shutdown.");
            }
        }

        private static void RunInline(Action body, JobHandle dependsOn, bool honorDependency)
        {
            if (honorDependency && dependsOn.id != 0)
            {
                dependsOn.Complete();
            }

            body();
        }

        private static void RunInlineBodies(List<Action> bodies, JobHandle dependsOn, bool honorDependency)
        {
            if (honorDependency && dependsOn.id != 0)
            {
                dependsOn.Complete();
            }

            if (bodies is null)
            {
                return;
            }

            foreach (Action body in bodies)
            {
                body();
            }
        }

        private static void AttachRemoval(long id, Task task)
        {
            task.ContinueWith(
                completed =>
                {
                    Running.TryRemove(id, out _);
                    if (completed.IsFaulted && completed.Exception is not null)
                    {
                        Faults.TryAdd(id, completed.Exception.GetBaseException());
                    }
                },
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }

        private static void RunJob(long id, long dependencyId, Action body, Task dependency)
        {
            try
            {
                if (dependency is not null && dependency.IsCanceled)
                {
                    throw new OperationCanceledException("job dependency was canceled");
                }

                if (dependency is not null && dependency.IsFaulted && dependency.Exception is not null)
                {
                    throw dependency.Exception.GetBaseException();
                }

                if (dependencyId != 0 && Faults.TryGetValue(dependencyId, out Exception dependencyFailure))
                {
                    throw dependencyFailure;
                }

                body();
            }
            catch (Exception exception)
            {
                Faults.TryAdd(id, exception);
            }
        }

        internal static void Complete(long id)
        {
            if (id == 0)
            {
                return;
            }

            Task task = null;
            lock (Sync)
            {
                if (Running.TryGetValue(id, out JobEntry entry))
                {
                    task = entry.Task;
                }
            }

            if (task is not null)
            {
                try
                {
                    task.GetAwaiter().GetResult();
                }
                catch (Exception exception)
                {
                    Faults.TryAdd(id, exception);
                }
            }

            if (Faults.TryGetValue(id, out Exception failure) && FaultsConsumed.TryAdd(id, 0))
            {
                ExceptionDispatchInfo.Capture(failure).Throw();
            }
        }
    }

    internal static class JobChunking
    {
        public static List<(int Start, int End)> Ranges(int length, int batchSize, int maxChunks)
        {
            var ranges = new List<(int Start, int End)>();
            if (length <= 0)
            {
                return ranges;
            }

            int batch = Math.Max(1, batchSize);
            int batchCount = (length + batch - 1) / batch;
            int chunkCount = Math.Clamp(maxChunks, 1, Math.Max(1, batchCount));
            int chunkSize = (length + chunkCount - 1) / chunkCount;
            chunkSize = ((chunkSize + batch - 1) / batch) * batch;
            for (int start = 0; start < length; start += chunkSize)
            {
                ranges.Add((start, Math.Min(length, start + chunkSize)));
            }

            return ranges;
        }
    }

    public static class IJobExtensions
    {
        public static JobHandle Schedule<T>(T jobData, JobHandle dependsOn)
            where T : struct, IJob
        {
            return JobDispatcher.Schedule(() =>
            {
                long timer = PerformanceDiagnostics.BeginTimedOperation();
                jobData.Execute();
                PerformanceDiagnostics.RecordJobs(1, timer);
            }, dependsOn);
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
            if (arrayLength <= 0)
            {
                return JobDispatcher.Schedule(() =>
                {
                    long timer = PerformanceDiagnostics.BeginTimedOperation();
                    PerformanceDiagnostics.RecordJobs(0, timer);
                }, dependsOn);
            }

            if (JobDispatcher.IsAsyncEnabled && arrayLength >= ParallelThreshold && JobDispatcher.WorkerBudget > 1)
            {
                var ranges = JobChunking.Ranges(arrayLength, Math.Clamp(innerloopBatchCount, 1, arrayLength), JobDispatcher.WorkerBudget);
                if (ranges.Count > 1)
                {
                    var bodies = new List<Action>(ranges.Count);
                    foreach (var range in ranges)
                    {
                        int start = range.Start;
                        int end = range.End;
                        T chunkJob = jobData;
                        bodies.Add(() =>
                        {
                            long timer = PerformanceDiagnostics.BeginTimedOperation();
                            for (int index = start; index < end; index++)
                            {
                                chunkJob.Execute(index);
                            }

                            PerformanceDiagnostics.RecordJobs(end - start, timer);
                        });
                    }

                    return JobDispatcher.ScheduleMany(bodies, dependsOn);
                }
            }

            return JobDispatcher.Schedule(() =>
            {
                long timer = PerformanceDiagnostics.BeginTimedOperation();
                for (int index = 0; index < arrayLength; index++)
                {
                    jobData.Execute(index);
                }

                PerformanceDiagnostics.RecordJobs(arrayLength, timer);
            }, dependsOn);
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
            return ScheduleParallel(jobData, arrayLength, 1, dependency);
        }

        public static JobHandle ScheduleParallel<T>(T jobData, int arrayLength, int innerloopBatchCount, JobHandle dependency)
            where T : struct, IJobFor
        {
            if (arrayLength <= 0)
            {
                return JobDispatcher.Schedule(() =>
                {
                    long timer = PerformanceDiagnostics.BeginTimedOperation();
                    PerformanceDiagnostics.RecordJobs(0, timer);
                }, dependency);
            }

            if (JobDispatcher.IsAsyncEnabled && arrayLength >= ParallelThreshold && JobDispatcher.WorkerBudget > 1)
            {
                var ranges = JobChunking.Ranges(arrayLength, Math.Clamp(innerloopBatchCount, 1, arrayLength), JobDispatcher.WorkerBudget);
                if (ranges.Count > 1)
                {
                    var bodies = new List<Action>(ranges.Count);
                    foreach (var range in ranges)
                    {
                        int start = range.Start;
                        int end = range.End;
                        T chunkJob = jobData;
                        bodies.Add(() =>
                        {
                            long timer = PerformanceDiagnostics.BeginTimedOperation();
                            for (int index = start; index < end; index++)
                            {
                                chunkJob.Execute(index);
                            }

                            PerformanceDiagnostics.RecordJobs(end - start, timer);
                        });
                    }

                    return JobDispatcher.ScheduleMany(bodies, dependency);
                }
            }

            return JobDispatcher.Schedule(() =>
            {
                long timer = PerformanceDiagnostics.BeginTimedOperation();
                for (int index = 0; index < arrayLength; index++)
                {
                    jobData.Execute(index);
                }

                PerformanceDiagnostics.RecordJobs(arrayLength, timer);
            }, dependency);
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
