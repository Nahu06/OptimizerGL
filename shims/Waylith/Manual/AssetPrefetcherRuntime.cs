using System.Collections.Generic;

namespace Waylith.Rendering
{
    public static class AssetPrefetcher
    {
        private static readonly object Sync = new();
        private static readonly Queue<string> Pending = new();

        public static void EnqueueAudio(IEnumerable<string> paths)
        {
            Enqueue(paths);
        }

        public static void EnqueueTextures(IEnumerable<string> paths)
        {
            Enqueue(paths);
        }

        private static void Enqueue(IEnumerable<string> paths)
        {
            if (paths is null)
            {
                return;
            }

            lock (Sync)
            {
                foreach (string path in paths)
                {
                    if (!string.IsNullOrWhiteSpace(path))
                    {
                        Pending.Enqueue(path);
                    }
                }
            }
        }

        public static void Drain()
        {
            Drain(int.MaxValue);
        }

        // The headless backend has no asset-prefetch worker.  Keep the queue
        // bounded and make Drain a deterministic headless no-op; the real
        // preload/worker path is implemented with the render backend in phase 5.
        public static void Drain(int upTo)
        {
            if (upTo <= 0)
            {
                return;
            }

            lock (Sync)
            {
                int count = System.Math.Min(upTo, Pending.Count);
                for (int i = 0; i < count; i++)
                {
                    Pending.Dequeue();
                }
            }
        }
    }
}
