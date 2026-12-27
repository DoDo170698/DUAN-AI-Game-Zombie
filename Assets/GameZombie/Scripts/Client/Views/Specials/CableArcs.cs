using GameZombie.Sim;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace GameZombie.Client
{
    /// <summary>
    /// The current of the cable thief: sparks on his hands, the arcs that grow around him while he charges, every link of a
    /// discharge, and the ring on the ground before he goes up for the last time. The charge and the ring follow the state of the
    /// match, so whoever joins late reads the same; only what has struck comes from events.
    /// </summary>
    internal sealed class CableArcs
    {
        private const int MostBolts = 12, Points = 24, RayPoints = 14;
        private const float BoltSeconds = 0.3f, BurstSeconds = 0.38f, ShapeSeconds = 0.05f, CalmShapeSeconds = 0.45f, Above = 0.07f, LightRange = 8f, LightReach = 34f, LightHeight = 2.5f, LightAhead = 0.9f;
        /// <summary>The same as the rim of the screen of whoever gets a shock, see ShockRim.</summary>
        internal static readonly Color Cold = new Color(0.36f, 0.64f, 1f);

        private struct Bolt { public Vector3 From, To; public float Left; public uint Shape; }

        private readonly Bolt[] _bolts = new Bolt[MostBolts];
        private readonly Vector3[] _path = new Vector3[Points];
        private readonly Light _light;
        private readonly NervousLamps _lamps;
        private int _next;
        private Vector3 _burst;
        private float _burstLeft, _burstRadius, _clock, _flash;
        private uint _shape;

        public CableArcs(Transform parent)
        {
            _light = new GameObject("Cable Light").AddComponent<Light>();
            _light.transform.SetParent(parent, false);
            _light.type = LightType.Point;
            _light.range = LightRange;
            // Cold, but skin and cloth must stay readable in it.
            _light.color = Color.Lerp(Color.white, Cold, 0.75f);
            _light.shadows = LightShadows.None;
            _light.enabled = false;
            _light.gameObject.AddComponent<UniversalAdditionalLightData>();
            _lamps = new NervousLamps();
        }

        /// <summary>Links and bursts that can be seen right now.</summary>
        internal int Count
        {
            get
            {
                int count = _burstLeft > 0f ? 1 : 0;
                foreach (Bolt bolt in _bolts) if (bolt.Left > 0f) count++;
                return count;
            }
        }

        /// <param name="e">Direction reaches from one end of the link to the other.</param>
        public void Strike(ZombieAnimator animator, in GameplayEvent e)
        {
            Vector3 from = e.Position, to = e.Position + e.Direction;
            // The first link leaves the copper in the hand that is nearer, not the chest.
            if (e.Param == 0 && animator.IsShown(e.TargetId) && animator.IsSpecial(e.TargetId))
            {
                Vector3 left = animator.OnBone(e.TargetId, animator.LeftHand, SpecialLayout.LeftTip), right = animator.OnBone(e.TargetId, animator.RightHand, SpecialLayout.RightTip);
                from = (left - to).sqrMagnitude < (right - to).sqrMagnitude ? left : right;
            }
            _bolts[_next] = new Bolt { From = from, To = to, Left = BoltSeconds, Shape = e.Tick * 31u + e.Param * 7u };
            _next = (_next + 1) % MostBolts;
            _flash = 1f;
        }

        public void Burst(Vector3 feet, float radius)
        {
            _burst = feet + Vector3.up * Above;
            _burstRadius = radius;
            _burstLeft = BurstSeconds;
            _flash = 1f;
        }

        /// <summary>How far on he is with a charge or with dying, 0 to 1; -1 for neither.</summary>
        internal static float ChargeOf(in SpecialState state, SpecialConfig config)
        {
            if (state.Kind != SpecialKind.Cable) return -1f;
            float whole = state.Phase == SpecialPhase.Windup ? config.Cable.windupSeconds : state.Phase == SpecialPhase.Dying ? config.dyingSeconds : 0f;
            return whole > 0f ? 1f - Mathf.Clamp01(state.PhaseLeft / whole) : -1f;
        }

        public void Update(IMatchView view, ZombieAnimator animator, ArcMesh arcs, Vector3 eye, bool calm, float dt)
        {
            _clock += dt;
            _flash = Mathf.Max(0f, _flash - dt / (calm ? 0.5f : 0.22f));
            // The shape of an arc changes all the time, its light never blinks: flashes are for the blow itself.
            _shape = (uint)(_clock / (calm ? CalmShapeSeconds : ShapeSeconds));
            float dim = calm ? 0.55f : 1f, best = LightReach * LightReach, charge = 0f;
            int nearest = -1;
            ISpecialView specials = view.Specials;
            for (int i = 0; i < specials.Capacity; i++)
            {
                ref readonly SpecialState state = ref specials.Get(i);
                if (state.Kind != SpecialKind.Cable || !animator.IsShown(state.Slot)) continue;
                float far = (animator.Position(state.Slot) - eye).sqrMagnitude, now = ChargeOf(state, view.Config.Specials);
                if (far < best) (nearest, best, charge) = (state.Slot, far, Mathf.Max(0f, now));
                if (now < 0f) Fizz(animator, arcs, state.Slot, dim);
                else Charge(animator, arcs, state.Slot, now, state.Phase == SpecialPhase.Dying, dim);
                if (state.Phase == SpecialPhase.Dying) Warn(arcs, animator.Position(state.Slot) + Vector3.up * Above, view.Config.Specials.shockBurstRadius, now, dim);
            }
            DrawBolts(arcs, dim, dt);
            DrawBurst(arcs, dim, dt);

            _light.enabled = nearest >= 0;
            if (_light.enabled)
            {
                // Above him and in front: from as near as his hands it would wash out who he is.
                _light.transform.position = animator.Position(nearest) + Quaternion.Euler(0f, animator.Yaw(nearest), 0f) * Vector3.forward * LightAhead + Vector3.up * LightHeight;
                // It trembles by a tenth, which nobody sees as a flash.
                float tremble = calm ? 1f : 1f + 0.1f * Mathf.Sin(_clock * 61f) * Mathf.Sin(_clock * 23f);
                _light.intensity = (0.7f + 4.3f * charge * charge) * tremble + 9f * _flash * _flash * (calm ? 0.35f : 1f);
            }
            _lamps.Update(view, animator, calm, dt);
        }

        private Vector3 On(ZombieAnimator animator, int slot, int place)
        {
            switch (place)
            {
                case 0: return animator.OnBone(slot, animator.LeftHand, SpecialLayout.LeftTip);
                case 1: return animator.OnBone(slot, animator.RightHand, SpecialLayout.RightTip);
                case 2: return animator.OnBone(slot, animator.Belly, SpecialLayout.Meter);
                case 3: return animator.OnBone(slot, animator.Chest, SpecialLayout.Breast);
                case 4: return animator.OnBone(slot, animator.Chest, SpecialLayout.HookTip);
                default: return animator.OnBone(slot, animator.Head, SpecialLayout.Mouth);
            }
        }

        /// <summary>He is live even when he only walks: now and then something jumps from a hand to the meter.</summary>
        private void Fizz(ZombieAnimator animator, ArcMesh arcs, int slot, float dim)
        {
            uint one = (uint)slot * 977u + _shape / 3;
            for (int hand = 0; hand < 2; hand++)
            {
                Vector3 tip = On(animator, slot, hand);
                arcs.Spot(tip, 0.09f, Glow(0.9f * dim, 0.4f));
                if (ArcMesh.Chance(one, (uint)hand) > 0.2f) continue;
                ArcMesh.Crook(_path, RayPoints, tip, On(animator, slot, 2 + (int)(ArcMesh.Chance(one, 5) * 2.99f)), Vector3.up * 0.06f, 1.2f, one + _shape);
                arcs.Strip(_path, RayPoints, 0.028f, Glow(1.1f * dim));
            }
        }

        /// <summary>More, thicker and brighter arcs the nearer the blow is. Most of them join his hands, so that from afar it is one bow of light over his head.</summary>
        private void Charge(ZombieAnimator animator, ArcMesh arcs, int slot, float charge, bool dying, float dim)
        {
            Vector3 left = On(animator, slot, 0), right = On(animator, slot, 1), feet = animator.Position(slot);
            uint one = (uint)slot * 977u + _shape * 13u;
            float bright = Mathf.Lerp(0.9f, 1.7f, charge) * dim, wide = Mathf.Lerp(0.035f, 0.075f, charge);
            arcs.Spot(left, Mathf.Lerp(0.14f, 0.42f, charge), Glow(bright, 0.4f));
            arcs.Spot(right, Mathf.Lerp(0.14f, 0.42f, charge), Glow(bright, 0.4f));
            int bows = 1 + (int)(charge * 3.99f);
            for (int i = 0; i < bows; i++)
            {
                float high = Mathf.Lerp(0.25f, 1f, charge) * (0.3f + 0.2f * i);
                ArcMesh.Crook(_path, Points, left, right, Vector3.up * high + (ArcMesh.Chance(one, (uint)i) - 0.5f) * 0.4f * Vector3.forward, 0.8f, one + (uint)i * 101u);
                arcs.Strip(_path, Points, wide * (1f - 0.15f * i), Glow(bright * (1f - 0.18f * i)));
            }
            int jumps = 2 + (int)(charge * 5.99f);
            for (int i = 0; i < jumps; i++)
            {
                uint jump = one + 500u + (uint)i * 37u;
                Vector3 from = i % 2 == 0 ? left : right, to;
                // Every third one finds the ground.
                if (i % 3 == 2 || dying && i % 2 == 0)
                {
                    float angle = ArcMesh.Chance(jump, 1) * 6.283f, away = 0.4f + ArcMesh.Chance(jump, 2) * Mathf.Lerp(0.4f, 1.1f, charge);
                    to = feet + new Vector3(Mathf.Cos(angle) * away, Above, Mathf.Sin(angle) * away);
                    arcs.Spot(to, 0.13f, Glow(0.7f * bright, 0.4f));
                }
                else to = On(animator, slot, 2 + i % 4);
                ArcMesh.Crook(_path, RayPoints, from, to, Vector3.zero, 1.3f, jump);
                arcs.Strip(_path, RayPoints, wide * 0.55f, Glow(bright * 0.7f));
            }
        }

        /// <summary>The ring says how far it will reach, what crawls from his feet to it says when.</summary>
        private void Warn(ArcMesh arcs, Vector3 feet, float radius, float progress, float dim)
        {
            arcs.Ring(feet, radius, 0.26f, Glow(Mathf.Lerp(1.1f, 1.9f, progress) * dim));
            float front = Mathf.Max(0.3f, radius * progress);
            arcs.Ring(feet, front, 0.4f, Glow(0.9f * dim, 0.15f));
            const int rays = 9;
            for (int i = 0; i < rays; i++)
            {
                float angle = (i + 0.5f * ArcMesh.Chance((uint)i, _shape / 2)) * 6.283f / rays;
                var way = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                ArcMesh.Crook(_path, RayPoints, feet + way * 0.2f, feet + way * front, Vector3.zero, 0.9f, _shape * 17u + (uint)i);
                for (int k = 0; k < RayPoints; k++) _path[k].y = feet.y;
                arcs.Strip(_path, RayPoints, 0.07f, Glow(1.5f * dim), true);
            }
        }

        private void DrawBolts(ArcMesh arcs, float dim, float dt)
        {
            for (int i = 0; i < MostBolts; i++)
            {
                ref Bolt bolt = ref _bolts[i];
                if (bolt.Left <= 0f) continue;
                float left = bolt.Left / BoltSeconds, bright = Mathf.Lerp(0.3f, 2.6f, left * left) * dim;
                uint shape = bolt.Shape + (dim < 1f ? 0u : _shape * 3u);
                Vector3 way = bolt.To - bolt.From;
                Vector3 bow = Vector3.up * Mathf.Min(0.35f, way.magnitude * 0.06f);
                ArcMesh.Crook(_path, Points, bolt.From, bolt.To, bow, 0.55f, shape);
                arcs.Strip(_path, Points, 0.09f * Mathf.Lerp(0.5f, 1f, left), Glow(bright));
                // Two twigs that find nothing.
                for (uint twig = 0; twig < 2; twig++)
                {
                    Vector3 root = _path[Points / 5 + (int)(ArcMesh.Chance(shape, 200 + twig) * Points / 2)];
                    Vector3 off = way * (0.1f + 0.12f * ArcMesh.Chance(shape, 210 + twig)) + new Vector3(ArcMesh.Chance(shape, 220 + twig) - 0.5f, ArcMesh.Chance(shape, 230 + twig) - 0.5f, ArcMesh.Chance(shape, 240 + twig) - 0.5f) * (way.magnitude * 0.35f);
                    DrawTwig(arcs, root, root + off, shape + twig + 1u, bright * 0.45f);
                }
                // A thinner one beside it.
                ArcMesh.Crook(_path, Points, bolt.From, bolt.To, -bow * 0.5f, 0.9f, shape + 991u);
                arcs.Strip(_path, Points, 0.045f, Glow(bright * 0.6f));
                arcs.Spot(bolt.To, 0.32f * Mathf.Lerp(0.6f, 1f, left), Glow(bright, 0.4f));
                arcs.Spot(bolt.From, 0.22f, Glow(bright * 0.7f, 0.4f));
                bolt.Left -= dt;
            }
        }

        private readonly Vector3[] _twig = new Vector3[9];

        private void DrawTwig(ArcMesh arcs, Vector3 from, Vector3 to, uint shape, float bright)
        {
            ArcMesh.Crook(_twig, _twig.Length, from, to, Vector3.zero, 1.2f, shape);
            arcs.Strip(_twig, _twig.Length, 0.035f, Glow(bright), Color.clear, false);
        }

        private void DrawBurst(ArcMesh arcs, float dim, float dt)
        {
            if (_burstLeft <= 0f) return;
            float left = _burstLeft / BurstSeconds, spread = 1f - left * left, bright = 2.4f * left * dim;
            _burstLeft -= dt;
            arcs.Ring(_burst, _burstRadius * Mathf.Max(0.1f, spread), Mathf.Lerp(0.2f, 0.5f, spread), Glow(bright, 0.6f));
            arcs.Ring(_burst, _burstRadius, 0.14f, Glow(bright * 0.6f));
            const int rays = 11;
            for (int i = 0; i < rays; i++)
            {
                uint ray = _shape * 19u + (uint)i;
                float angle = (i + ArcMesh.Chance(ray, 1)) * 6.283f / rays;
                Vector3 to = _burst + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (_burstRadius * Mathf.Lerp(0.55f, 1f, spread));
                ArcMesh.Crook(_path, Points, _burst + Vector3.up * (0.4f + 0.9f * ArcMesh.Chance(ray, 2)), to, Vector3.up * 0.4f, 0.9f, ray);
                arcs.Strip(_path, Points, 0.075f, Glow(bright * 0.8f));
            }
            arcs.Spot(_burst + Vector3.up * 0.9f, 1.3f * Mathf.Lerp(0.6f, 1f, left), Glow(bright * 0.5f, 0.4f));
        }

        private static Color Glow(float bright, float middle = 1f) => new Color(Cold.r * bright, Cold.g * bright, Cold.b * bright, middle);
    }

    /// <summary>The street lamps near a cable thief: they sink and catch themselves again, less than twice a second. Only those whose light is not baked.</summary>
    internal sealed class NervousLamps
    {
        private const float Reach = 9f, Beats = 1.8f;
        private readonly Light[] _lamps;
        private readonly float[] _full, _near;
        private float _clock;

        public NervousLamps()
        {
            // The yard of the last stand has its own rules, see StageLights.
            _lamps = System.Array.FindAll(Object.FindObjectsByType<Light>(), light => light.enabled && light.type != LightType.Directional && light.name != "Flood"
                && light.bakingOutput.isBaked && light.bakingOutput.lightmapBakeType == LightmapBakeType.Mixed);
            _full = System.Array.ConvertAll(_lamps, light => light.intensity);
            _near = new float[_lamps.Length];
        }

        public void Update(IMatchView view, ZombieAnimator animator, bool calm, float dt)
        {
            _clock += dt;
            ISpecialView specials = view.Specials;
            for (int lamp = 0; lamp < _lamps.Length; lamp++)
            {
                Light light = _lamps[lamp];
                if (light == null) continue;
                bool near = false;
                Vector3 place = light.transform.position;
                for (int i = 0; i < specials.Capacity && !near; i++)
                {
                    ref readonly SpecialState state = ref specials.Get(i);
                    if (state.Kind != SpecialKind.Cable || !animator.IsShown(state.Slot)) continue;
                    Vector3 way = animator.Position(state.Slot) - place;
                    near = way.x * way.x + way.z * way.z < Reach * Reach;
                }
                float before = _near[lamp];
                _near[lamp] = Mathf.MoveTowards(before, near ? 1f : 0f, dt * 2f);
                if (before == 0f && _near[lamp] == 0f) continue;
                light.intensity = _full[lamp] * Mathf.Lerp(1f, Power(_clock + lamp * 0.37f, calm), _near[lamp]);
            }
        }

        /// <summary>Share of its light. calm ("Giảm chớp sáng"): steady, and a little less.</summary>
        internal static float Power(float seconds, bool calm)
        {
            if (calm) return 0.7f;
            float beat = seconds * Beats, step = Mathf.Floor(beat), depth = 0.15f + 0.8f * ArcMesh.Chance((uint)(int)step, 7);
            // Down at once, up again within a third of a beat.
            return 1f - depth * Mathf.Exp(-5f * (beat - step));
        }
    }
}
