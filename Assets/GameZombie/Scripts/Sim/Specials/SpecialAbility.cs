using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>What the kinds have in common.</summary>
    internal abstract class SpecialAbility : ISpecialAbility
    {
        /// <summary>Set again every step, so the senses of an ordinary zombie never get a turn.</summary>
        private const float SensesOff = 1f;
        private const float ThinkSeconds = 0.5f, NoWaySeconds = 3f;

        protected readonly SpecialSystem System;
        protected readonly HordeData Data;
        protected readonly SimContext Ctx;
        protected readonly SpecialConfig Config;

        protected SpecialAbility(SpecialSystem system)
        {
            System = system;
            Data = system.Data;
            Ctx = system.Data.Ctx;
            Config = Ctx.Config.Specials;
        }

        public abstract void Tick(int index, float dt);
        public virtual bool HasOrdinarySenses(int index) => true;
        public virtual int FilterDamage(int index, in DamageInfo info) => info.Amount;
        public virtual void OnShoved(int index, int byId, Vector3 dir) { }
        public virtual bool CanBePushed(int index) => true;
        public virtual bool LetsBulletsThrough(int index) => false;
        /// <summary>How far what it carries reaches from the middle of its body. Zero when that is no farther than the body itself.</summary>
        public virtual float Reach(int index) => 0f;

        public virtual bool Raycast(int index, Vector3 origin, Vector3 dir, float maxDist, out float dist)
        {
            dist = maxDist;
            return false;
        }

        /// <summary>For kinds that look after themselves.</summary>
        protected void SwitchOffSenses(int slot) => Data.Minds[slot].IgnoreLeft = SensesOff;

        /// <summary>
        /// The nearest living survivor it can walk to, or -1. Whoever wears the card that draws special zombies comes first,
        /// then the healthy ones.
        /// </summary>
        /// <param name="current">Kept while another one is only a little nearer. -1 for none.</param>
        /// <param name="standing">Only somebody on his feet will do.</param>
        protected int ChooseTarget(int slot, int current, bool standing = false)
        {
            int best = -1;
            bool bestDraws = false;
            float bestDistance = float.MaxValue;
            for (int id = 0; id < Ctx.Survivors.Length; id++)
            {
                if (!CanGoFor(slot, id) || (standing && Ctx.Survivors[id].Life != LifeState.Healthy)) continue;
                bool draws = CardRules.Has(Ctx.View, id, CardId.C12);
                float distance = HordeData.FlatDistance(Ctx.Survivors[id].Position, Data.States[slot].Position);
                if (Ctx.Survivors[id].Life == LifeState.Downed) distance += Data.Config.downedTargetDistancePenalty;
                if (id == current) distance -= Data.Config.retargetHysteresis;
                if (draws == bestDraws ? distance >= bestDistance : bestDraws) continue;
                best = id;
                bestDraws = draws;
                bestDistance = distance;
            }
            return best;
        }

        /// <summary>
        /// For kinds that hunt with an attack of their own: thinks now and then about whom to go for. With nobody to go for it
        /// stands and waits.
        /// </summary>
        /// <returns>Somebody on his feet, or -1.</returns>
        protected int Follow(int index, float dt)
        {
            ref SpecialMind mind = ref System.Minds[index];
            int slot = Data.Specials[index].Slot;
            ref ZombieState zombie = ref Data.States[slot];
            // A path that led nowhere has put it to rest.
            bool noWay = mind.Walks && zombie.Mode == ZombieMode.Idle;
            mind.Walks = false;
            mind.ThinkLeft -= dt;
            if (noWay)
            {
                mind.ThinkLeft = NoWaySeconds;
                zombie.TargetSurvivorId = -1;
            }
            else if (mind.ThinkLeft <= 0f || (zombie.TargetSurvivorId >= 0 && Ctx.Survivors[zombie.TargetSurvivorId].Life != LifeState.Healthy))
            {
                mind.ThinkLeft = ThinkSeconds;
                zombie.TargetSurvivorId = ChooseTarget(slot, zombie.TargetSurvivorId, true);
            }
            int target = zombie.TargetSurvivorId;
            if (target < 0)
            {
                if (zombie.Mode != ZombieMode.Idle) Data.SetMode(slot, ZombieMode.Idle);
                System.Locomotion.Stand(slot, zombie.Position, dt);
                return -1;
            }
            if (zombie.Mode != ZombieMode.Chase) Data.SetMode(slot, ZombieMode.Chase);
            zombie.LastKnownPosition = Ctx.Survivors[target].Position;
            return target;
        }

        /// <summary>Call it in every step in which it walks; <see cref="Follow"/> then notices a way that leads nowhere.</summary>
        protected void WalkTo(int index, int target, float dt)
        {
            int slot = Data.Specials[index].Slot;
            System.Minds[index].Walks = true;
            Data.Minds[slot].Goal = Data.SurvivorGoals[target];
            System.Locomotion.MoveByPath(slot, Data.Minds[slot].ChaseSpeed, System.Tick, dt);
            System.Behaviour.RemoveIfStuck(slot, dt);
        }

        protected bool CanGoFor(int slot, int survivorId) =>
            Ctx.Survivors[survivorId].Life != LifeState.Dead &&
            !CardRules.IsHiddenFrom(Ctx.View, survivorId, Data.States[slot].Position) &&
            System.Regions.Connected(Data.Minds[slot].Region, System.Regions.OfSurvivor(survivorId));

        protected void EmitPartHit(int index, in DamageInfo info) =>
            System.Emit(GameplayEventType.SpecialPartHit, index, info.SourceId, info.Point, info.Direction, info.Amount);
    }
}
