using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// Brings a bot back that is stuck or has been too far away for botWarpAfterSeconds (BR-21), to a place its human cannot
    /// see. Bodies that a human controls, that lie on the ground or that are reviving are never moved.
    /// </summary>
    internal sealed class BotWarpService
    {
        private const int TriesPerTick = 4;

        private readonly SimContext _ctx;
        private readonly BotSquad _squad;
        private readonly BotConfig _config;
        private readonly float[] _awayTime, _stuckTime;
        private readonly Vector3[] _stuckAnchor;
        private SimRandom _random;

        public BotWarpService(SimContext ctx, BotSquad squad)
        {
            _ctx = ctx;
            _squad = squad;
            _config = ctx.Config.Bot;
            _awayTime = new float[ctx.Survivors.Length];
            _stuckTime = new float[ctx.Survivors.Length];
            _stuckAnchor = new Vector3[ctx.Survivors.Length];
            _random = new SimRandom(ctx.Match.Seed, RandomStream.Bot, 100);
        }

        public void Tick(float dt)
        {
            int anchor = _squad.Board.AnchorId;
            for (int id = 0; id < _ctx.Survivors.Length; id++)
            {
                ref SurvivorState s = ref _ctx.Survivors[id];
                if (anchor < 0 || id == anchor || s.IsHuman || s.Life != LifeState.Healthy ||
                    s.Action == HoldAction.Revive || _squad.Board.ReviveTarget[id] >= 0)
                {
                    _awayTime[id] = _stuckTime[id] = 0f;
                    continue;
                }
                Vector3 goal = _ctx.Survivors[anchor].Position;
                float distance = HordeData.FlatDistance(s.Position, goal);
                _awayTime[id] = distance > _squad.LeashOf(id) ? _awayTime[id] + dt : 0f;
                bool moved = HordeData.FlatDistance(s.Position, _stuckAnchor[id]) >= _config.botStuckMoveThreshold;
                if (moved || _ctx.Runtime[id].Command.Move.sqrMagnitude < 0.01f)
                {
                    if (moved) _stuckAnchor[id] = s.Position;
                    _stuckTime[id] = 0f;
                }
                else _stuckTime[id] += dt;
                if (_awayTime[id] < _config.botWarpAfterSeconds && _stuckTime[id] < _config.botWarpAfterSeconds) continue;
                if (TryWarp(id, anchor, goal, distance)) _awayTime[id] = _stuckTime[id] = 0f;
            }
        }

        private bool TryWarp(int id, int anchor, Vector3 goal, float distance)
        {
            for (int i = 0; i < TriesPerTick; i++)
            {
                float angle = _random.Range(0f, 2f * Mathf.PI);
                float radius = _random.Range(_config.botWarpMinDistance, _config.botWarpMaxDistance);
                Vector3 wanted = goal + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                if (!_ctx.Nav.TrySample(wanted, 1f, out Vector3 place)) continue;
                float away = HordeData.FlatDistance(place, goal);
                if (away < _config.botWarpMinDistance || away > _config.botWarpMaxDistance || ZombieNear(place)) continue;
                if (IsNoticed(anchor, place)) continue;
                if (!_squad.TryPathLength(place, goal, out float length) || length > _config.botWarpMaxDistance * 2f) continue;

                ref SurvivorState s = ref _ctx.Survivors[id];
                Vector3 from = s.Position;
                HoldActions.Cancel(_ctx, id);
                _ctx.Motors[id].Teleport(place);
                s.Position = s.PrevPosition = _ctx.Motors[id].Position;
                s.Velocity = Vector3.zero;
                _ctx.Events.Emit(new GameplayEvent
                {
                    Type = GameplayEventType.BotWarped, ActorId = id, TargetId = anchor, Position = s.Position,
                    Direction = s.Position - from, Value = distance
                });
                return true;
            }
            return false;
        }

        /// <summary>By the one it follows, or by any other player.</summary>
        private bool IsNoticed(int anchor, Vector3 place)
        {
            for (int id = 0; id < _ctx.Survivors.Length; id++)
                if ((id == anchor || _ctx.Survivors[id].IsHuman && _ctx.Survivors[id].Life != LifeState.Dead) && VisibilityCheck.Notices(_ctx, id, place)) return true;
            return false;
        }

        private bool ZombieNear(Vector3 place)
        {
            float clear = _config.botWarpClearRadius;
            for (int slot = 0; slot < _ctx.Horde.Capacity; slot++)
            {
                ref readonly ZombieState zombie = ref _ctx.Horde.Get(slot);
                if (zombie.Mode != ZombieMode.Inactive && _squad.Board.Stances[slot] != BotStance.Overlook &&
                    (zombie.Position - place).sqrMagnitude < clear * clear) return true;
            }
            return false;
        }
    }
}
