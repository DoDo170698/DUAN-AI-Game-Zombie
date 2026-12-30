using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>The blow of one kind of zombie.</summary>
    internal readonly struct AttackNumbers
    {
        public readonly int Damage;
        public readonly float Windup, Interval;

        public AttackNumbers(int damage, float windup, float interval)
        {
            Damage = damage;
            Windup = windup;
            Interval = interval;
        }
    }

    /// <summary>What a zombie does in each of its modes. Special zombies use it for everything that is not special about them.</summary>
    internal sealed class ZombieBehaviour
    {
        private const float ArriveDistance = 1f;
        private const float WanderArriveDistance = 0.4f;
        // Without a free attack slot, a zombie this many circle radii away already starts circling.
        private const float CrowdFactor = 2f;
        private const float CrowdLeaveFactor = 2.6f;
        /// <summary>The outermost ring of the waiting crowd, in circle radii.</summary>
        private const float OuterRing = 1.6f;
        /// <summary>How far beside the nearest ground a zombie may stand and still strike at somebody out of the usual reach.</summary>
        private const float CrowdSlack = 0.25f;

        private readonly HordeData _data;
        private readonly SimContext _ctx;
        private readonly ZombieConfig _config;
        private readonly IDamageService _damage;
        private readonly ZombieLocomotion _locomotion;

        public ZombieBehaviour(HordeData data, ZombieLocomotion locomotion, IDamageService damage)
        {
            _data = data;
            _ctx = data.Ctx;
            _config = data.Config;
            _locomotion = locomotion;
            _damage = damage;
        }

        /// <summary>Read every step, because tests change the numbers of a running match.</summary>
        public AttackNumbers OrdinaryAttack =>
            new AttackNumbers(_config.attackDamage, _config.attackWindupSeconds, _config.attackIntervalSeconds);

        public void Act(int slot, uint tick, float dt, in AttackNumbers attack)
        {
            switch (_data.States[slot].Mode)
            {
                case ZombieMode.Idle: Idle(slot, dt); break;
                case ZombieMode.Wander: Wander(slot, dt); break;
                case ZombieMode.Investigate: Investigate(slot, tick, dt); break;
                case ZombieMode.Chase: Chase(slot, tick, dt, attack); break;
                case ZombieMode.WaitTurn: WaitTurn(slot, dt); break;
                case ZombieMode.Attack: Attack(slot, dt, attack); break;
                case ZombieMode.Stagger: Stagger(slot, dt); break;
            }
        }

        private void Idle(int slot, float dt)
        {
            ref ZombieMind mind = ref _data.Minds[slot];
            _locomotion.Stand(slot, _data.States[slot].Position, dt);
            mind.PauseLeft -= dt;
            if (mind.PauseLeft > 0f) return;
            PickPointNear(slot, _data.States[slot].Position);
            _data.SetMode(slot, ZombieMode.Wander);
        }

        private void Wander(int slot, float dt)
        {
            ref ZombieState state = ref _data.States[slot];
            _locomotion.MoveStraight(slot, _config.wanderSpeed, dt);
            bool arrived = HordeData.FlatDistance(state.Position, _data.Minds[slot].Goal) < WanderArriveDistance;
            if (arrived || state.ModeTime > 2f * _ctx.Config.Tech.wanderRadius / _config.wanderSpeed) _data.Rest(slot);
        }

        private void Investigate(int slot, uint tick, float dt)
        {
            ref ZombieState state = ref _data.States[slot];
            ref ZombieMind mind = ref _data.Minds[slot];
            if (mind.SearchLeft < 0f)
            {
                _locomotion.MoveByPath(slot, mind.ChaseSpeed, tick, dt);
                if (HordeData.FlatDistance(state.Position, mind.Goal) >= ArriveDistance)
                {
                    RemoveIfStuck(slot, dt);
                    return;
                }
                mind.SearchLeft = _config.searchSeconds;
                PickPointNear(slot, state.LastKnownPosition);
                return;
            }
            mind.SearchLeft -= dt;
            if (mind.SearchLeft <= 0f)
            {
                _data.Rest(slot);
                return;
            }
            _locomotion.MoveStraight(slot, mind.ChaseSpeed * 0.5f, dt);
            mind.PauseLeft -= dt;
            if (HordeData.FlatDistance(state.Position, mind.Goal) < WanderArriveDistance || mind.PauseLeft <= 0f)
                PickPointNear(slot, state.LastKnownPosition);
        }

        private void PickPointNear(int slot, Vector3 center)
        {
            ref ZombieMind mind = ref _data.Minds[slot];
            float angle = _data.Rng.Range(0f, 2f * Mathf.PI);
            float radius = _ctx.Config.Tech.wanderRadius * Mathf.Sqrt(_data.Rng.Value01());
            Vector3 point = center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            mind.Goal = _ctx.Nav.TrySample(point, 2f, out Vector3 onMesh) ? onMesh : _data.States[slot].Position;
            mind.PauseLeft = 3f;
            _locomotion.DropPath(slot);
        }

        private void Chase(int slot, uint tick, float dt, in AttackNumbers attack)
        {
            ref ZombieState state = ref _data.States[slot];
            ref ZombieMind mind = ref _data.Minds[slot];
            int target = state.TargetSurvivorId;
            FollowTarget(ref state, ref mind);
            Vector3 targetPosition = state.LastKnownPosition;
            float distance = HordeData.FlatDistance(state.Position, targetPosition), start = StartRange(target);

            if (mind.TargetSeen && !mind.HasAttackSlot)
            {
                bool near = distance <= Mathf.Max(_config.waitCircleRadius, start) && _data.TryTakeAttackSlot(slot, target);
                if (!near && distance <= _config.waitCircleRadius * CrowdFactor &&
                    _data.Attackers[target] >= _config.maxAttackersPerTarget)
                {
                    if (mind.OtherSeen >= 0 && _data.Attackers[mind.OtherSeen] < _config.maxAttackersPerTarget) _data.Chase(slot, mind.OtherSeen);
                    else _data.SetMode(slot, ZombieMode.WaitTurn);
                    return;
                }
            }
            else if (mind.HasAttackSlot && distance > _config.waitCircleRadius * 1.5f) _data.ReleaseAttackSlot(slot);

            bool inReach = distance <= start &&
                           Mathf.Abs(state.Position.y - targetPosition.y) <= _ctx.Config.Tech.attackMaxHeightDelta;
            if (inReach && mind.HasAttackSlot && mind.TargetSeen)
            {
                mind.StuckTime = 0f;
                if (mind.AttackCooldown <= SimTime.Epsilon)
                {
                    mind.AttackCooldown = attack.Interval;
                    _data.SetMode(slot, ZombieMode.Attack);
                    _ctx.Events.Emit(new GameplayEvent
                    {
                        Type = GameplayEventType.ZombieAttack, ActorId = slot, TargetId = target, Position = state.Position
                    });
                    return;
                }
                // Leave room to swing instead of leaning on the victim.
                if (distance <= _config.attackStartRange * 0.7f)
                {
                    _locomotion.Stand(slot, targetPosition, dt);
                    return;
                }
            }
            _locomotion.MoveByPath(slot, mind.ChaseSpeed, tick, dt);
            RemoveIfStuck(slot, dt);
        }

        /// <summary>
        /// How far the survivor stands from the ground that zombies can walk on. Between things or on top of them this can be
        /// more than an arm's length, and nobody may be safe there: zombies then strike from where the ground ends.
        /// </summary>
        private float OffGround(int survivor) => HordeData.FlatDistance(_data.SurvivorGoals[survivor], _ctx.Survivors[survivor].Position);

        /// <summary>From how far a blow at this survivor may begin, and from how far it still hits.</summary>
        public float StartRange(int survivor) => Mathf.Max(_config.attackStartRange, OffGround(survivor) + CrowdSlack);
        private float HitRange(int survivor) => Mathf.Max(_config.attackHitRange, OffGround(survivor) + 2f * CrowdSlack);

        /// <summary>The real position is only read while the target is in sight.</summary>
        private void FollowTarget(ref ZombieState state, ref ZombieMind mind)
        {
            if (!mind.TargetSeen) return;
            Vector3 position = _ctx.Survivors[state.TargetSurvivorId].Position;
            float range = CardRules.SeenFrom(_ctx.View, state.TargetSurvivorId, RunBlackout.SightRange(_ctx.View));
            if ((position - state.Position).sqrMagnitude > range * range)
            {
                // Out of range before the next look, for example a warped bot.
                mind.TargetSeen = false;
                return;
            }
            state.LastKnownPosition = position;
            mind.Goal = _data.SurvivorGoals[state.TargetSurvivorId];
        }

        private void WaitTurn(int slot, float dt)
        {
            ref ZombieState state = ref _data.States[slot];
            ref ZombieMind mind = ref _data.Minds[slot];
            if (mind.TargetSeen) state.LastKnownPosition = _ctx.Survivors[state.TargetSurvivorId].Position;
            float distance = HordeData.FlatDistance(state.Position, state.LastKnownPosition);
            bool slotFree = _data.Attackers[state.TargetSurvivorId] < _config.maxAttackersPerTarget;
            if (distance > _config.waitCircleRadius * CrowdLeaveFactor || (slotFree && mind.TargetSeen))
            {
                _data.SetMode(slot, ZombieMode.Chase);
                return;
            }

            // Turn around when a wall or the crowd stops the walk.
            if (HordeData.FlatDistance(state.Position, mind.StuckAnchor) >= _config.stuckMoveThreshold)
            {
                mind.StuckAnchor = state.Position;
                mind.StuckTime = 0f;
            }
            else if ((mind.StuckTime += dt) > 1f)
            {
                mind.StuckTime = 0f;
                mind.CircleSign = -mind.CircleSign;
            }

            Vector3 outward = state.Position - state.LastKnownPosition;
            outward.y = 0f;
            outward = outward.sqrMagnitude > 1e-4f ? outward.normalized : Vector3.forward;
            Vector3 ahead = Quaternion.Euler(0f, 40f * mind.CircleSign, 0f) * outward;
            mind.Goal = state.LastKnownPosition + ahead * (_config.waitCircleRadius * Mathf.Lerp(1f, OuterRing, Mathf.Abs(mind.Lane)));
            mind.HasPath = false;
            _locomotion.MoveStraight(slot, mind.ChaseSpeed * 0.5f, dt);
        }

        private void Attack(int slot, float dt, in AttackNumbers attack)
        {
            ref ZombieState state = ref _data.States[slot];
            _locomotion.Stand(slot, _ctx.Survivors[state.TargetSurvivorId].Position, dt);
            if (state.ModeTime + SimTime.Epsilon >= attack.Windup) Strike(slot, attack.Damage);
        }

        /// <summary>The end of the warning: hits the target if it is still within reach, then goes on chasing.</summary>
        public void Strike(int slot, int damage)
        {
            ref ZombieState state = ref _data.States[slot];
            int target = state.TargetSurvivorId;
            Vector3 victim = _ctx.Survivors[target].Position, offset = victim - state.Position;
            bool inReach = HordeData.FlatDistance(victim, state.Position) <= HitRange(target) &&
                           Mathf.Abs(offset.y) <= _ctx.Config.Tech.attackMaxHeightDelta;
            if (inReach && HasFreeArm(slot, target))
            {
                offset.y = 0f;
                _damage.DamageSurvivor(target, new DamageInfo
                {
                    Source = DamageSource.Zombie, SourceId = slot, Amount = damage, Point = victim,
                    Direction = offset.sqrMagnitude > 1e-6f ? offset.normalized : SurvivorGeometry.Forward(state.Yaw, 0f)
                });
            }
            if (_ctx.Survivors[target].Life == LifeState.Dead) _data.Rest(slot);
            else _data.SetMode(slot, ZombieMode.Chase);
        }

        /// <summary>Nothing stands between its shoulder and the eyes of the survivor.</summary>
        public bool HasFreeArm(int slot, int survivorId) =>
            _ctx.World.HasLineOfSight(_data.States[slot].Position + Vector3.up * (_ctx.Config.Tech.zombieBodyHeight * 0.75f), _ctx.Eye(survivorId));

        private void Stagger(int slot, float dt)
        {
            ref ZombieState state = ref _data.States[slot];
            ref ZombieMind mind = ref _data.Minds[slot];
            _locomotion.Stand(slot, state.Position, dt);
            mind.StunLeft -= dt;
            if (mind.StunLeft > SimTime.Epsilon) return;
            if (state.TargetSurvivorId >= 0 && _ctx.Survivors[state.TargetSurvivorId].Life != LifeState.Dead)
                _data.SetMode(slot, ZombieMode.Chase);
            else if (mind.Alerted) _data.Investigate(slot, state.LastKnownPosition);
            else _data.Rest(slot);
        }

        public void RemoveIfStuck(int slot, float dt)
        {
            if (!_data.IsAlive(slot) || !_locomotion.UpdateStuck(slot, dt)) return;
            if (!VisibilityCheck.AnyoneNotices(_ctx, _data.States[slot].Position)) RemoveSilently(slot);
            // Somebody is watching: try again from scratch instead of vanishing.
            else _data.Minds[slot].StuckTime = 0f;
        }

        public void RemoveSilently(int slot)
        {
            _ctx.Events.Emit(new GameplayEvent
            {
                Type = GameplayEventType.ZombieRemoved, ActorId = -1, TargetId = slot, Position = _data.States[slot].Position
            });
            _data.Remove(slot);
        }
    }
}
