using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>The two baskets of a porter: 0 hangs in front, 1 behind. The pole turns with the body and lies across the way it walks.</summary>
    internal static class PorterBaskets
    {
        public const int Count = 2;

        /// <summary>Where it hangs in the picture as well, also while the pole turns for the sweep: that is the best moment to shoot at it.</summary>
        public static Vector3 Center(Vector3 feet, float yaw, in SpecialState porter, int basket, SpecialConfig config)
        {
            float turned = porter.Phase == SpecialPhase.Windup ? Mathf.Clamp01((config.Porter.windupSeconds - porter.PhaseLeft) / config.braceTurnSeconds) : 0f;
            turned *= turned * (3f - 2f * turned);
            float lean = config.braceLean * turned, along = basket == 0 ? config.basketReach : -config.basketReach;
            return feet + SurvivorGeometry.Forward(yaw, 0f) * (config.poleAhead + lean) + SurvivorGeometry.Forward(yaw + 90f, 0f) * config.poleRight +
                   SurvivorGeometry.Forward(yaw + Mathf.Lerp(config.poleAngle, config.braceAngle, turned), 0f) * along + Vector3.up * (config.basketHeight - lean);
        }

        public static int Health(in SpecialState porter, int basket) => basket == 0 ? porter.PartHealth : porter.OtherPartHealth;

        /// <summary>How far a basket reaches from the middle of a body that is so high. More than any arm.</summary>
        public static float Reach(float bodyHeight, SpecialConfig config)
        {
            float below = bodyHeight * 0.5f - config.basketHeight + config.braceLean;
            float away = new Vector2(config.poleRight, config.poleAhead + config.braceLean).magnitude + config.basketReach;
            return Mathf.Sqrt(away * away + below * below) + config.basketRadius;
        }

        /// <param name="dir">Must be normalized.</param>
        /// <returns>The nearest whole basket in the way of the ray, or -1.</returns>
        public static int Raycast(Vector3 origin, Vector3 dir, float maxDist, Vector3 feet, float yaw, in SpecialState porter, SpecialConfig config, out float dist)
        {
            int best = -1;
            dist = maxDist;
            for (int basket = 0; basket < Count; basket++)
            {
                if (Health(porter, basket) <= 0 || !HitMath.RaySphere(origin, dir, Center(feet, yaw, porter, basket, config), config.basketRadius, out float at) || at >= dist) continue;
                best = basket;
                dist = at;
            }
            return best;
        }

        /// <summary>Whether a shot at the middle of that basket reaches it first, and not the body or the other one.</summary>
        public static bool IsOpenTo(Vector3 eye, Vector3 feet, float yaw, in SpecialState porter, int basket, MatchConfig config)
        {
            Vector3 path = Center(feet, yaw, porter, basket, config.Specials) - eye;
            float length = path.magnitude;
            if (length < 0.01f) return true;
            Vector3 dir = path / length;
            if (Raycast(eye, dir, length, feet, yaw, porter, config.Specials, out float at) != basket) return false;
            return !HitMath.RayZombie(eye, dir, at, feet, config.Tech.zombieBodyHeight, config.Zombie.bodyHitRadius, config.Zombie.headHitRadius, out _, out _);
        }
    }
}
