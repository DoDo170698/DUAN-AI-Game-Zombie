using UnityEngine;

namespace GameZombie.Sim
{
    internal sealed class ShoveSystem
    {
        private readonly SimContext _ctx;
        private readonly SurvivorConfig _config;
        private readonly ReachQuery _reach;

        public ShoveSystem(SimContext ctx)
        {
            _ctx = ctx;
            _config = ctx.Config.Survivor;
            _reach = new ReachQuery(ctx);
        }

        public void Tick(float dt)
        {
            for (int id = 0; id < _ctx.Survivors.Length; id++) Step(id, dt);
        }

        /// <summary>One survivor alone; a client predicts its own shove with it.</summary>
        public void Step(int id, float dt)
        {
            ref SurvivorState s = ref _ctx.Survivors[id];
            s.ShoveCooldown = Mathf.Max(0f, s.ShoveCooldown - dt);
            if (s.Life == LifeState.Dead || !_ctx.Runtime[id].Pressed(CommandButtons.Shove)) return;
            if (s.Life != LifeState.Healthy) _ctx.Reject(id, RejectReason.WrongState);
            else if (s.ShoveCooldown > SimTime.Epsilon) _ctx.Reject(id, RejectReason.Busy);
            else Shove(id, ref s);
        }

        private void Shove(int id, ref SurvivorState s)
        {
            if (s.Action != HoldAction.None)
            {
                // The same held button must not restart what the shove just interrupted.
                if (s.Action == HoldAction.HealSelf) _ctx.Runtime[id].MedkitPress.Consumed = true;
                else _ctx.Runtime[id].InteractPress.Consumed = true;
                HoldActions.Cancel(_ctx, id);
            }
            s.ShoveCooldown = CardRules.ShoveCooldown(_ctx.View, id);
            bool domino = CardRules.Has(_ctx.View, id, CardId.C15);

            Vector3 forward = SurvivorGeometry.Forward(s.Yaw, 0f);
            int count = _reach.Find(id, _config.shoveRange, _config.shoveArc), pushed = Mathf.Min(count, _config.shoveMaxTargets);
            for (int n = 0; n < pushed; n++)
            {
                int slot = _reach.Nearest(n);
                ref readonly ZombieState zombie = ref _ctx.Horde.Get(slot);
                Vector3 direction = ReachQuery.Away(s.Position, zombie.Position, forward);
                _ctx.Horde.ApplyShove(new ZombieHandle((ushort)slot, zombie.Generation), id, direction,
                    _config.shoveKnockback, _config.shoveStunSeconds, domino);
            }
            _ctx.Events.Emit(new GameplayEvent
            {
                Type = GameplayEventType.Shoved, ActorId = id, Position = s.Position, Direction = forward, Amount = pushed
            });
        }
    }
}
