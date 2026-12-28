using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>What fits under a gate that is on its way up. Whoever crouches is stopped by the gate itself, not by a rule.</summary>
    public static class GateRules
    {
        /// <summary>A little more than a survivor needs to walk upright, so that nobody scrapes along the edge.</summary>
        public const float WalkHeight = 1.9f;

        /// <summary>Bots, zombies and the goal on the screen take the way from this moment on.</summary>
        public static bool LetsWalk(in GateDef gate, in GateState state) =>
            state.Mode == GateMode.Open || state.Mode == GateMode.Opening && gate.Size.y * state.Progress >= WalkHeight;

        public static bool LetsWalk(IMatchView view, int gateId) => LetsWalk(view.Level.Gates[gateId], view.Gate(gateId));
    }

    /// <summary>Roller gates: Closed, Opening, Open, one way only.</summary>
    internal sealed class GateSystem
    {
        private readonly SimContext _ctx;
        private readonly RescueConfig _config;
        private readonly uint[] _startTicks, _openTicks;
        private readonly uint _noiseTicks;

        public GateSystem(SimContext ctx)
        {
            _ctx = ctx;
            _config = ctx.Config.Rescue;
            _startTicks = new uint[ctx.Gates.Length];
            _openTicks = new uint[ctx.Gates.Length];
            _noiseTicks = System.Math.Max(1u, SimTime.ToTicks(_config.gateNoiseInterval));
        }

        /// <summary>Set when a gate starts opening; the director reads and clears it on its next update.</summary>
        public bool ActivatedSinceDirectorUpdate { get; set; }

        public void ApplyAll()
        {
            for (int i = 0; i < _ctx.Gates.Length; i++) _ctx.GateWorld.Apply(_ctx.Gates[i]);
        }

        public void BeginOpening(int gateId, int survivorId)
        {
            ref GateState gate = ref _ctx.Gates[gateId];
            if (gate.Mode != GateMode.Closed) return;
            gate.Mode = GateMode.Opening;
            _startTicks[gateId] = _ctx.Match.Tick;
            _openTicks[gateId] = System.Math.Max(1u, SimTime.ToTicks(TeamCardRules.GateSeconds(_ctx.View, gateId)));
            ActivatedSinceDirectorUpdate = true;
            _ctx.Events.Emit(new GameplayEvent
            {
                Type = GameplayEventType.GateActivated, ActorId = survivorId, TargetId = gateId,
                Position = _ctx.Level.Gates[gateId].Center
            });
        }

        /// <summary>At once and without a sound. For the door of a safe room, which also shuts again.</summary>
        public void Set(int gateId, bool open)
        {
            ref GateState gate = ref _ctx.Gates[gateId];
            gate.Mode = open ? GateMode.Open : GateMode.Closed;
            gate.Progress = open ? 1f : 0f;
            _ctx.GateWorld.Apply(gate);
        }

        public void Tick()
        {
            for (int i = 0; i < _ctx.Gates.Length; i++)
            {
                ref GateState gate = ref _ctx.Gates[i];
                if (gate.Mode != GateMode.Opening) continue;
                Vector3 center = _ctx.Level.Gates[i].Center;
                uint elapsed = _ctx.Match.Tick - _startTicks[i];
                uint duration = _openTicks[i];
                if (elapsed < duration)
                {
                    gate.Progress = elapsed / (float)duration;
                    if (elapsed % _noiseTicks == 0)
                        _ctx.Noise.Emit(new NoiseEvent
                        {
                            Position = center, Radius = _config.gateNoiseRadius, Kind = NoiseKind.Gate, SourceSurvivorId = -1
                        });
                }
                else
                {
                    gate.Progress = 1f;
                    gate.Mode = GateMode.Open;
                    _ctx.Events.Emit(new GameplayEvent { Type = GameplayEventType.GateOpened, ActorId = -1, TargetId = i, Position = center });
                }
                _ctx.GateWorld.Apply(gate);
            }
        }
    }
}
