using System;
using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>What lies about besides guns: things to throw, special rounds, a vest, a drink, a silencer. Seconds and metres.</summary>
    [Serializable]
    public sealed class GearConfig
    {
        // Things to throw
        /// <summary>Of one kind. Nobody carries two kinds.</summary>
        [field: SerializeField] public int throwMost { get; internal set; } = 2;
        [field: SerializeField] public float throwSpeed { get; internal set; } = 15f;
        /// <summary>Added upwards, so that a throw straight ahead makes an arc.</summary>
        [field: SerializeField] public float throwLift { get; internal set; } = 3.5f;
        [field: SerializeField] public float throwGravity { get; internal set; } = 15f;
        /// <summary>No shot for so long.</summary>
        [field: SerializeField] public float throwHandsSeconds { get; internal set; } = 0.55f;

        /// <summary>From the ground to the bang. A pack that runs is out of reach after a second, so whoever throws at its feet still gets it.</summary>
        [field: SerializeField] public float grenadeFuse { get; internal set; } = 0.35f;
        [field: SerializeField] public float grenadeRadius { get; internal set; } = 5.5f;
        [field: SerializeField] public int grenadeDamage { get; internal set; } = 300;
        /// <summary>Share of the damage that is left at the edge, and what the boss takes of it.</summary>
        [field: SerializeField] public float blastEdgeShare { get; internal set; } = 0.35f;
        [field: SerializeField] public float blastBossShare { get; internal set; } = 0.5f;
        [field: SerializeField] public float blastKnockback { get; internal set; } = 1.8f;
        [field: SerializeField] public float blastStunSeconds { get; internal set; } = 1.2f;
        [field: SerializeField] public float blastNoiseRadius { get; internal set; } = 55f;
        /// <summary>Of a shell on its way.</summary>
        [field: SerializeField] public float shellSpeed { get; internal set; } = 60f;

        [field: SerializeField] public float fireRadius { get; internal set; } = 3.2f;
        [field: SerializeField] public float fireSeconds { get; internal set; } = 9f;
        /// <summary>How long a zombie burns on after the fire, or after a burning round.</summary>
        [field: SerializeField] public float burnSeconds { get; internal set; } = 4f;
        [field: SerializeField] public int burnDamagePerSecond { get; internal set; } = 40;

        /// <summary>For so long they crack, and from so far they draw every ordinary zombie that has nobody right in front of it.</summary>
        [field: SerializeField] public float crackerSeconds { get; internal set; } = 7f;
        [field: SerializeField] public float crackerRadius { get; internal set; } = 26f;
        [field: SerializeField] public float crackerBlindRange { get; internal set; } = 2.5f;

        /// <summary>
        /// The loudspeakers of the karaoke. They play for so long, and who has nobody within the blind range leaves him for the
        /// music from so far. Whoever hunts nobody comes from as far as the noise goes.
        /// </summary>
        [field: SerializeField] public float karaokeSeconds { get; internal set; } = 12f;
        [field: SerializeField] public float karaokeRadius { get; internal set; } = 30f;
        [field: SerializeField] public float karaokeBlindRange { get; internal set; } = 4f;
        [field: SerializeField] public float karaokeNoiseRadius { get; internal set; } = 45f;

        // Rounds from a tin
        [field: SerializeField] public int tinMagazines { get; internal set; } = 2;
        [field: SerializeField] public int tinLeast { get; internal set; } = 10;
        [field: SerializeField] public int tinMost { get; internal set; } = 60;
        [field: SerializeField] public float blastRoundRadius { get; internal set; } = 1.8f;
        [field: SerializeField] public int blastRoundDamage { get; internal set; } = 55;
        /// <summary>So many bodies more than usual, and nothing is lost on the way.</summary>
        [field: SerializeField] public int pierceBodies { get; internal set; } = 3;
        [field: SerializeField] public float pierceDamageScale { get; internal set; } = 1.25f;

        // On the body
        [field: SerializeField] public int vestPoints { get; internal set; } = 100;
        /// <summary>The vest takes this share of every blow until it is worn out.</summary>
        [field: SerializeField] public float vestShare { get; internal set; } = 0.5f;
        [field: SerializeField] public int drinkHealth { get; internal set; } = 25;
        [field: SerializeField] public float drinkSeconds { get; internal set; } = 25f;
        [field: SerializeField] public float drinkSpeedScale { get; internal set; } = 1.18f;
        [field: SerializeField] public float silencerNoiseScale { get; internal set; } = 0.3f;
    }
}
