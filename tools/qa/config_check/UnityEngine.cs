// Stand-ins for the few UnityEngine types the simulation uses, with Unity's formulas.
using System;
namespace UnityEngine
{
    [AttributeUsage(AttributeTargets.All)] public sealed class SerializeField : Attribute { }
    [AttributeUsage(AttributeTargets.All)] public sealed class TooltipAttribute : Attribute { public TooltipAttribute(string t) { } }
    [AttributeUsage(AttributeTargets.All)] public sealed class HeaderAttribute : Attribute { public HeaderAttribute(string t) { } }
    public static class Mathf
    {
        public const float PI = MathF.PI, Deg2Rad = PI / 180f, Rad2Deg = 180f / PI, Infinity = float.PositiveInfinity, Epsilon = 1.401298E-45f;
        public static float Abs(float v) => Math.Abs(v); public static int Abs(int v) => Math.Abs(v);
        public static float Sin(float v) => (float)Math.Sin(v); public static float Cos(float v) => (float)Math.Cos(v); public static float Tan(float v) => (float)Math.Tan(v);
        public static float Asin(float v) => (float)Math.Asin(v); public static float Acos(float v) => (float)Math.Acos(v);
        public static float Atan2(float a, float b) => (float)Math.Atan2(a, b); public static float Atan(float a) => (float)Math.Atan(a);
        public static float Sqrt(float v) => (float)Math.Sqrt(v); public static float Exp(float v) => (float)Math.Exp(v); public static float Log(float v) => (float)Math.Log(v);
        public static float Pow(float a, float b) => (float)Math.Pow(a, b); public static float Sign(float v) => v >= 0f ? 1f : -1f;
        public static float Floor(float v) => (float)Math.Floor(v); public static float Ceil(float v) => (float)Math.Ceiling(v); public static float Round(float v) => (float)Math.Round(v);
        public static int FloorToInt(float v) => (int)Math.Floor(v); public static int CeilToInt(float v) => (int)Math.Ceiling(v); public static int RoundToInt(float v) => (int)Math.Round(v);
        public static float Max(float a, float b) => a > b ? a : b; public static float Min(float a, float b) => a < b ? a : b;
        public static int Max(int a, int b) => a > b ? a : b; public static int Min(int a, int b) => a < b ? a : b;
        public static float Max(params float[] v) { float r = v[0]; foreach (float x in v) if (x > r) r = x; return r; }
        public static float Min(params float[] v) { float r = v[0]; foreach (float x in v) if (x < r) r = x; return r; }
        public static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v; public static int Clamp(int v, int a, int b) => v < a ? a : v > b ? b : v;
        public static float Clamp01(float v) => Clamp(v, 0f, 1f);
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t); public static float LerpUnclamped(float a, float b, float t) => a + (b - a) * t;
        public static float InverseLerp(float a, float b, float v) => a != b ? Clamp01((v - a) / (b - a)) : 0f;
        public static float Repeat(float t, float l) => Clamp(t - Floor(t / l) * l, 0f, l);
        public static float DeltaAngle(float a, float b) { float d = Repeat(b - a, 360f); return d > 180f ? d - 360f : d; }
        public static float LerpAngle(float a, float b, float t) => a + DeltaAngle(a, b) * Clamp01(t);
        public static float MoveTowards(float c, float t, float m) => Abs(t - c) <= m ? t : c + Sign(t - c) * m;
        public static float MoveTowardsAngle(float c, float t, float m) { float d = DeltaAngle(c, t); return -m < d && d < m ? t : MoveTowards(c, c + d, m); }
        public static float SmoothStep(float a, float b, float t) { t = Clamp01(t); t = -2f * t * t * t + 3f * t * t; return b * t + a * (1f - t); }
        public static bool Approximately(float a, float b) => Abs(b - a) < Max(1E-06f * Max(Abs(a), Abs(b)), Epsilon * 8f);
    }
    public struct Vector2 : IEquatable<Vector2>
    {
        public float x, y; public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 zero => default; public static Vector2 up => new Vector2(0, 1); public static Vector2 one => new Vector2(1, 1); public static Vector2 right => new Vector2(1, 0);
        public float sqrMagnitude => x * x + y * y; public float magnitude => Mathf.Sqrt(sqrMagnitude);
        public Vector2 normalized { get { float m = magnitude; return m > 1E-05f ? new Vector2(x / m, y / m) : zero; } }
        public static Vector2 operator +(Vector2 a, Vector2 b) => new Vector2(a.x + b.x, a.y + b.y); public static Vector2 operator -(Vector2 a, Vector2 b) => new Vector2(a.x - b.x, a.y - b.y);
        public static Vector2 operator -(Vector2 a) => new Vector2(-a.x, -a.y);
        public static Vector2 operator *(Vector2 a, float f) => new Vector2(a.x * f, a.y * f); public static Vector2 operator *(float f, Vector2 a) => a * f; public static Vector2 operator /(Vector2 a, float f) => new Vector2(a.x / f, a.y / f);
        public static bool operator ==(Vector2 a, Vector2 b) => (a - b).sqrMagnitude < 9.99999944E-11f; public static bool operator !=(Vector2 a, Vector2 b) => !(a == b);
        public static Vector2 ClampMagnitude(Vector2 v, float m) => v.sqrMagnitude > m * m ? v.normalized * m : v;
        public static Vector2 MoveTowards(Vector2 c, Vector2 t, float m) { Vector2 d = t - c; float l = d.magnitude; return l == 0f || l <= m ? t : c + d / l * m; }
        public static float Distance(Vector2 a, Vector2 b) => (a - b).magnitude; public static float Dot(Vector2 a, Vector2 b) => a.x * b.x + a.y * b.y;
        public bool Equals(Vector2 o) => x == o.x && y == o.y; public override bool Equals(object o) => o is Vector2 v && Equals(v); public override int GetHashCode() => HashCode.Combine(x, y);
        public override string ToString() => "(" + x + ", " + y + ")";
    }
    public struct Vector3 : IEquatable<Vector3>
    { public string ToString(string f) => "(" + x.ToString(f) + ", " + y.ToString(f) + ", " + z.ToString(f) + ")"; 
        public float x, y, z; public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; } public Vector3(float x, float y) : this(x, y, 0f) { }
        public static Vector3 zero => default; public static Vector3 one => new Vector3(1, 1, 1); public static Vector3 up => new Vector3(0, 1, 0); public static Vector3 down => new Vector3(0, -1, 0);
        public static Vector3 forward => new Vector3(0, 0, 1); public static Vector3 back => new Vector3(0, 0, -1); public static Vector3 right => new Vector3(1, 0, 0); public static Vector3 left => new Vector3(-1, 0, 0);
        public float sqrMagnitude => x * x + y * y + z * z; public float magnitude => Mathf.Sqrt(sqrMagnitude);
        public Vector3 normalized => Normalize(this); public void Normalize() => this = Normalize(this);
        public static Vector3 Normalize(Vector3 v) { float m = v.magnitude; return m > 1E-05f ? v / m : zero; }
        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z); public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator -(Vector3 a) => new Vector3(-a.x, -a.y, -a.z); public static Vector3 operator *(Vector3 a, float f) => new Vector3(a.x * f, a.y * f, a.z * f);
        public static Vector3 operator *(float f, Vector3 a) => a * f; public static Vector3 operator /(Vector3 a, float f) => new Vector3(a.x / f, a.y / f, a.z / f);
        public static bool operator ==(Vector3 a, Vector3 b) => (a - b).sqrMagnitude < 9.99999944E-11f; public static bool operator !=(Vector3 a, Vector3 b) => !(a == b);
        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z; public static float Distance(Vector3 a, Vector3 b) => (a - b).magnitude; public static float SqrMagnitude(Vector3 a) => a.sqrMagnitude;
        public static Vector3 Cross(Vector3 a, Vector3 b) => new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        public static float Angle(Vector3 a, Vector3 b) { float d = Mathf.Sqrt(a.sqrMagnitude * b.sqrMagnitude); return d < 1E-15f ? 0f : (float)Math.Acos(Mathf.Clamp(Dot(a, b) / d, -1f, 1f)) * 57.29578f; }
        public static Vector3 ClampMagnitude(Vector3 v, float m) => v.sqrMagnitude > m * m ? v.normalized * m : v;
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t) => a + (b - a) * Mathf.Clamp01(t); public static Vector3 Scale(Vector3 a, Vector3 b) => new Vector3(a.x * b.x, a.y * b.y, a.z * b.z);
        public static Vector3 MoveTowards(Vector3 c, Vector3 t, float m) { Vector3 d = t - c; float l = d.magnitude; return l == 0f || l <= m ? t : c + d / l * m; }
        public static Vector3 Project(Vector3 v, Vector3 n) => n * (Dot(v, n) / n.sqrMagnitude); public static Vector3 ProjectOnPlane(Vector3 v, Vector3 n) => v - Project(v, n);
        public bool Equals(Vector3 o) => x == o.x && y == o.y && z == o.z; public override bool Equals(object o) => o is Vector3 v && Equals(v); public override int GetHashCode() => HashCode.Combine(x, y, z);
        public override string ToString() => "(" + x + ", " + y + ", " + z + ")";
    }
    public struct Quaternion
    {
        public float x, y, z, w; public Quaternion(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static Quaternion identity => new Quaternion(0, 0, 0, 1);
        public static Quaternion AngleAxis(float d, Vector3 a) { a.Normalize(); float h = d * Mathf.Deg2Rad * 0.5f, s = Mathf.Sin(h); return new Quaternion(a.x * s, a.y * s, a.z * s, Mathf.Cos(h)); }
        public static Quaternion Euler(float x, float y, float z) => AngleAxis(y, Vector3.up) * AngleAxis(x, Vector3.right) * AngleAxis(z, Vector3.forward);
        public static Quaternion LookRotation(Vector3 d) => Euler(-Mathf.Asin(d.normalized.y) * Mathf.Rad2Deg, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0f);
        /// <summary>Without roll.</summary>
        public Vector3 eulerAngles { get { Vector3 f = this * Vector3.forward; return new Vector3(Mathf.Repeat(-Mathf.Asin(Mathf.Clamp(f.y, -1f, 1f)) * Mathf.Rad2Deg, 360f), Mathf.Repeat(Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg, 360f), 0f); } }
        public static Quaternion Inverse(Quaternion q) => new Quaternion(-q.x, -q.y, -q.z, q.w);
        public static Quaternion operator *(Quaternion a, Quaternion b) => new Quaternion(a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y, a.w * b.y + a.y * b.w + a.z * b.x - a.x * b.z, a.w * b.z + a.z * b.w + a.x * b.y - a.y * b.x, a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z);
        public static Vector3 operator *(Quaternion q, Vector3 v) { var u = new Vector3(q.x, q.y, q.z); Vector3 t = 2f * Vector3.Cross(u, v); return v + q.w * t + Vector3.Cross(u, t); }
    }
    public struct Ray { public Vector3 origin, direction; public Ray(Vector3 o, Vector3 d) { origin = o; direction = d.normalized; } }
    public struct Bounds
    {
        public Vector3 center, size; public Bounds(Vector3 c, Vector3 s) { center = c; size = s; } public Vector3 extents => size * 0.5f;
        public Vector3 min => center - size * 0.5f; public Vector3 max => center + size * 0.5f;
        public bool Contains(Vector3 p) { Vector3 a = min, b = max; return p.x >= a.x && p.x <= b.x && p.y >= a.y && p.y <= b.y && p.z >= a.z && p.z <= b.z; }
        public bool IntersectRay(Ray r, out float distance)
        {
            distance = 0f; float near = float.NegativeInfinity, far = float.PositiveInfinity; Vector3 a = min, b = max;
            if (!Slab(r.origin.x, r.direction.x, a.x, b.x, ref near, ref far) || !Slab(r.origin.y, r.direction.y, a.y, b.y, ref near, ref far) || !Slab(r.origin.z, r.direction.z, a.z, b.z, ref near, ref far) || far < 0f) return false;
            distance = near; return true;
        }
        private static bool Slab(float o, float d, float a, float b, ref float near, ref float far)
        {
            if (Math.Abs(d) < 1e-12f) return o >= a && o <= b;
            float t1 = (a - o) / d, t2 = (b - o) / d; if (t1 > t2) (t1, t2) = (t2, t1); near = Math.Max(near, t1); far = Math.Min(far, t2); return near <= far;
        }
    }
}
