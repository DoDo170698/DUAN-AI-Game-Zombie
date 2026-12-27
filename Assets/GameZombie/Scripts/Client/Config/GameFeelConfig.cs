using System;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>04-game-design.md section 8. Presentation only: none of it may change match state.</summary>
    [Serializable]
    public sealed class GameFeelConfig
    {
        [field: SerializeField] public float cameraShakeScale { get; internal set; } = 1f;
        /// <summary>Camera shake with "Giảm rung màn hình" on; recoil is simulation and stays.</summary>
        [field: SerializeField] public float reducedShakeScale { get; internal set; } = 0.25f;
        /// <summary>Muzzle flash, zombie hit flash and red screen edge with "Giảm chớp sáng" on.</summary>
        [field: SerializeField] public float reducedFlashScale { get; internal set; } = 0.3f;
        [field: SerializeField] public float muzzleFlashSeconds { get; internal set; } = 0.04f;
        [field: SerializeField] public float tracerSeconds { get; internal set; } = 0.06f;
        [field: SerializeField] public float weaponKickback { get; internal set; } = 0.05f;
        [field: SerializeField] public float fireShakePistol { get; internal set; } = 0.15f;
        [field: SerializeField] public float fireShakeRifle { get; internal set; } = 0.12f;
        [field: SerializeField] public float fireShakeShotgun { get; internal set; } = 0.6f;
        [field: SerializeField] public float fireShakeSeconds { get; internal set; } = 0.1f;
        [field: SerializeField] public float hitMarkerSeconds { get; internal set; } = 0.12f;
        [field: SerializeField] public float headshotMarkerScale { get; internal set; } = 1.4f;
        [field: SerializeField] public float killMarkerSeconds { get; internal set; } = 0.25f;
        [field: SerializeField] public float killFreezeSeconds { get; internal set; } = 0.05f;
        [field: SerializeField] public float killFreezeCooldown { get; internal set; } = 0.15f;
        [field: SerializeField] public float corpseImpulse { get; internal set; } = 4f;
        [field: SerializeField] public float corpseImpulseShotgun { get; internal set; } = 7f;
        [field: SerializeField] public float hitFlashSeconds { get; internal set; } = 0.06f;
        [field: SerializeField] public float shoveShake { get; internal set; } = 0.4f;
        [field: SerializeField] public float damageArcSeconds { get; internal set; } = 1f;
        [field: SerializeField] public float damageVignetteSeconds { get; internal set; } = 0.4f;
        [field: SerializeField] public float damageShake { get; internal set; } = 0.8f;
        [field: SerializeField] public float damageShakeSeconds { get; internal set; } = 0.15f;
        [field: SerializeField] public int lowHealthThreshold { get; internal set; } = 30;
        [field: SerializeField] public float heartbeatInterval { get; internal set; } = 0.9f;
        [field: SerializeField] public float downedCameraSeconds { get; internal set; } = 0.4f;
        [field: SerializeField] public float downedRoll { get; internal set; } = 12f;
        /// <summary>Percent.</summary>
        [field: SerializeField] public float downedDesaturation { get; internal set; } = 60f;
        [field: SerializeField] public float revivedFadeSeconds { get; internal set; } = 0.6f;
        [field: SerializeField] public float adsFieldOfView { get; internal set; } = 48f;
        [field: SerializeField] public float adsSensitivityMultiplier { get; internal set; } = 0.75f;
        [field: SerializeField] public float gunDuckingDb { get; internal set; } = -4f;
        [field: SerializeField] public float gunDuckingSeconds { get; internal set; } = 0.3f;
        /// <summary>Degrees, for whoever gets a shock.</summary>
        [field: SerializeField] public float shockShake { get; internal set; } = 1.3f;
        /// <summary>Degrees the view tips when a blow throws the player three metres: to the side, and ahead or back.</summary>
        [field: SerializeField] public float thrownRoll { get; internal set; } = 8f;
        [field: SerializeField] public float thrownPitch { get; internal set; } = 3f;
    }
}
