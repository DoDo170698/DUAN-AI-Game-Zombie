using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>04-game-design.md section 4.</summary>
    [Serializable]
    public sealed class ZombieConfig
    {
        [field: SerializeField] public int zombieHealth { get; internal set; } = 100;
        [field: SerializeField] public float bodyHitRadius { get; internal set; } = 0.3f;
        [field: SerializeField] public float headHitRadius { get; internal set; } = 0.16f;
        [field: SerializeField] public float wanderSpeed { get; internal set; } = 0.8f;
        [field: SerializeField] public float chaseSpeed { get; internal set; } = 4.4f;
        [field: SerializeField] public float chaseSpeedCap { get; internal set; } = 5.6f;
        /// <summary>Slow, normal, fast.</summary>
        public IReadOnlyList<float> variantSpeedMultipliers { get => _variantSpeedMultipliers; internal set => _variantSpeedMultipliers = value?.ToArray(); }
        [SerializeField] private float[] _variantSpeedMultipliers = { 0.8f, 1f, 1.2f };
        public IReadOnlyList<float> variantWeights { get => _variantWeights; internal set => _variantWeights = value?.ToArray(); }
        [SerializeField] private float[] _variantWeights = { 25f, 55f, 20f };
        [field: SerializeField] public int attackDamage { get; internal set; } = 10;
        [field: SerializeField] public float attackWindupSeconds { get; internal set; } = 0.45f;
        [field: SerializeField] public float attackIntervalSeconds { get; internal set; } = 1.5f;
        [field: SerializeField] public float attackStartRange { get; internal set; } = 1.4f;
        [field: SerializeField] public float attackHitRange { get; internal set; } = 1.8f;
        [field: SerializeField] public int maxAttackersPerTarget { get; internal set; } = 4;
        [field: SerializeField] public float visionRange { get; internal set; } = 25f;
        [field: SerializeField] public float visionAngle { get; internal set; } = 120f;
        [field: SerializeField] public float visionConfirmSeconds { get; internal set; } = 0.4f;
        [field: SerializeField] public float proximityDetectRange { get; internal set; } = 4f;
        [field: SerializeField] public float hearingMultiplier { get; internal set; } = 1f;
        [field: SerializeField] public float retargetInterval { get; internal set; } = 1f;
        [field: SerializeField] public float retargetHysteresis { get; internal set; } = 3f;
        [field: SerializeField] public float downedTargetDistancePenalty { get; internal set; } = 6f;
        [field: SerializeField] public float searchSeconds { get; internal set; } = 8f;
        [field: SerializeField] public float hitSlowMultiplier { get; internal set; } = 0.7f;
        [field: SerializeField] public float hitSlowSeconds { get; internal set; } = 0.2f;
        [field: SerializeField] public int staggerDamageThreshold { get; internal set; } = 50;
        [field: SerializeField] public float staggerWindowSeconds { get; internal set; } = 0.2f;
        [field: SerializeField] public float staggerSeconds { get; internal set; } = 0.4f;
        [field: SerializeField] public float staggerCooldown { get; internal set; } = 1f;
        [field: SerializeField] public float shotgunKnockback { get; internal set; } = 0.8f;
        [field: SerializeField] public float corpseSeconds { get; internal set; } = 6f;
        [field: SerializeField] public float corpseFadeSeconds { get; internal set; } = 1f;
        [field: SerializeField] public int corpseMax { get; internal set; } = 40;
        [field: SerializeField] public float stuckRepathSeconds { get; internal set; } = 3f;
        [field: SerializeField] public float stuckRemoveSeconds { get; internal set; } = 8f;
        [field: SerializeField] public float stuckMoveThreshold { get; internal set; } = 0.5f;
        [field: SerializeField] public float waitCircleRadius { get; internal set; } = 2.5f;
    }
}
