using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>What one bot does in the role the squad gave it: where it goes, what it keeps its eyes on and when it pushes.</summary>
    internal sealed class BotSpecialist
    {
        /// <summary>From here on whoever is about to push only looks at the zombie.</summary>
        private const float FaceDistance = 4f;
        private const float PushDistance = 1.2f, ReachMargin = 0.1f;
        /// <summary>Share of the arc of a push that is used, so a step to the side does not make it miss.</summary>
        private const float ArcShare = 0.8f;
        /// <summary>A mannequin is pushed again when its shell is about to close.</summary>
        private const float ClosingSeconds = 0.4f, ReturnSeconds = 1.2f;
        private const float SprintDistance = 5f, CatchDistance = 2f, ChestHeight = 1.15f;

        private readonly BotSquadBoard _board;
        private readonly BotConfig _config;
        private readonly int _id;

        public BotSpecialist(BotSquadBoard board, BotConfig config, int id)
        {
            _board = board;
            _config = config;
            _id = id;
        }

        public BotRole Role => _board.Role[_id];
        /// <summary>Its place in <see cref="IMatchView.Specials"/>, or -1.</summary>
        public int Target => _board.RoleTarget[_id];
        /// <summary>Whoever is about to push does not step back.</summary>
        public bool StandsItsGround => Role == BotRole.Shover;

        /// <summary>
        /// How far from the direction of its zombie the bot may aim: anywhere without a role, not at all right before a push,
        /// and never so far that a mannequin leaves its view.
        /// </summary>
        public float AimLimit(IMatchView view, in SurvivorState self)
        {
            if (Role == BotRole.None || Role == BotRole.SpeakerShooter) return 180f;
            ref readonly SpecialState special = ref view.Specials.Get(Target);
            if (special.Kind == SpecialKind.Cable) return 0f;
            if (Role == BotRole.Watcher || special.Phase == SpecialPhase.Cracked) return _config.botWatchAngle;
            if (DistanceTo(view, self) <= FaceDistance) return 0f;
            bool alone = (special.Watchers & ~(1 << _id)) == 0;
            return special.Kind == SpecialKind.Mannequin && alone ? _config.botWatchAngle : 180f;
        }

        public void Walk(IMatchView view, in SurvivorState self, BotMover mover)
        {
            ref readonly SpecialState special = ref view.Specials.Get(Target);
            Vector3 position = PositionOf(view, special);
            float distance = DistanceTo(view, self);
            switch (Role)
            {
                case BotRole.Shover:
                    // While the shell is open there is time to shoot from where the push left it.
                    if (special.Phase == SpecialPhase.Cracked && special.PhaseLeft > ReturnSeconds && distance <= FaceDistance) mover.Stop();
                    else mover.GoTo(position, PushDistance);
                    break;
                case BotRole.Watcher:
                    if (distance > _config.botWatchRange || (special.Watchers & (1 << _id)) == 0) mover.GoTo(position, FaceDistance);
                    else mover.Stop();
                    break;
                default:
                    if (distance > view.Config.Specials.keepDistanceMax) mover.GoTo(position, view.Config.Specials.keepDistanceMin);
                    else mover.Stop();
                    break;
            }
        }

        /// <summary>A mannequin that nobody holds is faster than a walk, and a cable is soon ready.</summary>
        public bool Hurries(IMatchView view, in SurvivorState self) => Role == BotRole.Shover &&
            DistanceTo(view, self) > (IsRunning(view.Specials.Get(Target)) ? CatchDistance : SprintDistance);

        private static bool IsRunning(in SpecialState special) => special.Kind == SpecialKind.Cable ||
            special.Kind == SpecialKind.Mannequin && special.Watchers == 0 && special.Phase != SpecialPhase.Cracked;

        /// <summary>The point it keeps its eyes on while it has nothing to shoot.</summary>
        public Vector3 LookPoint(IMatchView view) => PositionOf(view, view.Specials.Get(Target)) + Vector3.up * ChestHeight;

        /// <summary>Every bot pushes what a push makes vulnerable, with a role or without one.</summary>
        public bool WantsPush(IMatchView view, in SurvivorState self)
        {
            if (!_board.SpecialsAround) return false;
            SurvivorConfig config = view.Config.Survivor;
            for (int index = 0; index < view.Specials.Capacity; index++)
            {
                ref readonly SpecialState special = ref view.Specials.Get(index);
                if (special.Kind == SpecialKind.Cable ? !TakesTheCharge(view, special) : !_board.Understood[index] || !OpensByPush(special)) continue;
                Vector3 offset = PositionOf(view, special) - self.Position;
                if (offset.magnitude > config.shoveRange - ReachMargin) continue;
                float side = Mathf.DeltaAngle(self.Yaw, Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg);
                if (Mathf.Abs(side) <= config.shoveArc * 0.5f * ArcShare) return true;
            }
            return false;
        }

        /// <summary>A cable that charges, once the bot has noticed that.</summary>
        private bool TakesTheCharge(IMatchView view, in SpecialState special) => special.Phase == SpecialPhase.Windup &&
            view.Config.Specials.Cable.windupSeconds - special.PhaseLeft >= _config.botDodgeReaction && !IsForAPlayer(view, special);

        /// <summary>A player stands next to a cable that charges, and there is still time for him to push it. The bot only stays near.</summary>
        private static bool IsForAPlayer(IMatchView view, in SpecialState cable)
        {
            BotConfig config = view.Config.Bot;
            if (cable.PhaseLeft <= config.botPlayerPushSeconds) return false;
            for (int id = 0; id < view.SurvivorCount; id++)
            {
                ref readonly SurvivorState player = ref view.Survivor(id);
                if (player.IsHuman && player.Life == LifeState.Healthy && player.ShoveCooldown <= cable.PhaseLeft &&
                    HordeData.FlatDistance(player.Position, PositionOf(view, cable)) <= config.botPlayerPushRange) return true;
            }
            return false;
        }

        private static bool OpensByPush(in SpecialState special)
        {
            if (special.Kind == SpecialKind.Helmet) return special.Phase == SpecialPhase.Active;
            if (special.Kind == SpecialKind.Guard) return special.Phase == SpecialPhase.Alerted;
            return special.Kind == SpecialKind.Mannequin && special.Revealed &&
                   (special.Phase != SpecialPhase.Cracked || special.PhaseLeft < ClosingSeconds);
        }

        private float DistanceTo(IMatchView view, in SurvivorState self) =>
            HordeData.FlatDistance(PositionOf(view, view.Specials.Get(Target)), self.Position);

        private static Vector3 PositionOf(IMatchView view, in SpecialState special) => view.Zombies.Get(special.Slot).Position;
    }
}
