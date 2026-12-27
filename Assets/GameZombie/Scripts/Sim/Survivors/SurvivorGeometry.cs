using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>Eye and reach geometry shared by the simulation, bots, camera and HUD.</summary>
    public static class SurvivorGeometry
    {
        public static float EyeHeight(in SurvivorState survivor, SurvivorConfig config)
        {
            if (survivor.Life != LifeState.Healthy) return config.downedEyeHeight;
            return survivor.Crouching ? config.crouchEyeHeight : config.eyeHeight;
        }

        public static Vector3 EyePosition(in SurvivorState survivor, SurvivorConfig config) =>
            survivor.Position + Vector3.up * EyeHeight(survivor, config);

        /// <summary>Unit direction; positive pitch looks down.</summary>
        public static Vector3 Forward(float yaw, float pitch) => Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward;

        /// <summary>Distance from a point to the feet-to-eyes line, so a switch at hand height is not "far".</summary>
        public static float ReachDistance(in SurvivorState survivor, Vector3 point, SurvivorConfig config)
        {
            Vector3 offset = point - survivor.Position;
            offset.y -= Mathf.Clamp(offset.y, 0f, EyeHeight(survivor, config));
            return offset.magnitude;
        }
    }
}
