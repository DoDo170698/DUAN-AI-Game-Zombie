using GameZombie.Host;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameZombie.Client
{
    /// <summary>Something that was knocked off or torn off: it flies, bounces, comes to rest and is only a picture.</summary>
    internal struct LoosePiece
    {
        public Vector3 Position, Speed, Axis;
        public Quaternion Rotation;
        /// <summary>For things so big that one sees them settle: turned and lowered as drawn, which follows a moment later.</summary>
        public Quaternion Shown;
        public float Down;
        public float Spin, Age;
        public bool Used, Resting;

        /// <param name="radius">Of the ball it flies as.</param>
        /// <param name="up">The axis of the piece that is upright when it lies there, one way round or the other.</param>
        /// <param name="tip">How far `up` points up once it rests: less than 1 for what falls over, to the side it already leans to.</param>
        public void Fly(float radius, Vector3 up, float dt, float tip = 1f)
        {
            Speed += Physics.gravity * dt;
            Vector3 way = Speed * dt;
            if (Physics.SphereCast(Position, radius, way.normalized, out RaycastHit hit, way.magnitude, GameLayers.WorldMask))
            {
                Position += way.normalized * Mathf.Max(0f, hit.distance - 0.005f);
                Vector3 off = Vector3.Reflect(Speed, hit.normal), away = Vector3.Project(off, hit.normal);
                Speed = away * 0.35f + (off - away) * 0.6f;
                Spin *= 0.55f;
                if (hit.normal.y > 0.6f)
                {
                    // It rolls onto its crown or its rim, whichever is nearer.
                    Resting = away.magnitude * 0.35f < 0.5f;
                    Vector3 axis = Rotation * up, side = Vector3.ProjectOnPlane(axis, hit.normal), flat = Vector3.Dot(axis, Vector3.up) > -0.2f ? hit.normal : -hit.normal;
                    if (tip < 1f) flat = hit.normal * tip + (side.sqrMagnitude > 0.0001f ? side.normalized : Vector3.right) * Mathf.Sqrt(1f - tip * tip);
                    Rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Rotation * up, flat), Resting ? 0.92f : 0.5f) * Rotation;
                    if (Resting) return;
                }
            }
            else Position += way;
            Rotation = Quaternion.Normalize(Quaternion.AngleAxis(Spin * dt, Axis) * Rotation);
            // Off the map or stuck in the air: nobody will see it land.
            if (Age > 6f) Resting = true;
        }
    }

    /// <summary>Helmets that were knocked off: a small fixed pool with a simple flight of its own, drawn instanced. Only a picture.</summary>
    internal sealed class LooseHelmets
    {
        public const int Capacity = 6;
        public const float Seconds = 20f;
        private const float SinkSeconds = 1f, Radius = 0.13f, Height = 0.26f;

        private readonly LoosePiece[] _pieces = new LoosePiece[Capacity];
        private readonly Matrix4x4[] _at = new Matrix4x4[Capacity];
        private readonly Mesh[] _lods;
        private readonly Material _material;
        private int _next;

        public LooseHelmets(Mesh[] lods, Material material)
        {
            _lods = lods;
            _material = material;
        }

        public int Count
        {
            get
            {
                int count = 0;
                foreach (LoosePiece piece in _pieces) if (piece.Used) count++;
                return count;
            }
        }

        /// <summary>center: the middle of the helmet. The oldest one makes room.</summary>
        public void Throw(Vector3 center, Quaternion rotation, Vector3 direction)
        {
            direction.y = 0f;
            direction = direction.sqrMagnitude > 0.001f ? direction.normalized : rotation * Vector3.back;
            _pieces[_next] = new LoosePiece
            {
                Used = true, Position = center, Rotation = rotation, Speed = direction * Random.Range(2.4f, 3.3f) + Vector3.up * Random.Range(1.8f, 2.6f),
                Axis = (Vector3.Cross(Vector3.up, direction) + Random.insideUnitSphere * 0.45f).normalized, Spin = Random.Range(420f, 640f)
            };
            _next = (_next + 1) % Capacity;
        }

        public void Step(float dt)
        {
            for (int i = 0; i < Capacity; i++)
            {
                ref LoosePiece piece = ref _pieces[i];
                if (!piece.Used) continue;
                piece.Age += dt;
                if (piece.Age >= Seconds) piece.Used = false;
                else if (!piece.Resting) piece.Fly(Radius, Vector3.up, dt);
            }
        }

        /// <summary>One batch at most: all of them at the detail the nearest one needs.</summary>
        public void Draw(Vector3 eye)
        {
            int count = 0;
            float nearest = float.MaxValue;
            for (int i = 0; i < Capacity; i++)
            {
                ref LoosePiece piece = ref _pieces[i];
                if (!piece.Used) continue;
                Vector3 place = piece.Position + Vector3.down * (0.35f * Mathf.Clamp01((piece.Age - Seconds + SinkSeconds) / SinkSeconds));
                // The mesh stands on its lowest point.
                _at[count++] = Matrix4x4.TRS(place - piece.Rotation * Vector3.up * (Height * 0.5f), piece.Rotation, Vector3.one);
                nearest = Mathf.Min(nearest, Vector3.Distance(place, eye));
            }
            if (count == 0) return;
            var parameters = new RenderParams(_material) { worldBounds = new Bounds(eye, Vector3.one * 200f), receiveShadows = true, shadowCastingMode = nearest < 12f ? ShadowCastingMode.On : ShadowCastingMode.Off };
            Graphics.RenderMeshInstanced(parameters, _lods[Mathf.Min(nearest < 6f ? 0 : nearest < 14f ? 1 : 2, _lods.Length - 1)], 0, _at, count);
        }
    }
}
