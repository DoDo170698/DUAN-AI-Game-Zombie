using System;
using UnityEngine;

namespace GameZombie.Sim
{
    public enum FireMode : byte { SemiAuto, Auto }

    /// <summary>04-game-design.md section 3, one instance per weapon. Field defaults are the pistol.</summary>
    [Serializable]
    public sealed class WeaponConfig
    {
        [field: SerializeField] public WeaponId id { get; internal set; } = WeaponId.Pistol;
        [field: SerializeField] public FireMode fireMode { get; internal set; } = FireMode.SemiAuto;
        [field: SerializeField] public int damage { get; internal set; } = 26;
        [field: SerializeField] public int pelletsPerShot { get; internal set; } = 1;
        [field: SerializeField] public float headMultiplier { get; internal set; } = 4f;
        [field: SerializeField] public float roundsPerMinute { get; internal set; } = 300f;
        [field: SerializeField] public int magazineSize { get; internal set; } = 15;
        /// <summary>-1 means unlimited.</summary>
        [field: SerializeField] public int reserveStart { get; internal set; } = -1;
        [field: SerializeField] public int reserveMax { get; internal set; } = -1;
        [field: SerializeField] public float reloadSeconds { get; internal set; } = 1.5f;
        [field: SerializeField] public float reloadStartSeconds { get; internal set; }
        /// <summary>Above zero: rounds are loaded one by one and firing interrupts.</summary>
        [field: SerializeField] public float reloadPerShellSeconds { get; internal set; }
        [field: SerializeField] public float equipSeconds { get; internal set; } = 0.35f;
        [field: SerializeField] public float adsSeconds { get; internal set; } = 0.15f;
        [field: SerializeField] public float spreadStand { get; internal set; } = 1f;
        [field: SerializeField] public float spreadMove { get; internal set; } = 2f;
        [field: SerializeField] public float spreadAds { get; internal set; } = 0.2f;
        [field: SerializeField] public float spreadAir { get; internal set; } = 4f;
        [field: SerializeField] public float spreadCrouchMultiplier { get; internal set; } = 0.8f;
        [field: SerializeField] public float spreadBloomPerShot { get; internal set; } = 0.4f;
        [field: SerializeField] public float spreadBloomMax { get; internal set; } = 1.2f;
        [field: SerializeField] public float spreadBloomRecovery { get; internal set; } = 1.2f;
        [field: SerializeField] public float recoilPitch { get; internal set; } = 1.2f;
        [field: SerializeField] public float recoilYawRange { get; internal set; } = 0.3f;
        [field: SerializeField] public float recoilRecoverySpeed { get; internal set; } = 3.5f;
        [field: SerializeField] public float recoilMaxPitch { get; internal set; } = 5f;
        [field: SerializeField] public float recoilAdsMultiplier { get; internal set; } = 0.7f;
        [field: SerializeField] public float falloffStart { get; internal set; } = 15f;
        [field: SerializeField] public float falloffEnd { get; internal set; } = 40f;
        [field: SerializeField] public float maxRange { get; internal set; } = 80f;
        [field: SerializeField] public float falloffMinMultiplier { get; internal set; } = 0.6f;
        [field: SerializeField] public int penetrationCount { get; internal set; }
        [field: SerializeField] public float penetrationDamageMultiplier { get; internal set; }
        [field: SerializeField] public float noiseRadius { get; internal set; } = 30f;

        // A blade. It has one round that is never used up, so everything that counts rounds takes it for loaded.
        /// <summary>How many zombies one swing hits at most. Zero for a gun.</summary>
        [field: SerializeField] [MayBeZero] public int meleeTargets { get; internal set; }
        [field: SerializeField] [MayBeZero] public float meleeRange { get; internal set; }
        /// <summary>The whole width of a swing in degrees.</summary>
        [field: SerializeField] [MayBeZero] public float meleeArc { get; internal set; }
        [field: SerializeField] [MayBeZero] public float meleeKnockback { get; internal set; }
        public bool IsMelee => meleeTargets > 0;

        public static WeaponConfig CreateDefault(WeaponId weapon)
        {
            switch (weapon)
            {
                case WeaponId.Pistol: return new WeaponConfig();
                case WeaponId.Rifle: return CreateRifle();
                case WeaponId.Shotgun: return CreateShotgun();
                case WeaponId.Smg: return CreateSmg();
                case WeaponId.Machete: return CreateMachete();
                default: throw new ArgumentOutOfRangeException(nameof(weapon));
            }
        }

