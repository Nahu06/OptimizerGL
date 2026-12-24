namespace UnityEngine
{
    public static class Random
    {
        private static readonly object Gate = new();
        private static readonly System.Random Inner = new System.Random(Environment.TickCount ^ Environment.ProcessId);

        public static float value
        {
            get
            {
                lock (Gate)
                {
                    return (float)Inner.NextDouble();
                }
            }
        }

        public static float Range(float minInclusive, float maxInclusive)
        {
            return minInclusive + (maxInclusive - minInclusive) * value;
        }

        public static int Range(int minInclusive, int maxExclusive)
        {
            lock (Gate)
            {
                return Inner.Next(minInclusive, maxExclusive);
            }
        }

        public static Vector3 insideUnitSphere
        {
            get
            {
                while (true)
                {
                    float x = Range(-1f, 1f);
                    float y = Range(-1f, 1f);
                    float z = Range(-1f, 1f);
                    float lengthSq = x * x + y * y + z * z;
                    if (lengthSq <= 1f && lengthSq > 0f)
                    {
                        float scale = MathF.Pow(value, 1f / 3f) / MathF.Sqrt(lengthSq);
                        return new Vector3(x * scale, y * scale, z * scale);
                    }
                }
            }
        }
    }
}
