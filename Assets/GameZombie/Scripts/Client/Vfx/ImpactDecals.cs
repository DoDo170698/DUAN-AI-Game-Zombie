using UnityEngine;
using UnityEngine.Rendering;

namespace GameZombie.Client
{
    /// <summary>A fixed pool of marks on the world, drawn in one instanced call. The oldest mark makes room for a new one.</summary>
    internal sealed class ImpactDecals
    {
        private const float Depth = 0.15f, FadeSeconds = 5f;
        private static readonly int MarkId = Shader.PropertyToID("_Mark");

        private readonly Matrix4x4[] _boxes;
        private readonly Vector4[] _marks;
        private readonly float[] _age, _opacity, _grow;
        private readonly float _keepSeconds;
        private readonly MaterialPropertyBlock _properties = new MaterialPropertyBlock();
        private readonly Mesh _box;
        private readonly Material _material;
        private int _next, _count;

        /// <param name="keepSeconds">A mark fades after this long.</param>
        public ImpactDecals(int capacity, float keepSeconds, Mesh box, Material material)
        {
            _boxes = new Matrix4x4[capacity];
            _marks = new Vector4[capacity];
            _age = new float[capacity];
            _opacity = new float[capacity];
            _grow = new float[capacity];
            _keepSeconds = keepSeconds;
            _box = box;
            _material = material;
            _properties.SetVectorArray(MarkId, _marks);
        }

        /// <param name="right">Where the right side of the picture points; the part along the surface counts.</param>
        /// <param name="growSeconds">Time to reach the full size; zero is at once.</param>
        public void Add(Vector3 point, Vector3 normal, Vector3 right, float size, int cell, float opacity, float growSeconds)
        {
            right = Vector3.ProjectOnPlane(right, normal);
            if (right.sqrMagnitude < 1e-4f) right = Vector3.ProjectOnPlane(Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right, normal);
            _boxes[_next] = Matrix4x4.TRS(point, Quaternion.LookRotation(normal, Vector3.Cross(normal, right)), new Vector3(size, size, Mathf.Max(Depth, size * 0.12f)));
            _marks[_next] = new Vector4(cell, opacity, growSeconds > 0f ? 0.3f : 1f, size);
            _age[_next] = 0f;
            _opacity[_next] = opacity;
            _grow[_next] = growSeconds;
            _next = (_next + 1) % _boxes.Length;
            _count = Mathf.Min(_count + 1, _boxes.Length);
        }

        public void Draw(float dt)
        {
            if (_count == 0) return;
            for (int i = 0; i < _count; i++)
            {
                _age[i] += dt;
                _marks[i].y = _opacity[i] * Mathf.Clamp01((_keepSeconds + FadeSeconds - _age[i]) / FadeSeconds);
                if (_grow[i] > 0f) _marks[i].z = Mathf.Lerp(0.3f, 1f, Mathf.Sqrt(Mathf.Clamp01(_age[i] / _grow[i])));
            }
            _properties.SetVectorArray(MarkId, _marks);
            var parameters = new RenderParams(_material)
            {
                worldBounds = new Bounds(Vector3.zero, Vector3.one * 1000f), shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false, matProps = _properties
            };
            Graphics.RenderMeshInstanced(parameters, _box, 0, _boxes, _count);
        }
    }
}
