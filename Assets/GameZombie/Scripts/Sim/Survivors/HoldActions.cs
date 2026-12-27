using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>The single place where a held action (revive, heal, gate, radio) starts and stops.</summary>
    internal static class HoldActions
    {
        public static void Begin(SimContext ctx, int id, HoldAction action, int targetId)
        {
            ref SurvivorState s = ref ctx.Survivors[id];
            s.Action = action;
            s.ActionTargetId = targetId;
            s.ActionProgress = 0f;
            s.Reloading = false;
            s.ReloadLeft = 0f;
            if (action == HoldAction.Revive)
            {
                ctx.Survivors[targetId].ReviverId = id;
                Emit(ctx, GameplayEventType.ReviveStarted, id, targetId);
            }
            else if (IsHeal(action)) Emit(ctx, GameplayEventType.HealStarted, id, targetId);
        }

        public static void Cancel(SimContext ctx, int id)
        {
            ref SurvivorState s = ref ctx.Survivors[id];
            if (s.Action == HoldAction.None) return;
            HoldAction action = s.Action;
            int targetId = s.ActionTargetId;
            Clear(ctx, id);
            if (action == HoldAction.Revive) Emit(ctx, GameplayEventType.ReviveCancelled, id, targetId);
            else if (IsHeal(action)) Emit(ctx, GameplayEventType.HealCancelled, id, targetId);
        }

        /// <summary>Ends the action without a cancel event and releases a revive target.</summary>
        public static void Clear(SimContext ctx, int id)
        {
            ref SurvivorState s = ref ctx.Survivors[id];
            if (s.Action == HoldAction.Revive && ctx.Survivors[s.ActionTargetId].ReviverId == id)
                ctx.Survivors[s.ActionTargetId].ReviverId = -1;
            s.Action = HoldAction.None;
            s.ActionTargetId = 0;
            s.ActionProgress = 0f;
        }

        public static bool IsHeal(HoldAction action) => action == HoldAction.HealSelf || action == HoldAction.HealOther;

        private static void Emit(SimContext ctx, GameplayEventType type, int id, int targetId) =>
            ctx.Events.Emit(new GameplayEvent
            {
                Type = type, ActorId = id, TargetId = targetId, Position = ctx.Survivors[targetId].Position
            });
    }
}
