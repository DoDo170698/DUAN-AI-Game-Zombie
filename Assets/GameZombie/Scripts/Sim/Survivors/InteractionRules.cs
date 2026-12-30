using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>Whether an interaction is allowed right now. The simulation and the focus search use the same rules.</summary>
    internal static class InteractionRules
    {
        /// <param name="range">interactRange to start, interactCancelRange to keep going.</param>
        public static bool Check(IMatchView view, int id, InteractKind kind, int targetId, float range, out RejectReason reason)
        {
            ref readonly SurvivorState self = ref view.Survivor(id);
            SurvivorConfig config = view.Config.Survivor;
            reason = RejectReason.Invalid;
            if (!TryGetPoint(view, id, kind, targetId, out Vector3 point)) return false;
            if (self.Life != LifeState.Healthy) return Fail(RejectReason.WrongState, out reason);

            switch (kind)
            {
                case InteractKind.Revive:
                {
                    ref readonly SurvivorState target = ref view.Survivor(targetId);
                    if (target.Life != LifeState.Downed) return Fail(RejectReason.WrongState, out reason);
                    if (target.ReviverId >= 0 && target.ReviverId != id) return Fail(RejectReason.Busy, out reason);
                    break;
                }
                case InteractKind.HealOther:
                    if (!CanHeal(view, id, targetId, out reason)) return false;
                    break;
                case InteractKind.Pickup:
                {
                    ref readonly PickupState pickup = ref view.Pickup(targetId);
                    if (!pickup.Available) return Fail(RejectReason.WrongState, out reason);
                    if (OutOfRange(self, point, config, range)) return Fail(RejectReason.OutOfRange, out reason);
                    if (pickup.Kind == PickupKind.Medkit)
                    {
                        if (self.Medkits >= config.medkitCarryMax) return Fail(RejectReason.MedkitFull, out reason);
                    }
                    else if (pickup.Kind == PickupKind.Gear)
                    {
                        if (!GearRules.Helps(view, id, pickup.Gear)) return Fail(RejectReason.GearFull, out reason);
                    }
                    else if (pickup.Kind != PickupKind.Gun && self.Primary.Reserve >= view.Config.Weapons[(int)self.Primary.Id].reserveMax)
                        return Fail(RejectReason.AmmoFull, out reason);
                    break;
                }
                case InteractKind.OpenGate:
                    if (view.Gate(targetId).Mode != GateMode.Closed) return Fail(RejectReason.WrongState, out reason);
                    break;
                case InteractKind.CallRescue:
                    if (view.Match.Phase != MatchPhase.Advancing) return Fail(RejectReason.WrongState, out reason);
                    break;
                case InteractKind.HoldBreaker:
                    if (view.Match.Phase != MatchPhase.Advancing) return Fail(RejectReason.WrongState, out reason);
                    break;
                case InteractKind.CloseSafeDoor:
                    if (!RunRules.DoorIsOpen(view)) return Fail(RejectReason.WrongState, out reason);
                    if (OutOfRange(self, point, config, range)) return Fail(RejectReason.OutOfRange, out reason);
                    // Somebody on his feet is still outside.
                    if (!RunRules.MayCloseDoor(view, id, view.Level.Exit.Room)) return Fail(RejectReason.Busy, out reason);
                    break;
                case InteractKind.TakeRoad:
                    if (view.Match.Phase != MatchPhase.SafeRoom || view.Run.State.Road != 0) return Fail(RejectReason.WrongState, out reason);
                    break;
                case InteractKind.OpenCabinet:
                    if (!IsUnlocked(view, targetId)) return Fail(RejectReason.WrongState, out reason);
                    break;
                case InteractKind.StartHorn:
                    if (!TeamCardRules.HornIsReady(view)) return Fail(RejectReason.WrongState, out reason);
                    break;
                case InteractKind.StartKaraoke:
                    if (view.Karaoke.Speaker(targetId).Mode != KaraokeMode.Ready) return Fail(RejectReason.WrongState, out reason);
                    break;
                case InteractKind.ThrowSwitch:
                    if (view.Boss.Circle(targetId).Mode != CircleMode.Ready) return Fail(RejectReason.WrongState, out reason);
                    break;
            }
            return !OutOfRange(self, point, config, range) || Fail(RejectReason.OutOfRange, out reason);
        }

        /// <summary>The cabinet waits for its gate. An open one is out of the game: <see cref="TryGetPoint"/> does not find it.</summary>
        public static bool IsUnlocked(IMatchView view, int cabinetId) => GateRules.LetsWalk(view, view.Level.Cabinets[cabinetId].GateId);

        /// <summary>Also true when only somebody next to the healer would gain from it, with a card that shares the medkit.</summary>
        public static bool CanHeal(IMatchView view, int healerId, int targetId, out RejectReason reason)
        {
            if (CanTreat(view, healerId, targetId, out reason)) return true;
            if (reason != RejectReason.HealthFull) return false;
            for (int id = 0; id < view.SurvivorCount; id++)
                if (id != targetId && CardRules.SharesHeal(view, healerId, id) && CanTreat(view, healerId, id, out _)) return true;
            return false;
        }

        /// <summary>Medkit rules shared by healing oneself and healing a teammate, whatever the others would gain.</summary>
        public static bool CanTreat(IMatchView view, int healerId, int targetId, out RejectReason reason)
        {
            ref readonly SurvivorState healer = ref view.Survivor(healerId);
            ref readonly SurvivorState target = ref view.Survivor(targetId);
            reason = RejectReason.Invalid;
            if (healer.Life != LifeState.Healthy || target.Life != LifeState.Healthy) return Fail(RejectReason.WrongState, out reason);
            if (healer.Medkits <= 0) return Fail(RejectReason.NoMedkit, out reason);
            if (CardRules.MostHealth(view, targetId) - target.Health < Mathf.Max(1, view.Config.Survivor.medkitMinMissingHealth))
                return Fail(RejectReason.HealthFull, out reason);
            return true;
        }

        /// <summary>False when the target does not exist or is the survivor itself.</summary>
        public static bool TryGetPoint(IMatchView view, int id, InteractKind kind, int targetId, out Vector3 point)
        {
            point = default;
            switch (kind)
            {
                case InteractKind.Revive:
                case InteractKind.HealOther:
                    if (targetId < 0 || targetId >= view.SurvivorCount || targetId == id) return false;
                    point = view.Survivor(targetId).Position;
                    return true;
                case InteractKind.Pickup:
                    if (targetId < 0 || targetId >= view.PickupCount) return false;
                    point = view.Pickup(targetId).Position;
                    return true;
                case InteractKind.OpenGate:
                    if (targetId < 0 || targetId >= view.GateCount || view.Level.Exit.Exists && view.Level.Exit.GateId == targetId) return false;
                    point = view.Level.Gates[targetId].SwitchPosition;
                    return true;
                case InteractKind.CallRescue:
                    point = view.Level.RadioPosition;
                    return !RunRules.LeadsToSafeRoom(view);
                case InteractKind.HoldBreaker:
                    point = view.Level.Exit.Breaker;
                    return RunRules.LeadsToSafeRoom(view);
                case InteractKind.CloseSafeDoor:
                    point = view.Level.Exit.Door;
                    return RunRules.LeadsToSafeRoom(view);
                case InteractKind.TakeRoad:
                    point = targetId == 0 ? view.Level.Exit.RoadA : view.Level.Exit.RoadB;
                    return targetId >= 0 && targetId <= 1 && RunRules.LeadsToSafeRoom(view);
                case InteractKind.OpenCabinet:
                    if (!view.Config.Roguelite.enabled || targetId < 0 || targetId >= view.Level.Cabinets.Count ||
                        (view.Cards.Team.OpenedCabinets & (1 << targetId)) != 0) return false;
                    point = view.Level.Cabinets[targetId].Position;
                    return true;
                case InteractKind.StartHorn:
                    point = view.Cards.Team.HornPlace;
                    return view.Cards.Team.Horn != HornMode.None;
                case InteractKind.StartKaraoke:
                    if (targetId < 0 || targetId >= view.Karaoke.Count) return false;
                    point = view.Level.Karaoke[targetId].Switch;
                    return true;
                case InteractKind.ThrowSwitch:
                    if (targetId < 0 || targetId >= view.Boss.CircleCount || !IsBossThere(view)) return false;
                    point = view.Level.Circles[targetId].SwitchPosition;
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>The switches of the stage lights do nothing without him.</summary>
        private static bool IsBossThere(IMatchView view)
        {
            BossAct act = view.Boss.State.Act;
            return act != BossAct.None && act != BossAct.Dying;
        }

        private static bool OutOfRange(in SurvivorState self, Vector3 point, SurvivorConfig config, float range) =>
            SurvivorGeometry.ReachDistance(self, point, config) > range;

        private static bool Fail(RejectReason value, out RejectReason reason)
        {
            reason = value;
            return false;
        }
    }
}
