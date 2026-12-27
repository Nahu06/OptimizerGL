using System.Globalization;
using RimWorld.Engine;

namespace UnityEngine
{
    public struct Mathf
    {
        public static float Epsilon = float.Epsilon;
        public const float PI = 3.14159274f;
        public const float Deg2Rad = 0.0174532924f;
        public const float Rad2Deg = 57.29578f;
        public const float Infinity = float.PositiveInfinity;
        public const float NegativeInfinity = float.NegativeInfinity;

        public static float Abs(float f) => MathF.Abs(f);
        public static int Abs(int value) => Math.Abs(value);
        public static float Min(float a, float b) => MathF.Min(a, b);
        public static int Min(int a, int b) => Math.Min(a, b);
        public static float Min(float[] values) { float r = float.PositiveInfinity; foreach (var v in values) r = MathF.Min(r, v); return r; }
        public static int Min(int[] values) { int r = int.MaxValue; foreach (var v in values) r = Math.Min(r, v); return r; }
        public static float Max(float a, float b) => MathF.Max(a, b);
        public static int Max(int a, int b) => Math.Max(a, b);
        public static float Max(float[] values) { float r = float.NegativeInfinity; foreach (var v in values) r = MathF.Max(r, v); return r; }
        public static int Max(int[] values) { int r = int.MinValue; foreach (var v in values) r = Math.Max(r, v); return r; }
        public static float Sqrt(float f) => MathF.Sqrt(f);
        public static float Pow(float f, float p) => MathF.Pow(f, p);
        public static float Exp(float power) => MathF.Exp(power);
        public static float Log(float f) => MathF.Log(f);
        public static float Log(float f, float p) => MathF.Log(f, p);
        public static float Sin(float f) => MathF.Sin(f);
        public static float Cos(float f) => MathF.Cos(f);
        public static float Tan(float f) => MathF.Tan(f);
        public static float Asin(float f) => MathF.Asin(f);
        public static float Acos(float f) => MathF.Acos(f);
        public static float Atan2(float y, float x) => MathF.Atan2(y, x);
        public static float Floor(float f) => MathF.Floor(f);
        public static float Ceil(float f) => MathF.Ceiling(f);
        public static float Round(float f) => MathF.Round(f);
        public static int FloorToInt(float f) => (int)MathF.Floor(f);
        public static int CeilToInt(float f) => (int)MathF.Ceiling(f);
        public static int RoundToInt(float f) => (int)MathF.Round(f);
        public static float Sign(float f) => f >= 0f ? 1f : -1f;
        public static float Clamp(float value, float min, float max) => value < min ? min : value > max ? max : value;
        public static int Clamp(int value, int min, int max) => value < min ? min : value > max ? max : value;
        public static float Clamp01(float value) => Clamp(value, 0f, 1f);
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        public static float LerpUnclamped(float a, float b, float t) => a + (b - a) * t;
        public static float InverseLerp(float a, float b, float value) => a == b ? 0f : Clamp01((value - a) / (b - a));
        public static bool Approximately(float a, float b) => MathF.Abs(b - a) < MathF.Max(1E-06f * MathF.Max(MathF.Abs(a), MathF.Abs(b)), Epsilon * 8f);
        public static float SmoothStep(float from, float to, float t) { t = Clamp01(t); t = t * t * (3f - 2f * t); return to * t + from * (1f - t); }
        public static float Repeat(float t, float length) => Clamp(t - MathF.Floor(t / length) * length, 0f, length);
        public static float PingPong(float t, float length) { t = Repeat(t, length * 2f); return length - MathF.Abs(t - length); }
        public static float DeltaAngle(float current, float target) { float num = Repeat(target - current, 360f); if (num > 180f) num -= 360f; return num; }
        public static bool IsPowerOfTwo(int value) => value > 0 && (value & (value - 1)) == 0;
        public static int NextPowerOfTwo(int value) { if (value <= 0) return 1; value--; value |= value >> 1; value |= value >> 2; value |= value >> 4; value |= value >> 8; value |= value >> 16; return value + 1; }
        public static float PerlinNoise1D(float x) => MathF.Sin(x * 12.9898f) * 0.5f + 0.5f;
        public static float SmoothDamp(float current, float target, ref float currentVelocity, float smoothTime) => SmoothDamp(current, target, ref currentVelocity, smoothTime, float.PositiveInfinity, Time.deltaTime);
        public static float SmoothDamp(float current, float target, ref float currentVelocity, float smoothTime, float maxSpeed, float deltaTime)
        {
            smoothTime = MathF.Max(0.0001f, smoothTime);
            float num = 2f / smoothTime;
            float num2 = num * deltaTime;
            float num3 = 1f / (1f + num2 + 0.48f * num2 * num2 + 0.235f * num2 * num2 * num2);
            float num4 = current - target;
            float num5 = target;
            float num6 = maxSpeed * smoothTime;
            num4 = Clamp(num4, 0f - num6, num6);
            target = current - num4;
            float num7 = (currentVelocity + num * num4) * deltaTime;
            currentVelocity = (currentVelocity - num * num7) * num3;
            float num8 = target + (num4 + num7) * num3;
            if (num5 - current > 0f == num8 > num5) { num8 = num5; currentVelocity = (num8 - num5) / deltaTime; }
            return num8;
        }
    }

