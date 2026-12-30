using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// Nón Bảo Hiểm: chases and hits like any other, but hits on the head do nothing until somebody pushes it and the helmet
    /// falls off. After that one good hit on the head is enough.
    /// </summary>
    internal sealed class HelmetAbility : SpecialAbility
    {
        private const float ThinkSeconds = 0.25f;
        private const float EyeHeight = 1.6f;
        /// <summary>How much the helmet flies up on its way.</summary>
        private const float Lift = 0.7f;

        public HelmetAbility(SpecialSystem system) : base(system) { }

        public override void Tick(int index, float dt)
        {
            int slot = Data.Specials[index].Slot;
            ref SpecialMind mind = ref System.Minds[index];
            mind.ThinkLeft -= dt;
            if (mind.ThinkLeft <= 0f)
            {
                mind.ThinkLeft = ThinkSeconds;
                GoForTheOneWhoDraws(slot);
            }
            SpecialKindConfig numbers = Config.Helmet;
            System.Behaviour.Act(slot, System.Tick, dt, new AttackNumbers(numbers.damage, numbers.windupSeconds, numbers.attackInterval));
        }

        /// <summary>It picks its target like any other, except that the card C12 beats every distance.</summary>
        private void GoForTheOneWhoDraws(int slot)
        {
            ref ZombieState zombie = ref Data.States[slot];
            if (zombie.Mode == ZombieMode.Attack || zombie.Mode == ZombieMode.Stagger) return;
            int nearest = -1;
            float best = RunBlackout.SightRange(Ctx.View);
            for (int id = 0; id < Ctx.Survivors.Length; id++)
            {
                if (!CardRules.Has(Ctx.View, id, CardId.C12) || !CanGoFor(slot, id)) continue;
                float distance = Vector3.Distance(Ctx.Survivors[id].Position, zombie.Position);
                if (distance >= best || !Ctx.World.HasLineOfSight(zombie.Position + Vector3.up * EyeHeight, Ctx.Eye(id))) continue;
                best = distance;
                nearest = id;
            }
            if (nearest < 0) return;
            if (zombie.TargetSurvivorId != nearest) Data.Chase(slot, nearest);
            else Data.Minds[slot].RetargetLeft = Data.Config.retargetInterval;
        }

        public override int FilterDamage(int index, in DamageInfo info)
        {
            if (info.Zone != HitZone.Head) return info.Amount;
            if (info.Pierces || Data.Specials[index].Phase == SpecialPhase.Broken) return Mathf.RoundToInt(info.Amount * Config.bareHeadMultiplier);
            EmitPartHit(index, info);
            return 0;
        }

        public override void OnShoved(int index, int byId, Vector3 dir)
        {
            ref SpecialState special = ref Data.Specials[index];
            if (special.Phase != SpecialPhase.Active) return;
            special.Phase = SpecialPhase.Broken;
            special.Countered = true;
            if (Ctx.IsSurvivor(byId)) Ctx.Survivors[byId].Stats.HelmetsKnocked++;
            System.Emit(GameplayEventType.SpecialPartBroken, index, byId,
                Data.States[special.Slot].Position + Vector3.up * Data.Tech.zombieBodyHeight, (dir + Vector3.up * Lift).normalized);
        }
    }
}
