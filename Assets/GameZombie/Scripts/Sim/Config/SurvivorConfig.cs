using System;
using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>04-game-design.md section 2. Seconds, metres, degrees.</summary>
    [Serializable]
    public sealed class SurvivorConfig
    {
        [field: SerializeField] public int maxHealth { get; internal set; } = 100;
        [field: SerializeField] public float walkSpeed { get; internal set; } = 4f;
        [field: SerializeField] public float sprintSpeed { get; internal set; } = 6f;
        [field: SerializeField] public float adsMoveSpeed { get; internal set; } = 2.4f;
        [field: SerializeField] public float crouchSpeed { get; internal set; } = 2f;
        [field: SerializeField] public float backpedalMultiplier { get; internal set; } = 0.8f;
        [field: SerializeField] public float moveAcceleration { get; internal set; } = 40f;
        [field: SerializeField] public float airControlMultiplier { get; internal set; } = 0.4f;
        [field: SerializeField] public float jumpHeight { get; internal set; } = 0.8f;
        [field: SerializeField] public float gravity { get; internal set; } = 20f;
        [field: SerializeField] public float capsuleHeight { get; internal set; } = 1.8f;
        [field: SerializeField] public float capsuleRadius { get; internal set; } = 0.35f;
        [field: SerializeField] public float crouchCapsuleHeight { get; internal set; } = 1.2f;
        [field: SerializeField] public float eyeHeight { get; internal set; } = 1.65f;
        [field: SerializeField] public float crouchEyeHeight { get; internal set; } = 1f;
        [field: SerializeField] public float stepOffset { get; internal set; } = 0.3f;
        [field: SerializeField] public float interactRange { get; internal set; } = 1.8f;
        [field: SerializeField] public float interactCancelRange { get; internal set; } = 2.5f;
        [field: SerializeField] public float footstepNoiseRadius { get; internal set; } = 6f;
        [field: SerializeField] public float sprintNoiseRadius { get; internal set; } = 12f;
        [field: SerializeField] public float footstepNoiseInterval { get; internal set; } = 0.5f;
        /// <summary>Lowest <see cref="SurvivorCommand.Voice"/> that counts as a whisper, as talking and as a shout.</summary>
        [field: SerializeField] public int voiceWhisperLevel { get; internal set; } = 1;
        [field: SerializeField] public int voiceTalkLevel { get; internal set; } = 80;
        [field: SerializeField] public int voiceShoutLevel { get; internal set; } = 200;
        [field: SerializeField] public float voiceWhisperRadius { get; internal set; } = 8f;
        [field: SerializeField] public float voiceTalkRadius { get; internal set; } = 16f;
        [field: SerializeField] public float voiceShoutRadius { get; internal set; } = 28f;
        [field: SerializeField] public float voiceNoiseInterval { get; internal set; } = 0.5f;
        /// <summary>The wheel of words: how far bots and players understand one, and the time between two. For zombies it is a whisper.</summary>
        [field: SerializeField] public float quickWordRange { get; internal set; } = 16f;
        [field: SerializeField] public float quickWordRest { get; internal set; } = 2f;

        [field: SerializeField] public float shoveRange { get; internal set; } = 1.8f;
        [field: SerializeField] public float shoveArc { get; internal set; } = 90f;
        [field: SerializeField] public int shoveMaxTargets { get; internal set; } = 4;
        [field: SerializeField] public float shoveKnockback { get; internal set; } = 1.5f;
        [field: SerializeField] public float shoveStunSeconds { get; internal set; } = 0.8f;
        [field: SerializeField] public float shoveCooldown { get; internal set; } = 1f;

        [field: SerializeField] public float downedBleedOutSeconds { get; internal set; } = 40f;
        [field: SerializeField] public float downedRepeatPenaltySeconds { get; internal set; } = 8f;
        [field: SerializeField] public float downedMinBleedOutSeconds { get; internal set; } = 20f;
        [field: SerializeField] public float downedHitTimePenalty { get; internal set; } = 3f;
        [field: SerializeField] public float downedSpreadMultiplier { get; internal set; } = 1.5f;
        [field: SerializeField] public float downedEyeHeight { get; internal set; } = 0.6f;
        [field: SerializeField] public float reviveSeconds { get; internal set; } = 4f;
        [field: SerializeField] public int revivedHealth { get; internal set; } = 35;
        [field: SerializeField] public float reviveInvulnerableSeconds { get; internal set; } = 1.5f;

        [field: SerializeField] public int medkitCarryMax { get; internal set; } = 1;
        [field: SerializeField] public int startMedkits { get; internal set; } = 1;
        [field: SerializeField] public int medkitHealAmount { get; internal set; } = 60;
        [field: SerializeField] public float medkitUseSeconds { get; internal set; } = 3f;
        [field: SerializeField] public float medkitMoveMultiplier { get; internal set; } = 0.5f;
        [field: SerializeField] public int medkitMinMissingHealth { get; internal set; } = 10;
        [field: SerializeField] public int ammoBoxRifleRounds { get; internal set; } = 90;
        [field: SerializeField] public int ammoBoxShotgunShells { get; internal set; } = 24;
        [field: SerializeField] public int ammoBoxSmgRounds { get; internal set; } = 100;

        [field: SerializeField] public float fireInputBufferSeconds { get; internal set; } = 0.1f;
        [field: SerializeField] public bool autoReloadOnEmpty { get; internal set; } = true;
        [field: SerializeField] public float baseFieldOfView { get; internal set; } = 60f;
    }
}
