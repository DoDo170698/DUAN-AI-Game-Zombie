using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>All zombies of a match: storage, behaviour, and what bullets and shoves do to them.</summary>
    internal sealed class ZombieHorde : IZombieHordeCombat
    {
        /// <summary>Zombies of the same kind differ by up to this share in speed.</summary>
        private const float PaceSpread = 0.1f;
        /// <summary>D6: so many metres around the loudspeaker they gather.</summary>
        private const float HornCrowd = 4f;

        private readonly HordeData _data;
        private readonly SimContext _ctx;
        private readonly ZombieConfig _config;
        private readonly PathBudget _budget;
        private readonly NavRegions _regions;
        private readonly ZombiePerception _perception;
        private readonly ZombieLocomotion _locomotion;
        private readonly ZombieBehaviour _behaviour;
        private readonly SpecialSystem _specials;
        private readonly float _hitHeight, _boundsCenter, _boundsRadius;

        public ZombieHorde(SimContext ctx, IMatchView view, IDamageService damage)
        {
            _ctx = ctx;
            _config = ctx.Config.Zombie;
            _data = new HordeData(ctx, view);
            _budget = new PathBudget(ctx.Config.Tech.pathsPerTick);
            var corners = new Vector3[HordeData.MaxCorners];
            _regions = new NavRegions(ctx, _budget, _data.Ground, corners);
            _perception = new ZombiePerception(_data, _regions);
            _locomotion = new ZombieLocomotion(_data, _regions, _budget, corners);
            _behaviour = new ZombieBehaviour(_data, _locomotion, damage);
            _specials = new SpecialSystem(_data, _behaviour, _locomotion, _regions, damage);
            _hitHeight = ctx.Config.Tech.zombieBodyHeight;
            _boundsCenter = _hitHeight * 0.5f;
            _boundsRadius = _hitHeight * 0.5f + _config.bodyHitRadius;
        }

        public int Capacity => HordeData.Capacity;
        public int AliveCount => _data.AliveCount;
        public ref readonly ZombieState Get(int slot) => ref _data.States[slot];
        public ISpecialView Specials => _specials;

        public int UndisturbedCount
        {
            get
            {
                int count = 0;
                for (int slot = 0; slot < HordeData.Capacity; slot++)
                    if (_data.IsAlive(slot) && _data.Minds[slot].Kind == SpawnKind.Initial && !_data.Minds[slot].Alerted) count++;
                return count;
            }
        }

        internal ref readonly ZombieMind Mind(int slot) => ref _data.Minds[slot];
        internal int AttackersOn(int survivorId) => _data.Attackers[survivorId];

        public bool TrySpawn(in SpawnRequest request, out ZombieHandle handle)
        {
            handle = default;
            if (_data.AliveCount >= Mathf.Min(HordeData.Capacity, _ctx.Config.Director.hardMaxAlive)) return false;
            if (request.Special != SpecialKind.None && !_specials.HasRoom) return false;
            int slot = 0;
            while (_data.IsAlive(slot)) slot++;

            // A mannequin stands exactly like the real ones around it.
            bool exactly = request.Special == SpecialKind.Mannequin;
            Vector3 position = !exactly && _ctx.Nav.TrySample(request.Position, 1f, out Vector3 onMesh) ? onMesh : request.Position;
            ref ZombieState state = ref _data.States[slot];
            state = new ZombieState
            {
                Generation = state.Generation, Mode = ZombieMode.Idle, Variant = request.Variant, Position = position,
                PrevPosition = position, Yaw = Mathf.Repeat(request.Yaw, 360f), Health = _config.zombieHealth, TargetSurvivorId = -1
            };
            // Its own stream: the choice depends on nothing that happened before.
            var own = new SimRandom(_ctx.Match.Seed, RandomStream.ZombieAi, 1u + (uint)slot + (uint)state.Generation * HordeData.Capacity);
            float lane = own.Range(-1f, 1f);
            float pace = request.ChaseSpeed * own.Range(1f - PaceSpread, 1f + PaceSpread);
            _data.Minds[slot] = new ZombieMind
            {
                Kind = request.Kind, ChaseSpeed = Mathf.Min(pace, Mathf.Max(request.ChaseSpeed, _config.chaseSpeedCap)), ConfirmId = -1, OtherSeen = -1, LastKnockSource = -1,
                Region = _ctx.Match.Phase == MatchPhase.Preparing ? _regions.LookUp(position) : NavRegions.Pending,
                WaitingSince = _ctx.Match.Tick, StuckAnchor = position,
                // Who comes along the left edge goes around the left side.
                Lane = lane, CircleSign = lane < 0f ? 1f : -1f
            };
            _data.AliveCount++;
            handle = new ZombieHandle((ushort)slot, state.Generation);
            _ctx.Events.Emit(new GameplayEvent
            {
                Type = GameplayEventType.ZombieSpawned, ActorId = -1, TargetId = slot, Position = position,
                Param = (byte)request.Kind, Param2 = request.Variant
            });
            if (request.Special != SpecialKind.None) _specials.Attach(slot, request.Special);
            if (request.HasClue) _data.Investigate(slot, request.Clue);
            else _data.Rest(slot);
            return true;
        }

        public void Despawn(ZombieHandle handle)
        {
            if (_data.IsCurrent(handle)) _data.Remove(handle.Slot);
        }

        public void Tick(uint tick, float dt)
        {
            _budget.Refill();
            _data.Ground.Forget();
            _regions.Tick(tick);
            for (int id = 0; id < _ctx.Survivors.Length; id++)
                _data.Ground.TryFind(_ctx.Survivors[id].Position, 2f, out _data.SurvivorGoals[id]);
            _specials.Prepare(tick);
            _perception.Tick(tick);
            _locomotion.ServePathQueue(tick);
            _locomotion.RebuildGrid();
            int cleanupPeriod = SimTime.TicksPerSecond / 5;
            AttackNumbers attack = _behaviour.OrdinaryAttack;
            for (int slot = 0; slot < HordeData.Capacity; slot++)
            {
                if (!_data.IsAlive(slot)) continue;
                _data.States[slot].PrevPosition = _data.States[slot].Position;
                AdvanceTimers(ref _data.States[slot], ref _data.Minds[slot], dt);
                int special = _data.SpecialIndex[slot];
                if (special < 0) _behaviour.Act(slot, tick, dt, attack);
                else _specials.Act(special, dt);
                if (_data.IsAlive(slot) && (tick + (uint)slot) % (uint)cleanupPeriod == 0) RecycleIfFar(slot, cleanupPeriod * dt);
            }
            _data.History.Record(tick, _data.States);
        }

        private static void AdvanceTimers(ref ZombieState state, ref ZombieMind mind, float dt)
        {
            state.ModeTime += dt;
            mind.AttackCooldown = Mathf.Max(0f, mind.AttackCooldown - dt);
            mind.StaggerCooldownLeft = Mathf.Max(0f, mind.StaggerCooldownLeft - dt);
            mind.SlowLeft = Mathf.Max(0f, mind.SlowLeft - dt);
            mind.LitLeft = Mathf.Max(0f, mind.LitLeft - dt);
            mind.HitWindowLeft = Mathf.Max(0f, mind.HitWindowLeft - dt);
        }

        private void RecycleIfFar(int slot, float seconds)
        {
            if (slot == _data.Heavy) return;
            ref ZombieMind mind = ref _data.Minds[slot];
            if (mind.Kind == SpawnKind.Initial && !mind.Alerted) return;
            Vector3 position = _data.States[slot].Position;
            float limit = _ctx.Config.Director.recycleDistance;
            bool far = true;
            for (int id = 0; id < _ctx.Survivors.Length && far; id++)
                far = _ctx.Survivors[id].Life == LifeState.Dead || (_ctx.Survivors[id].Position - position).sqrMagnitude > limit * limit;
            if (!far || VisibilityCheck.AnyoneSees(_data.View, _ctx.World, position))
            {
                mind.FarTime = 0f;
                return;
            }
            mind.FarTime += seconds;
            if (mind.FarTime >= _ctx.Config.Director.recycleUnseenSeconds && !VisibilityCheck.AnyoneNotices(_ctx, position)) _behaviour.RemoveSilently(slot);
        }

        public DamageResult ApplyDamage(ZombieHandle zombie, in DamageInfo info)
        {
            if (!_data.IsCurrent(zombie)) return DamageResult.Ignored;
            int slot = zombie.Slot, special = _data.SpecialIndex[slot], lost = info.Amount;
            ref ZombieState state = ref _data.States[slot];
            ref ZombieMind mind = ref _data.Minds[slot];
            bool bySurvivor = info.Source == DamageSource.Survivor && _ctx.IsSurvivor(info.SourceId);
            if (special >= 0)
            {
                lost = _specials.FilterDamage(special, info);
                bySurvivor &= _specials.HasOrdinarySenses(special);
                if (lost <= 0)
                {
                    if (bySurvivor) GiveAway(slot, info.SourceId);
                    return DamageResult.Ignored;
                }
            }
            state.Health -= lost;
            if (state.Health <= 0)
            {
                state.Health = 0;
                if (special >= 0) _specials.ReportKill(special, info);
                _data.Remove(slot);
                return DamageResult.Killed;
            }

            mind.SlowLeft = _config.hitSlowSeconds;
            // All pellets of one shot arrive in the same tick from the same shooter.
            float push = info.Weapon == WeaponId.Shotgun ? _config.shotgunKnockback : _ctx.Weapon(info.Weapon).meleeKnockback;
            if (bySurvivor && push > 0f && !info.Burns &&
                (mind.LastKnockSource != info.SourceId || mind.LastKnockTick != _ctx.Match.Tick))
            {
                mind.LastKnockSource = info.SourceId;
                mind.LastKnockTick = _ctx.Match.Tick;
                Vector3 direction = new Vector3(info.Direction.x, 0f, info.Direction.z);
                mind.KnockbackLeft += direction.normalized * push;
            }

            if (mind.HitWindowLeft <= 0f)
            {
                mind.HitWindowDamage = 0;
                mind.HitWindowLeft = _config.staggerWindowSeconds;
            }
            mind.HitWindowDamage += lost;
            bool heavy = mind.HitWindowDamage >= _config.staggerDamageThreshold && mind.StaggerCooldownLeft <= 0f;

            if (bySurvivor) GiveAway(slot, info.SourceId);
            if ((info.Zone == HitZone.Head || heavy) && !_data.Steady[slot])
            {
                mind.StaggerCooldownLeft = _config.staggerCooldown;
                _data.Stun(slot, _config.staggerSeconds);
            }
            return DamageResult.Applied;
        }

        /// <summary>Being shot gives the shooter away, but not across a closed gate.</summary>
        private void GiveAway(int slot, int shooterId)
        {
            ref ZombieState state = ref _data.States[slot];
            ref ZombieMind mind = ref _data.Minds[slot];
            if (mind.HornUntil > _ctx.Match.Tick) return;
            if (state.TargetSurvivorId >= 0 || !_regions.Connected(mind.Region, _regions.OfSurvivor(shooterId))) return;
            float stun = mind.StunLeft;
            bool staggered = state.Mode == ZombieMode.Stagger;
            _data.Investigate(slot, _ctx.Survivors[shooterId].Position);
            if (staggered) _data.Stun(slot, stun);
        }

        public void ApplyShove(ZombieHandle zombie, Vector3 direction, float knockback, float stunSeconds) =>
            ApplyShove(zombie, -1, direction, knockback, stunSeconds, false);

        public void ApplyShove(ZombieHandle zombie, int survivorId, Vector3 direction, float knockback, float stunSeconds, bool domino)
        {
            if (!_data.IsCurrent(zombie) || zombie.Slot == _data.Heavy) return;
            int slot = zombie.Slot, special = _data.SpecialIndex[slot];
            if (special >= 0 && !_specials.CanBePushed(special)) return;
            if (special >= 0) _specials.OnShoved(special, survivorId, direction);
            _data.Minds[slot].KnockbackLeft = direction * knockback;
            _data.Stun(slot, stunSeconds);
            if (domino) StaggerInTheWay(slot, direction, knockback);
        }

        /// <summary>C15: whoever stands where the pushed one flies staggers too. It goes no further than that.</summary>
        private void StaggerInTheWay(int pushed, Vector3 direction, float knockback)
        {
            Vector3 from = _data.States[pushed].Position;
            float contact = 2f * _ctx.Config.Tech.zombieSeparationRadius;
            for (int slot = 0; slot < HordeData.Capacity; slot++)
            {
                if (slot == pushed || !_data.IsAlive(slot) || _data.Steady[slot]) continue;
                Vector3 offset = _data.States[slot].Position - from;
                if (Mathf.Abs(offset.y) >= _hitHeight) continue;
                offset.y = 0f;
                Vector3 beside = offset - direction * Mathf.Clamp(Vector3.Dot(offset, direction), 0f, knockback);
                if (beside.sqrMagnitude < contact * contact) _data.Stun(slot, _config.staggerSeconds);
            }
        }

        public int Lure(int survivorId, float radius, float seconds)
        {
            if (!_ctx.IsSurvivor(survivorId) || _ctx.Survivors[survivorId].Life == LifeState.Dead) return 0;
            Vector3 center = _ctx.Survivors[survivorId].Position;
            int region = _regions.OfSurvivor(survivorId), count = 0;
            for (int slot = 0; slot < HordeData.Capacity; slot++)
            {
                ref ZombieState state = ref _data.States[slot];
                if (!_data.IsAlive(slot) || _data.SpecialIndex[slot] >= 0 || (state.Position - center).sqrMagnitude > radius * radius ||
                    !_regions.Connected(_data.Minds[slot].Region, region)) continue;
                // One that staggers finishes that first and then goes for the new target.
                float stun = state.Mode == ZombieMode.Stagger ? _data.Minds[slot].StunLeft : 0f;
                _data.Chase(slot, survivorId);
                if (stun > 0f) _data.Stun(slot, stun);
                // Until then it neither looks nor listens.
                _data.Minds[slot].IgnoreLeft = seconds;
                count++;
            }
            return count;
        }

        public int LureTo(Vector3 place, float radius, float blindRange, float seconds)
        {
            int region = _ctx.Nav.TrySample(place, 3f, out Vector3 onMesh) ? _regions.LookUp(onMesh) : NavRegions.None, count = 0;
            if (region < 0) return 0;
            uint until = _ctx.Match.Tick + SimTime.ToTicks(seconds);
            for (int slot = 0; slot < HordeData.Capacity; slot++)
            {
                if (!_data.IsAlive(slot) || _data.SpecialIndex[slot] >= 0) continue;
                ref ZombieState state = ref _data.States[slot];
                ref ZombieMind mind = ref _data.Minds[slot];
                bool follows = mind.HornUntil > _ctx.Match.Tick;
                if (SomebodyWithin(state.Position, blindRange))
                {
                    if (follows) mind.IgnoreLeft = 0f;
                    mind.HornUntil = 0u;
                    continue;
                }
                if (state.Mode == ZombieMode.Attack || (state.Position - place).sqrMagnitude > radius * radius || !_regions.Connected(mind.Region, region)) continue;
                count++;
                mind.IgnoreLeft = seconds;
                mind.HornUntil = until;
                // It mills around there instead of starting over again.
                if (follows && state.Mode == ZombieMode.Investigate) continue;
                float stun = state.Mode == ZombieMode.Stagger ? mind.StunLeft : 0f;
                // A crowd needs more room than one spot.
                _data.Investigate(slot, place + SurvivorGeometry.Forward(slot * 137.5f, 0f) * (HornCrowd * Mathf.Sqrt(slot / (float)HordeData.Capacity)));
                state.LastKnownPosition = place;
                if (stun > 0f) _data.Stun(slot, stun);
            }
            return count;
        }

        private bool SomebodyWithin(Vector3 position, float range)
        {
            for (int id = 0; id < _ctx.Survivors.Length; id++)
                if (_ctx.Survivors[id].Life != LifeState.Dead && (_ctx.Survivors[id].Position - position).sqrMagnitude < range * range) return true;
            return false;
        }

        public int StunAround(Vector3 center, float radius, float seconds) => _data.StunAround(center, radius, seconds);
        public void Dazzle(int slot, float seconds) => _data.Minds[slot].LitLeft = seconds;
        public void HoldMannequins(bool hold) => _specials.HoldMannequins = hold;
        public int TakeCalled() => _specials.TakeCalled();

        public int RaycastNearest(Vector3 origin, Vector3 dir, float maxDist, out HitZone zone, out float dist) =>
            RaycastNearest(origin, dir, maxDist, null, 0, out zone, out dist);

        public int RaycastNearest(Vector3 origin, Vector3 dir, float maxDist, int[] ignoredSlots, int ignoredCount,
            out HitZone zone, out float dist) => RaycastPast(0, origin, dir, maxDist, ignoredSlots, ignoredCount, out zone, out dist);

        public int RaycastPast(int ticksBack, Vector3 origin, Vector3 dir, float maxDist, int[] ignoredSlots, int ignoredCount,
            out HitZone zone, out float dist)
        {
            int best = -1;
            zone = HitZone.Body;
            dist = maxDist;
            for (int slot = 0; slot < HordeData.Capacity; slot++)
            {
                if (!_data.IsAlive(slot)) continue;
                Vector3 feet = ticksBack > 0 ? _data.History.Position(slot, ticksBack, _data.States[slot]) : _data.States[slot].Position;
                Vector3 offset = new Vector3(feet.x - origin.x, feet.y + _boundsCenter - origin.y, feet.z - origin.z);
                int special = _data.SpecialIndex[slot];
                float along = Vector3.Dot(offset, dir), bounds = slot == _data.Heavy ? BossSpeakers.Reach : special < 0 ? _boundsRadius : Mathf.Max(_boundsRadius, _specials.Reach(special));
                if (along < -bounds || along > dist + bounds) continue;
                if (offset.sqrMagnitude - along * along > bounds * bounds) continue;
                if (IsIgnored(slot, ignoredSlots, ignoredCount) || (special >= 0 && _specials.LetsBulletsThrough(special))) continue;
                if (HitMath.RayZombie(origin, dir, dist, feet, _hitHeight, _config.bodyHitRadius, _config.headHitRadius,
                        out HitZone hitZone, out float hitDist))
                {
                    best = slot;
                    zone = hitZone;
                    dist = hitDist;
                }
                if (special < 0 || !RaycastPart(slot, ticksBack, feet, origin, dir, dist, out float partDist)) continue;
                best = slot;
                zone = HitZone.Part;
                dist = partDist;
            }
            return best;
        }

        /// <summary>Its ability knows where the part is now, so a shot into the past is turned and moved to the present.</summary>
        private bool RaycastPart(int slot, int ticksBack, Vector3 feet, Vector3 origin, Vector3 dir, float maxDist, out float dist)
        {
            ref ZombieState now = ref _data.States[slot];
            if (ticksBack > 0)
            {
                Quaternion turn = Quaternion.Euler(0f, now.Yaw - _data.History.Yaw(slot, ticksBack, now), 0f);
                origin = now.Position + turn * (origin - feet);
                dir = turn * dir;
            }
            return _specials.RaycastPart(_data.SpecialIndex[slot], origin, dir, maxDist, out dist);
        }

        private static bool IsIgnored(int slot, int[] ignored, int count)
        {
            for (int i = 0; i < count; i++) if (ignored[i] == slot) return true;
            return false;
        }

        public int QueryRadius(Vector3 center, float radius, int[] slots)
        {
            int count = 0;
            for (int slot = 0; slot < HordeData.Capacity && count < slots.Length; slot++)
                if (_data.IsAlive(slot) && (_data.States[slot].Position - center).sqrMagnitude <= radius * radius) slots[count++] = slot;
            return count;
        }
    }
}