        private static WeaponConfig CreateRifle() => new WeaponConfig
        {
            id = WeaponId.Rifle, fireMode = FireMode.Auto, damage = 34, pelletsPerShot = 1, headMultiplier = 3f,
            roundsPerMinute = 600f, magazineSize = 30, reserveStart = 180, reserveMax = 180, reloadSeconds = 2.2f,
            equipSeconds = 0.5f, adsSeconds = 0.2f,
            spreadStand = 1.5f, spreadMove = 2.8f, spreadAds = 0.25f, spreadAir = 5f, spreadCrouchMultiplier = 0.8f,
            spreadBloomPerShot = 0.35f, spreadBloomMax = 1.5f, spreadBloomRecovery = 2f,
            recoilPitch = 1f, recoilYawRange = 0.25f, recoilRecoverySpeed = 5f, recoilMaxPitch = 6f, recoilAdsMultiplier = 0.7f,
            falloffStart = 25f, falloffEnd = 60f, maxRange = 120f, falloffMinMultiplier = 0.7f,
            penetrationCount = 1, penetrationDamageMultiplier = 0.5f, noiseRadius = 45f
        };

        private static WeaponConfig CreateShotgun() => new WeaponConfig
        {
            id = WeaponId.Shotgun, fireMode = FireMode.SemiAuto, damage = 18, pelletsPerShot = 9, headMultiplier = 1.5f,
            roundsPerMinute = 75f, magazineSize = 8, reserveStart = 40, reserveMax = 40, reloadSeconds = 0f,
            reloadStartSeconds = 0.4f, reloadPerShellSeconds = 0.45f, equipSeconds = 0.5f, adsSeconds = 0.2f,
            spreadStand = 3.2f, spreadMove = 3.8f, spreadAds = 2.4f, spreadAir = 5f, spreadCrouchMultiplier = 0.9f,
            spreadBloomPerShot = 0.9f, spreadBloomMax = 1.2f, spreadBloomRecovery = 0.8f,
            recoilPitch = 4.5f, recoilYawRange = 0.6f, recoilRecoverySpeed = 4.5f, recoilMaxPitch = 7f, recoilAdsMultiplier = 0.85f,
            falloffStart = 8f, falloffEnd = 22f, maxRange = 40f, falloffMinMultiplier = 0.3f,
            penetrationCount = 1, penetrationDamageMultiplier = 0.6f, noiseRadius = 50f
        };

        // For a crowd close by: more rounds a second than the rifle and good from the hip, but weak beyond 15 m and it stops at the first body.
        private static WeaponConfig CreateSmg() => new WeaponConfig
        {
            id = WeaponId.Smg, fireMode = FireMode.Auto, damage = 34, pelletsPerShot = 1, headMultiplier = 2.5f,
            roundsPerMinute = 900f, magazineSize = 40, reserveStart = 200, reserveMax = 200, reloadSeconds = 1.8f,
            equipSeconds = 0.4f, adsSeconds = 0.15f,
            spreadStand = 1.5f, spreadMove = 2.2f, spreadAds = 0.8f, spreadAir = 4.5f, spreadCrouchMultiplier = 0.8f,
            spreadBloomPerShot = 0.25f, spreadBloomMax = 1.8f, spreadBloomRecovery = 2.5f,
            recoilPitch = 0.95f, recoilYawRange = 0.55f, recoilRecoverySpeed = 5f, recoilMaxPitch = 8f, recoilAdsMultiplier = 0.8f,
            falloffStart = 10f, falloffEnd = 25f, maxRange = 80f, falloffMinMultiplier = 0.4f,
            penetrationCount = 0, noiseRadius = 40f
        };

        // Two blows for an ordinary zombie, three of them in 1.2 s, and hardly a sound. The price is to stand among them.
        private static WeaponConfig CreateMachete() => new WeaponConfig
        {
            id = WeaponId.Machete, fireMode = FireMode.Auto, damage = 55, headMultiplier = 1f, roundsPerMinute = 100f, magazineSize = 1,
            equipSeconds = 0.35f, noiseRadius = 8f, meleeTargets = 3, meleeRange = 2.1f, meleeArc = 100f, meleeKnockback = 0.5f
        };
    }
}