    public struct Vector2
    {
        public float x;
        public float y;

        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 zero => new Vector2(0f, 0f);
        public static Vector2 one => new Vector2(1f, 1f);
        public static Vector2 up => new Vector2(0f, 1f);
        public static Vector2 down => new Vector2(0f, -1f);
        public static Vector2 left => new Vector2(-1f, 0f);
        public static Vector2 right => new Vector2(1f, 0f);
        public float magnitude => MathF.Sqrt(x * x + y * y);
        public float sqrMagnitude => x * x + y * y;
        public Vector2 normalized { get { float m = magnitude; return m > 1E-05f ? new Vector2(x / m, y / m) : zero; } }
        public void Normalize() { float m = magnitude; if (m > 1E-05f) { x /= m; y /= m; } }
        public static float Distance(Vector2 a, Vector2 b) => (a - b).magnitude;
        public static float Dot(Vector2 lhs, Vector2 rhs) => lhs.x * rhs.x + lhs.y * rhs.y;
        public static float SqrMagnitude(Vector2 a) => a.sqrMagnitude;
        public static Vector2 Min(Vector2 lhs, Vector2 rhs) => new Vector2(MathF.Min(lhs.x, rhs.x), MathF.Min(lhs.y, rhs.y));
        public static Vector2 Max(Vector2 lhs, Vector2 rhs) => new Vector2(MathF.Max(lhs.x, rhs.x), MathF.Max(lhs.y, rhs.y));
        public static Vector2 Perpendicular(Vector2 inDirection) => new Vector2(0f - inDirection.y, inDirection.x);
        public static Vector2 Lerp(Vector2 a, Vector2 b, float t) { t = Mathf.Clamp01(t); return new Vector2(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t); }
        public static Vector2 MoveTowards(Vector2 current, Vector2 target, float maxDistanceDelta)
        {
            Vector2 d = target - current;
            float m = d.magnitude;
            if (m <= maxDistanceDelta || m == 0f) return target;
            return current + d / m * maxDistanceDelta;
        }
        public void Scale(Vector2 scale) { x *= scale.x; y *= scale.y; }
        public static Vector2 operator +(Vector2 a, Vector2 b) => new Vector2(a.x + b.x, a.y + b.y);
        public static Vector2 operator -(Vector2 a, Vector2 b) => new Vector2(a.x - b.x, a.y - b.y);
        public static Vector2 operator -(Vector2 a) => new Vector2(0f - a.x, 0f - a.y);
        public static Vector2 operator *(Vector2 a, float d) => new Vector2(a.x * d, a.y * d);
        public static Vector2 operator *(float d, Vector2 a) => new Vector2(a.x * d, a.y * d);
        public static Vector2 operator *(Vector2 a, Vector2 b) => new Vector2(a.x * b.x, a.y * b.y);
        public static Vector2 operator /(Vector2 a, float d) => new Vector2(a.x / d, a.y / d);
        public static Vector2 operator /(Vector2 a, Vector2 b) => new Vector2(a.x / b.x, a.y / b.y);
        public static bool operator ==(Vector2 lhs, Vector2 rhs) => (lhs - rhs).sqrMagnitude < 9.99999944E-11f;
        public static bool operator !=(Vector2 lhs, Vector2 rhs) => !(lhs == rhs);
        public static implicit operator Vector3(Vector2 v) => new Vector3(v.x, v.y, 0f);
        public static implicit operator Vector2(Vector3 v) => new Vector2(v.x, v.y);
        public string ToString(string format) => string.Format(CultureInfo.InvariantCulture, "({0}, {1})", x.ToString(format, CultureInfo.InvariantCulture), y.ToString(format, CultureInfo.InvariantCulture));
        public override string ToString() => ToString("F2");
        public override bool Equals(object other) => other is Vector2 v && x == v.x && y == v.y;
        public override int GetHashCode() => HashCode.Combine(x, y);
    }

    public struct Vector3
    {
        public float x;
        public float y;
        public float z;

