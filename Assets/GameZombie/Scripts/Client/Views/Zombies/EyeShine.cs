using GameZombie.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameZombie.Client
{
    /// <summary>
    /// Eyes throw the light of a lamp back to where it came from, so one only sees it along one's own beam: two small dull
    /// points, in a street without lamps the first one knows of a zombie that looks this way. The dead have none, and neither
    /// has a mannequin that is still taken for a real one.
    /// </summary>
    internal sealed class EyeShine
    {
        private const int Most = 40, Sides = 6, Corners = Sides + 1;
        private const float Radius = 0.011f, LeastPixels = 1.7f, InFront = 0.015f, Reach = 31f, Brightest = 0.32f;
        /// <summary>The place of the streak texture that is full.</summary>
        internal static readonly Vector2 White = new Vector2(0.82f, 0.5f);
        private static readonly Color Amber = new Color(1f, 0.84f, 0.58f);

        private readonly Material _material;
        private readonly Mesh _mesh = new Mesh { name = "Eyes" };
        private readonly Vector3[] _places = new Vector3[Most * 2 * Corners];
        private readonly Color[] _colors = new Color[Most * 2 * Corners];
        private readonly Vector2[] _ring = new Vector2[Sides];

        public EyeShine(Material material)
        {
            _material = material;
            for (int side = 0; side < Sides; side++) _ring[side] = new Vector2(Mathf.Cos(side * 2f * Mathf.PI / Sides), Mathf.Sin(side * 2f * Mathf.PI / Sides));
            var uvs = new Vector2[_places.Length];
            var triangles = new int[Most * 2 * Sides * 3];
            for (int i = 0; i < uvs.Length; i++) uvs[i] = White;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int side = i / 3, middle = side / Sides * Corners;
                (triangles[i], triangles[i + 1], triangles[i + 2]) = (middle, middle + 1 + (side + 1) % Sides, middle + 1 + side % Sides);
            }
            for (int i = 0; i < _colors.Length; i++) _colors[i] = Color.black;
            _mesh.MarkDynamic();
            _mesh.vertices = _places;
            _mesh.uv = uvs;
            _mesh.triangles = triangles;
        }

        public void Release() => Object.Destroy(_mesh);

        /// <param name="lamp">Of the one whose eyes the camera uses.</param>
        public void Draw(IMatchView view, ZombieAnimator animator, Camera camera, Light lamp)
        {
            if (lamp == null || !lamp.isActiveAndEnabled) return;
            Vector3 from = lamp.transform.position, beam = lamp.transform.forward, right = camera.transform.right, up = camera.transform.up;
            float outer = Mathf.Cos(lamp.spotAngle * 0.5f * Mathf.Deg2Rad), inner = Mathf.Cos(lamp.innerSpotAngle * 0.5f * Mathf.Deg2Rad);
            float pixel = 2f * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Max(camera.pixelHeight, 1);
            int dots = 0;
            for (int slot = 0; slot < animator.LivingCount && dots < Most * 2; slot++)
            {
                if (!animator.IsShown(slot)) continue;
                Vector3 way = animator.Position(slot) + Vector3.up * 1.6f - from;
                // Most of them end here: too far, or beside the beam.
                if (way.sqrMagnitude > Reach * Reach || Vector3.Dot(way, beam) < (outer - 0.1f) * way.magnitude || !HasEyes(view, slot)) continue;
                animator.Eyes(slot, out Vector3 left, out Vector3 other, out Vector3 look);
                float strength = Strength(from, beam, outer, inner, (left + other) * 0.5f, look);
                if (strength < 0.01f) continue;
                // No two of them shine alike.
                strength *= Brightest * (0.7f + 0.3f * (slot * 37 % 64 / 63f));
                float radius = Mathf.Max(Radius, LeastPixels * pixel * way.magnitude);
                Dot(dots++, left, from, right * radius, up * radius, strength);
                Dot(dots++, other, from, right * radius, up * radius, strength);
            }
            if (dots == 0) return;
            _mesh.SetVertices(_places);
            _mesh.SetColors(_colors);
            _mesh.SetSubMesh(0, new SubMeshDescriptor(0, dots * Sides * 3), MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
            var parameters = new RenderParams(_material)
            {
                worldBounds = new Bounds(from, Vector3.one * (2f * Reach)), shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, motionVectorMode = MotionVectorGenerationMode.Camera
            };
            Graphics.RenderMesh(parameters, _mesh, 0, Matrix4x4.identity);
        }

        private static bool HasEyes(IMatchView view, int slot)
        {
            int special = view.Specials.IndexOf(slot);
            if (special < 0) return true;
            ref readonly SpecialState state = ref view.Specials.Get(special);
            return state.Kind != SpecialKind.Showman && state.Phase != SpecialPhase.Dormant;
        }

        /// <summary>0 to 1: in the middle of the beam, looking into it, not so near that one sees the eyes themselves.</summary>
        /// <param name="outer">Cosine of half the cone; inner of half its full middle.</param>
        internal static float Strength(Vector3 lamp, Vector3 beam, float outer, float inner, Vector3 eyes, Vector3 look)
        {
            Vector3 way = eyes - lamp;
            float distance = way.magnitude;
            if (distance < 0.01f) return 0f;
            float cone = Mathf.Clamp01((Vector3.Dot(way, beam) / distance - outer) / Mathf.Max(inner - outer, 0.001f));
            float faces = Mathf.SmoothStep(0f, 1f, (-Vector3.Dot(way, look.normalized) / distance - 0.45f) / 0.4f);
            return cone * cone * faces * Mathf.Clamp01((distance - 2.5f) / 2f) * Mathf.Clamp01((Reach - distance) / 9f);
        }

        private void Dot(int dot, Vector3 eye, Vector3 lamp, Vector3 right, Vector3 up, float strength)
        {
            int middle = dot * Corners;
            // Before the lids.
            eye += (lamp - eye).normalized * InFront;
            _places[middle] = eye;
            _colors[middle] = new Color(Amber.r * strength, Amber.g * strength, Amber.b * strength);
            for (int side = 0; side < Sides; side++) _places[middle + 1 + side] = eye + right * _ring[side].x + up * _ring[side].y;
        }
    }
}
