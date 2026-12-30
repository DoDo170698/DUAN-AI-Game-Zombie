using System.Collections.Generic;
using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>Feeds the director with what happened in the match and passes its orders to the spawn queue.</summary>
    internal sealed class PacingSystem
    {
        private readonly SimContext _ctx;
        private readonly GateSystem _gates;
        private readonly Director _director;
        private readonly SpawnQueue _queue;
        /// <summary>Null without the roguelite rules.</summary>
        private readonly SpecialDirector _specials;
        private readonly DirectorInput _input = new DirectorInput();
        private readonly List<SpawnOrder> _orders = new List<SpawnOrder>(8);
        private readonly uint _period;
        private SimRandom _random;

        public PacingSystem(SimContext ctx, IMatchView view, GateSystem gates)
        {
            _ctx = ctx;
            _gates = gates;
            bool roguelite = ctx.Config.Roguelite.enabled;
            _director = new Director(ctx.Config.Director, ctx.Config.Holdout, roguelite ? ctx.Config.Roguelite.spawnMultiplier : 1f,
                ctx.Stage?.Hold, ctx.Stage?.HordeScale ?? 1f);
            _queue = new SpawnQueue(ctx, view, new SpawnResolver(ctx));
            if (ctx.Boss != null) ctx.Boss.Queue = _queue;
            if (roguelite) _specials = new SpecialDirector(ctx, view, _queue, new SpawnResolver(ctx));
            _random = new SimRandom(ctx.Match.Seed, RandomStream.Director);
            _period = System.Math.Max(1u, SimTime.ToTicks(ctx.Config.Director.directorTickSeconds));
        }

        public PacingPhase Phase => _director.Phase;
        public float TeamIntensity => _director.TeamIntensity;
        internal SpawnQueue Queue => _queue;
        internal SpecialDirector Specials => _specials;

        public void Tick(float dt)
        {
            if (_ctx.Match.Phase == MatchPhase.SafeRoom)
            {
                // Whatever was on its way stays outside.
                if (_queue.PendingCount > 0) _queue.Clear();
                return;
            }
            if (_ctx.Match.Tick % _period == 0) UpdateDirector();
            if (BossRules) _queue.HoldHordeUntil = 0;
            else _specials?.Tick(_director.Phase, dt);
            int called = _ctx.Horde.TakeCalled();
            if (called > 0) _queue.Add(new SpawnOrder { Kind = SpawnKind.Horde, Count = called, Directions = _ctx.Config.Specials.guardCallDirections });
            called = _ctx.TeamCards?.TakeCalled() ?? 0;
            if (called > 0) _queue.Add(new SpawnOrder { Kind = SpawnKind.Horde, Count = called, Directions = 1 });
            _queue.Tick(dt);
        }

        private bool BossRules => _ctx.Boss != null && _ctx.Boss.RulesTheStand;

        private void UpdateDirector()
        {
            _input.Boss = BossRules;
            _input.Elapsed = _ctx.Stage?.CurveSeconds(_ctx.Match.Elapsed) ?? _ctx.Match.Elapsed;
            _input.Dt = SimTime.ToSeconds(_period);
            _input.Match = _ctx.Match.Phase;
            _input.PhaseTimeLeft = _ctx.Match.PhaseTimeLeft;
            _input.HoldoutSeconds = _ctx.Match.HoldoutSeconds;
            _input.LeftBehind = _ctx.LeftBehind;
            _input.Early = _ctx.Early;
            _input.GateActivated = _gates.ActivatedSinceDirectorUpdate;
            _gates.ActivatedSinceDirectorUpdate = false;
            _input.CrowdScale = _ctx.Stage?.CrowdIn(MatchLayout.RegionOf(_ctx.Level, TeamCenter())) ?? 1f;
            _input.GateHordeScale = TeamCardRules.GateHordeScale(_ctx.View);
            _input.RestSeconds = TeamCardRules.RestSeconds(_ctx.View);
            _input.BellSeconds = TeamCardRules.BellSeconds(_ctx.View);
            _input.HumanCount = 0;
            for (int id = 0; id < _ctx.Survivors.Length; id++)
            {
                ref SurvivorState s = ref _ctx.Survivors[id];
                if (s.IsHuman) _input.HumanCount++;
                _input.Survivors[id] = new DirectorSurvivorInput
                {
                    Life = s.Life, IsHuman = s.IsHuman, DamageTaken = _ctx.Runtime[id].DamageSinceDirectorUpdate,
                    NearChasers = s.Life == LifeState.Healthy ? NearChasers(id, s.Position) : 0
                };
                _ctx.Runtime[id].DamageSinceDirectorUpdate = 0;
            }

            PacingPhase before = _director.Phase;
            _orders.Clear();
            _director.Tick(_input, ref _random, _orders);
            if (_director.Phase != before)
            {
                // A stand has waves of its own, and whoever was left behind has been counted.
                if (_director.Phase == PacingPhase.Rest || _director.Phase == PacingPhase.Holdout && (_ctx.Stage?.Hold != null || _ctx.LeftBehind > 0)) _queue.Clear();
                _ctx.Events.Emit(new GameplayEvent
                {
                    Type = GameplayEventType.PacingChanged, ActorId = -1, Param = (byte)_director.Phase, Value = _director.TeamIntensity
                });
            }
            for (int i = 0; i < _orders.Count; i++) _queue.Add(_orders[i]);
        }

        private Vector3 TeamCenter()
        {
            Vector3 sum = Vector3.zero;
            int alive = 0;
            foreach (SurvivorState s in _ctx.Survivors)
            {
                if (s.Life == LifeState.Dead) continue;
                sum += s.Position;
                alive++;
            }
            return alive > 0 ? sum / alive : sum;
        }

        private int NearChasers(int survivorId, Vector3 position)
        {
            float radius = _ctx.Config.Director.intensityNearRadius;
            int count = 0;
            for (int slot = 0; slot < _ctx.Horde.Capacity; slot++)
            {
                ref readonly ZombieState zombie = ref _ctx.Horde.Get(slot);
                if (zombie.Mode != ZombieMode.Inactive && zombie.TargetSurvivorId == survivorId &&
                    (zombie.Position - position).sqrMagnitude <= radius * radius) count++;
            }
            return count;
        }
    }
}
