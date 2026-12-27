using System;
using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>Technical defaults from 03-architecture.md section 3.8; not part of the game design.</summary>
    [Serializable]
    public sealed class TechConfig
    {
        [field: SerializeField] public float zombieAcceleration { get; internal set; } = 12f;
        [field: SerializeField] public float zombieTurnSpeedDeg { get; internal set; } = 360f;
        [field: SerializeField] public float zombieBodyHeight { get; internal set; } = 1.8f;
        [field: SerializeField] public float zombieSeparationRadius { get; internal set; } = 0.35f;
        [field: SerializeField] public float loseSightSeconds { get; internal set; } = 0.5f;
        [field: SerializeField] public float wanderRadius { get; internal set; } = 6f;
        [field: SerializeField] public float attackMaxHeightDelta { get; internal set; } = 2.6f;
        [field: SerializeField] public float perceptionHz { get; internal set; } = 5f;
        [field: SerializeField] public int pathsPerTick { get; internal set; } = 6;
        [field: SerializeField] public int spawnPointsPerTick { get; internal set; } = 8;
        [field: SerializeField] public float spawnViewAspect { get; internal set; } = 2.4f;
        [field: SerializeField] public int maxTicksPerFrame { get; internal set; } = 4;
    }
}
