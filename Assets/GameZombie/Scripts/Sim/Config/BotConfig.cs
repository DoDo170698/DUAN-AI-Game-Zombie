using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>04-game-design.md section 6. "Percent" fields hold 0..100.</summary>
    [Serializable]
    public sealed class BotConfig
    {
        [field: SerializeField] public int botRifleCount { get; internal set; } = 3;
        [field: SerializeField] public int botShotgunCount { get; internal set; } = 2;

        [field: SerializeField] public float botThinkInterval { get; internal set; } = 0.2f;
        [field: SerializeField] public float botFollowMin { get; internal set; } = 3f;
        [field: SerializeField] public float botFollowMax { get; internal set; } = 8f;
        public IReadOnlyList<float> botSlotAngles { get => _botSlotAngles; internal set => _botSlotAngles = value?.ToArray(); }
        [SerializeField] private float[] _botSlotAngles = { 60f, -60f, 120f, -120f, 180f };
        [field: SerializeField] public float botSlotRadius { get; internal set; } = 5f;
        [field: SerializeField] public float botSlotRefreshDegrees { get; internal set; } = 45f;
        /// <summary>For so long a player has to look that way before the others change places.</summary>
        [field: SerializeField] public float botSlotRefreshSeconds { get; internal set; } = 3f;
        [field: SerializeField] public float botSprintDistance { get; internal set; } = 12f;
        [field: SerializeField] public float botLeashDistance { get; internal set; } = 25f;
        [field: SerializeField] public float botWarpAfterSeconds { get; internal set; } = 12f;
        [field: SerializeField] public float botWarpMinDistance { get; internal set; } = 8f;
        [field: SerializeField] public float botWarpMaxDistance { get; internal set; } = 15f;
        [field: SerializeField] public float botStuckMoveThreshold { get; internal set; } = 0.5f;
        [field: SerializeField] public float botStuckSeconds { get; internal set; } = 2f;
        [field: SerializeField] public float botPersonalSpace { get; internal set; } = 1.2f;
        [field: SerializeField] public float botLineOfFireClearance { get; internal set; } = 1f;
        [field: SerializeField] public float botLineOfFireLength { get; internal set; } = 15f;
        [field: SerializeField] public float botLineOfFireGrace { get; internal set; } = 0.3f;
        [field: SerializeField] public float botSidestepDistance { get; internal set; } = 1.5f;
        [field: SerializeField] public float botWarpClearRadius { get; internal set; } = 6f;

        [field: SerializeField] public float distanceWeight { get; internal set; } = 50f;
        [field: SerializeField] public float attackingMeBonus { get; internal set; } = 40f;
        [field: SerializeField] public float attackingHumanBonus { get; internal set; } = 35f;
        [field: SerializeField] public float attackingDownedBonus { get; internal set; } = 30f;
        [field: SerializeField] public float crowdPenalty { get; internal set; } = 12f;
        [field: SerializeField] public float botTargetSwitchMargin { get; internal set; } = 10f;
        [field: SerializeField] public float botSelfDefenseRange { get; internal set; } = 2.5f;
        [field: SerializeField] public float botReactionMin { get; internal set; } = 0.35f;
        [field: SerializeField] public float botReactionMax { get; internal set; } = 0.6f;
        [field: SerializeField] public float botTurnSpeed { get; internal set; } = 300f;
        [field: SerializeField] public float botViewRange { get; internal set; } = 40f;
        [field: SerializeField] public float botViewAngle { get; internal set; } = 120f;
        [field: SerializeField] public float botFireRangeRifle { get; internal set; } = 35f;
        [field: SerializeField] public float botFireRangeShotgun { get; internal set; } = 12f;
        [field: SerializeField] public float botFireRangePistol { get; internal set; } = 25f;
        [field: SerializeField] public float botFireRangeSmg { get; internal set; } = 18f;
        /// <summary>A bot with a blade draws it when a zombie is this near and puts it away beyond the second number.</summary>
        [field: SerializeField] public float botBladeDrawRange { get; internal set; } = 3f;
        [field: SerializeField] public float botBladeKeepRange { get; internal set; } = 5f;
        /// <summary>A bot takes another gun when its own holds less than this and the other one has this much more, both in percent of all its rounds.</summary>
        [field: SerializeField] [MayBeZero] public float botSwapGunPercent { get; internal set; } = 25f;
        [field: SerializeField] [MayBeZero] public float botSwapGunGain { get; internal set; } = 25f;
        /// <summary>For a blade it gives a gun away only when that one is as good as empty.</summary>
        [field: SerializeField] [MayBeZero] public float botTakeBladePercent { get; internal set; } = 3f;
        [field: SerializeField] public float botAimSigma { get; internal set; } = 1.6f;
        [field: SerializeField] public float botFirstShotSigmaMultiplier { get; internal set; } = 1.8f;
        [field: SerializeField] public float botAimSettleSeconds { get; internal set; } = 0.6f;
        [field: SerializeField] public float botMovingSigmaMultiplier { get; internal set; } = 1.5f;
        [field: SerializeField] public float botHeadAimChance { get; internal set; } = 10f;
        [field: SerializeField] public int botBurstMin { get; internal set; } = 3;
        [field: SerializeField] public int botBurstMax { get; internal set; } = 5;
        [field: SerializeField] public float botBurstPauseMin { get; internal set; } = 0.25f;
        [field: SerializeField] public float botBurstPauseMax { get; internal set; } = 0.45f;
        [field: SerializeField] public float botPistolInterval { get; internal set; } = 0.35f;
        [field: SerializeField] public float botThreatNearDistance { get; internal set; } = 3f;
        [field: SerializeField] public float botHearingRange { get; internal set; } = 6f;

        // Where a bot looks that has nothing to shoot at and stands still
        /// <summary>To where somebody will come from who hunts within this range.</summary>
        [field: SerializeField] public float botAlertRange { get; internal set; } = 30f;
        /// <summary>Otherwise over its share of the surroundings, somewhere else after so many seconds.</summary>
        [field: SerializeField] public float botGazeMinSeconds { get; internal set; } = 2f;
        [field: SerializeField] public float botGazeMaxSeconds { get; internal set; } = 5f;
        [field: SerializeField] public float botGazeTurnSpeed { get; internal set; } = 180f;
        /// <summary>Not for long at what is nearer than this. Whatever is further away than the second number is as good as open.</summary>
        [field: SerializeField] public float botGazeNear { get; internal set; } = 2.5f;
        [field: SerializeField] public float botGazeFar { get; internal set; } = 12f;

        [field: SerializeField] public float botTacticalReloadPercent { get; internal set; } = 40f;
        [field: SerializeField] public float botTacticalReloadSafeRange { get; internal set; } = 10f;
        [field: SerializeField] public float botSaveAmmoPercent { get; internal set; } = 15f;
        [field: SerializeField] public float botSeekAmmoPercent { get; internal set; } = 40f;
        [field: SerializeField] public float botPickupRange { get; internal set; } = 12f;
        [field: SerializeField] public float botYieldRange { get; internal set; } = 15f;
        [field: SerializeField] public float humanNeedsAmmoPercent { get; internal set; } = 60f;
        [field: SerializeField] public float botPickupDelay { get; internal set; } = 4f;
        /// <summary>The same for guns while the player has none, and for gear he has a use for.</summary>
        [field: SerializeField] public float botFindDelay { get; internal set; } = 10f;
        /// <summary>From the beginning of a match, for the mat by the start: so long the bots stand back while a player there has no gun yet.</summary>
        [field: SerializeField] public float botMatDelay { get; internal set; } = 30f;
        /// <summary>A bot takes a vest when less than this is left of its own, and a drink when it has less health than that.</summary>
        [field: SerializeField] public int botVestBelow { get; internal set; } = 50;
        [field: SerializeField] public int botDrinkHealth { get; internal set; } = 60;
        [field: SerializeField] public int botHealSelfHealth { get; internal set; } = 40;
        [field: SerializeField] public float botHealSafeRange { get; internal set; } = 8f;
        [field: SerializeField] public int botHealHumanHealth { get; internal set; } = 35;
        [field: SerializeField] public float botHealHumanRange { get; internal set; } = 10f;
        [field: SerializeField] public int botHealSelfFirstHealth { get; internal set; } = 25;
        [field: SerializeField] public int botHealBotHealth { get; internal set; } = 25;
        [field: SerializeField] public float botReviveMaxPath { get; internal set; } = 40f;
        [field: SerializeField] public int botReviveGuards { get; internal set; } = 2;
        [field: SerializeField] public int botReviveAbortHealth { get; internal set; } = 20;
        [field: SerializeField] public int botHealBotOwnHealth { get; internal set; } = 60;
        [field: SerializeField] public float botDangerRadius { get; internal set; } = 10f;
        [field: SerializeField] public int botSaveAmmoMaxZombies { get; internal set; } = 3;
        [field: SerializeField] public float botItemGazeRange { get; internal set; } = 3f;

        [field: SerializeField] public float botHoldoutHumanRadius { get; internal set; } = 20f;
        [field: SerializeField] public float botBoardAtRemaining { get; internal set; } = 20f;
        [field: SerializeField] public float botStopReviveRemaining { get; internal set; } = 8f;
        [field: SerializeField] public float botLeaderClearRadius { get; internal set; } = 4f;
        [field: SerializeField] public float botLeaderMaxWaitSeconds { get; internal set; } = 12f;
        [field: SerializeField] public float botLeaderReadyHealth { get; internal set; } = 50f;

        // What a player says on the wheel
        /// <summary>So long a bot waits or stays with whoever called it.</summary>
        [field: SerializeField] public float botWordSeconds { get; internal set; } = 10f;
        [field: SerializeField] public float botGatherRadius { get; internal set; } = 2.5f;
        /// <summary>Who asks for a medkit gets one below this, and the bot may take so long about it.</summary>
        [field: SerializeField] public int botWordHealHealth { get; internal set; } = 60;
        [field: SerializeField] public float botWordHealSeconds { get; internal set; } = 15f;
        /// <summary>It begins to bandage when nobody hunts it from nearer than this.</summary>
        [field: SerializeField] public float botWordHealSafeRange { get; internal set; } = 5f;

        // Special zombies
        /// <summary>From the moment one bot notices it until the team starts to do something about it. Looking at a mannequin does not wait.</summary>
        [field: SerializeField] [MayBeZero] public float botSpecialReaction { get; internal set; } = 6f;
        /// <summary>How far a bot goes to push the helmet off, and to push a mannequin that somebody looks at.</summary>
        [field: SerializeField] public float botHelmetRange { get; internal set; } = 9f;
        [field: SerializeField] public float botMannequinRange { get; internal set; } = 14f;
        /// <summary>Whoever has begun may go this far from the team, or it would turn back half-way again and again. Longer than the usual leash.</summary>
        [field: SerializeField] public float botSpecialLeash { get; internal set; } = 35f;
        /// <summary>The others wait this long after the helmet fell off.</summary>
        [field: SerializeField] [MayBeZero] public float botHelmetWaitSeconds { get; internal set; } = 0.5f;
        /// <summary>After this long without success the bots shoot whatever part they can hit.</summary>
        [field: SerializeField] public float botSpecialPatience { get; internal set; } = 25f;
        /// <summary>Added to the score of a weak spot that is open.</summary>
        [field: SerializeField] public float botWeakSpotBonus { get; internal set; } = 60f;
        /// <summary>A watcher shoots only at what is this close to the direction of the mannequin, and keeps this near to it.</summary>
        [field: SerializeField] public float botWatchAngle { get; internal set; } = 35f;
        [field: SerializeField] public float botWatchRange { get; internal set; } = 12f;
        /// <summary>So far from each other they go while a cable charges. The current does not jump as far.</summary>
        [field: SerializeField] public float botShockSpacing { get; internal set; } = 5f;
        /// <summary>They do not let a porter come nearer than this as long as it has its pole.</summary>
        [field: SerializeField] public float botPorterDistance { get; internal set; } = 4f;
        /// <summary>From the moment a cable charges or a porter braces until the first bot moves, and how far beyond the reach of it is far enough.</summary>
        [field: SerializeField] [MayBeZero] public float botDodgeReaction { get; internal set; } = 0.25f;
        [field: SerializeField] [MayBeZero] public float botDodgeMargin { get; internal set; } = 0.6f;
        /// <summary>A player this near to a charging cable may push it himself, until there is only so much time left.</summary>
        [field: SerializeField] public float botPlayerPushRange { get; internal set; } = 3f;
        [field: SerializeField] [MayBeZero] public float botPlayerPushSeconds { get; internal set; } = 0.45f;
        /// <summary>For a small target, aimed at with care.</summary>
        [field: SerializeField] public float botCarefulSigmaMultiplier { get; internal set; } = 0.4f;

        // Cards
        [field: SerializeField] public float botLureMinDistance { get; internal set; } = 6f;
        [field: SerializeField] public float botLureMaxDistance { get; internal set; } = 20f;
        [field: SerializeField] public int botLureMinHealth { get; internal set; } = 60;
        /// <summary>A teammate with a larger share of its reserve than this has rounds to give away, so the bot reloads next to them sooner.</summary>
        [field: SerializeField] public float botSwapMatePercent { get; internal set; } = 50f;
        [field: SerializeField] public float botSwapReloadPercent { get; internal set; } = 70f;
        /// <summary>C09: with less health than this it takes no blows for others.</summary>
        [field: SerializeField] public int botShieldHealth { get; internal set; } = 40;
        /// <summary>So many zombies at arm's length are worth a push, and so many when each one knocks others over.</summary>
        [field: SerializeField] public int botShoveZombies { get; internal set; } = 2;
        [field: SerializeField] public int botDominoZombies { get; internal set; } = 3;
        [field: SerializeField] public int botShareHealMates { get; internal set; } = 2;
        [field: SerializeField] public float botCabinetRange { get; internal set; } = 40f;
        /// <summary>C02: so many hunters this near are a horde, and then nobody needs the beat again for a while.</summary>
        [field: SerializeField] public int botBeatZombies { get; internal set; } = 6;
        [field: SerializeField] public float botBeatRange { get; internal set; } = 15f;
        [field: SerializeField] public float botBeatInterval { get; internal set; } = 12f;
        /// <summary>C03: so many on their way are worth a lid, while nobody is nearer than this. It never lands closer than that to a teammate.</summary>
        [field: SerializeField] public int botLidZombies { get; internal set; } = 6;
        [field: SerializeField] public float botLidClearRange { get; internal set; } = 10f;
        /// <summary>So many together are worth a grenade or a bottle, and so many in all are worth firecrackers. Then nobody throws for a while.</summary>
        [field: SerializeField] public int botTossZombies { get; internal set; } = 6;
        [field: SerializeField] public int botCrackerZombies { get; internal set; } = 10;
        [field: SerializeField] public float botTossInterval { get; internal set; } = 7f;
        /// <summary>Never nearer to a teammate, and not with a hunter this near.</summary>
        [field: SerializeField] public float botTossClearRange { get; internal set; } = 4f;
        [field: SerializeField] public float botTossRange { get; internal set; } = 20f;
        /// <summary>C05: share of the usual distance at which it opens fire.</summary>
        [field: SerializeField] public float botMuffledRangeScale { get; internal set; } = 0.7f;
        /// <summary>C06: with less health than this it sits down and holds its breath, unless somebody needs help.</summary>
        [field: SerializeField] public int botHideHealth { get; internal set; } = 30;

        /// <summary>D6: with so many on their heels one of them switches the loudspeaker on.</summary>
        [field: SerializeField] public int botHornZombies { get; internal set; } = 25;
        /// <summary>With so many a karaoke set does as well, if one of them is this near to it and the room this far from the team.</summary>
        [field: SerializeField] public int botKaraokeZombies { get; internal set; } = 12;
        [field: SerializeField] public float botKaraokeRange { get; internal set; } = 6f;
        [field: SerializeField] public float botKaraokeAway { get; internal set; } = 8f;

        // The boss
        /// <summary>Whoever has less health does not call him, as long as somebody else can.</summary>
        [field: SerializeField] public int botBaitMinHealth { get; internal set; } = 60;
        /// <summary>The one who calls him waits this far behind the middle of the circle, as a share of its radius.</summary>
        [field: SerializeField] [MayBeZero] public float botBaitDepth { get; internal set; } = 0.8f;
        /// <summary>While he goes for somebody else, it comes this near to be heard better.</summary>
        [field: SerializeField] public float botBaitCallRange { get; internal set; } = 8f;
        /// <summary>So long before he can walk again it calls.</summary>
        [field: SerializeField] [MayBeZero] public float botBaitCallsBefore { get; internal set; } = 2f;
        /// <summary>The one at the switch starts when he needs no longer than this to the circle, and goes on while he is this near to it.</summary>
        [field: SerializeField] [MayBeZero] public float botSwitchLeadSeconds { get; internal set; } = 1f;
        [field: SerializeField] [MayBeZero] public float botSwitchKeepRange { get; internal set; } = 3f;
        /// <summary>They run when it is further than this to where they are needed.</summary>
        [field: SerializeField] public float botBossHurry { get; internal set; } = 5f;
        /// <summary>The others stay this far apart, and look for new places when he comes from a direction that differs by this much.</summary>
        [field: SerializeField] public float botBossSpacing { get; internal set; } = 3.5f;
        [field: SerializeField] public float botBossTurn { get; internal set; } = 45f;
        /// <summary>This far beside him the cart is open to them.</summary>
        [field: SerializeField] public float botBossFlank { get; internal set; } = 6.5f;
        /// <summary>With so many zombies at arm's length nobody shoots at speakers.</summary>
        [field: SerializeField] public int botBossAttackers { get; internal set; } = 2;
        /// <summary>How long a bot needs to see the wave coming, and how far out of it is far enough.</summary>
        [field: SerializeField] [MayBeZero] public float botFanReaction { get; internal set; } = 0.25f;
        [field: SerializeField] [MayBeZero] public float botFanMargin { get; internal set; } = 0.4f;
        /// <summary>A player who has called him has this long the part of the one who calls.</summary>
        [field: SerializeField] public float botPlayerCallsSeconds { get; internal set; } = 6f;
        /// <summary>A player this near to a switch for so long looks after it, if it works again soon enough.</summary>
        [field: SerializeField] public float botPlayerSwitchRange { get; internal set; } = 2f;
        [field: SerializeField] public float botPlayerSwitchSeconds { get; internal set; } = 2f;
        [field: SerializeField] public float botPlayerSwitchPatience { get; internal set; } = 5f;
        /// <summary>So long a box that lies near a player is left to him, even when he is short of ammunition.</summary>
        [field: SerializeField] public float botBossPickupDelay { get; internal set; } = 6f;

        // Marks
        /// <summary>Whoever stands this near to a player who calls out a zombie shoots at that one.</summary>
        [field: SerializeField] public float botCallRange { get; internal set; } = 16f;
        /// <summary>Added to the score of a zombie that somebody only points at.</summary>
        [field: SerializeField] public float botMarkBonus { get; internal set; } = 15f;

        // A guard on his round
        /// <summary>This near to him nobody shoots at a zombie that has not noticed the team, except for a while after a player has fired.</summary>
        [field: SerializeField] public float botGuardQuietRange { get; internal set; } = 30f;
        [field: SerializeField] [MayBeZero] public float botGuardLoudSeconds { get; internal set; } = 8f;
        /// <summary>From here on they aim at him. A little further than he can see anybody, and near enough to hit him.</summary>
        [field: SerializeField] public float botGuardShotRange { get; internal set; } = 35f;
        /// <summary>Without a player they take him down once so many aim at him, or after one of them has aimed for so long.</summary>
        [field: SerializeField] public int botGuardShooters { get; internal set; } = 3;
        [field: SerializeField] [MayBeZero] public float botGuardPatience { get; internal set; } = 6f;
        /// <summary>Rounds in a row at him. A few hits at the same time take his breath away.</summary>
        [field: SerializeField] public int botGuardBurst { get; internal set; } = 3;
        /// <summary>From the moment he notices somebody to the first shot of a bot that aims at him already.</summary>
        [field: SerializeField] [MayBeZero] public float botGuardReaction { get; internal set; } = 0.25f;

        /// <summary>The gun of the n-th bot when nobody chose one.</summary>
        public WeaponId PrimaryOf(int botIndex) =>
            botIndex % Mathf.Max(1, botRifleCount + botShotgunCount) < botRifleCount ? WeaponId.Rifle : WeaponId.Shotgun;
    }
}
