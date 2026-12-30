using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>Picks what the interact button would act on. Shared by the human brain, bots and HUD.</summary>
    public static class InteractionQuery
    {
        // Wider for downed teammates: they lie at the survivor's feet, far below the crosshair.
        private const float DownedMaxAngle = 100f;
        private const float OtherMaxAngle = 60f;
        // A wounded teammate standing around must not take the press meant for a switch, the radio or an item, and with it the
        // player's only medkit: the crosshair has to be this much nearer to the teammate than to the other thing.
        private const float HealHandicap = 25f;
        // Height of a standing teammate's chest, so aiming at the body counts as looking at it.
        private const float ChestHeight = 1.2f;

        /// <summary>
        /// Downed teammates come first, otherwise the target nearest to the centre of view, with healing a teammate held back.
        /// Pickups are returned even when the survivor is full, and cabinets and light switches while they do not work, so the
        /// press can be answered with a reason.
        /// </summary>
        public static bool FindFocus(IMatchView view, int survivorId, out InteractKind kind, out int targetId)
        {
            kind = InteractKind.None;
            targetId = 0;
            if (survivorId < 0 || survivorId >= view.SurvivorCount) return false;
            ref readonly SurvivorState self = ref view.Survivor(survivorId);
            if (self.Life != LifeState.Healthy) return false;

            float best = DownedMaxAngle;
            for (int i = 0; i < view.SurvivorCount; i++)
                Consider(view, survivorId, InteractKind.Revive, i, 0f, ref best, ref kind, ref targetId);
            if (kind != InteractKind.None) return true;

            best = OtherMaxAngle;
            for (int i = 0; i < view.PickupCount; i++)
                Consider(view, survivorId, InteractKind.Pickup, i, 0f, ref best, ref kind, ref targetId);
            for (int i = 0; i < view.GateCount; i++)
                Consider(view, survivorId, InteractKind.OpenGate, i, 0f, ref best, ref kind, ref targetId);
            Consider(view, survivorId, InteractKind.CallRescue, 0, 0f, ref best, ref kind, ref targetId);
            Consider(view, survivorId, InteractKind.HoldBreaker, 0, 0f, ref best, ref kind, ref targetId);
            Consider(view, survivorId, InteractKind.CloseSafeDoor, 0, 0f, ref best, ref kind, ref targetId);
            for (int road = 0; road < 2; road++)
                Consider(view, survivorId, InteractKind.TakeRoad, road, 0f, ref best, ref kind, ref targetId);
            for (int i = 0; i < view.Level.Cabinets.Count; i++)
                Consider(view, survivorId, InteractKind.OpenCabinet, i, 0f, ref best, ref kind, ref targetId);
            Consider(view, survivorId, InteractKind.StartHorn, 0, 0f, ref best, ref kind, ref targetId);
            for (int i = 0; i < view.Karaoke.Count; i++)
                Consider(view, survivorId, InteractKind.StartKaraoke, i, 0f, ref best, ref kind, ref targetId);
            for (int i = 0; i < view.Boss.CircleCount; i++)
                Consider(view, survivorId, InteractKind.ThrowSwitch, i, 0f, ref best, ref kind, ref targetId);
            if (kind != InteractKind.None) best -= HealHandicap;
            for (int i = 0; i < view.SurvivorCount; i++)
                Consider(view, survivorId, InteractKind.HealOther, i, ChestHeight, ref best, ref kind, ref targetId);
            return kind != InteractKind.None;
        }

        private static void Consider(IMatchView view, int id, InteractKind candidate, int candidateId, float lookHeight,
            ref float bestAngle, ref InteractKind kind, ref int targetId)
        {
            SurvivorConfig config = view.Config.Survivor;
            if (!InteractionRules.Check(view, id, candidate, candidateId, config.interactRange, out RejectReason reason) &&
                reason != RejectReason.MedkitFull && reason != RejectReason.AmmoFull && reason != RejectReason.GearFull &&
                (candidate != InteractKind.CloseSafeDoor || reason != RejectReason.Busy) &&
                (candidate != InteractKind.OpenCabinet && candidate != InteractKind.ThrowSwitch || reason != RejectReason.WrongState || !InReach(view, id, candidate, candidateId))) return;

            InteractionRules.TryGetPoint(view, id, candidate, candidateId, out Vector3 point);
            ref readonly SurvivorState self = ref view.Survivor(id);
            Vector3 toPoint = point + Vector3.up * lookHeight - SurvivorGeometry.EyePosition(self, config);
            float angle = Vector3.Angle(SurvivorGeometry.Forward(self.Yaw, self.Pitch), toPoint);
            if (angle >= bestAngle) return;
            bestAngle = angle;
            kind = candidate;
            targetId = candidateId;
        }

        private static bool InReach(IMatchView view, int id, InteractKind kind, int targetId) =>
            InteractionRules.TryGetPoint(view, id, kind, targetId, out Vector3 point) &&
            SurvivorGeometry.ReachDistance(view.Survivor(id), point, view.Config.Survivor) <= view.Config.Survivor.interactRange;
    }
}
