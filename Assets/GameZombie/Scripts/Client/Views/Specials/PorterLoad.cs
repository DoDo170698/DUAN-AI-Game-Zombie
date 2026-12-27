using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// What a porter carries: the pole on her shoulder and a basket at each end that swings with her steps and flies out when she
    /// turns. What still hangs there is read from the match, what falls out of a basket comes with the event.
    /// </summary>
    internal sealed class PorterLoad
    {
        private const int MostPorters = 2, TrailPoints = 16;
        /// <summary>A rope and half a basket long, so once to and fro takes 1.7 seconds.</summary>
        private const float Length = SpecialLayout.BasketMiddle, Pull = 9.81f / Length, Damping = 1.2f, MostSwing = 0.45f;
        private const float SwingDrive = 2.8f, SwingMetres = 2.08f, FlungOut = 0.42f, FlungBack = 0.16f, FlungAt = 14f, Lean = 5f, ShadowDistance = 20f;
        /// <summary>How much of a jerk of the pole a basket feels. All of it, and she would brace with baskets that trail outside of where the match hits them.</summary>
        private const float Jerk = 0.35f;
        private static readonly Color Dust = new Color(0.62f, 0.58f, 0.5f, 0f);

        private struct Basket
        {
            public bool Whole, Empty;
            /// <summary>Of its middle, on the ground plan, from where it hangs.</summary>
            public Vector3 Off, Speed, Hang, HangSpeed;
            public Matrix4x4 Now, Before;
        }

        private struct Load
        {
            public bool Used, Dropped, Seen;
            public int Slot, Fresh;
            public ushort Generation;
            public float Lean, Steps;
            public Matrix4x4 Pole, PoleBefore;
            public Basket Front, Back;
        }

        private readonly Load[] _loads = new Load[MostPorters];
        private readonly SpecialDraw.Instance[] _one = new SpecialDraw.Instance[1];
        private readonly Vector3[] _trail = new Vector3[TrailPoints];
        private readonly PorterArt _art;
        private readonly LooseGoods _goods;

        public PorterLoad(PorterArt art, LooseGoods goods) => (_art, _goods) = (art, goods);

        /// <summary>Porters that still have a pole on the shoulder.</summary>
        internal int Count
        {
            get
            {
                int count = 0;
                foreach (Load load in _loads) if (load.Used && !load.Dropped) count++;
                return count;
            }
        }

        /// <summary>Metres that the basket hangs out of the plumb line, for tests.</summary>
        internal float Swing(int slot, int part) => Find(slot, out int i) ? (part == 0 ? _loads[i].Front : _loads[i].Back).Off.magnitude : 0f;

        internal Vector3 MiddleOf(int slot, int part) =>
            Find(slot, out int i) ? (part == 0 ? _loads[i].Front : _loads[i].Back).Now.MultiplyPoint3x4(Vector3.down * SpecialLayout.BasketMiddle) : Vector3.zero;

        private bool Find(int slot, out int index)
        {
            for (index = 0; index < MostPorters; index++)
                if (_loads[index].Used && _loads[index].Slot == slot) return true;
            index = 0;
            return false;
        }

        /// <summary>A bullet that a basket caught pushes it.</summary>
        public void Knock(int slot, int part, Vector3 direction)
        {
            if (!Find(slot, out int i)) return;
            ref Basket basket = ref part == 0 ? ref _loads[i].Front : ref _loads[i].Back;
            basket.Speed += new Vector3(direction.x, 0f, direction.z) * 0.55f;
        }

        public void Break(int slot, int part, Vector3 direction)
        {
            if (!Find(slot, out int i)) return;
            ref Load load = ref _loads[i];
            ref Basket basket = ref part == 0 ? ref load.Front : ref load.Back;
            basket.Whole = false;
            Spill(ref basket, part, direction, 1f);
            // The rest of it jumps the other way as it gets light.
            basket.Speed += new Vector3(direction.x, 0f, direction.z) * 1.6f;
            if (!load.Dropped && !load.Front.Whole && !load.Back.Whole) Drop(ref load, direction);
        }

        /// <summary>She is dead: whatever is still on her shoulder falls down.</summary>
        public void Kill(int slot, Vector3 direction)
        {
            if (!Find(slot, out int i)) return;
            if (!_loads[i].Dropped) Drop(ref _loads[i], direction);
            _loads[i].Used = false;
        }

        /// <summary>Once for each basket, whichever comes first: the state of the match or the event.</summary>
        private void Spill(ref Basket basket, int part, Vector3 direction, float share)
        {
            if (basket.Empty) return;
            basket.Empty = true;
            Throw(basket, Good.Shard, direction, share);
            Throw(basket, Good.Rim, direction, share);
            if (part == 0)
            {
                Throw(basket, Good.Cabbage, direction, share);
                Throw(basket, Good.Gourd, direction, share);
                Throw(basket, Good.Tomato, direction, share);
                Throw(basket, Good.Tomato, direction, share);
            }
            else
            {
                Throw(basket, Good.Bananas, direction, share);
                Throw(basket, Good.Bananas, direction, share);
            }
        }

        private void Throw(in Basket basket, Good good, Vector3 direction, float share)
        {
            Vector3 outward = Random.insideUnitSphere, from = basket.Now.MultiplyPoint3x4(Vector3.down * (SpecialLayout.BasketMiddle - 0.05f)) + outward * 0.16f;
            outward.y = 0f;
            Vector3 speed = new Vector3(direction.x, 0f, direction.z) * Random.Range(0.6f, 1.6f) + outward * 2.4f + Vector3.up * Random.Range(1.2f, 3f);
            _goods.Throw(good, from, Random.rotationUniform, speed * share, Random.Range(200f, 700f));
        }

        private void Drop(ref Load load, Vector3 direction)
        {
            load.Dropped = true;
            var way = new Vector3(direction.x, 0f, direction.z);
            // A basket that falls over with everything in it empties itself.
            if (load.Front.Whole) Spill(ref load.Front, 0, direction, 0.6f);
            if (load.Back.Whole) Spill(ref load.Back, 1, direction, 0.6f);
            Let(load.Pole, Good.Pole, way * 0.5f + Vector3.up * 0.4f, 60f);
            Let(load.Front.Now, Good.FrontWreck, way * 0.8f, 90f);
            Let(load.Back.Now, Good.BackWreck, way * 0.8f, 90f);
        }

        private void Let(in Matrix4x4 at, Good good, Vector3 speed, float spin) => _goods.Throw(good, at.GetPosition(), at.rotation, speed, spin);

        public void Update(ISpecialView specials, ZombieAnimator animator, ArcMesh arcs, Vector3 eye, float dt)
        {
            for (int i = 0; i < MostPorters; i++) _loads[i].Seen = false;
            for (int i = 0; i < specials.Capacity; i++)
            {
                ref readonly SpecialState state = ref specials.Get(i);
                if (state.Kind != SpecialKind.Porter || !animator.IsShown(state.Slot)) continue;
                if (!Find(state.Slot, out int index) || _loads[index].Generation != state.Generation)
                {
                    if (state.Phase == SpecialPhase.Broken) continue;
                    if (!Free(state, out index)) continue;
                }
                ref Load load = ref _loads[index];
                load.Seen = true;
                if (load.Dropped) continue;
                if (state.Phase == SpecialPhase.Broken)
                {
                    // The match is ahead of the event that says so.
                    Drop(ref load, Vector3.zero);
                    continue;
                }
                (load.Front.Whole, load.Back.Whole) = (state.PartHealth > 0, state.OtherPartHealth > 0);
                Carry(ref load, animator, dt);
                float far = Vector3.Distance(animator.Position(state.Slot), eye);
                Draw(load, far);
                if (animator.SweepTime(state.Slot) >= 0f) Trail(load, animator, arcs);
            }
            for (int i = 0; i < MostPorters; i++)
                if (!_loads[i].Seen) _loads[i].Used = false;
        }

        private bool Free(in SpecialState state, out int index)
        {
            for (index = 0; index < MostPorters; index++)
            {
                if (_loads[index].Used && _loads[index].Slot != state.Slot) continue;
                _loads[index] = new Load { Used = true, Slot = state.Slot, Generation = state.Generation, Fresh = 1 };
                return true;
            }
            return false;
        }

        private static void Carry(ref Load load, ZombieAnimator animator, float dt)
        {
            float yaw = animator.Yaw(load.Slot) + animator.PoleYaw(load.Slot), sweep = animator.SweepTime(load.Slot), speed = animator.Speed(load.Slot);
            bool first = load.Fresh != 0, flung = sweep >= SpecialLayout.SweepFrom && sweep <= SpecialLayout.SweepTo;
            load.Fresh = 0;
            // The end that has lost its basket goes up.
            float lean = load.Front.Whole == load.Back.Whole ? 0f : load.Front.Whole ? Lean : -Lean;
            load.Lean = first ? lean : Mathf.MoveTowards(load.Lean, lean, dt * 18f);
            load.Steps = Mathf.Repeat(load.Steps + speed * dt / SwingMetres, 1f);
            Quaternion turn = Quaternion.Euler(load.Lean, yaw, 0f);
            load.PoleBefore = load.Pole;
            load.Pole = Matrix4x4.TRS(animator.OnBone(load.Slot, animator.Chest, SpecialLayout.Shoulder), turn, Vector3.one);
            if (first) load.PoleBefore = load.Pole;

            // In step: forwards on one foot, backwards on the other, and both baskets against each other.
            float beat = Mathf.Sin(load.Steps * 2f * Mathf.PI) * SwingDrive * Mathf.Clamp(speed / 2.2f, 0f, 1.2f);
            Vector3 ahead = Quaternion.Euler(0f, animator.Yaw(load.Slot), 0f) * new Vector3(0.35f, 0f, 1f), along = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            for (int part = 0; part < 2; part++)
            {
                ref Basket basket = ref part == 0 ? ref load.Front : ref load.Back;
                Vector3 hang = load.Pole.MultiplyPoint3x4(SpecialLayout.Hang[part]);
                float side = part == 0 ? 1f : -1f;
                if (first) (basket.Hang, basket.HangSpeed, basket.Off, basket.Speed) = (hang, Vector3.zero, Vector3.zero, Vector3.zero);
                if (dt > 0f)
                {
                    Vector3 now = (hang - basket.Hang) / dt;
                    now.y = 0f;
                    now = Vector3.ClampMagnitude(now, 6f);
                    if (flung)
                    {
                        // Out by its own weight and a little behind the end of the pole, which turns to the right.
                        Vector3 outward = along * side, behind = Vector3.Cross(outward, Vector3.up);
                        basket.Off = Vector3.Lerp(basket.Off, outward * FlungOut + behind * FlungBack, 1f - Mathf.Exp(-FlungAt * dt));
                        basket.Speed = Vector3.zero;
                        basket.HangSpeed = Vector3.zero;
                    }
                    else
                    {
                        Vector3 smooth = Vector3.Lerp(basket.HangSpeed, now, 1f - Mathf.Exp(-10f * dt));
                        if (sweep < 0f) basket.Speed -= (smooth - basket.HangSpeed) * Jerk;
                        basket.HangSpeed = smooth;
                        // Two halves are steady down to 20 frames a second.
                        for (int half = 0; half < 2; half++)
                        {
                            basket.Speed += (ahead * (beat * side) - basket.Off * Pull - basket.Speed * Damping) * (dt * 0.5f);
                            basket.Off += basket.Speed * (dt * 0.5f);
                        }
                        basket.Off = Vector3.ClampMagnitude(basket.Off, MostSwing);
                    }
                }
                basket.Hang = hang;
                float low = Mathf.Sqrt(Mathf.Max(0.01f, Length * Length - basket.Off.sqrMagnitude));
                Quaternion swung = Quaternion.FromToRotation(Vector3.down, new Vector3(basket.Off.x, -low, basket.Off.z)) * Quaternion.Euler(0f, yaw, 0f);
                basket.Before = basket.Now;
                basket.Now = Matrix4x4.TRS(hang, swung, Vector3.one);
                if (first) basket.Before = basket.Now;
            }
        }

        private void Draw(in Load load, float far)
        {
            bool shadows = far < ShadowDistance;
            One(Good.Pole, load.Pole, load.PoleBefore, far, shadows);
            One(load.Front.Whole ? Good.Front : Good.FrontWreck, load.Front.Now, load.Front.Before, far, shadows);
            One(load.Back.Whole ? Good.Back : Good.BackWreck, load.Back.Now, load.Back.Before, far, shadows);
        }

        private void One(Good good, in Matrix4x4 now, in Matrix4x4 before, float far, bool shadows)
        {
            _one[0] = new SpecialDraw.Instance { objectToWorld = now, prevObjectToWorld = before };
            SpecialDraw.Solid(_art.MeshOf(good, far), _art.Material, new Bounds(now.GetPosition(), Vector3.one * 3f), _one, 1, shadows);
        }

        /// <summary>A faint band behind each basket for as long as they fly, so that the eye sees a whole turn and not two spokes.</summary>
        private void Trail(in Load load, ZombieAnimator animator, ArcMesh arcs)
        {
            float time = animator.SweepTime(load.Slot), left = Mathf.Clamp01((SpecialLayout.SweepTo + 0.18f - time) / 0.18f);
            if (left <= 0f) return;
            Vector3 middle = load.Pole.GetPosition();
            float body = animator.Yaw(load.Slot), now = SpecialLayout.PoleYawAt(ZombieMotion.PorterSweep, time), behind = Mathf.Min(110f, now - SpecialLayout.PoleYawAt(ZombieMotion.PorterSweep, 0f));
            for (int part = 0; part < 2; part++)
            {
                ref readonly Basket basket = ref part == 0 ? ref load.Front : ref load.Back;
                Vector3 at = basket.Now.MultiplyPoint3x4(Vector3.down * SpecialLayout.BasketMiddle);
                float reach = new Vector2(at.x - middle.x, at.z - middle.z).magnitude;
                for (int i = 0; i < TrailPoints; i++)
                {
                    float angle = (body + now + part * 180f - behind * i / (TrailPoints - 1f)) * Mathf.Deg2Rad;
                    _trail[i] = new Vector3(middle.x + Mathf.Sin(angle) * reach, at.y, middle.z + Mathf.Cos(angle) * reach);
                }
                arcs.Band(_trail, TrailPoints, 0.38f, Dust * (0.5f * left), Color.clear);
            }
        }
    }
}
