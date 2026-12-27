using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>A player who stands before the two roads in a safe room and cannot decide. For pictures: the vote waits for him.</summary>
    internal sealed class RoadLooker : ISurvivorBrain
    {
        private const float Distance = 1.7f;

        public bool IsHuman => true;
        public void OnAttached(int survivorId) { }
        public void OnDetached() { }

        public SurvivorCommand Think(in BrainContext ctx)
        {
            ref readonly SurvivorState self = ref ctx.View.Survivor(ctx.SelfId);
            StageExit exit = ctx.View.Level.Exit;
            Vector3 roads = (exit.RoadA + exit.RoadB) * 0.5f, away = exit.Room.center - roads;
            // Straight away from the counter, whichever wall that stands at.
            away = Mathf.Abs(away.x) > Mathf.Abs(away.z) ? new Vector3(Mathf.Sign(away.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(away.z));
            Vector3 way = roads + away * Distance - self.Position, aim = roads - SurvivorGeometry.EyePosition(self, ctx.View.Config.Survivor);
            way.y = 0f;
            float yaw = Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg;
            Vector3 local = Quaternion.Euler(0f, -yaw, 0f) * (way.magnitude > 0.2f ? Vector3.ClampMagnitude(way, 1f) : Vector3.zero);
            return new SurvivorCommand { Yaw = yaw, Pitch = -Mathf.Atan2(aim.y, new Vector2(aim.x, aim.z).magnitude) * Mathf.Rad2Deg, Move = new Vector2(local.x, local.z) };
        }
    }
}
