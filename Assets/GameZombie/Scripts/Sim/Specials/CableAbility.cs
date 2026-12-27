using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// Câu Điện: stops as soon as it sees somebody in range, charges, and sends its current from one survivor to the next as long
    /// as they stand close together. A push takes the charge away. When its health is gone it twitches for a moment and then
    /// discharges once more at everybody around it.
    /// </summary>
    internal sealed class CableAbility : SpecialAbility
    {
        private const int LookPeriodTicks = SimTime.TicksPerSecond / 10;
        private const float EyeHeight = 1.6f;
        /// <summary>Where the current leaves the zombie, above the feet, and where it meets a survivor, below the eyes.</summary>
        private const float HandHeight = 1.1f, ChestBelowEye = 0.45f;
        /// <summary>It walks no closer: without current its hands are good for nothing.</summary>
        private const float ClosestDistance = 2.5f;

        /// <summary>The blow that comes after the last discharge is the one that really kills it.</summary>
        private bool _finishing;

        public CableAbility(SpecialSystem system) : base(system) { }

        public override bool HasOrdinarySenses(int index) => false;
        public override bool CanBePushed(int index) => !LetsBulletsThrough(index);
        public override bool LetsBulletsThrough(int index) => Data.Specials[index].Phase == SpecialPhase.Dying;

        public override void Tick(int index, float dt)
        {
            ref SpecialState special = ref Data.Specials[index];
            int slot = special.Slot;
            SwitchOffSenses(slot);
            if (special.Phase == SpecialPhase.Dying)
            {
                // The hit that did it may have staggered it as well.
                if (Data.States[slot].Mode != ZombieMode.Idle) Data.SetMode(slot, ZombieMode.Idle);
                Data.States[slot].TargetSurvivorId = -1;
                Data.Minds[slot].KnockbackLeft = Vector3.zero;
                System.Locomotion.GiveWay(slot, dt);
                if ((special.PhaseLeft -= dt) <= SimTime.Epsilon) Burst(index);
            }
            else if (Data.States[slot].Mode == ZombieMode.Stagger)
            {
                // Whatever stuns it takes the charge away.
                if (special.Phase == SpecialPhase.Windup) Enter(index, SpecialPhase.Active, 0f);
                System.Behaviour.Act(slot, System.Tick, dt, System.Behaviour.OrdinaryAttack);
            }
            else if (special.Phase == SpecialPhase.Windup) Charge(index, dt);
            else Hunt(index, dt);
        }

        private void Enter(int index, SpecialPhase phase, float seconds)
        {
            Data.Specials[index].Phase = phase;
            Data.Specials[index].PhaseLeft = seconds;
            // While it charges only a push helps, no bullet.
            System.RefreshAura();
        }

        private void Hunt(int index, float dt)
        {
            int slot = Data.Specials[index].Slot, target = Follow(index, dt);
            if (target < 0) return;
            ref ZombieState zombie = ref Data.States[slot];
            Vector3 victim = Ctx.Survivors[target].Position;
            bool ready = Data.Minds[slot].AttackCooldown <= SimTime.Epsilon && (System.Tick + (uint)index) % LookPeriodTicks == 0;
            if (ready && Reaches(slot, target, Range))
            {
                Data.Minds[slot].AttackCooldown = Config.Cable.attackInterval;
                Enter(index, SpecialPhase.Windup, Config.Cable.windupSeconds);
                System.Locomotion.Stand(slot, victim, dt);
                System.Emit(GameplayEventType.SpecialWindup, index, target, zombie.Position, default, 0, Config.Cable.windupSeconds);
            }
            else if (HordeData.FlatDistance(zombie.Position, victim) <= ClosestDistance) System.Locomotion.Stand(slot, victim, dt);
            else WalkTo(index, target, dt);
        }

        private float Range => RangeOf(Ctx.View);

        /// <summary>Water carries the current further.</summary>
        internal static float RangeOf(IMatchView view) =>
            view.Config.Specials.shockRange * Mathf.Lerp(1f, view.Config.Specials.shockRainScale, RunRules.Rain(view));

        private void Charge(int index, float dt)
        {
            ref SpecialState special = ref Data.Specials[index];
            int slot = special.Slot, target = Data.States[slot].TargetSurvivorId;
            System.Locomotion.Stand(slot, target >= 0 ? Ctx.Survivors[target].Position : Data.States[slot].Position, dt);
            if ((special.PhaseLeft -= dt) > SimTime.Epsilon) return;
            Enter(index, SpecialPhase.Active, 0f);
            int hit = 0;
            Conduct(index, Victim(slot, target), Hand(slot), 0, ref hit);
        }

        /// <summary>The one it stopped for. If he got away in time, the nearest one the current still reaches, or nobody.</summary>
        private int Victim(int slot, int target)
        {
            float range = Range, nearest = float.MaxValue;
            if (target >= 0 && Reaches(slot, target, range)) return target;
            int best = -1;
            for (int id = 0; id < Ctx.Survivors.Length; id++)
            {
                float distance = HordeData.FlatDistance(Ctx.Survivors[id].Position, Data.States[slot].Position);
                if (distance >= nearest || !Reaches(slot, id, range)) continue;
                nearest = distance;
                best = id;
            }
            return best;
        }

        private bool Reaches(int slot, int id, float range) =>
            Conducts(id) && HordeData.FlatDistance(Ctx.Survivors[id].Position, Data.States[slot].Position) <= range &&
            Ctx.World.HasLineOfSight(Data.States[slot].Position + Vector3.up * EyeHeight, Ctx.Eye(id));

        /// <summary>The current passes over those who lie on the ground, and the lights of the boss take it away.</summary>
        private bool Conducts(int id) => Ctx.Survivors[id].Life == LifeState.Healthy && (Ctx.Boss == null || !Ctx.Boss.IsProtected(id));

        private Vector3 Hand(int slot) => Data.States[slot].Position + Vector3.up * HandHeight;
        private Vector3 Chest(int id) => Ctx.Eye(id) + Vector3.down * ChestBelowEye;

        /// <summary>From one survivor to the nearest one who stands close enough and has not had it yet.</summary>
        /// <param name="first">-1 for nobody.</param>
        /// <param name="hit">One bit for everybody who has had it.</param>
        private void Conduct(int index, int first, Vector3 from, int link, ref int hit)
        {
            for (int id = first; id >= 0; id = Next(id, hit))
            {
                Shock(index, id, from, link++, ref hit);
                from = Chest(id);
            }
        }

        private void Shock(int index, int id, Vector3 from, int link, ref int hit)
        {
            hit |= 1 << id;
            int slot = Data.Specials[index].Slot, health = Ctx.Survivors[id].Health;
            Vector3 chest = Chest(id), arc = chest - from;
            System.Damage.DamageSurvivor(id, new DamageInfo
            {
                Source = DamageSource.Shock, SourceId = slot, Amount = Config.Cable.damage, Point = chest,
                Direction = arc.sqrMagnitude > 1e-6f ? arc.normalized : Vector3.up
            });
            Ctx.Events.Emit(new GameplayEvent
            {
                Type = GameplayEventType.ShockArc, ActorId = id, TargetId = slot, Position = from, Direction = arc,
                Amount = health - Ctx.Survivors[id].Health, Param = (byte)link
            });
        }

        private int Next(int from, int hit)
        {
            int best = -1;
            float nearest = Config.shockJumpRange;
            for (int id = 0; id < Ctx.Survivors.Length; id++)
            {
                if ((hit & (1 << id)) != 0 || !Conducts(id)) continue;
                float distance = Vector3.Distance(Ctx.Survivors[from].Position, Ctx.Survivors[id].Position);
                if (distance >= nearest || !Ctx.World.HasLineOfSight(Ctx.Eye(from), Ctx.Eye(id))) continue;
                nearest = distance;
                best = id;
            }
            return best;
        }

        public override void OnShoved(int index, int byId, Vector3 dir)
        {
            if (Data.Specials[index].Phase != SpecialPhase.Windup) return;
            Data.Specials[index].Countered = true;
            Enter(index, SpecialPhase.Active, 0f);
        }

        /// <summary>The last hit leaves it standing, with one point of health, until the current is out.</summary>
        public override int FilterDamage(int index, in DamageInfo info)
        {
            ref SpecialState special = ref Data.Specials[index];
            if (special.Phase == SpecialPhase.Dying) return _finishing ? info.Amount : 0;
            int health = Data.States[special.Slot].Health;
            if (info.Amount < health) return info.Amount;
            special.Countered |= info.Source == DamageSource.Survivor;
            System.Minds[index].LastBlow = info;
            Data.ReleaseAttackSlot(special.Slot);
            Enter(index, SpecialPhase.Dying, Config.dyingSeconds);
            System.Emit(GameplayEventType.SpecialWindup, index, -1, Data.States[special.Slot].Position, default, 0, Config.dyingSeconds, 1);
            return health - 1;
        }

        /// <summary>Everybody near it gets the current straight from it, and it goes on from each of them.</summary>
        private void Burst(int index)
        {
            int slot = Data.Specials[index].Slot, hit = 0;
            System.Emit(GameplayEventType.ShockBurst, index, -1, Data.States[slot].Position, default, 0, Config.shockBurstRadius);
            for (int id = 0; id < Ctx.Survivors.Length; id++)
                if (Reaches(slot, id, Config.shockBurstRadius)) Shock(index, id, Hand(slot), 0, ref hit);
            for (int id = 0, near = hit; id < Ctx.Survivors.Length; id++)
                if ((near & (1 << id)) != 0) Conduct(index, Next(id, hit), Chest(id), 1, ref hit);
            _finishing = true;
            System.Damage.DamageZombie(new ZombieHandle((ushort)slot, Data.States[slot].Generation), System.Minds[index].LastBlow);
            _finishing = false;
        }
    }
}
