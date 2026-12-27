using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GameZombie.Sim
{
    [Serializable]
    public struct DifficultyPoint
    {
        public float minute, buildUpRate, hordeSize, maxAlive, speedMultiplier;

        public DifficultyPoint(float minute, float buildUpRate, float hordeSize, float maxAlive, float speedMultiplier)
        {
            this.minute = minute;
            this.buildUpRate = buildUpRate;
            this.hordeSize = hordeSize;
            this.maxAlive = maxAlive;
            this.speedMultiplier = speedMultiplier;
        }
    }

    /// <summary>04-game-design.md sections 5.1 to 5.4.</summary>
    [Serializable]
    public sealed class DirectorConfig
    {
        [field: SerializeField] public float directorTickSeconds { get; internal set; } = 0.5f;
        [field: SerializeField] public float intensityPerDamage { get; internal set; } = 1f;
        [field: SerializeField] public float intensityNearRadius { get; internal set; } = 8f;
        [field: SerializeField] public float intensityPerNearZombie { get; internal set; } = 0.8f;
        [field: SerializeField] public float intensityNearCap { get; internal set; } = 5f;
        [field: SerializeField] public float intensityDecay { get; internal set; } = 5f;
        [field: SerializeField] public float intensityDecayDelay { get; internal set; } = 3f;
        [field: SerializeField] public float intensityHumanWeight { get; internal set; } = 1f;
        [field: SerializeField] public float intensityBotWeight { get; internal set; } = 0.5f;
        [field: SerializeField] public float teamAverageShare { get; internal set; } = 0.5f;
        [field: SerializeField] public float teamMaxShare { get; internal set; } = 0.5f;

        [field: SerializeField] public float openingGraceSeconds { get; internal set; } = 25f;
        [field: SerializeField] public float buildUpMinSeconds { get; internal set; } = 40f;
        [field: SerializeField] public float buildUpMaxSeconds { get; internal set; } = 75f;
        [field: SerializeField] public float peakEnterIntensity { get; internal set; } = 55f;
        [field: SerializeField] public float peakMinSeconds { get; internal set; } = 15f;
        [field: SerializeField] public float peakMaxSeconds { get; internal set; } = 35f;
        [field: SerializeField] public float peakExitIntensity { get; internal set; } = 75f;
        [field: SerializeField] public float peakExitHoldSeconds { get; internal set; } = 3f;
        [field: SerializeField] public float peakTrickleMultiplier { get; internal set; } = 0.5f;
        [field: SerializeField] public float restMinSeconds { get; internal set; } = 20f;
        [field: SerializeField] public float restMaxSeconds { get; internal set; } = 35f;
        [field: SerializeField] public float restExitIntensity { get; internal set; } = 25f;
        [field: SerializeField] public bool gateRequestsPeak { get; internal set; } = true;

        public IReadOnlyList<DifficultyPoint> difficultyCurve { get => _difficultyCurve; internal set => _difficultyCurve = value?.ToArray(); }
        [SerializeField] private DifficultyPoint[] _difficultyCurve =
        {
            new DifficultyPoint(0f, 0.30f, 16f, 35f, 0.90f),
            new DifficultyPoint(2f, 0.45f, 24f, 50f, 0.95f),
            new DifficultyPoint(4f, 0.60f, 32f, 65f, 1.00f),
            new DifficultyPoint(6f, 0.75f, 40f, 80f, 1.05f),
            new DifficultyPoint(9f, 0.90f, 50f, 95f, 1.10f),
            new DifficultyPoint(12f, 1.20f, 65f, 120f, 1.15f),
            new DifficultyPoint(15f, 1.60f, 80f, 140f, 1.20f)
        };

        [field: SerializeField] public int hardMaxAlive { get; internal set; } = 150;
        [field: SerializeField] public int initialWanderers { get; internal set; } = 20;
        [field: SerializeField] public float spawnMinDistance { get; internal set; } = 18f;
        [field: SerializeField] public float spawnMaxDistance { get; internal set; } = 45f;
        [field: SerializeField] public float spawnMaxPathLength { get; internal set; } = 80f;
        [field: SerializeField] public float spawnViewMarginDegrees { get; internal set; } = 10f;
        [field: SerializeField] public float botSpawnViewAngle { get; internal set; } = 100f;
        [field: SerializeField] public int spawnVisibilityRays { get; internal set; } = 5;
        [field: SerializeField] public int spawnGroupMin { get; internal set; } = 3;
        [field: SerializeField] public int spawnGroupMax { get; internal set; } = 6;
        [field: SerializeField] public float hordeReleaseSeconds { get; internal set; } = 10f;
        [field: SerializeField] public int hordeDirectionsMin { get; internal set; } = 1;
        [field: SerializeField] public int hordeDirectionsMax { get; internal set; } = 2;
        [field: SerializeField] public float spawnWeightAhead { get; internal set; } = 50f;
        [field: SerializeField] public float spawnWeightSide { get; internal set; } = 30f;
        [field: SerializeField] public float spawnWeightBehind { get; internal set; } = 20f;
        [field: SerializeField] public float maxSpawnsPerSecond { get; internal set; } = 10f;
        [field: SerializeField] public int spawnBudgetCap { get; internal set; } = 40;
        [field: SerializeField] public float recycleDistance { get; internal set; } = 60f;
        [field: SerializeField] public float recycleUnseenSeconds { get; internal set; } = 15f;

        /// <summary>Index 0 is one human player.</summary>
        public IReadOnlyList<float> humanCountSpawnMultiplier { get => _humanCountSpawnMultiplier; internal set => _humanCountSpawnMultiplier = value?.ToArray(); }
        [SerializeField] private float[] _humanCountSpawnMultiplier = { 1f, 1f, 1f, 1f, 1f, 1f };
        /// <summary>From the order of a horde to its first zombie, and from its howl to the drums.</summary>
        [field: SerializeField] public float hordeWarningSeconds { get; internal set; } = 3f;
        /// <summary>A horde howls when the first of it can be with somebody so soon, however far away it begins.</summary>
        [field: SerializeField] public float hordeArrivalSeconds { get; internal set; } = 9.5f;
        /// <summary>So many zombies that a team ran past come back as one wave of the stand, which lasts so much longer for each of them.</summary>
        [field: SerializeField] public int leftBehindWave { get; internal set; } = 24;
        [field: SerializeField] public float leftBehindWaveSeconds { get; internal set; } = 20f;
    }
}
