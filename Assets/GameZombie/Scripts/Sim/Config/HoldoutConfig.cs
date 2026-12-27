using System;
using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>04-game-design.md section 5.5.</summary>
    [Serializable]
    public sealed class HoldoutConfig
    {
        [field: SerializeField] public float firstWaveDelay { get; internal set; } = 5f;
        [field: SerializeField] public float waveInterval { get; internal set; } = 30f;
        [field: SerializeField] public int waveBaseSize { get; internal set; } = 18;
        [field: SerializeField] public int waveSizeStep { get; internal set; } = 6;
        [field: SerializeField] public int waveSizeMax { get; internal set; } = 42;
        [field: SerializeField] public float waveSkipRemaining { get; internal set; } = 40f;
        [field: SerializeField] public float finalWaveRemaining { get; internal set; } = 25f;
        [field: SerializeField] public int finalWaveSize { get; internal set; } = 48;
        [field: SerializeField] public float finalWaveWarningSeconds { get; internal set; } = 3f;
        [field: SerializeField] public float holdoutTrickleRate { get; internal set; } = 0.5f;
        [field: SerializeField] public float boardingTrickleRate { get; internal set; } = 0.8f;
        [field: SerializeField] public int holdoutMaxAlive { get; internal set; } = 110;
        [field: SerializeField] public float rescueNoiseRadius { get; internal set; } = 120f;
        [field: SerializeField] public float rescueNoiseInterval { get; internal set; } = 5f;
    }
}
