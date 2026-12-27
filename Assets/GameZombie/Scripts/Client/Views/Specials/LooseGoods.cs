using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>Vegetables, bits of basket and the pole of a porter: a small fixed pool. The oldest one makes room.</summary>
    internal sealed class LooseGoods
    {
        public const int Capacity = 22;
        public const float Seconds = 28f;
        private const float SinkSeconds = 1.2f;

        /// <summary>Radius of the ball it flies as, the middle of it in its mesh, the axis that is upright when it lies (or tipped over, see LoosePiece.Fly), and how far its lowest point is from the middle then.</summary>
        private readonly struct Shape
        {
            public readonly Vector3 Middle, Up;
            public readonly float Radius, Under, Tip;
            public Shape(float radius, float under, Vector3 up, Vector3 middle = default, float tip = 1f) => (Radius, Under, Up, Middle, Tip) = (radius, under, up, middle, tip);
        }

        // From special_porter_props.json, in the order of Good.
        private static readonly Vector3 s_Basket = Vector3.down * SpecialLayout.BasketMiddle;
        /// <summary>The ropes are as stiff as the rest of the mesh. With a basket this far over, their end is on the ground as well.</summary>
        private const float OnItsSide = -0.34f;
        private static readonly Shape[] s_Shapes =
        {
            new Shape(0.1f, 0.05f, Vector3.forward), new Shape(0.05f, 0.029f, Vector3.up), new Shape(0.076f, 0.076f, Vector3.up), new Shape(0.055f, 0.055f, Vector3.up),
            new Shape(0.03f, 0.03f, Vector3.up), new Shape(0.05f, 0.035f, Vector3.up), new Shape(0.08f, 0.03f, Vector3.up), new Shape(0.2f, 0.29f, Vector3.up, s_Basket, OnItsSide),
            new Shape(0.2f, 0.29f, Vector3.up, s_Basket, OnItsSide), new Shape(0.2f, 0.29f, Vector3.up, s_Basket, OnItsSide), new Shape(0.2f, 0.29f, Vector3.up, s_Basket, OnItsSide)
        };

        private readonly LoosePiece[] _pieces = new LoosePiece[Capacity];
        private readonly Good[] _what = new Good[Capacity];
        private readonly SpecialDraw.Instance[] _at = new SpecialDraw.Instance[Capacity];
        private readonly PorterArt _art;
        private int _next;

        public LooseGoods(PorterArt art) => _art = art;

        public int Count
        {
            get
            {
                int count = 0;
                foreach (LoosePiece piece in _pieces) if (piece.Used) count++;
                return count;
            }
        }

        /// <param name="origin">Of its mesh: where it was drawn a moment ago.</param>
        /// <param name="spin">Degrees a second.</param>
        public void Throw(Good good, Vector3 origin, Quaternion rotation, Vector3 speed, float spin)
        {
            Vector3 way = new Vector3(speed.x, 0f, speed.z);
            _what[_next] = good;
            _pieces[_next] = new LoosePiece
            {
                Used = true, Position = origin + rotation * s_Shapes[(int)good].Middle, Rotation = rotation, Shown = rotation, Speed = speed,
                Axis = (Vector3.Cross(Vector3.up, way.sqrMagnitude > 0.01f ? way.normalized : Vector3.forward) + Random.insideUnitSphere * 0.5f).normalized, Spin = spin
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
                if (piece.Age >= Seconds)
                {
                    piece.Used = false;
                    continue;
                }
                ref readonly Shape shape = ref s_Shapes[(int)_what[i]];
                if (!piece.Resting) piece.Fly(shape.Radius, shape.Up, dt, shape.Tip);
                // It falls over and settles; the ball it flew as is not as thick as the thing itself.
                piece.Shown = Quaternion.RotateTowards(piece.Shown, piece.Rotation, (piece.Spin + 320f) * dt);
                piece.Down = Mathf.MoveTowards(piece.Down, piece.Resting ? shape.Radius - shape.Under : 0f, dt * 0.5f);
            }
        }

        /// <summary>One batch for each kind of thing that lies there.</summary>
        public void Draw(Vector3 eye)
        {
            for (Good good = 0; good < Good.Count; good++)
            {
                ref readonly Shape shape = ref s_Shapes[(int)good];
                int count = 0;
                float nearest = float.MaxValue;
                var bounds = new Bounds();
                for (int i = 0; i < Capacity; i++)
                {
                    ref LoosePiece piece = ref _pieces[i];
                    if (!piece.Used || _what[i] != good) continue;
                    Vector3 middle = piece.Position + Vector3.down * (piece.Down + 0.7f * Mathf.Clamp01((piece.Age - Seconds + SinkSeconds) / SinkSeconds));
                    Matrix4x4 at = Matrix4x4.TRS(middle - piece.Shown * shape.Middle, piece.Shown, Vector3.one);
                    _at[count] = new SpecialDraw.Instance { objectToWorld = at, prevObjectToWorld = at };
                    var room = new Bounds(middle, Vector3.one * 2.6f);
                    if (count++ == 0) bounds = room;
                    else bounds.Encapsulate(room);
                    nearest = Mathf.Min(nearest, Vector3.Distance(middle, eye));
                }
                if (count > 0) SpecialDraw.Solid(_art.MeshOf(good, nearest), _art.Material, bounds, _at, count, nearest < (good >= Good.Pole ? 14f : 5f));
            }
        }
    }
}
