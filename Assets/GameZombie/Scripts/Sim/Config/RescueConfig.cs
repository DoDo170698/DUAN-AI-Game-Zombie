using System;
using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>04-game-design.md section 7.</summary>
    [Serializable]
    public sealed class RescueConfig
    {
        [field: SerializeField] public float radioHoldSeconds { get; internal set; } = 2f;
        [field: SerializeField] public float rescueEarliestArrival { get; internal set; } = 500f;
        [field: SerializeField] public float holdoutMin { get; internal set; } = 150f;
        [field: SerializeField] public float holdoutMax { get; internal set; } = 210f;
        [field: SerializeField] public float rescueZoneRadius { get; internal set; } = 6f;
        [field: SerializeField] public float boardingSeconds { get; internal set; } = 30f;
        [field: SerializeField] public float boardingEarlyCloseSeconds { get; internal set; } = 3f;
        [field: SerializeField] public float gateHoldSeconds { get; internal set; } = 1.5f;
        [field: SerializeField] public float gate1OpenSeconds { get; internal set; } = 20f;
        [field: SerializeField] public float gate2OpenSeconds { get; internal set; } = 30f;
        [field: SerializeField] public float gateNoiseRadius { get; internal set; } = 40f;
        /// <summary>The level builder checks the placed pickups against these two counts.</summary>
        [field: SerializeField] public int mapMedkits { get; internal set; } = 6;
        [field: SerializeField] public int mapAmmoBoxes { get; internal set; } = 10;
        [field: SerializeField] public float gateNoiseInterval { get; internal set; } = 5f;
        [field: SerializeField] public float rescueZoneHeight { get; internal set; } = 3f;
    }
}