        public Vector3(float x, float y) { this.x = x; this.y = y; z = 0f; }
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 zero => new Vector3(0f, 0f, 0f);
        public static Vector3 one => new Vector3(1f, 1f, 1f);
        public static Vector3 up => new Vector3(0f, 1f, 0f);
        public static Vector3 down => new Vector3(0f, -1f, 0f);
        public static Vector3 left => new Vector3(-1f, 0f, 0f);
        public static Vector3 right => new Vector3(1f, 0f, 0f);
        public static Vector3 forward => new Vector3(0f, 0f, 1f);
        public static Vector3 back => new Vector3(0f, 0f, -1f);
        public float magnitude => MathF.Sqrt(x * x + y * y + z * z);
        public float sqrMagnitude => x * x + y * y + z * z;
        public Vector3 normalized { get { float m = magnitude; return m > 1E-05f ? new Vector3(x / m, y / m, z / m) : zero; } }
        public void Normalize() { float m = magnitude; if (m > 1E-05f) { x /= m; y /= m; z /= m; } }
        public static float Distance(Vector3 a, Vector3 b) => (a - b).magnitude;
        public static float Dot(Vector3 lhs, Vector3 rhs) => lhs.x * rhs.x + lhs.y * rhs.y + lhs.z * rhs.z;
        public static Vector3 Cross(Vector3 lhs, Vector3 rhs) => new Vector3(lhs.y * rhs.z - lhs.z * rhs.y, lhs.z * rhs.x - lhs.x * rhs.z, lhs.x * rhs.y - lhs.y * rhs.x);
        public static Vector3 Scale(Vector3 a, Vector3 b) => new Vector3(a.x * b.x, a.y * b.y, a.z * b.z);
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t) { t = Mathf.Clamp01(t); return a + (b - a) * t; }
        public static Vector3 LerpUnclamped(Vector3 a, Vector3 b, float t) => a + (b - a) * t;
        public static Vector3 MoveTowards(Vector3 current, Vector3 target, float maxDistanceDelta)
        {
            Vector3 d = target - current;
            float m = d.magnitude;
            if (m <= maxDistanceDelta || m == 0f) return target;
            return current + d / m * maxDistanceDelta;
        }
        public static float Angle(Vector3 from, Vector3 to)
        {
            float denominator = MathF.Sqrt(from.sqrMagnitude * to.sqrMagnitude);
            if (denominator < 1E-15f) return 0f;
            return MathF.Acos(Mathf.Clamp(Dot(from, to) / denominator, -1f, 1f)) * Mathf.Rad2Deg;
        }
        public static float SignedAngle(Vector3 from, Vector3 to, Vector3 axis) => Angle(from, to) * MathF.Sign(Dot(axis, Cross(from, to)));
        public static Vector3 ProjectOnPlane(Vector3 vector, Vector3 planeNormal) { float sqr = planeNormal.sqrMagnitude; if (sqr < 1E-15f) return vector; return vector - planeNormal * (Dot(vector, planeNormal) / sqr); }
        public static Vector3 RotateTowards(Vector3 current, Vector3 target, float maxRadiansDelta, float maxMagnitudeDelta) => Vector3.Slerp(current, target, Mathf.Clamp01(maxRadiansDelta));
        public static Vector3 Slerp(Vector3 a, Vector3 b, float t) => Lerp(a, b, t);
        public static Vector3 SmoothDamp(Vector3 current, Vector3 target, ref Vector3 currentVelocity, float smoothTime) => SmoothDamp(current, target, ref currentVelocity, smoothTime, float.PositiveInfinity, Time.deltaTime);
        public static Vector3 SmoothDamp(Vector3 current, Vector3 target, ref Vector3 currentVelocity, float smoothTime, float maxSpeed, float deltaTime)
        {
            float vx = currentVelocity.x;
            float vy = currentVelocity.y;
            float vz = currentVelocity.z;
            float x = Mathf.SmoothDamp(current.x, target.x, ref vx, smoothTime, maxSpeed, deltaTime);
            float y = Mathf.SmoothDamp(current.y, target.y, ref vy, smoothTime, maxSpeed, deltaTime);
            float z = Mathf.SmoothDamp(current.z, target.z, ref vz, smoothTime, maxSpeed, deltaTime);
            currentVelocity = new Vector3(vx, vy, vz);
            return new Vector3(x, y, z);
        }
        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator -(Vector3 a) => new Vector3(0f - a.x, 0f - a.y, 0f - a.z);
        public static Vector3 operator *(Vector3 a, float d) => new Vector3(a.x * d, a.y * d, a.z * d);
        public static Vector3 operator *(float d, Vector3 a) => new Vector3(a.x * d, a.y * d, a.z * d);
        public static Vector3 operator /(Vector3 a, float d) => new Vector3(a.x / d, a.y / d, a.z / d);
        public static bool operator ==(Vector3 lhs, Vector3 rhs) => (lhs - rhs).sqrMagnitude < 9.99999944E-11f;
        public static bool operator !=(Vector3 lhs, Vector3 rhs) => !(lhs == rhs);
        public string ToString(string format) => string.Format(CultureInfo.InvariantCulture, "({0}, {1}, {2})", x.ToString(format, CultureInfo.InvariantCulture), y.ToString(format, CultureInfo.InvariantCulture), z.ToString(format, CultureInfo.InvariantCulture));
        public override string ToString() => ToString("F2");
        public override bool Equals(object other) => other is Vector3 v && x == v.x && y == v.y && z == v.z;
        public override int GetHashCode() => HashCode.Combine(x, y, z);
    }

    public struct Rect
    {
        private float m_X;
        private float m_Y;
        private float m_Width;
        private float m_Height;

        public float x { get => m_X; set => m_X = value; }
        public float y { get => m_Y; set => m_Y = value; }
        public float width { get => m_Width; set => m_Width = value; }
        public float height { get => m_Height; set => m_Height = value; }

        public Rect(float x, float y, float width, float height) { this.x = x; this.y = y; this.width = width; this.height = height; }
        public Rect(Rect source) { x = source.x; y = source.y; width = source.width; height = source.height; }
        public Rect(Vector2 position, Vector2 size) { x = position.x; y = position.y; width = size.x; height = size.y; }
        public static Rect zero => new Rect(0f, 0f, 0f, 0f);
        public float xMin { get => x; set { float max = xMax; x = value; width = max - x; } }
        public float yMin { get => y; set { float max = yMax; y = value; height = max - y; } }
        public float xMax { get => x + width; set => width = value - x; }
        public float yMax { get => y + height; set => height = value - y; }
        public Vector2 center => new Vector2(x + width / 2f, y + height / 2f);
        public Vector2 min
        {
            get => new Vector2(xMin, yMin);
            set { xMin = value.x; yMin = value.y; }
        }
        public Vector2 max
        {
            get => new Vector2(xMax, yMax);
            set { xMax = value.x; yMax = value.y; }
        }
        public Vector2 position { get => new Vector2(x, y); set { x = value.x; y = value.y; } }
        public Vector2 size { get => new Vector2(width, height); set { width = value.x; height = value.y; } }
        public bool Contains(Vector2 point) => point.x >= xMin && point.x < xMax && point.y >= yMin && point.y < yMax;
        public bool Contains(Vector3 point) => point.x >= xMin && point.x < xMax && point.y >= yMin && point.y < yMax;
        public bool Overlaps(Rect other) => other.xMax > xMin && other.xMin < xMax && other.yMax > yMin && other.yMin < yMax;
        public static Rect MinMaxRect(float xmin, float ymin, float xmax, float ymax) => new Rect(xmin, ymin, xmax - xmin, ymax - ymin);
        public static bool operator ==(Rect lhs, Rect rhs) => lhs.x == rhs.x && lhs.y == rhs.y && lhs.width == rhs.width && lhs.height == rhs.height;
        public static bool operator !=(Rect lhs, Rect rhs) => !(lhs == rhs);
        public bool Equals(Rect other) => this == other;
        public override bool Equals(object other) => other is Rect rect && Equals(rect);
        public override int GetHashCode() => HashCode.Combine(x, y, width, height);
        public override string ToString() => string.Format(CultureInfo.InvariantCulture, "(x:{0}, y:{1}, width:{2}, height:{3})", x, y, width, height);
    }

    public struct Color
    {
        public float r;
        public float g;
        public float b;
        public float a;

        public Color(float r, float g, float b, float a) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public Color(float r, float g, float b) { this.r = r; this.g = g; this.b = b; a = 1f; }
        public static Color white => new Color(1f, 1f, 1f, 1f);
        public static Color black => new Color(0f, 0f, 0f, 1f);
        public static Color clear => new Color(0f, 0f, 0f, 0f);
        public static Color red => new Color(1f, 0f, 0f, 1f);
        public static Color green => new Color(0f, 1f, 0f, 1f);
        public static Color blue => new Color(0f, 0f, 1f, 1f);
        public static Color yellow => new Color(1f, 0.9215686f, 0.015686275f, 1f);
        public static Color cyan => new Color(0f, 1f, 1f, 1f);
        public static Color magenta => new Color(1f, 0f, 1f, 1f);
        public static Color grey => new Color(0.5f, 0.5f, 0.5f, 1f);
        public static Color gray => grey;
        public static Color Lerp(Color a, Color b, float t) { t = Mathf.Clamp01(t); return new Color(a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t, a.b + (b.b - a.b) * t, a.a + (b.a - a.a) * t); }
        public static Color operator +(Color a, Color b) => new Color(a.r + b.r, a.g + b.g, a.b + b.b, a.a + b.a);
        public static Color operator -(Color a, Color b) => new Color(a.r - b.r, a.g - b.g, a.b - b.b, a.a - b.a);
        public static Color operator *(Color a, Color b) => new Color(a.r * b.r, a.g * b.g, a.b * b.b, a.a * b.a);
        public static Color operator *(Color a, float b) => new Color(a.r * b, a.g * b, a.b * b, a.a * b);
        public static Color operator *(float b, Color a) => a * b;
        public static bool operator ==(Color lhs, Color rhs) => lhs.r == rhs.r && lhs.g == rhs.g && lhs.b == rhs.b && lhs.a == rhs.a;
        public static bool operator !=(Color lhs, Color rhs) => !(lhs == rhs);
        public static implicit operator Vector4(Color c) => new Vector4(c.r, c.g, c.b, c.a);
        public static implicit operator Color(Vector4 v) => new Color(v.x, v.y, v.z, v.w);
        public static Color HSVToRGB(float H, float S, float V) => HSVToRGB(H, S, V, true);
        public static Color HSVToRGB(float H, float S, float V, bool hdr)
        {
            Color white = Color.white;
            if (S == 0f) { white.r = V; white.g = V; white.b = V; }
            else if (V == 0f) { white.r = 0f; white.g = 0f; white.b = 0f; }
            else
            {
                white.r = 0f; white.g = 0f; white.b = 0f;
                float num = H * 6f;
                int num2 = (int)MathF.Floor(num);
                float num3 = num - num2;
                float num4 = V * (1f - S);
                float num5 = V * (1f - S * num3);
                float num6 = V * (1f - S * (1f - num3));
                switch (num2 + 1)
                {
                    case 0: white.r = V; white.g = num4; white.b = num5; break;
                    case 1: white.r = V; white.g = num6; white.b = num4; break;
                    case 2: white.r = num5; white.g = V; white.b = num4; break;
                    case 3: white.r = num4; white.g = V; white.b = num6; break;
                    case 4: white.r = num4; white.g = num5; white.b = V; break;
                    case 5: white.r = num6; white.g = num4; white.b = V; break;
                    case 6: white.r = V; white.g = num4; white.b = num5; break;
                    case 7: white.r = V; white.g = num6; white.b = num4; break;
                }
            }
            white.a = 1f;
            return white;
        }
        public static void RGBToHSV(Color rgbColor, out float H, out float S, out float V)
        {
            float max = MathF.Max(rgbColor.r, MathF.Max(rgbColor.g, rgbColor.b));
            float min = MathF.Min(rgbColor.r, MathF.Min(rgbColor.g, rgbColor.b));
            float delta = max - min;
            V = max;
            S = max == 0f ? 0f : delta / max;
            if (max == min) { H = 0f; return; }
            if (max == rgbColor.r) H = (rgbColor.g - rgbColor.b) / delta;
            else if (max == rgbColor.g) H = 2f + (rgbColor.b - rgbColor.r) / delta;
            else H = 4f + (rgbColor.r - rgbColor.g) / delta;
            H /= 6f;
            if (H < 0f) H += 1f;
        }
        public override bool Equals(object other) => other is Color c && this == c;
        public override int GetHashCode() => HashCode.Combine(r, g, b, a);
        public override string ToString() => string.Format(CultureInfo.InvariantCulture, "RGBA({0}, {1}, {2}, {3})", r, g, b, a);
    }

    public struct Color32
    {
        public byte r;
        public byte g;
        public byte b;
        public byte a;

        public Color32(byte r, byte g, byte b, byte a) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static implicit operator Color(Color32 c) => new Color(c.r / 255f, c.g / 255f, c.b / 255f, c.a / 255f);
        public static implicit operator Color32(Color c) => new Color32((byte)(Mathf.Clamp01(c.r) * 255f), (byte)(Mathf.Clamp01(c.g) * 255f), (byte)(Mathf.Clamp01(c.b) * 255f), (byte)(Mathf.Clamp01(c.a) * 255f));
    }

    public struct Quaternion
    {
        public float x;
        public float y;
        public float z;
        public float w;

        public Quaternion(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static Quaternion identity => new Quaternion(0f, 0f, 0f, 1f);
        public Vector3 eulerAngles
        {
            get
            {
                Matrix4x4 m = Matrix4x4.Rotate(this);
                float xAngle = MathF.Asin(Mathf.Clamp(-m.m12, -1f, 1f));
                float yAngle;
                float zAngle;
                if (m.m12 > 0.999999f)
                {
                    xAngle = -Mathf.PI * 0.5f;
                    zAngle = 0f;
                    yAngle = MathF.Atan2(-m.m01, m.m00);
                }
                else if (m.m12 < -0.999999f)
                {
                    xAngle = Mathf.PI * 0.5f;
                    zAngle = 0f;
                    yAngle = MathF.Atan2(m.m01, m.m00);
                }
                else
                {
                    zAngle = MathF.Atan2(m.m10, m.m11);
                    yAngle = MathF.Atan2(m.m02, m.m22);
                }

                return new Vector3(xAngle * Mathf.Rad2Deg, yAngle * Mathf.Rad2Deg, zAngle * Mathf.Rad2Deg);
            }
            set
            {
                Quaternion q = Euler(value);
                x = q.x; y = q.y; z = q.z; w = q.w;
            }
        }
        public static Quaternion Euler(float x, float y, float z) => Euler(new Vector3(x, y, z));
        public static Quaternion Euler(Vector3 euler)
        {
            float cx = MathF.Cos(euler.x * Mathf.Deg2Rad * 0.5f);
            float sx = MathF.Sin(euler.x * Mathf.Deg2Rad * 0.5f);
            float cy = MathF.Cos(euler.y * Mathf.Deg2Rad * 0.5f);
            float sy = MathF.Sin(euler.y * Mathf.Deg2Rad * 0.5f);
            float cz = MathF.Cos(euler.z * Mathf.Deg2Rad * 0.5f);
            float sz = MathF.Sin(euler.z * Mathf.Deg2Rad * 0.5f);
            return new Quaternion(
                sx * cy * cz + cx * sy * sz,
                cx * sy * cz - sx * cy * sz,
                cx * cy * sz - sx * sy * cz,
                cx * cy * cz + sx * sy * sz);
        }
        public static Quaternion AngleAxis(float angle, Vector3 axis)
        {
            Vector3 a = axis.normalized;
            float rad = angle * Mathf.Deg2Rad * 0.5f;
            float s = MathF.Sin(rad);
            return new Quaternion(a.x * s, a.y * s, a.z * s, MathF.Cos(rad));
        }
        public static Quaternion LookRotation(Vector3 forward) => LookRotation(forward, Vector3.up);
        public static Quaternion LookRotation(Vector3 forward, Vector3 upwards)
        {
            Vector3 z = forward.normalized;
            if (z.sqrMagnitude < 0.5f)
            {
                z = new Vector3(0f, 0f, 1f);
            }

            Vector3 x = Vector3.Cross(upwards, z);
            if (x.sqrMagnitude < 1e-8f)
            {
                Vector3 fallback = MathF.Abs(z.y) > 0.9f ? new Vector3(1f, 0f, 0f) : new Vector3(0f, 1f, 0f);
                x = Vector3.Cross(fallback, z);
            }

            x = x.normalized;
            Vector3 y = Vector3.Cross(z, x);
            float m00 = x.x, m01 = y.x, m02 = z.x;
            float m10 = x.y, m11 = y.y, m12 = z.y;
            float m20 = x.z, m21 = y.z, m22 = z.z;
            float trace = m00 + m11 + m22;
            if (trace > 0f)
            {
                float s = MathF.Sqrt(trace + 1f) * 2f;
                return new Quaternion((m21 - m12) / s, (m02 - m20) / s, (m10 - m01) / s, 0.25f * s);
            }

            if (m00 > m11 && m00 > m22)
            {
                float s = MathF.Sqrt(1f + m00 - m11 - m22) * 2f;
                return new Quaternion(0.25f * s, (m01 + m10) / s, (m02 + m20) / s, (m21 - m12) / s);
            }

            if (m11 > m22)
            {
                float s = MathF.Sqrt(1f + m11 - m00 - m22) * 2f;
                return new Quaternion((m01 + m10) / s, 0.25f * s, (m12 + m21) / s, (m02 - m20) / s);
            }

            float sz = MathF.Sqrt(1f + m22 - m00 - m11) * 2f;
            return new Quaternion((m02 + m20) / sz, (m12 + m21) / sz, 0.25f * sz, (m10 - m01) / sz);
        }
        public static Quaternion FromToRotation(Vector3 fromDirection, Vector3 toDirection)
        {
            Vector3 from = fromDirection.normalized;
            Vector3 to = toDirection.normalized;
            float dot = Vector3.Dot(from, to);
            if (dot > 0.999999f)
            {
                return identity;
            }

            if (dot < -0.999999f)
            {
                Vector3 axis = MathF.Abs(from.x) < 0.9f ? Vector3.Cross(from, new Vector3(1f, 0f, 0f)) : Vector3.Cross(from, new Vector3(0f, 1f, 0f));
                return AngleAxis(180f, axis.normalized);
            }

            float angle = MathF.Acos(Mathf.Clamp(dot, -1f, 1f)) * Mathf.Rad2Deg;
            return AngleAxis(angle, Vector3.Cross(from, to));
        }
        public static Quaternion Inverse(Quaternion rotation) => new Quaternion(0f - rotation.x, 0f - rotation.y, 0f - rotation.z, rotation.w);
        public static Quaternion Lerp(Quaternion a, Quaternion b, float t)
        {
            t = Mathf.Clamp01(t);
            var result = new Quaternion(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, a.z + (b.z - a.z) * t, a.w + (b.w - a.w) * t);
            float length = MathF.Sqrt(result.x * result.x + result.y * result.y + result.z * result.z + result.w * result.w);
            if (length > 1e-8f)
            {
                result = new Quaternion(result.x / length, result.y / length, result.z / length, result.w / length);
            }

            return result;
        }
        public static Quaternion operator *(Quaternion lhs, Quaternion rhs) => new Quaternion(
            lhs.w * rhs.x + lhs.x * rhs.w + lhs.y * rhs.z - lhs.z * rhs.y,
            lhs.w * rhs.y + lhs.y * rhs.w + lhs.z * rhs.x - lhs.x * rhs.z,
            lhs.w * rhs.z + lhs.z * rhs.w + lhs.x * rhs.y - lhs.y * rhs.x,
            lhs.w * rhs.w - lhs.x * rhs.x - lhs.y * rhs.y - lhs.z * rhs.z);
        public static Vector3 operator *(Quaternion rotation, Vector3 point)
        {
            Vector3 u = new Vector3(rotation.x, rotation.y, rotation.z);
            Vector3 uv = Vector3.Cross(u, point);
            Vector3 uuv = Vector3.Cross(u, uv);
            return point + (uv * (rotation.w * 2f) + uuv * 2f);
        }
        public static bool operator ==(Quaternion lhs, Quaternion rhs) => lhs.x == rhs.x && lhs.y == rhs.y && lhs.z == rhs.z && lhs.w == rhs.w;
        public static bool operator !=(Quaternion lhs, Quaternion rhs) => !(lhs == rhs);
        public string ToString(string format) => string.Format(CultureInfo.InvariantCulture, "({0}, {1}, {2}, {3})", x.ToString(format, CultureInfo.InvariantCulture), y.ToString(format, CultureInfo.InvariantCulture), z.ToString(format, CultureInfo.InvariantCulture), w.ToString(format, CultureInfo.InvariantCulture));
        public override string ToString() => ToString("F5");
        public override bool Equals(object other) => other is Quaternion q && this == q;
        public override int GetHashCode() => HashCode.Combine(x, y, z, w);
    }

    public struct Matrix4x4
    {
        public float m00, m10, m20, m30;
        public float m01, m11, m21, m31;
        public float m02, m12, m22, m32;
        public float m03, m13, m23, m33;

        public static Matrix4x4 identity => new Matrix4x4 { m00 = 1f, m11 = 1f, m22 = 1f, m33 = 1f };
        public static Matrix4x4 TRS(Vector3 pos, Quaternion q, Vector3 s) => Translate(pos) * Rotate(q) * Scale(s);
        public static Matrix4x4 Translate(Vector3 vector) { Matrix4x4 m = identity; m.m03 = vector.x; m.m13 = vector.y; m.m23 = vector.z; return m; }
        public static Matrix4x4 Scale(Vector3 vector) { Matrix4x4 m = identity; m.m00 = vector.x; m.m11 = vector.y; m.m22 = vector.z; return m; }
        public static Matrix4x4 Rotate(Quaternion q) { Matrix4x4 m = identity; float x = q.x * 2f, y = q.y * 2f, z = q.z * 2f; float xx = q.x * x, yy = q.y * y, zz = q.z * z; float xy = q.x * y, xz = q.x * z, yz = q.y * z; float wx = q.w * x, wy = q.w * y, wz = q.w * z; m.m00 = 1f - (yy + zz); m.m10 = xy + wz; m.m20 = xz - wy; m.m01 = xy - wz; m.m11 = 1f - (xx + zz); m.m21 = yz + wx; m.m02 = xz + wy; m.m12 = yz - wx; m.m22 = 1f - (xx + yy); return m; }
        public void SetTRS(Vector3 pos, Quaternion q, Vector3 s) { this = TRS(pos, q, s); }
        public static Matrix4x4 operator *(Matrix4x4 lhs, Matrix4x4 rhs)
        {
            Matrix4x4 r = default;
            r.m00 = lhs.m00 * rhs.m00 + lhs.m01 * rhs.m10 + lhs.m02 * rhs.m20 + lhs.m03 * rhs.m30;
            r.m01 = lhs.m00 * rhs.m01 + lhs.m01 * rhs.m11 + lhs.m02 * rhs.m21 + lhs.m03 * rhs.m31;
            r.m02 = lhs.m00 * rhs.m02 + lhs.m01 * rhs.m12 + lhs.m02 * rhs.m22 + lhs.m03 * rhs.m32;
            r.m03 = lhs.m00 * rhs.m03 + lhs.m01 * rhs.m13 + lhs.m02 * rhs.m23 + lhs.m03 * rhs.m33;
            r.m10 = lhs.m10 * rhs.m00 + lhs.m11 * rhs.m10 + lhs.m12 * rhs.m20 + lhs.m13 * rhs.m30;
            r.m11 = lhs.m10 * rhs.m01 + lhs.m11 * rhs.m11 + lhs.m12 * rhs.m21 + lhs.m13 * rhs.m31;
            r.m12 = lhs.m10 * rhs.m02 + lhs.m11 * rhs.m12 + lhs.m12 * rhs.m22 + lhs.m13 * rhs.m32;
            r.m13 = lhs.m10 * rhs.m03 + lhs.m11 * rhs.m13 + lhs.m12 * rhs.m23 + lhs.m13 * rhs.m33;
            r.m20 = lhs.m20 * rhs.m00 + lhs.m21 * rhs.m10 + lhs.m22 * rhs.m20 + lhs.m23 * rhs.m30;
            r.m21 = lhs.m20 * rhs.m01 + lhs.m21 * rhs.m11 + lhs.m22 * rhs.m21 + lhs.m23 * rhs.m31;
            r.m22 = lhs.m20 * rhs.m02 + lhs.m21 * rhs.m12 + lhs.m22 * rhs.m22 + lhs.m23 * rhs.m32;
            r.m23 = lhs.m20 * rhs.m03 + lhs.m21 * rhs.m13 + lhs.m22 * rhs.m23 + lhs.m23 * rhs.m33;
            r.m30 = lhs.m30 * rhs.m00 + lhs.m31 * rhs.m10 + lhs.m32 * rhs.m20 + lhs.m33 * rhs.m30;
            r.m31 = lhs.m30 * rhs.m01 + lhs.m31 * rhs.m11 + lhs.m32 * rhs.m21 + lhs.m33 * rhs.m31;
            r.m32 = lhs.m30 * rhs.m02 + lhs.m31 * rhs.m12 + lhs.m32 * rhs.m22 + lhs.m33 * rhs.m32;
            r.m33 = lhs.m30 * rhs.m03 + lhs.m31 * rhs.m13 + lhs.m32 * rhs.m23 + lhs.m33 * rhs.m33;
            return r;
        }
        public Vector4 GetColumn(int index) => index switch
        {
            0 => new Vector4(m00, m10, m20, m30),
            1 => new Vector4(m01, m11, m21, m31),
            2 => new Vector4(m02, m12, m22, m32),
            _ => new Vector4(m03, m13, m23, m33)
        };
        public void SetRow(int index, Vector4 row)
        {
            switch (index)
            {
                case 0: m00 = row.x; m01 = row.y; m02 = row.z; m03 = row.w; break;
                case 1: m10 = row.x; m11 = row.y; m12 = row.z; m13 = row.w; break;
                case 2: m20 = row.x; m21 = row.y; m22 = row.z; m23 = row.w; break;
                case 3: m30 = row.x; m31 = row.y; m32 = row.z; m33 = row.w; break;
            }
        }
        public float this[int index]
        {
            get => index switch { 0 => m00, 1 => m10, 2 => m20, 3 => m30, 4 => m01, 5 => m11, 6 => m21, 7 => m31, 8 => m02, 9 => m12, 10 => m22, 11 => m32, 12 => m03, 13 => m13, 14 => m23, 15 => m33, _ => 0f };
            set { switch (index) { case 0: m00 = value; break; case 1: m10 = value; break; case 2: m20 = value; break; case 3: m30 = value; break; case 4: m01 = value; break; case 5: m11 = value; break; case 6: m21 = value; break; case 7: m31 = value; break; case 8: m02 = value; break; case 9: m12 = value; break; case 10: m22 = value; break; case 11: m32 = value; break; case 12: m03 = value; break; case 13: m13 = value; break; case 14: m23 = value; break; case 15: m33 = value; break; } }
        }
        public Matrix4x4 inverse => Inverse(this);
        public static Matrix4x4 Inverse(Matrix4x4 m)
        {
            float[,] a = new float[4, 8];
            for (int r = 0; r < 4; r++)
            {
                for (int c = 0; c < 4; c++)
                {
                    a[r, c] = m[c * 4 + r];
                }

                a[r, 4 + r] = 1f;
            }

            for (int col = 0; col < 4; col++)
            {
                int pivot = col;
                float best = MathF.Abs(a[col, col]);
                for (int r = col + 1; r < 4; r++)
                {
                    float v = MathF.Abs(a[r, col]);
                    if (v > best)
                    {
                        best = v;
                        pivot = r;
                    }
                }

                if (best < 1e-12f)
                {
                    return identity;
                }

                if (pivot != col)
                {
                    for (int c = 0; c < 8; c++)
                    {
                        float t = a[col, c];
                        a[col, c] = a[pivot, c];
                        a[pivot, c] = t;
                    }
                }

                float d = a[col, col];
                for (int c = 0; c < 8; c++)
                {
                    a[col, c] /= d;
                }

                for (int r = 0; r < 4; r++)
                {
                    if (r == col)
                    {
                        continue;
                    }

                    float f = a[r, col];
                    if (f == 0f)
                    {
                        continue;
                    }

                    for (int c = 0; c < 8; c++)
                    {
                        a[r, c] -= f * a[col, c];
                    }
                }
            }

            Matrix4x4 result = default;
            for (int r = 0; r < 4; r++)
            {
                for (int c = 0; c < 4; c++)
                {
                    result[c * 4 + r] = a[r, 4 + c];
                }
            }

            return result;
        }
        public Vector3 MultiplyPoint(Vector3 point) => MultiplyPoint3x4(point);
        public Vector3 MultiplyPoint3x4(Vector3 point) => new Vector3(
            m00 * point.x + m01 * point.y + m02 * point.z + m03,
            m10 * point.x + m11 * point.y + m12 * point.z + m13,
            m20 * point.x + m21 * point.y + m22 * point.z + m23);
    }

    public struct Bounds
    {
        private Vector3 m_Center;
        private Vector3 m_Size;

        public Vector3 center { get => m_Center; set => m_Center = value; }
        public Vector3 size { get => m_Size; set => m_Size = value; }

        public Bounds(Vector3 center, Vector3 size) { this.center = center; this.size = size; }
        public Vector3 extents { get => size * 0.5f; set => size = value * 2f; }
        public Vector3 min { get => center - extents; set { Vector3 oldMax = max; size = oldMax - value; center = (value + oldMax) * 0.5f; } }
        public Vector3 max { get => center + extents; set { Vector3 oldMin = min; size = value - oldMin; center = (oldMin + value) * 0.5f; } }
        public void SetMinMax(Vector3 min, Vector3 max) { center = (min + max) * 0.5f; size = max - min; }
        public Vector3 ClosestPoint(Vector3 point) => new Vector3(
            Mathf.Clamp(point.x, min.x, max.x),
            Mathf.Clamp(point.y, min.y, max.y),
            Mathf.Clamp(point.z, min.z, max.z));
    }

    public struct LayerMask
    {
        private static readonly object layerGate = new();
        private static readonly Dictionary<string, int> layerNames = new(StringComparer.Ordinal)
        {
            ["Default"] = 0,
            ["TransparentFX"] = 1,
            ["Ignore Raycast"] = 2,
            ["Water"] = 4,
            ["UI"] = 5,
            ["World"] = 8,
            ["WorldSkybox"] = 9
        };
        private static int nextCustomLayer = 10;

        private int m_Value;

        public int value { get => m_Value; set => m_Value = value; }

        public static int NameToLayer(string layerName)
        {
            if (string.IsNullOrEmpty(layerName))
            {
                return -1;
            }

            lock (layerGate)
            {
                if (layerNames.TryGetValue(layerName, out int existing))
                {
                    return existing;
                }

                while (nextCustomLayer < 32 && layerNames.ContainsValue(nextCustomLayer))
                {
                    nextCustomLayer++;
                }

                int assigned = nextCustomLayer < 32 ? nextCustomLayer++ : 31;
                layerNames[layerName] = assigned;
                return assigned;
            }
        }

        public static int GetMask(params string[] layerNames)
        {
            if (layerNames is null)
            {
                return 0;
            }

            int mask = 0;
            foreach (string name in layerNames)
            {
                int layer = NameToLayer(name);
                if (layer >= 0 && layer < 32)
                {
                    mask |= 1 << layer;
                }
            }

            return mask;
        }

        public static implicit operator int(LayerMask mask) => mask.value;
        public static implicit operator LayerMask(int intVal) => new LayerMask { value = intVal };
    }
}
