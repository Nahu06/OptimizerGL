using System.Numerics;

namespace Unity.Mathematics
{
    public struct float3
    {
        public float x;
        public float y;
        public float z;

        public static float3 zero;

        public float3(float x, float y, float z)
        {
            this.x = x;
            this.y = y;
            this.z = z;
        }

        public static implicit operator float3(UnityEngine.Vector3 v)
        {
            return new float3(v.x, v.y, v.z);
        }

        public static implicit operator UnityEngine.Vector3(float3 v)
        {
            return new UnityEngine.Vector3(v.x, v.y, v.z);
        }

        public bool Equals(float3 rhs)
        {
            return x == rhs.x && y == rhs.y && z == rhs.z;
        }

        public override bool Equals(object other)
        {
            return other is float3 rhs && Equals(rhs);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(x, y, z);
        }

        public static float3 operator -(float3 lhs, float3 rhs)
        {
            return new float3(lhs.x - rhs.x, lhs.y - rhs.y, lhs.z - rhs.z);
        }

        public static float3 operator +(float3 lhs, float3 rhs)
        {
            return new float3(lhs.x + rhs.x, lhs.y + rhs.y, lhs.z + rhs.z);
        }

        public static float3 operator *(float3 lhs, float scale)
        {
            return new float3(lhs.x * scale, lhs.y * scale, lhs.z * scale);
        }
    }

    public struct int3
    {
        public int x;
        public int y;
        public int z;

        public static int3 zero;

        public int3(int x, int y, int z)
        {
            this.x = x;
            this.y = y;
            this.z = z;
        }
    }

    public static class math
    {
        public static int min(int x, int y) => Math.Min(x, y);
        public static float pow(float x, float y) => MathF.Pow(x, y);
        public static int countbits(int x) => BitOperations.PopCount((uint)x);
        public static int countbits(ulong x) => BitOperations.PopCount(x);
        public static int tzcnt(uint x) => x == 0 ? 32 : BitOperations.TrailingZeroCount(x);
        public static int lzcnt(uint x) => BitOperations.LeadingZeroCount(x);
        public static int abs(int x) => Math.Abs(x);
        public static int max(int x, int y) => Math.Max(x, y);
        public static float abs(float x) => MathF.Abs(x);
        public static float distancesq(float3 x, float3 y)
        {
            float dx = x.x - y.x;
            float dy = x.y - y.y;
            float dz = x.z - y.z;
            return dx * dx + dy * dy + dz * dz;
        }

        public static float lengthsq(float3 x) => x.x * x.x + x.y * x.y + x.z * x.z;

        public static float3 normalize(float3 x)
        {
            float length = MathF.Sqrt(lengthsq(x));
            return length > 0f ? new float3(x.x / length, x.y / length, x.z / length) : new float3(0f, 0f, 0f);
        }

        public static float dot(float3 x, float3 y) => x.x * y.x + x.y * y.y + x.z * y.z;
        public static float acos(float x) => MathF.Acos(x);
    }
}
