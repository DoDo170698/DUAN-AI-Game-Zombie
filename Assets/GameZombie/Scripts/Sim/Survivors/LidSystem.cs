using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// C03: a lid thrown away from the team. The key of the shove pushes at once as always; held on, it throws. Where the lid
    /// lands is settled in the hand, and there it rings for whatever has ears.
    /// </summary>
    internal sealed class LidSystem
    {
        /// <summary>Metres a second, and the shortest flight anybody can follow with his eyes.</summary>
        private const float FlightSpeed = 12f, ShortestFlight = 0.25f;
        private const float HandDrop = 0.3f, WallGap = 0.3f, LongestDrop = 12f, RingInterval = 0.5f;

        private struct Lid { public Vector3 Way, Landing; public float FlightSeconds, FlightLeft, RingLeft, NoiseLeft; public bool Flies; }

        private readonly SimContext _ctx;
        private readonly CardConfig _cards;
        /// <summary>How long the key is held. Below zero this press has had its turn.</summary>
        private readonly float[] _held;
        private readonly Lid[] _lids;

        public LidSystem(SimContext ctx)
        {
            _ctx = ctx;
            _cards = ctx.Config.Cards;
            _held = new float[ctx.Survivors.Length];
            _lids = new Lid[ctx.Survivors.Length];
        }

        /// <summary>After the shove, before the zombies listen.</summary>
        public void Tick(float dt)
        {
            for (int id = 0; id < _lids.Length; id++)
            {
                Follow(id, ref _lids[id], dt);
                Hold(id, dt);
            }
        }

        private void Hold(int id, float dt)
        {
            ref SurvivorState s = ref _ctx.Survivors[id];
            if (s.Life != LifeState.Healthy || !_ctx.Runtime[id].Held(CommandButtons.Shove) || !CardRules.Has(_ctx.View, id, CardId.C03))
            {
                _held[id] = 0f;
                return;
            }
            if (_held[id] < 0f) return;
            _held[id] += dt;
            if (_held[id] + SimTime.Epsilon < _cards.lidHoldSeconds) return;
            // One press, one lid, and none by surprise when the last one is ready again.
            _held[id] = -1f;
            ref HandState hand = ref _ctx.Cards.HandOf(id);
            if (hand.LidCooldownLeft > SimTime.Epsilon) return;
            hand.LidCooldownLeft = _cards.lidCooldown;
            s.EquipLeft = Mathf.Max(s.EquipLeft, _cards.lidHandsSeconds);
            Throw(id, ref _lids[id]);
        }

        private void Throw(int id, ref Lid lid)
        {
            Vector3 hand = _ctx.Eye(id) + Vector3.down * HandDrop;
            Vector3 landing = LandingPoint(_ctx.View, _ctx.World, _ctx.Nav, id, _ctx.Survivors[id].Yaw, _ctx.Survivors[id].Pitch);
            lid.Landing = landing;
            lid.Way = landing - hand;
            lid.FlightSeconds = lid.FlightLeft = Mathf.Max(ShortestFlight, lid.Way.magnitude / FlightSpeed);
            lid.RingLeft = 0f;
            lid.Flies = true;
            Emit(GameplayEventType.LidThrown, id, hand, lid);
        }

        /// <summary>
        /// Along the view, up to the first wall, and from there straight down. Whoever looks up throws as far as somebody who looks
        /// ahead.
        /// </summary>
        internal static Vector3 LandingPoint(IMatchView view, IWorldQuery world, INavQuery nav, int id, float yaw, float pitch)
        {
            Vector3 eye = SurvivorGeometry.EyePosition(view.Survivor(id), view.Config.Survivor), way = SurvivorGeometry.Forward(yaw, Mathf.Max(0f, pitch));
            float reach = view.Config.Cards.lidRange;
            if (world.Raycast(eye, way, reach, out WorldHit wall)) reach = Mathf.Max(0f, wall.Distance - WallGap);
            Vector3 end = eye + way * reach;
            if (world.Raycast(end, Vector3.down, LongestDrop, out WorldHit ground)) return ground.Point;
            return nav.TrySample(end, LongestDrop, out Vector3 onMesh) ? onMesh : view.Survivor(id).Position;
        }

        private void Follow(int id, ref Lid lid, float dt)
        {
            if (lid.Flies)
            {
                lid.FlightLeft -= dt;
                if (lid.FlightLeft > SimTime.Epsilon) return;
                lid.Flies = false;
                lid.RingLeft = _cards.lidRingSeconds;
                lid.NoiseLeft = 0f;
                Emit(GameplayEventType.LidRang, id, lid.Landing, lid);
            }
            if (lid.RingLeft <= SimTime.Epsilon) return;
            if (lid.NoiseLeft <= SimTime.Epsilon)
            {
                lid.NoiseLeft += RingInterval;
                _ctx.Noise.Emit(new NoiseEvent { Position = lid.Landing, Radius = _cards.lidNoiseRadius, Kind = NoiseKind.Other, SourceSurvivorId = -1 });
            }
            lid.NoiseLeft -= dt;
            lid.RingLeft -= dt;
        }

        private void Emit(GameplayEventType type, int id, Vector3 position, in Lid lid) => _ctx.Events.Emit(new GameplayEvent
        {
            Type = type, ActorId = id, TargetId = -1, Position = position, Direction = lid.Way, Value = lid.FlightSeconds
        });
    }
}
