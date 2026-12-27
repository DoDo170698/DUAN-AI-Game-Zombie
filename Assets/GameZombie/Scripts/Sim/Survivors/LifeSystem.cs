using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>Healthy, Downed, Dead: the only transitions between them, and the bleed-out clock.</summary>
    internal sealed class LifeSystem
    {
        private readonly SimContext _ctx;
        private readonly SurvivorConfig _config;

        public LifeSystem(SimContext ctx)
        {
            _ctx = ctx;
            _config = ctx.Config.Survivor;
        }

        public void Tick(float dt)
        {
            for (int id = 0; id < _ctx.Survivors.Length; id++)
            {
                ref SurvivorState s = ref _ctx.Survivors[id];
                s.InvulnerableLeft = Mathf.Max(0f, s.InvulnerableLeft - dt);
                if (s.Life != LifeState.Downed || s.ReviverId >= 0) continue;
                LoseBleedout(id, dt);
            }
        }

        public void EnterDowned(int id, int attackerId)
        {
            ref SurvivorState s = ref _ctx.Survivors[id];
            HoldActions.Cancel(_ctx, id);
            s.Life = LifeState.Downed;
            s.Health = 0;
            // Whoever falls in the middle of a throw must not fly on when he is helped up.
            s.Push = Vector3.zero;
            s.PushLeft = 0f;
            s.BleedoutLeft = Mathf.Max(_config.downedMinBleedOutSeconds,
                CardRules.BleedoutSeconds(_ctx.View) - _config.downedRepeatPenaltySeconds * s.Stats.TimesDowned);
            s.Stats.TimesDowned++;
            s.ReviverId = -1;
            s.Reloading = false;
            s.ReloadLeft = 0f;
            _ctx.Runtime[id].SlotBeforeDown = s.Active;
            _ctx.Runtime[id].FireBufferLeft = 0f;
            SwitchTo(ref s, StaysInHand(id) ? s.Active : WeaponSlot.Pistol);
            _ctx.Events.Emit(new GameplayEvent
            {
                Type = GameplayEventType.SurvivorDowned, ActorId = attackerId, TargetId = id,
                Position = s.Position, Value = s.BleedoutLeft
            });
        }

        /// <summary>C11, unless there is nothing left to shoot with it.</summary>
        private bool StaysInHand(int id)
        {
            ref readonly SurvivorState s = ref _ctx.Survivors[id];
            return CardRules.MayHoldDowned(_ctx.View, id, s.Active) && s.Primary.Magazine + s.Primary.Reserve > 0;
        }

        /// <summary>C11: every kill on the ground gives a little time. Whoever had more than the most keeps it.</summary>
        public void EarnBleedout(int id)
        {
            CardConfig cards = _ctx.Config.Cards;
            ref SurvivorState s = ref _ctx.Survivors[id];
            if (s.BleedoutLeft < cards.notDoneMostSeconds && CardRules.Has(_ctx.View, id, CardId.C11))
                s.BleedoutLeft = Mathf.Min(s.BleedoutLeft + cards.notDoneSecondsPerKill, cards.notDoneMostSeconds);
        }

        /// <summary>Returns true when the survivor died.</summary>
        public bool LoseBleedout(int id, float seconds)
        {
            ref SurvivorState s = ref _ctx.Survivors[id];
            s.BleedoutLeft -= seconds;
            if (s.BleedoutLeft > SimTime.Epsilon) return false;
            s.BleedoutLeft = 0f;
            s.Life = LifeState.Dead;
            s.Reloading = false;
            s.ReloadLeft = 0f;
            s.Aiming = false;
            s.Velocity = Vector3.zero;
            _ctx.Events.Emit(new GameplayEvent { Type = GameplayEventType.SurvivorDied, ActorId = -1, TargetId = id, Position = s.Position });
            return true;
        }

        public void Revive(int id, int reviverId)
        {
            ref SurvivorState s = ref _ctx.Survivors[id];
            s.Life = LifeState.Healthy;
            s.Health = Mathf.Min(_config.revivedHealth, CardRules.MostHealth(_ctx.View, id));
            s.BleedoutLeft = 0f;
            s.InvulnerableLeft = _config.reviveInvulnerableSeconds;
            s.ReviverId = -1;
            s.Reloading = false;
            s.ReloadLeft = 0f;
            SwitchTo(ref s, _ctx.Runtime[id].SlotBeforeDown);
            _ctx.Survivors[reviverId].Stats.RevivesDone++;
            _ctx.Events.Emit(new GameplayEvent
            {
                Type = GameplayEventType.SurvivorRevived, ActorId = reviverId, TargetId = id,
                Position = s.Position, Amount = s.Health
            });
        }

        private void SwitchTo(ref SurvivorState s, WeaponSlot slot)
        {
            if (s.Active == slot) return;
            s.Active = slot;
            s.AdsProgress = 0f;
            s.EquipLeft = _ctx.Weapon(slot == WeaponSlot.Pistol ? s.Pistol.Id : s.Primary.Id).equipSeconds;
        }
    }
}
