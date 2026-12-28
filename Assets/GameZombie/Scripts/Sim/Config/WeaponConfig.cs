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
        /// <summary>Share of the usual speed with it in the hands.</summary>
        [field: SerializeField] public float moveScale { get; internal set; } = 1f;
        /// <summary>What a box of ammunition holds for it.</summary>
        [field: SerializeField] [MayBeZero] public int boxRounds { get; internal set; }
        /// <summary>Above zero it looks through a scope: the field of view, in degrees.</summary>
        [field: SerializeField] [MayBeZero] public float scopeFieldOfView { get; internal set; }
        /// <summary>Above zero it fires a shell that bursts where it comes to an end. Nothing else of it hurts.</summary>
        [field: SerializeField] [MayBeZero] public float blastRadius { get; internal set; }
        [field: SerializeField] [MayBeZero] public int blastDamage { get; internal set; }

        // A blade. It has one round that is never used up, so everything that counts rounds takes it for loaded.
        /// <summary>How many zombies one swing hits at most. Zero for a gun.</summary>
        [field: SerializeField] [MayBeZero] public int meleeTargets { get; internal set; }
        [field: SerializeField] [MayBeZero] public float meleeRange { get; internal set; }
        /// <summary>The whole width of a swing in degrees.</summary>
        [field: SerializeField] [MayBeZero] public float meleeArc { get; internal set; }
        /// <summary>How far a hit throws a zombie back. Some guns do that too.</summary>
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
                case WeaponId.Carbine: return CreateCarbine();
                case WeaponId.Sniper: return CreateSniper();
                case WeaponId.Lmg: return CreateLmg();
                case WeaponId.Sawed: return CreateSawed();
                case WeaponId.Launcher: return CreateLauncher();
                case WeaponId.Crossbow: return CreateCrossbow();
                case WeaponId.Axe: return CreateAxe();
                case WeaponId.Revolver: return CreateRevolver();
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
            penetrationCount = 1, penetrationDamageMultiplier = 0.5f, noiseRadius = 45f, boxRounds = 90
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
            penetrationCount = 1, penetrationDamageMultiplier = 0.6f, noiseRadius = 50f, boxRounds = 24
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
            penetrationCount = 0, noiseRadius = 40f, boxRounds = 100
        };

        // Two blows for an ordinary zombie, three of them in 1.2 s, and hardly a sound. The price is to stand among them.
        private static WeaponConfig CreateMachete() => new WeaponConfig
        {
            id = WeaponId.Machete, fireMode = FireMode.Auto, damage = 55, headMultiplier = 1f, roundsPerMinute = 100f, magazineSize = 1,
            equipSeconds = 0.35f, noiseRadius = 8f, meleeTargets = 3, meleeRange = 2.1f, meleeArc = 100f, meleeKnockback = 0.5f
        };

        // The easy one: a little weaker than the rifle, but it hardly climbs and stays together at a distance.
        private static WeaponConfig CreateCarbine() => new WeaponConfig
        {
            id = WeaponId.Carbine, fireMode = FireMode.Auto, damage = 30, pelletsPerShot = 1, headMultiplier = 3f,
            roundsPerMinute = 750f, magazineSize = 30, reserveStart = 210, reserveMax = 210, reloadSeconds = 1.9f,
            equipSeconds = 0.45f, adsSeconds = 0.17f,
            spreadStand = 1.3f, spreadMove = 2.4f, spreadAds = 0.18f, spreadAir = 4.8f, spreadCrouchMultiplier = 0.8f,
            spreadBloomPerShot = 0.24f, spreadBloomMax = 1.3f, spreadBloomRecovery = 2.2f,
            recoilPitch = 0.68f, recoilYawRange = 0.2f, recoilRecoverySpeed = 5.5f, recoilMaxPitch = 5f, recoilAdsMultiplier = 0.65f,
            falloffStart = 28f, falloffEnd = 65f, maxRange = 120f, falloffMinMultiplier = 0.65f,
            penetrationCount = 1, penetrationDamageMultiplier = 0.4f, noiseRadius = 43f, boxRounds = 105
        };

        // One shot, one zombie, and the ones behind it. From the hip it hits nothing.
        private static WeaponConfig CreateSniper() => new WeaponConfig
        {
            id = WeaponId.Sniper, fireMode = FireMode.SemiAuto, damage = 190, pelletsPerShot = 1, headMultiplier = 3f,
            roundsPerMinute = 52f, magazineSize = 5, reserveStart = 35, reserveMax = 35, reloadSeconds = 2.8f,
            equipSeconds = 0.6f, adsSeconds = 0.26f,
            spreadStand = 3.6f, spreadMove = 5f, spreadAds = 0.02f, spreadAir = 7f, spreadCrouchMultiplier = 0.8f,
            spreadBloomPerShot = 1.2f, spreadBloomMax = 1.2f, spreadBloomRecovery = 1f,
            recoilPitch = 4.8f, recoilYawRange = 0.7f, recoilRecoverySpeed = 4f, recoilMaxPitch = 7f, recoilAdsMultiplier = 0.55f,
            falloffStart = 80f, falloffEnd = 120f, maxRange = 160f, falloffMinMultiplier = 0.8f,
            penetrationCount = 4, penetrationDamageMultiplier = 0.85f, noiseRadius = 60f, moveScale = 0.95f, boxRounds = 15, scopeFieldOfView = 17f,
            meleeKnockback = 0.6f
        };

        // A hundred rounds without a break, and then a long one. Its weight is felt.
        private static WeaponConfig CreateLmg() => new WeaponConfig
        {
            id = WeaponId.Lmg, fireMode = FireMode.Auto, damage = 36, pelletsPerShot = 1, headMultiplier = 2.5f,
            roundsPerMinute = 660f, magazineSize = 100, reserveStart = 200, reserveMax = 200, reloadSeconds = 4.6f,
            equipSeconds = 0.8f, adsSeconds = 0.32f,
            spreadStand = 2.4f, spreadMove = 4.4f, spreadAds = 0.5f, spreadAir = 7f, spreadCrouchMultiplier = 0.6f,
            spreadBloomPerShot = 0.26f, spreadBloomMax = 1.6f, spreadBloomRecovery = 2f,
            recoilPitch = 0.75f, recoilYawRange = 0.4f, recoilRecoverySpeed = 5.5f, recoilMaxPitch = 6f, recoilAdsMultiplier = 0.75f,
            falloffStart = 25f, falloffEnd = 60f, maxRange = 120f, falloffMinMultiplier = 0.65f,
            penetrationCount = 1, penetrationDamageMultiplier = 0.6f, noiseRadius = 52f, moveScale = 0.88f, boxRounds = 100
        };

        // A wall of lead at arm's length and nothing beyond ten steps.
        private static WeaponConfig CreateSawed() => new WeaponConfig
        {
            id = WeaponId.Sawed, fireMode = FireMode.SemiAuto, damage = 20, pelletsPerShot = 12, headMultiplier = 1.4f,
            roundsPerMinute = 95f, magazineSize = 5, reserveStart = 40, reserveMax = 40, reloadSeconds = 0f,
            reloadStartSeconds = 0.35f, reloadPerShellSeconds = 0.38f, equipSeconds = 0.35f, adsSeconds = 0.15f,
            spreadStand = 5.6f, spreadMove = 6f, spreadAds = 4.6f, spreadAir = 7.5f, spreadCrouchMultiplier = 0.95f,
            spreadBloomPerShot = 0.9f, spreadBloomMax = 1.2f, spreadBloomRecovery = 1f,
            recoilPitch = 5.6f, recoilYawRange = 0.9f, recoilRecoverySpeed = 6f, recoilMaxPitch = 8f, recoilAdsMultiplier = 0.9f,
            falloffStart = 4.5f, falloffEnd = 13f, maxRange = 30f, falloffMinMultiplier = 0.2f,
            penetrationCount = 1, penetrationDamageMultiplier = 0.6f, noiseRadius = 52f, moveScale = 1.04f, boxRounds = 24, meleeKnockback = 1.1f
        };

        // For a crowd that comes in one piece. One shell at a time, few of them, and everything hears it.
        private static WeaponConfig CreateLauncher() => new WeaponConfig
        {
            id = WeaponId.Launcher, fireMode = FireMode.SemiAuto, damage = 1, pelletsPerShot = 1, headMultiplier = 1f,
            roundsPerMinute = 60f, magazineSize = 1, reserveStart = 12, reserveMax = 12, reloadSeconds = 2.1f,
            equipSeconds = 0.6f, adsSeconds = 0.22f,
            spreadStand = 1.6f, spreadMove = 2.6f, spreadAds = 0.3f, spreadAir = 5f, spreadCrouchMultiplier = 0.8f,
            spreadBloomPerShot = 1.2f, spreadBloomMax = 1.2f, spreadBloomRecovery = 1f,
            recoilPitch = 5.2f, recoilYawRange = 0.6f, recoilRecoverySpeed = 4.8f, recoilMaxPitch = 7f, recoilAdsMultiplier = 0.8f,
            falloffStart = 60f, falloffEnd = 80f, maxRange = 90f, falloffMinMultiplier = 1f,
            penetrationCount = 0, noiseRadius = 45f, moveScale = 0.95f, boxRounds = 4, blastRadius = 4.6f, blastDamage = 260
        };

        // Nobody hears it. It goes through two of them, and every arrow is loaded by hand.
        private static WeaponConfig CreateCrossbow() => new WeaponConfig
        {
            id = WeaponId.Crossbow, fireMode = FireMode.SemiAuto, damage = 150, pelletsPerShot = 1, headMultiplier = 3f,
            roundsPerMinute = 90f, magazineSize = 1, reserveStart = 30, reserveMax = 30, reloadSeconds = 1.35f,
            equipSeconds = 0.5f, adsSeconds = 0.2f,
            spreadStand = 1.4f, spreadMove = 2.6f, spreadAds = 0.08f, spreadAir = 5f, spreadCrouchMultiplier = 0.7f,
            spreadBloomPerShot = 0.8f, spreadBloomMax = 0.8f, spreadBloomRecovery = 1f,
            recoilPitch = 1.6f, recoilYawRange = 0.3f, recoilRecoverySpeed = 2f, recoilMaxPitch = 4f, recoilAdsMultiplier = 0.8f,
            falloffStart = 35f, falloffEnd = 70f, maxRange = 90f, falloffMinMultiplier = 0.7f,
            penetrationCount = 1, penetrationDamageMultiplier = 0.8f, noiseRadius = 5f, boxRounds = 12, meleeKnockback = 0.4f
        };

        // One blow, one zombie. Slower than the machete and never three at a time.
        private static WeaponConfig CreateAxe() => new WeaponConfig
        {
            id = WeaponId.Axe, fireMode = FireMode.Auto, damage = 130, headMultiplier = 1f, roundsPerMinute = 72f, magazineSize = 1,
            equipSeconds = 0.4f, noiseRadius = 9f, meleeTargets = 2, meleeRange = 2.2f, meleeArc = 70f, meleeKnockback = 1f, moveScale = 1f
        };

        // Beside a big gun instead of the pistol: every hit counts, but there are only six before a long pause.
        private static WeaponConfig CreateRevolver() => new WeaponConfig
        {
            id = WeaponId.Revolver, fireMode = FireMode.SemiAuto, damage = 82, pelletsPerShot = 1, headMultiplier = 4f,
            roundsPerMinute = 170f, magazineSize = 6, reserveStart = -1, reserveMax = -1, reloadSeconds = 2.4f,
            equipSeconds = 0.4f, adsSeconds = 0.18f,
            spreadStand = 1.4f, spreadMove = 2.6f, spreadAds = 0.15f, spreadAir = 5f, spreadCrouchMultiplier = 0.8f,
            spreadBloomPerShot = 1.4f, spreadBloomMax = 1.8f, spreadBloomRecovery = 2.6f,
            recoilPitch = 4.2f, recoilYawRange = 0.7f, recoilRecoverySpeed = 7f, recoilMaxPitch = 8f, recoilAdsMultiplier = 0.75f,
            falloffStart = 18f, falloffEnd = 45f, maxRange = 90f, falloffMinMultiplier = 0.6f,
            penetrationCount = 1, penetrationDamageMultiplier = 0.5f, noiseRadius = 42f, meleeKnockback = 0.4f
        };
    }
}
