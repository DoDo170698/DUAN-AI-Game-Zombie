using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>Sight and hearing. A zombie only reacts to what it has a complete path to.</summary>
    internal sealed class ZombiePerception
    {
        private const float EyeHeight = 1.6f;

        private readonly HordeData _data;
        private readonly SimContext _ctx;
        private readonly ZombieConfig _config;
        private readonly NavRegions _regions;
        private readonly int _periodTicks;
        private readonly float _period;

        public ZombiePerception(HordeData data, NavRegions regions)
        {
            _data = data;
            _ctx = data.Ctx;
            _config = data.Config;
            _regions = regions;
            _periodTicks = Mathf.Max(1, Mathf.RoundToInt(SimTime.TicksPerSecond / data.Tech.perceptionHz));
            _period = _periodTicks * SimTime.TickSeconds;
        }

        public void Tick(uint tick)
        {
            for (int n = 0; n < _ctx.Noise.Count; n++) Hear(_ctx.Noise[n]);
            for (int slot = (int)(tick % (uint)_periodTicks); slot < HordeData.Capacity; slot += _periodTicks)
                if (_data.IsAlive(slot)) Look(slot);
        }

        private void Hear(in NoiseEvent noise)
        {
            float radius = noise.Radius * _config.hearingMultiplier;
            if (radius <= 0f) return;
            bool fromSurvivor = _ctx.IsSurvivor(noise.SourceSurvivorId);
            int region = fromSurvivor ? _regions.OfSurvivor(noise.SourceSurvivorId) : NavRegions.Pending;
            int speaker = fromSurvivor && noise.Kind == NoiseKind.Voice ? noise.SourceSurvivorId : -1;
            for (int slot = 0; slot < HordeData.Capacity; slot++)
            {
                ZombieMode mode = _data.States[slot].Mode;
                if (mode != ZombieMode.Idle && mode != ZombieMode.Wander && mode != ZombieMode.Investigate) continue;
                if ((_data.States[slot].Position - noise.Position).sqrMagnitude > radius * radius) continue;
                if (_data.Minds[slot].Region < 0 || _data.Minds[slot].IgnoreLeft > 0f) continue;
                // One lookup for the whole event, and only when somebody is close enough to care.
                if (region == NavRegions.Pending) region = LookUpNoise(noise.Position);
                if (region == NavRegions.None) return;
                if (_regions.Connected(_data.Minds[slot].Region, region)) _data.Investigate(slot, noise.Position, speaker);
            }
        }

        private int LookUpNoise(Vector3 position) =>
            _ctx.Nav.TrySample(position, 3f, out Vector3 onMesh) ? _regions.LookUp(onMesh) : NavRegions.None;

        private void Look(int slot)
        {
            ref ZombieState state = ref _data.States[slot];
            ref ZombieMind mind = ref _data.Minds[slot];
            if (mind.Region < 0) return;
            if (mind.IgnoreLeft > 0f)
            {
                mind.IgnoreLeft -= _period;
                return;
            }

            int current = state.TargetSurvivorId;
            if (current >= 0 && (_ctx.Survivors[current].Life == LifeState.Dead || CardRules.IsHiddenFrom(_ctx.View, current, state.Position))) current = -1;
            bool currentSeen = current >= 0 && CanSee(slot, current, ignoreAngle: true);

            // At most two sight tests: the current target plus the nearest other, or the two nearest.
            int first = NearestCandidate(slot, current, -1);
            int seen = first >= 0 && CanSee(slot, first, ignoreAngle: false) ? first : -1;
            if (seen < 0 && current < 0 && first >= 0)
            {
                int second = NearestCandidate(slot, first, -1);
                if (second >= 0 && CanSee(slot, second, ignoreAngle: false)) seen = second;
            }
            mind.OtherSeen = seen;

            if (state.TargetSurvivorId < 0) Confirm(slot, ref mind, seen);
            else KeepTarget(slot, ref state, ref mind, current, currentSeen, seen);
        }

        private void Confirm(int slot, ref ZombieMind mind, int seen)
        {
            if (seen < 0 || mind.ConfirmId != seen)
            {
                mind.ConfirmId = seen;
                mind.ConfirmTime = 0f;
                if (seen < 0 || _config.visionConfirmSeconds > 0f) return;
            }
            else mind.ConfirmTime += _period;
            // A staggered zombie finishes that first; it is still confirming meanwhile.
            if (mind.ConfirmTime + SimTime.Epsilon < _config.visionConfirmSeconds || _data.States[slot].Mode == ZombieMode.Stagger) return;
            mind.ConfirmId = -1;
            _data.Chase(slot, seen);
        }

        private void KeepTarget(int slot, ref ZombieState state, ref ZombieMind mind, int current, bool currentSeen, int other)
        {
            mind.TargetSeen = currentSeen;
            mind.LostTime = currentSeen ? 0f : mind.LostTime + _period;
            bool busy = state.Mode == ZombieMode.Attack || state.Mode == ZombieMode.Stagger;
            if (busy) return;

            if (current < 0)
            {
                if (other >= 0) _data.Chase(slot, other);
                else _data.Rest(slot);
                return;
            }
            mind.RetargetLeft -= _period;
            if (mind.RetargetLeft <= 0f)
            {
                mind.RetargetLeft = _config.retargetInterval;
                if (other >= 0 && Score(slot, other) + _config.retargetHysteresis < Score(slot, current))
                {
                    _data.Chase(slot, other);
                    return;
                }
            }
            if (mind.LostTime + SimTime.Epsilon >= _data.Tech.loseSightSeconds) _data.Investigate(slot, state.LastKnownPosition);
        }

        /// <summary>Nearest living survivor in the same region and in vision range, skipping two ids.</summary>
        private int NearestCandidate(int slot, int skipA, int skipB)
        {
            int best = -1;
            float bestScore = float.MaxValue;
            for (int id = 0; id < _ctx.Survivors.Length; id++)
            {
                if (id == skipA || id == skipB || _ctx.Survivors[id].Life == LifeState.Dead ||
                    CardRules.IsHiddenFrom(_ctx.View, id, _data.States[slot].Position)) continue;
                if (!_regions.Connected(_data.Minds[slot].Region, _regions.OfSurvivor(id))) continue;
                float range = CardRules.SeenFrom(_ctx.View, id, RunBlackout.SightRange(_ctx.View));
                if ((_ctx.Survivors[id].Position - _data.States[slot].Position).sqrMagnitude > range * range) continue;
                float score = Score(slot, id);
                if (score >= bestScore) continue;
                bestScore = score;
                best = id;
            }
            return best;
        }

        private float Score(int slot, int survivorId)
        {
            float distance = Vector3.Distance(_ctx.Survivors[survivorId].Position, _data.States[slot].Position);
            return _ctx.Survivors[survivorId].Life == LifeState.Downed ? distance + _config.downedTargetDistancePenalty : distance;
        }

        private bool CanSee(int slot, int survivorId, bool ignoreAngle)
        {
            ref ZombieState state = ref _data.States[slot];
            if (!_regions.Connected(_data.Minds[slot].Region, _regions.OfSurvivor(survivorId))) return false;
            Vector3 offset = _ctx.Survivors[survivorId].Position - state.Position;
            float distance = offset.magnitude;
            if (distance > CardRules.SeenFrom(_ctx.View, survivorId, RunBlackout.SightRange(_ctx.View))) return false;
            if (!ignoreAngle && distance > _config.proximityDetectRange)
            {
                offset.y = 0f;
                if (Vector3.Angle(SurvivorGeometry.Forward(state.Yaw, 0f), offset) > _config.visionAngle * 0.5f) return false;
            }
            return _ctx.World.HasLineOfSight(state.Position + Vector3.up * EyeHeight, _ctx.Eye(survivorId));
        }
    }
}
