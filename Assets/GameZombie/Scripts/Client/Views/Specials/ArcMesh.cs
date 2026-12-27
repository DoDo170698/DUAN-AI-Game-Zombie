using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameZombie.Client
{
    /// <summary>
    /// Arcs, rings, trails and spots of light: ribbons turned to the eye, all in one mesh that is written anew in every frame that
    /// needs one. So any number of them is one draw call, and an empty frame costs nothing.
    /// </summary>
    internal sealed class ArcMesh
    {
        public const int MostPoints = 2400;
        /// <summary>Half as wide, in metres for every metre from the eye: from afar an arc must not get thinner than a few pixels.</summary>
        private const float Thinnest = 0.0026f;
        /// <summary>And right before the eye it must not become a wall of light.</summary>
        private const float Widest = 0.035f;
        private const int RingPoints = 49;
        private const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontResetBoneBounds;

        [StructLayout(LayoutKind.Sequential)]
        private struct Vertex { public Vector3 Place; public Color Color; public Vector2 Across; }

        private static readonly VertexAttributeDescriptor[] s_Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.Float32, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2)
        };

        private readonly Vertex[] _vertices = new Vertex[MostPoints * 2];
        private readonly ushort[] _indices = new ushort[MostPoints * 6];
        private readonly Vector3[] _ring = new Vector3[RingPoints];
        private readonly Material _material;
        private Mesh _mesh;
        private Vector3 _eye;
        private int _points, _used;

        public ArcMesh(Material material) => _material = material;

        /// <summary>Points of the last frame.</summary>
        public int Points => _points;

        public void Begin(Vector3 eye)
        {
            _eye = eye;
            _points = _used = 0;
        }

        /// <param name="half">Metres from the middle to the end of the light around it; the hot middle is a tenth of that.</param>
        /// <param name="color">May be brighter than white. Alpha: how much of a hot middle there is.</param>
        /// <param name="flat">Lies on the ground instead of turning to the eye.</param>
        public void Strip(Vector3[] path, int count, float half, Color color, bool flat = false) => Strip(path, count, half, color, color, flat);

        public void Strip(Vector3[] path, int count, float half, Color start, Color end, bool flat)
        {
            if (count < 2 || _points + count > MostPoints) return;
            for (int i = 0; i < count; i++)
            {
                Vector3 at = path[i], way = path[Mathf.Min(i + 1, count - 1)] - path[Mathf.Max(i - 1, 0)], look = _eye - at;
                Vector3 across = Vector3.Cross(way, flat ? Vector3.up : look).normalized * Width(half, look.magnitude, flat);
                Color color = Color.Lerp(start, end, i / (count - 1f));
                Put(at - across, color, new Vector2(-1f, 0f));
                Put(at + across, color, new Vector2(1f, 0f));
                if (i > 0) Join();
            }
        }

        /// <summary>Upright, and so the same from every side: what flies round someone in a circle.</summary>
        public void Band(Vector3[] path, int count, float half, Color start, Color end)
        {
            if (count < 2 || _points + count > MostPoints) return;
            for (int i = 0; i < count; i++)
            {
                // Thin as air: where it turns its edge to the eye it fades instead of ending in a hard line.
                Vector3 way = path[Mathf.Min(i + 1, count - 1)] - path[Mathf.Max(i - 1, 0)];
                float facing = Mathf.Abs(Vector3.Dot(Vector3.Cross(way, Vector3.up).normalized, (_eye - path[i]).normalized));
                Color color = Color.Lerp(start, end, i / (count - 1f)) * facing;
                Put(path[i] + Vector3.down * half, color, new Vector2(-1f, 0f));
                Put(path[i] + Vector3.up * half, color, new Vector2(1f, 0f));
                if (i > 0) Join();
            }
        }

        private static float Width(float half, float far, bool flat) => Mathf.Max(flat ? half : Mathf.Min(half, far * Widest), far * Thinnest);

        /// <summary>A round glow.</summary>
        public void Spot(Vector3 at, float radius, Color color)
        {
            if (_points + 2 > MostPoints) return;
            Vector3 look = (_eye - at).normalized, side = Vector3.Cross(Vector3.up, look).normalized * radius, up = Vector3.Cross(look, side);
            for (int end = -1; end <= 1; end += 2)
            {
                Put(at + up * end - side, color, new Vector2(-1f, end));
                Put(at + up * end + side, color, new Vector2(1f, end));
                if (end > 0) Join();
            }
        }

        /// <summary>On the ground.</summary>
        public void Ring(Vector3 center, float radius, float half, Color color)
        {
            for (int i = 0; i < RingPoints; i++)
            {
                float angle = i * 2f * Mathf.PI / (RingPoints - 1);
                _ring[i] = center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            }
            Strip(_ring, RingPoints, half, color, true);
        }

        private void Put(Vector3 place, Color color, Vector2 across) => _vertices[_points++] = new Vertex { Place = place, Color = color, Across = across };

        /// <summary>The last two pairs of points.</summary>
        private void Join()
        {
            int a = _points - 4;
            _indices[_used++] = (ushort)a;
            _indices[_used++] = (ushort)(a + 1);
            _indices[_used++] = (ushort)(a + 2);
            _indices[_used++] = (ushort)(a + 2);
            _indices[_used++] = (ushort)(a + 1);
            _indices[_used++] = (ushort)(a + 3);
        }

        public void Draw()
        {
            if (_used == 0) return;
            if (_mesh == null)
            {
                _mesh = new Mesh { name = "Arcs", hideFlags = HideFlags.HideAndDontSave };
                _mesh.MarkDynamic();
                _mesh.SetVertexBufferParams(_vertices.Length, s_Layout);
                _mesh.SetIndexBufferParams(_indices.Length, IndexFormat.UInt16);
                _mesh.subMeshCount = 1;
            }
            var bounds = new Bounds(_eye, Vector3.one * 200f);
            _mesh.SetVertexBufferData(_vertices, 0, 0, _points, 0, Quiet);
            _mesh.SetIndexBufferData(_indices, 0, 0, _used, Quiet);
            _mesh.SetSubMesh(0, new SubMeshDescriptor(0, _used) { bounds = bounds, vertexCount = _points }, Quiet);
            _mesh.bounds = bounds;
            SpecialDraw.Glow(_mesh, _material, bounds);
        }

        public void Release()
        {
            if (_mesh == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(_mesh);
            else UnityEngine.Object.DestroyImmediate(_mesh);
            _mesh = null;
        }

        // ---- Shapes

        /// <summary>A crooked way from one point to another, always the same for the same number. rough: 1 for an arc through the air.</summary>
        public static void Crook(Vector3[] path, int count, Vector3 from, Vector3 to, Vector3 bow, float rough, uint shape)
        {
            const float bends = 5f, kinks = 13f;
            float length = Vector3.Distance(from, to);
            for (int i = 0; i < count; i++)
            {
                float t = i / (count - 1f), arch = 4f * t * (1f - t);
                Vector3 aside = Bend(shape, 0, t * bends) * 0.15f + Bend(shape, 40, t * kinks) * 0.075f + Aside(shape, 80 + (uint)i) * 0.035f;
                path[i] = Vector3.Lerp(from, to, t) + bow * arch + aside * (length * rough * Mathf.Min(1f, arch * 2f));
            }
        }

        private static Vector3 Bend(uint shape, uint first, float at)
        {
            uint bend = (uint)at;
            return Vector3.Lerp(Aside(shape, first + bend), Aside(shape, first + bend + 1), at - bend);
        }

        private static Vector3 Aside(uint shape, uint what) => new Vector3(Chance(shape, what * 3) - 0.5f, Chance(shape, what * 3 + 1) - 0.5f, Chance(shape, what * 3 + 2) - 0.5f);

        /// <summary>From 0 to 1, always the same for the same two numbers.</summary>
        public static float Chance(uint shape, uint what)
        {
            unchecked
            {
                uint h = shape * 2654435761u ^ what * 19349663u;
                h = (h ^ h >> 13) * 1274126177u;
                h = (h ^ h >> 16) * 2246822519u;
                return (h >> 8) / 16777216f;
            }
        }
    }

    /// <summary>What the props draw. A tool that takes pictures without a running game listens here instead.</summary>
    internal static class SpecialDraw
    {
        // Field names are Unity's: RenderMeshInstanced finds them by name.
        public struct Instance { public Matrix4x4 objectToWorld, prevObjectToWorld; }

        public static Action<Mesh, Material, Matrix4x4> Recorder;

        public static void Glow(Mesh mesh, Material material, Bounds bounds)
        {
            if (Recorder != null)
            {
                Recorder(mesh, material, Matrix4x4.identity);
                return;
            }
            var parameters = new RenderParams(material) { worldBounds = bounds, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, motionVectorMode = MotionVectorGenerationMode.Camera };
            Graphics.RenderMesh(parameters, mesh, 0, Matrix4x4.identity);
        }

        public static void Solid(Mesh mesh, Material material, Bounds bounds, Instance[] at, int count, bool shadows)
        {
            if (Recorder != null)
            {
                for (int i = 0; i < count; i++) Recorder(mesh, material, at[i].objectToWorld);
                return;
            }
            var parameters = new RenderParams(material)
            {
                worldBounds = bounds, receiveShadows = true, shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off, motionVectorMode = MotionVectorGenerationMode.Object
            };
            Graphics.RenderMeshInstanced(parameters, mesh, 0, at, count);
        }
    }
}
