using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>Turns commands into motor displacement: stance, speed, jump, gravity and the soft push between survivors.</summary>
    internal sealed class SurvivorMovement
    {
        private const float GroundStickSpeed = 2f;
        private const float MaxPushSpeed = 1.5f;
        private const float FootstepMinSpeed = 0.5f;
        /// <summary>A hand that swings the view does not stop from one step to the next, so its speed fades.</summary>
        private const float TurnFades = 0.9f;

        private readonly SimContext _ctx;
        private readonly SurvivorConfig _config;

        public SurvivorMovement(SimContext ctx)
        {
            _ctx = ctx;
            _config = ctx.Config.Survivor;
        }

        public void Tick(float dt)
        {
            for (int id = 0; id < _ctx.Survivors.Length; id++) Step(id, dt);
        }

        /// <summary>One survivor alone; a client predicts its own body with it.</summary>
        public void Step(int id, float dt)
        {
            ref SurvivorState s = ref _ctx.Survivors[id];
            SurvivorRuntime rt = _ctx.Runtime[id];
            s.PrevPosition = s.Position;
            s.BoostLeft = Mathf.Max(0f, s.BoostLeft - dt);
            rt.Sprinting = false;
            if (s.Life == LifeState.Dead)
            {
                s.Velocity = s.Push = Vector3.zero;
                s.PushLeft = 0f;
                return;
            }

            ISurvivorMotor motor = _ctx.Motors[id];
            rt.TurnPerTick = Mathf.Max(Mathf.Abs(Mathf.DeltaAngle(s.Yaw, rt.Command.Yaw)), rt.TurnPerTick * TurnFades);
            s.Yaw = rt.Command.Yaw;
            s.Pitch = rt.Command.Pitch;
            s.Aiming = rt.Held(CommandButtons.Aim) && !_ctx.Weapon(s.Held.Id).IsMelee && !s.Reloading && s.Action == HoldAction.None &&
                       s.EquipLeft <= SimTime.Epsilon;

            bool healthy = s.Life == LifeState.Healthy;
            if (healthy)
            {
                bool wantCrouch = rt.Held(CommandButtons.Crouch);
                if (wantCrouch != s.Crouching && motor.TrySetCrouched(wantCrouch)) s.Crouching = wantCrouch;
            }

            Vector3 horizontal = Accelerate(ref s, rt, healthy, dt);
            float vertical = s.Velocity.y;
            if (s.Grounded && vertical <= 0f) vertical = -GroundStickSpeed;
            if (healthy && s.Grounded && rt.Pressed(CommandButtons.Jump))
                vertical = Mathf.Sqrt(2f * _config.gravity * _config.jumpHeight);

            float rise = vertical * dt - 0.5f * _config.gravity * dt * dt;
            vertical -= _config.gravity * dt;
            Vector3 displacement = (horizontal + (healthy ? SoftPush(id) + Thrown(ref s, dt) : Vector3.zero)) * dt;
            displacement.y = rise;

            Vector3 before = motor.Position;
            motor.Move(displacement);
            Vector3 moved = motor.Position - before;

            s.Position = motor.Position;
            if (rise > 0f && moved.y < rise * 0.5f) vertical = Mathf.Min(vertical, 0f);
            s.Grounded = motor.Grounded && vertical <= 0f;
            if (s.Grounded) vertical = 0f;

            // Walls take away the speed they block.
            Vector3 achieved = Vector3.ClampMagnitude(new Vector3(moved.x, 0f, moved.z) / dt, horizontal.magnitude);
            s.Velocity = new Vector3(achieved.x, vertical, achieved.z);
            Footsteps(id, ref s, rt, dt);
        }

        private Vector3 Accelerate(ref SurvivorState s, SurvivorRuntime rt, bool healthy, float dt)
        {
            Vector2 move = healthy ? rt.Command.Move : Vector2.zero;
            Vector3 target = Quaternion.Euler(0f, s.Yaw, 0f) * new Vector3(move.x, 0f, move.y) * MoveSpeed(ref s, rt, move);
            float rate = _config.moveAcceleration * (s.Grounded ? 1f : _config.airControlMultiplier);
            return Vector3.MoveTowards(new Vector3(s.Velocity.x, 0f, s.Velocity.z), target, rate * dt);
        }

        private float MoveSpeed(ref SurvivorState s, SurvivorRuntime rt, Vector2 move)
        {
            bool canSprint = !s.Crouching && !s.Aiming && !s.Reloading && s.Action == HoldAction.None &&
                             !rt.Held(CommandButtons.Fire) && !rt.Held(CommandButtons.Aim);
            rt.Sprinting = canSprint && rt.Held(CommandButtons.Sprint) && move.y > 0.01f;

            float speed = rt.Sprinting ? _config.sprintSpeed : _config.walkSpeed;
            if (s.Crouching) speed = Mathf.Min(speed, _config.crouchSpeed);
            if (s.Aiming) speed = Mathf.Min(speed, _config.adsMoveSpeed);
            if (move.y < -0.01f) speed *= _config.backpedalMultiplier;
            if (s.Action == HoldAction.HealSelf || s.Action == HoldAction.HealOther) speed *= _config.medkitMoveMultiplier;
            if (s.BoostLeft > SimTime.Epsilon) speed *= _ctx.Config.Gear.drinkSpeedScale;
            return speed * _ctx.Weapon(s.Held.Id).moveScale;
        }

        /// <summary>The blow of the boss carries somebody on top of what he does himself. A client works it out in the same way.</summary>
        private static Vector3 Thrown(ref SurvivorState s, float dt)
        {
            if (s.PushLeft <= SimTime.Epsilon) return Vector3.zero;
            Vector3 push = s.Push;
            s.PushLeft = Mathf.Max(0f, s.PushLeft - dt);
            if (s.PushLeft <= SimTime.Epsilon)
            {
                s.PushLeft = 0f;
                s.Push = Vector3.zero;
            }
            return push;
        }

        /// <summary>Survivors do not collide; overlapping ones drift apart so a bot never blocks a doorway.</summary>
        private Vector3 SoftPush(int id)
        {
            Vector3 position = _ctx.Survivors[id].Position;
            float minDistance = _config.capsuleRadius * 2f;
            Vector3 push = Vector3.zero;
            for (int other = 0; other < _ctx.Survivors.Length; other++)
            {
                if (other == id || _ctx.Survivors[other].Life != LifeState.Healthy) continue;
                Vector3 away = position - _ctx.Survivors[other].Position;
                if (Mathf.Abs(away.y) > _config.capsuleHeight) continue;
                away.y = 0f;
                float distance = away.magnitude;
                if (distance >= minDistance) continue;
                // On the exact same spot the ids decide who goes which way.
                Vector3 direction = distance > 0.001f ? away / distance : (id < other ? Vector3.left : Vector3.right);
                push += direction * (1f - distance / minDistance);
            }
            return Vector3.ClampMagnitude(push * MaxPushSpeed, MaxPushSpeed);
        }

        private void Footsteps(int id, ref SurvivorState s, SurvivorRuntime rt, float dt)
        {
            rt.FootstepLeft = Mathf.Max(0f, rt.FootstepLeft - dt);
            bool moving = new Vector2(s.Velocity.x, s.Velocity.z).sqrMagnitude > FootstepMinSpeed * FootstepMinSpeed;
            if (!moving || !s.Grounded || s.Crouching || rt.FootstepLeft > SimTime.Epsilon) return;
            rt.FootstepLeft = _config.footstepNoiseInterval;
            if (CardRules.Has(_ctx.View, id, CardId.C04)) return;
            _ctx.Noise.Emit(new NoiseEvent
            {
                Position = s.Position, Kind = NoiseKind.Footstep, SourceSurvivorId = id,
                Radius = rt.Sprinting ? _config.sprintNoiseRadius : _config.footstepNoiseRadius
            });
        }
    }
}
