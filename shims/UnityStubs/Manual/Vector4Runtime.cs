namespace UnityEngine
{
    public struct Vector4
    {
        public float x;
        public float y;
        public float z;
        public float w;

        public Vector4(float x, float y, float z, float w)
        {
            this.x = x;
            this.y = y;
            this.z = z;
            this.w = w;
        }

        public Vector4(float x, float y, float z)
        {
            this.x = x;
            this.y = y;
            this.z = z;
            w = 0f;
        }

        public Vector4(float x, float y)
        {
            this.x = x;
            this.y = y;
            z = 0f;
            w = 0f;
        }

        public static Vector4 zero => new Vector4(0f, 0f, 0f, 0f);
        public static Vector4 one => new Vector4(1f, 1f, 1f, 1f);
        public float magnitude => MathF.Sqrt(x * x + y * y + z * z + w * w);
        public float sqrMagnitude => x * x + y * y + z * z + w * w;

        public static Vector4 operator +(Vector4 a, Vector4 b) => new Vector4(a.x + b.x, a.y + b.y, a.z + b.z, a.w + b.w);
        public static Vector4 operator -(Vector4 a, Vector4 b) => new Vector4(a.x - b.x, a.y - b.y, a.z - b.z, a.w - b.w);
        public static Vector4 operator -(Vector4 a) => new Vector4(0f - a.x, 0f - a.y, 0f - a.z, 0f - a.w);
        public static Vector4 operator *(Vector4 a, float d) => new Vector4(a.x * d, a.y * d, a.z * d, a.w * d);
        public static Vector4 operator *(float d, Vector4 a) => a * d;
        public static Vector4 operator /(Vector4 a, float d) => new Vector4(a.x / d, a.y / d, a.z / d, a.w / d);
        public static bool operator ==(Vector4 lhs, Vector4 rhs) => lhs.x == rhs.x && lhs.y == rhs.y && lhs.z == rhs.z && lhs.w == rhs.w;
        public static bool operator !=(Vector4 lhs, Vector4 rhs) => !(lhs == rhs);
        public static implicit operator Vector3(Vector4 v) => new Vector3(v.x, v.y, v.z);
        public static implicit operator Vector4(Vector3 v) => new Vector4(v.x, v.y, v.z, 0f);
        public static implicit operator Vector4(Vector2 v) => new Vector4(v.x, v.y, 0f, 0f);
        public static Vector4 Lerp(Vector4 a, Vector4 b, float t)
        {
            t = Mathf.Clamp01(t);
            return new Vector4(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, a.z + (b.z - a.z) * t, a.w + (b.w - a.w) * t);
        }

        public string ToString(string format) => string.Format(
            System.Globalization.CultureInfo.InvariantCulture,
            "({0}, {1}, {2}, {3})",
            x.ToString(format, System.Globalization.CultureInfo.InvariantCulture),
            y.ToString(format, System.Globalization.CultureInfo.InvariantCulture),
            z.ToString(format, System.Globalization.CultureInfo.InvariantCulture),
            w.ToString(format, System.Globalization.CultureInfo.InvariantCulture));

        public override string ToString() => ToString("F2");
        public override bool Equals(object other) => other is Vector4 v && this == v;
        public override int GetHashCode() => HashCode.Combine(x, y, z, w);
    }

    public struct Ray
    {
        private Vector3 originValue;
        private Vector3 directionValue;

        public Ray(Vector3 origin, Vector3 direction)
        {
            originValue = origin;
            directionValue = direction;
        }

        public Vector3 origin
        {
            get => originValue;
            set => originValue = value;
        }

        public Vector3 direction
        {
            get => directionValue;
            set => directionValue = value;
        }
    }
}
