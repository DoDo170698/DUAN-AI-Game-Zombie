using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    internal enum Goal { None, Gate1Go, Gate1Open, Gate1Wait, Gate2Go, Gate2Open, Gate2Wait, Radio, Holdout, Board, InZone,
        // The stand against Bầu Sô.
        BossComes, BossLure, BossKeep, BossSwitch, BossLit, BossHold, BossShoot, BossDown,
        // A stage of a run.
        GateGo, GateOpen, GateWait, Breaker, Stand, EnterRoom, WaitForTeam, ShutDoor, PickRoad, PickCards, PickTeamCard, WaitForCards }

    /// <summary>What the team should do now, as seen by one survivor (04-ui-spec.md section 3.4).</summary>
    internal sealed class ObjectiveTracker
    {
        // Close enough to talk about the switch; only a real retreat brings the walking goal back.
        private const float NearDistance = 12f, FarDistance = 16f;

        private int _nearGate = -1;

        public BossGuide Boss { get; } = new BossGuide();

        /// <summary>From the call to the moment the bus comes.</summary>
        public static bool IsBoss(Goal goal) => goal >= Goal.BossComes && goal <= Goal.BossDown;
        /// <summary>Until he is dead.</summary>
        public static bool IsFight(Goal goal) => goal >= Goal.BossComes && goal < Goal.BossDown;

        public Goal Evaluate(IMatchView view, int survivorId)
        {
            ref readonly MatchState match = ref view.Match;
            ref readonly SurvivorState self = ref view.Survivor(survivorId);
            if (RunRules.LeadsToSafeRoom(view) && match.Phase != MatchPhase.Advancing) return EndOfStage(view, survivorId);
            if (match.Phase == MatchPhase.Boarding)
                return self.Life != LifeState.Dead && RescueZone.Contains(view, self.Position) ? Goal.InZone : Goal.Board;
            if (match.Phase == MatchPhase.Holdout) return BossGuide.Comes(view) ? Boss.Evaluate(view, survivorId) : Goal.Holdout;
            if (match.Phase == MatchPhase.Ended) return Goal.None;
            // In a level built for one, the last gate is the door of the safe room.
            bool stage = view.Level.Exit.Exists && view.Level.Exit.GateId >= 0;
            for (int i = 0; i < view.GateCount && i < 2; i++)
            {
                if (stage && i == view.Level.Exit.GateId) continue;
                GateMode mode = view.Gate(i).Mode;
                if (mode == GateMode.Open) continue;
                if (mode == GateMode.Opening) return stage ? Goal.GateWait : i == 0 ? Goal.Gate1Wait : Goal.Gate2Wait;
                float limit = _nearGate == i ? FarDistance : NearDistance;
                Vector3 offset = view.Level.Gates[i].SwitchPosition - self.Position;
                bool near = offset.x * offset.x + offset.z * offset.z <= limit * limit;
                _nearGate = near ? i : -1;
                if (stage) return near ? Goal.GateOpen : Goal.GateGo;
                return i == 0 ? near ? Goal.Gate1Open : Goal.Gate1Go : near ? Goal.Gate2Open : Goal.Gate2Go;
            }
            return RunRules.LeadsToSafeRoom(view) ? Goal.Breaker : Goal.Radio;
        }

        private static Goal EndOfStage(IMatchView view, int survivorId)
        {
            ref readonly RunViewState run = ref view.Run.State;
            switch (view.Match.Phase)
            {
                case MatchPhase.SafeRoom: 
                    if (run.Road == 0) return Goal.PickRoad;
                    return view.Cards.Hand(survivorId).Turns > 0 ? Goal.PickCards
                        : CardRowPanel.OpenPicks(view, survivorId) > 0 ? Goal.PickTeamCard : Goal.WaitForCards;
                case MatchPhase.Holdout:
                    if (!RunRules.DoorIsOpen(view)) return Goal.Stand;
                    if (!view.Level.Exit.Room.Contains(view.Survivor(survivorId).Position)) return Goal.EnterRoom;
                    return run.Outside == 0 ? Goal.ShutDoor : Goal.WaitForTeam;
                default: return Goal.None;
            }
        }

        /// <summary>Where to go, if there is a place to go to.</summary>
        /// <param name="circle">The one the goal is about.</param>
        public static bool Target(IMatchView view, Goal goal, out Vector3 position, out Icon icon, int circle = -1)
        {
            position = default;
            icon = Icon.None;
            switch (goal)
            {
                case Goal.Gate1Go:
                case Goal.Gate1Open:
                case Goal.Gate2Go:
                case Goal.Gate2Open:
                    position = view.Level.Gates[goal == Goal.Gate1Go || goal == Goal.Gate1Open ? 0 : 1].SwitchPosition;
                    icon = Icon.Gate;
                    return true;
                case Goal.Radio:
                    position = view.Level.RadioPosition;
                    icon = Icon.Radio;
                    return true;
                case Goal.Holdout:
                case Goal.Board:
                case Goal.InZone:
                case Goal.BossDown:
                    position = view.Level.RescueZoneCenter + Vector3.up * 1.5f;
                    icon = Icon.Bus;
                    return true;
                case Goal.BossLure:
                case Goal.BossKeep:
                case Goal.BossLit:
                    position = view.Level.Circles[circle].Center + Vector3.up * 1.5f;
                    icon = Icon.Lamp;
                    return true;
                case Goal.BossSwitch:
                    position = view.Level.Circles[circle].SwitchPosition;
                    icon = Icon.Crack;
                    return true;
                case Goal.BossShoot:
                    position = view.Zombies.Get(view.Boss.State.Slot).Position + Vector3.up * 2f;
                    icon = Icon.Target;
                    return true;
                case Goal.GateGo:
                case Goal.GateOpen:
                    position = view.Level.Gates[0].SwitchPosition;
                    icon = Icon.Gate;
                    return true;
                case Goal.Breaker:
                    position = view.Level.Exit.Breaker;
                    icon = Icon.Target;
                    return true;
                case Goal.EnterRoom:
                case Goal.ShutDoor:
                    position = view.Level.Exit.Door;
                    icon = Icon.Gate;
                    return true;
                case Goal.PickRoad:
                    position = (view.Level.Exit.RoadA + view.Level.Exit.RoadB) * 0.5f;
                    icon = Icon.Target;
                    return true;
                default: return false;
            }
        }
    }
}
