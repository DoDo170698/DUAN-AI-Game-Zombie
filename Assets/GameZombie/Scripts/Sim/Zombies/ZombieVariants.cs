using UnityEngine;

namespace GameZombie.Sim
{
    internal static class ZombieVariants
    {
        public static byte Pick(ZombieConfig config, ref SimRandom random)
        {
            float total = 0f;
            for (int i = 0; i < config.variantWeights.Count; i++) total += config.variantWeights[i];
            float roll = random.Value01() * total;
            for (int i = 0; i < config.variantWeights.Count; i++)
            {
                roll -= config.variantWeights[i];
                if (roll < 0f) return (byte)i;
            }
            return 0;
        }

        /// <summary>Fixed at spawn; always slower than a sprinting survivor.</summary>
        public static float ChaseSpeed(ZombieConfig config, byte variant, float speedMultiplier) =>
            Mathf.Min(config.chaseSpeed * config.variantSpeedMultipliers[variant] * speedMultiplier, config.chaseSpeedCap);
    }
}
