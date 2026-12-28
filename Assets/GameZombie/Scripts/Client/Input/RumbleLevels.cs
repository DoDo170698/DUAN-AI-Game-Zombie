using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// How strongly the two motors of a gamepad turn: the heavy one on the left for what shakes the body, the light one on the
    /// right for the gun. Every shake fades by itself, and the strongest one counts instead of the sum.
    /// </summary>
    public sealed class RumbleLevels
    {
        /// <summary>From here on the stamping of the boss is not felt.</summary>
        public const float StompRange = 30f;

        private float _lowFade, _highFade;

        public float Low { get; private set; }
        public float High { get; private set; }
        public bool Still => Low <= 0f && High <= 0f;

        public void Shot(WeaponId weapon)
        {
            weapon = weapon.Like();
            if (weapon == WeaponId.Shotgun) Add(0.55f, 0.7f, 0.18f);
            else if (weapon == WeaponId.Machete) Add(0.2f, 0.25f, 0.1f);
            else Add(weapon == WeaponId.Rifle ? 0.18f : 0.1f, 0.45f, 0.08f);
        }

        /// <param name="amount">Health lost, of 100.</param>
        public void Hurt(int amount) => Add(Mathf.Clamp(0.4f + amount / 50f, 0.4f, 1f), 0.35f, 0.25f);

        /// <param name="distance">From the boss to the player.</param>
        public void Stomp(float distance) => Add(Mathf.Clamp01(1f - distance / StompRange), 0.3f * Mathf.Clamp01(1f - distance / StompRange), 0.5f);

        /// <summary>Something blew up so many metres away.</summary>
        public void Blast(float distance) => Add(Mathf.Clamp01(1.1f - distance / StompRange), 0.6f * Mathf.Clamp01(1.1f - distance / StompRange), 0.35f);

        public void Update(float dt)
        {
            Low = Mathf.Max(0f, Low - _lowFade * dt);
            High = Mathf.Max(0f, High - _highFade * dt);
        }

        public void Stop() => Low = High = 0f;

        private void Add(float low, float high, float seconds)
        {
            if (low > Low) (Low, _lowFade) = (low, low / seconds);
            if (high > High) (High, _highFade) = (high, high / seconds);
        }
    }
}
