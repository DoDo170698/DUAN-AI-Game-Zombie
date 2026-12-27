using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Net
{
    /// <summary>
    /// Stands in for a player on a client without a screen: walks in circles and shoots the nearest zombie of its own picture.
    /// Unlike the bots it knows nothing the client was not sent.
    /// </summary>
    public sealed class WanderingShooter : ISurvivorBrain
    {
        private const float Range = 25f, CircleSeconds = 12f;
        private float _time, _yaw;

        public bool IsHuman => true;
        public void OnAttached(int survivorId) { }
        public void OnDetached() { }

        public SurvivorCommand Think(in BrainContext ctx)
        {
            _time += ctx.Dt;
            ref readonly SurvivorState self = ref ctx.View.Survivor(ctx.SelfId);
            Vector3 eye = SurvivorGeometry.EyePosition(self, ctx.View.Config.Survivor);
            float heading = _time / CircleSeconds * 360f, best = Range * Range;
            var target = new Vector3();
            for (int slot = 0; slot < ctx.View.Zombies.Capacity; slot++)
            {
                ref readonly ZombieState zombie = ref ctx.View.Zombies.Get(slot);
                float distance = (zombie.Position - eye).sqrMagnitude;
                if (zombie.Mode == ZombieMode.Inactive || distance >= best) continue;
                best = distance;
                target = zombie.Position + Vector3.up * 1.1f;
            }
            bool found = best < Range * Range;
            Vector3 aim = target - eye;
            _yaw = found ? Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg : heading;
            float walk = (heading - _yaw) * Mathf.Deg2Rad;
            return new SurvivorCommand
            {
                Yaw = _yaw, Pitch = found ? -Mathf.Atan2(aim.y, new Vector2(aim.x, aim.z).magnitude) * Mathf.Rad2Deg - self.RecoilPitch : 0f,
                Move = new Vector2(Mathf.Sin(walk), Mathf.Cos(walk)),
                // Letting go now and then makes the pistol and the shotgun fire again.
                Buttons = found && _time % 0.5f < 0.4f ? CommandButtons.Fire : CommandButtons.None
            };
        }
    }
}
