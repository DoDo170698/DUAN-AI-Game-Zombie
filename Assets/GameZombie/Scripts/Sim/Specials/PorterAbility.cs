using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// Gánh: walks straight up to the team and sweeps everybody around it away with its pole. The load makes it tough and keeps
    /// it on its feet. Each basket can be shot off; without both it is nothing but a slow zombie.
    /// </summary>
    internal sealed class PorterAbility : SpecialAbility
    {
        private const float ChestHeight = 1.1f;
        /// <summary>Share of the range of its sweep at which it stops walking up to its victim.</summary>
        private const float CloseEnough = 0.7f;

        private readonly PushSystem _push;
        /// <summary>The basket the last ray reached. The hit that belongs to it follows at once.</summary>
        private int _struck;

        public PorterAbility(SpecialSystem system) : base(system) => _push = new PushSystem(system.Data.Ctx);

        private bool IsLoaded(int index) => Data.Specials[index].Phase != SpecialPhase.Broken;

        public override bool HasOrdinarySenses(int index) => !IsLoaded(index);
        public override bool CanBePushed(int index) => !IsLoaded(index);
        public override float Reach(int index) => IsLoaded(index) ? PorterBaskets.Reach(Data.Tech.zombieBodyHeight, Config) : 0f;

        public override void Tick(int index, float dt)
        {
            ref SpecialState special = ref Data.Specials[index];
            int slot = special.Slot;
            bool loaded = IsLoaded(index);
            if (loaded) SwitchOffSenses(slot);
            if (!loaded || Data.States[slot].Mode == ZombieMode.Stagger)
            {
                // Only the scream of a speaker gets it out of its step.
                if (special.Phase == SpecialPhase.Windup) Enter(ref special, SpecialPhase.Active, 0f);
                System.Behaviour.Act(slot, System.Tick, dt, System.Behaviour.OrdinaryAttack);
                return;
            }
            Data.Minds[slot].KnockbackLeft = Vector3.zero;
            if (special.Phase == SpecialPhase.Windup) Brace(index, dt);
            else Hunt(index, dt);
        }

        private static void Enter(ref SpecialState special, SpecialPhase phase, float seconds)
        {
            special.Phase = phase;
            special.PhaseLeft = seconds;
        }

        private void Hunt(int index, float dt)
        {
            int slot = Data.Specials[index].Slot, target = Follow(index, dt), near = Data.Minds[slot].AttackCooldown <= SimTime.Epsilon ? NearestInReach(slot) : -1;
            ref ZombieState zombie = ref Data.States[slot];
            if (near >= 0)
            {
                Data.Minds[slot].AttackCooldown = Config.Porter.attackInterval;
                Enter(ref Data.Specials[index], SpecialPhase.Windup, Config.Porter.windupSeconds);
                System.Locomotion.Stand(slot, Ctx.Survivors[near].Position, dt);
                System.Emit(GameplayEventType.SpecialWindup, index, near, zombie.Position, default, 0, Config.Porter.windupSeconds);
                return;
            }
            if (target < 0) return;
            Vector3 victim = Ctx.Survivors[target].Position;
            if (HordeData.FlatDistance(zombie.Position, victim) <= Config.sweepRange * CloseEnough) System.Locomotion.Stand(slot, victim, dt);
            else WalkTo(index, target, dt);
        }

        /// <summary>It keeps its feet and its pole where they are, so everybody sees where to step out.</summary>
        private void Brace(int index, float dt)
        {
            ref SpecialState special = ref Data.Specials[index];
            System.Locomotion.Stand(special.Slot, Data.States[special.Slot].Position, dt);
            if ((special.PhaseLeft -= dt) > SimTime.Epsilon) return;
            Enter(ref special, SpecialPhase.Active, 0f);
            Sweep(index);
        }

        private int NearestInReach(int slot)
        {
            int best = -1;
            float nearest = float.MaxValue;
            for (int id = 0; id < Ctx.Survivors.Length; id++)
            {
                float distance = HordeData.FlatDistance(Ctx.Survivors[id].Position, Data.States[slot].Position);
                if (distance >= nearest || !IsInReach(slot, id)) continue;
                nearest = distance;
                best = id;
            }
            return best;
        }

        /// <summary>The pole passes over those who lie on the ground, and a wall stops it.</summary>
        private bool IsInReach(int slot, int id)
        {
            Vector3 feet = Data.States[slot].Position, position = Ctx.Survivors[id].Position;
            return Ctx.Survivors[id].Life == LifeState.Healthy && HordeData.FlatDistance(position, feet) <= Config.sweepRange &&
                   Mathf.Abs(position.y - feet.y) <= Data.Tech.attackMaxHeightDelta && Ctx.World.HasLineOfSight(feet + Vector3.up * ChestHeight, Ctx.Eye(id));
        }

        private void Sweep(int index)
        {
            int slot = Data.Specials[index].Slot, hit = 0;
            Vector3 feet = Data.States[slot].Position;
            for (int id = 0; id < Ctx.Survivors.Length; id++)
            {
                if (!IsInReach(slot, id)) continue;
                Vector3 position = Ctx.Survivors[id].Position, away = ReachQuery.Away(feet, position, SurvivorGeometry.Forward(Data.States[slot].Yaw, 0f));
                DamageResult result = System.Damage.DamageSurvivor(id, new DamageInfo
                {
                    Source = DamageSource.Sweep, SourceId = slot, Amount = Config.Porter.damage, Point = position, Direction = away
                });
                if (result == DamageResult.Ignored) continue;
                hit++;
                if (!_push.Apply(id, away * (Config.throwDistance / Config.throwSeconds), Config.throwSeconds)) continue;
                ref readonly SurvivorState thrown = ref Ctx.Survivors[id];
                System.Emit(GameplayEventType.SurvivorThrown, index, id, position, away, 0, thrown.Push.magnitude * thrown.PushLeft);
            }
            System.Emit(GameplayEventType.PorterSweep, index, -1, feet, default, hit, Config.sweepRange);
        }

        public override bool Raycast(int index, Vector3 origin, Vector3 dir, float maxDist, out float dist)
        {
            ref SpecialState special = ref Data.Specials[index];
            ref ZombieState zombie = ref Data.States[special.Slot];
            int basket = PorterBaskets.Raycast(origin, dir, maxDist, zombie.Position, zombie.Yaw, special, Config, out dist);
            // Somebody else may be in the way of the next ray; what this one has reached is still the last one.
            if (basket >= 0) _struck = basket;
            return basket >= 0;
        }

        public override int FilterDamage(int index, in DamageInfo info)
        {
            if (!IsLoaded(index)) return info.Amount;
            if (info.Zone != HitZone.Part) return Mathf.Max(1, Mathf.RoundToInt(info.Amount * Config.loadedDamageScale));
            ref SpecialState special = ref Data.Specials[index];
            int basket = PorterBaskets.Health(special, _struck) > 0 ? _struck : 1 - _struck;
            ref int health = ref basket == 0 ? ref special.PartHealth : ref special.OtherPartHealth;
            System.Emit(GameplayEventType.SpecialPartHit, index, info.SourceId, info.Point, info.Direction, info.Amount, 0f, (byte)basket);
            health = Mathf.Max(0, health - info.Amount);
            if (health > 0) return 0;
            ref ZombieState zombie = ref Data.States[special.Slot];
            System.Emit(GameplayEventType.SpecialPartBroken, index, info.SourceId, PorterBaskets.Center(zombie.Position, zombie.Yaw, special, basket, Config), info.Direction, 0, 0f, (byte)basket);
            if (special.PartHealth + special.OtherPartHealth == 0) DropPole(index);
            return 0;
        }

        /// <summary>From now on it has the senses and the manners of an ordinary zombie.</summary>
        private void DropPole(int index)
        {
            ref SpecialState special = ref Data.Specials[index];
            Enter(ref special, SpecialPhase.Broken, 0f);
            special.Countered = true;
            System.RefreshAura();
            Data.Minds[special.Slot].IgnoreLeft = 0f;
            System.Locomotion.DropPath(special.Slot);
        }
    }
}
