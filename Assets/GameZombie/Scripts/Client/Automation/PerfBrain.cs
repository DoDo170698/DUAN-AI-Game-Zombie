using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>Load generator for the performance scene: circles its start point and shoots the nearest zombie. Not a teammate AI.</summary>
    internal sealed class PerfBrain : ISurvivorBrain
    {
        private const float TurnSpeed = 240f;
        private const float RetargetSeconds = 0.4f;
        private const float BlockedSpeed = 0.3f, BlockedSeconds = 0.5f;

        private readonly bool _human, _callRescue;
        private Vector3 _home;
        private bool _hasHome, _trigger;
        private int _target = -1;
        private float _retargetLeft, _yaw, _pitch, _blockedFor, _round = 1f;

        /// <param name="callRescue">Hold the radio, or the breaker of a stage, before the first shot.</param>
        public PerfBrain(bool human, bool callRescue = false)
        {
            _human = human;
            _callRescue = callRescue;
        }

        public bool IsHuman => _human;
        public void OnAttached(int survivorId) => _hasHome = false;
        public void OnDetached() { }

        public SurvivorCommand Think(in BrainContext ctx)
        {
            ref readonly SurvivorState self = ref ctx.View.Survivor(ctx.SelfId);
            if (!_hasHome)
            {
                _hasHome = true;
                _home = self.Position;
                _yaw = self.Yaw;
            }

            if (_callRescue && ctx.View.Match.Phase == MatchPhase.Advancing) return HoldRadio(ctx, self);

            IZombieHordeView zombies = ctx.View.Zombies;
            _retargetLeft -= ctx.Dt;
            if (_retargetLeft <= 0f || _target < 0 || zombies.Get(_target).Mode == ZombieMode.Inactive)
            {
                _retargetLeft = RetargetSeconds;
                _target = Nearest(zombies, self.Position);
            }

            var command = new SurvivorCommand();
            if (_target >= 0)
            {
                Vector3 eye = SurvivorGeometry.EyePosition(self, ctx.View.Config.Survivor);
                Vector3 aim = zombies.Get(_target).Position + Vector3.up * 1.2f - eye;
                float wantedYaw = Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg;
                float wantedPitch = -Mathf.Atan2(aim.y, new Vector2(aim.x, aim.z).magnitude) * Mathf.Rad2Deg;
                _yaw = Mathf.MoveTowardsAngle(_yaw, wantedYaw, TurnSpeed * ctx.Dt);
                _pitch = Mathf.MoveTowards(_pitch, wantedPitch, TurnSpeed * ctx.Dt);
                // Alternating the trigger fires semi-automatic weapons too.
                _trigger = !_trigger;
                bool automatic = ctx.View.Config.Weapons[(int)self.Primary.Id].fireMode == FireMode.Auto;
                if (Mathf.Abs(Mathf.DeltaAngle(_yaw, wantedYaw)) < 5f && (automatic || _trigger)) command.Buttons |= CommandButtons.Fire;
            }
            command.Yaw = _yaw;
            command.Pitch = _pitch;

            // Something in the way turns the walk round. Whoever only pushed against it would be moved elsewhere by the match
            // after botWarpAfterSeconds, out of the picture.
            _blockedFor = (self.Position - self.PrevPosition).magnitude < BlockedSpeed * ctx.Dt ? _blockedFor + ctx.Dt : 0f;
            if (_blockedFor > BlockedSeconds)
            {
                _blockedFor = 0f;
                _round = -_round;
            }

            // Walk a circle of 1.5 m around the start, whatever the view direction.
            Vector3 fromHome = self.Position - _home;
            fromHome.y = 0f;
            Vector3 outward = fromHome.sqrMagnitude > 0.01f ? fromHome.normalized : Vector3.forward;
            Vector3 walk = Vector3.Cross(Vector3.up, outward) * _round + outward * (1.5f - fromHome.magnitude);
            Vector3 local = Quaternion.Euler(0f, -_yaw, 0f) * walk;
            command.Move = Vector2.ClampMagnitude(new Vector2(local.x, local.z), 1f);
            return command;
        }

        private SurvivorCommand HoldRadio(in BrainContext ctx, in SurvivorState self)
        {
            bool breaker = RunRules.LeadsToSafeRoom(ctx.View);
            Vector3 toRadio = (breaker ? ctx.View.Level.Exit.Breaker : ctx.View.Level.RadioPosition) - SurvivorGeometry.EyePosition(self, ctx.View.Config.Survivor);
            _yaw = Mathf.Atan2(toRadio.x, toRadio.z) * Mathf.Rad2Deg;
            return new SurvivorCommand
                { Yaw = _yaw, Pitch = _pitch, Buttons = CommandButtons.Interact, InteractKind = breaker ? InteractKind.HoldBreaker : InteractKind.CallRescue };
        }

        private static int Nearest(IZombieHordeView zombies, Vector3 position)
        {
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < zombies.Capacity; i++)
            {
                ref readonly ZombieState zombie = ref zombies.Get(i);
                if (zombie.Mode == ZombieMode.Inactive) continue;
                float distance = (zombie.Position - position).sqrMagnitude;
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                best = i;
            }
            return best;
        }
    }
}
