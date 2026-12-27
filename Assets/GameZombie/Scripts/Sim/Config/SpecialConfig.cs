using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>What every kind of special zombie has.</summary>
    [Serializable]
    public sealed class SpecialKindConfig
    {
        [field: SerializeField] public int health { get; internal set; } = 200;
        [field: SerializeField] [MayBeZero] public int partHealth { get; internal set; }
        [field: SerializeField] public float chaseSpeed { get; internal set; } = 4.4f;
        [field: SerializeField] [MayBeZero] public int damage { get; internal set; } = 10;
        [field: SerializeField] [MayBeZero] public float windupSeconds { get; internal set; } = 0.45f;
        [field: SerializeField] [MayBeZero] public float attackInterval { get; internal set; } = 1.5f;
        /// <summary>Points of the match budget.</summary>
        [field: SerializeField] public int cost { get; internal set; } = 1;
        /// <summary>Zero keeps this kind out of the match.</summary>
        [field: SerializeField] [MayBeZero] public int maxAlive { get; internal set; } = 1;

        internal SpecialKindConfig Copy() => (SpecialKindConfig)MemberwiseClone();
    }

    /// <summary>One way to spend the points of a match.</summary>
    [Serializable]
    public sealed class SpecialNight
    {
        [field: SerializeField] [MayBeZero] public int helmets { get; internal set; }
        [field: SerializeField] [MayBeZero] public int speakers { get; internal set; }
        [field: SerializeField] [MayBeZero] public int mannequins { get; internal set; }
        /// <summary>They come out of the points before speakers and helmets do.</summary>
        [field: SerializeField] [MayBeZero] public int guards { get; internal set; }
        /// <summary>Big ones: they come out of the points first. In a run it is the stage that says which kinds there are.</summary>
        [field: SerializeField] [MayBeZero] public int cables { get; internal set; }
        [field: SerializeField] [MayBeZero] public int porters { get; internal set; }
    }

    /// <summary>04-game-design.md of the roguelite run, sections 6.2 to 6.4 and 9.</summary>
    [Serializable]
    public sealed class SpecialConfig : ICheckedConfig
    {
        [field: SerializeField] public SpecialKindConfig Helmet { get; internal set; } =
            new SpecialKindConfig { health = 200, chaseSpeed = 4.4f, damage = 10, windupSeconds = 0.45f, attackInterval = 1.5f, cost = 1, maxAlive = 6 };
        /// <summary>It only hits when its speaker is gone, and then like an ordinary zombie.</summary>
        [field: SerializeField] public SpecialKindConfig Speaker { get; internal set; } =
            new SpecialKindConfig { health = 350, partHealth = 120, chaseSpeed = 3.2f, damage = 0, windupSeconds = 0f, attackInterval = 0f, cost = 3, maxAlive = 1 };
        [field: SerializeField] public SpecialKindConfig Mannequin { get; internal set; } =
            new SpecialKindConfig { health = 260, chaseSpeed = 5.2f, damage = 25, windupSeconds = 0.5f, attackInterval = 2f, cost = 3, maxAlive = 2 };
        [field: SerializeField] public SpecialKindConfig Guard { get; internal set; } =
            new SpecialKindConfig { health = 220, chaseSpeed = 4.8f, damage = 10, windupSeconds = 1.5f, attackInterval = 25f, cost = 3, maxAlive = 0 };
        /// <summary>Only the body the horde moves around. Everything that decides the fight is in <see cref="BossConfig"/>.</summary>
        [field: SerializeField] public SpecialKindConfig Showman { get; internal set; } =
            new SpecialKindConfig { health = 1000, chaseSpeed = 2.8f, damage = 0, windupSeconds = 0f, attackInterval = 0f };
        /// <summary>Damage of every link of a discharge; windupSeconds is the charge, attackInterval passes from the start of one to the start of the next.</summary>
        [field: SerializeField] public SpecialKindConfig Cable { get; internal set; } =
            new SpecialKindConfig { health = 300, chaseSpeed = 3.6f, damage = 15, windupSeconds = 1.2f, attackInterval = 5f, cost = 3, maxAlive = 1 };
        /// <summary>partHealth is that of each basket, damage that of the sweep. Without baskets it hits like an ordinary zombie.</summary>
        [field: SerializeField] public SpecialKindConfig Porter { get; internal set; } =
            new SpecialKindConfig { health = 900, partHealth = 200, chaseSpeed = 2.6f, damage = 15, windupSeconds = 0.7f, attackInterval = 4f, cost = 4, maxAlive = 1 };

        // Which of them come, and when
        /// <summary>Points for the whole match.</summary>
        [field: SerializeField] [MayBeZero] public int budget { get; internal set; } = 10;
        /// <summary>
        /// The seed picks one, so matches with neighbouring seeds differ. The points go to cables and porters first, then to
        /// mannequins, guards, speakers and helmets, so each row wants more than it gets and is still full when a kind is
        /// switched off. Never a cable and a porter in the same night: a match of its own is played in a narrow place. The stages
        /// of a run have their own rule, see <see cref="SpecialPlan"/>.
        /// </summary>
        public IReadOnlyList<SpecialNight> nights { get => _nights; internal set => _nights = value?.ToArray(); }
        [SerializeField] private SpecialNight[] _nights =
        {
            new SpecialNight { helmets = 4, speakers = 1, mannequins = 1, guards = 1, cables = 1 },
            new SpecialNight { helmets = 4, mannequins = 2, guards = 1, porters = 1 },
            new SpecialNight { helmets = 1, speakers = 2, mannequins = 1, cables = 1 },
            new SpecialNight { helmets = 4, speakers = 2, guards = 1, porters = 1 },
            new SpecialNight { helmets = 1, speakers = 1, mannequins = 2 }
        };
        /// <summary>Counted from the first build-up.</summary>
        [field: SerializeField] [MayBeZero] public float firstDelaySeconds { get; internal set; } = 12f;
        [field: SerializeField] public float gapMinSeconds { get; internal set; } = 25f;
        [field: SerializeField] public float gapMaxSeconds { get; internal set; } = 45f;
        /// <summary>How long no horde and no other kind comes when a kind shows itself for the first time.</summary>
        [field: SerializeField] [MayBeZero] public float aloneSeconds { get; internal set; } = 20f;
        /// <summary>A kind shows itself for the first time only while at most this many zombies chase the team.</summary>
        [field: SerializeField] [MayBeZero] public int aloneMaxChasers { get; internal set; } = 6;
        /// <summary>No speaker and no mannequin comes while this many are down, or soon after somebody went down.</summary>
        [field: SerializeField] public int downedLimit { get; internal set; } = 2;
        [field: SerializeField] [MayBeZero] public float downedPauseSeconds { get; internal set; } = 15f;

        // Helmet
        /// <summary>Without the helmet one good hit on the head is enough again, although the body is twice as tough.</summary>
        [field: SerializeField] public float bareHeadMultiplier { get; internal set; } = 2f;

        // Speaker
        [field: SerializeField] public float keepDistanceMin { get; internal set; } = 12f;
        [field: SerializeField] public float keepDistanceMax { get; internal set; } = 18f;
        [field: SerializeField] public float auraRadius { get; internal set; } = 12f;
        [field: SerializeField] public float burstRadius { get; internal set; } = 6f;
        [field: SerializeField] public float burstStunSeconds { get; internal set; } = 3f;
        // The box on its back, as modelled: centre above the feet and behind the spine, and half its size.
        [field: SerializeField] public float boxHeight { get; internal set; } = 1.265f;
        [field: SerializeField] public float boxBehind { get; internal set; } = 0.315f;
        [field: SerializeField] public float boxHalfWidth { get; internal set; } = 0.25f;
        [field: SerializeField] public float boxHalfHeight { get; internal set; } = 0.365f;
        [field: SerializeField] public float boxHalfDepth { get; internal set; } = 0.145f;

        // Mannequin
        /// <summary>Somebody this close who is not looking at it wakes it up.</summary>
        [field: SerializeField] public float wakeRange { get; internal set; } = 8f;
        /// <summary>One that was passed while it had to stand still comes after the team up to this distance.</summary>
        [field: SerializeField] public float stalkRange { get; internal set; } = 30f;
        /// <summary>Added to the edge of the picture, because the picture of a player on another machine is a little old.</summary>
        [field: SerializeField] [MayBeZero] public float watchMarginDegrees { get; internal set; } = 8f;
        /// <summary>It moves only after nobody has looked at it for this long.</summary>
        [field: SerializeField] [MayBeZero] public float unwatchedSeconds { get; internal set; } = 0.4f;
        [field: SerializeField] [MayBeZero] public float watchedDamageScale { get; internal set; } = 0.15f;
        [field: SerializeField] public float crackedDamageScale { get; internal set; } = 1.5f;
        [field: SerializeField] public float crackedSeconds { get; internal set; } = 3f;

        // Guard. His whistle takes windupSeconds, and attackInterval passes from the start of one to the start of the next.
        [field: SerializeField] public float guardWalkSpeed { get; internal set; } = 1.4f;
        /// <summary>At each end of his round, while he turns his torch from side to side.</summary>
        [field: SerializeField] public float guardStopSeconds { get; internal set; } = 4f;
        /// <summary>Length and full angle of the light in which he sees somebody. A little wider than the lamp in the picture.</summary>
        [field: SerializeField] public float guardSightRange { get; internal set; } = 20f;
        [field: SerializeField] public float guardSightAngle { get; internal set; } = 40f;
        /// <summary>This close he needs no light.</summary>
        [field: SerializeField] public float guardNearRange { get; internal set; } = 4f;
        /// <summary>The share of both distances at which he sees somebody who crouches or lies.</summary>
        [field: SerializeField] public float guardLowScale { get; internal set; } = 0.5f;
        /// <summary>So long in his light and he is sure.</summary>
        [field: SerializeField] public float guardConfirmSeconds { get; internal set; } = 0.5f;
        /// <summary>He hears voices and whistles from so much further away than other zombies.</summary>
        [field: SerializeField] public float guardVoiceScale { get; internal set; } = 1.5f;
        /// <summary>How long he looks to where he saw or heard something.</summary>
        [field: SerializeField] public float guardLookSeconds { get; internal set; } = 4f;
        /// <summary>What a finished whistle brings, and from how many sides.</summary>
        [field: SerializeField] public int guardCallSize { get; internal set; } = 12;
        [field: SerializeField] public int guardCallDirections { get; internal set; } = 2;

        // Cable
        /// <summary>From here on, counting from 0, a run may have as many at once as the next number says.</summary>
        [field: SerializeField] [MayBeZero] public int cableLateStage { get; internal set; } = 2;
        /// <summary>Zero in Cable.maxAlive keeps it out of these stages too.</summary>
        [field: SerializeField] public int cableLateMaxAlive { get; internal set; } = 2;
        /// <summary>How far the discharge reaches from the zombie, in the dry. It also has to see its victim.</summary>
        [field: SerializeField] public float shockRange { get; internal set; } = 10f;
        /// <summary>Times the range in a downpour. The jump from one survivor to the next stays as short as it is.</summary>
        [field: SerializeField] public float shockRainScale { get; internal set; } = 1.5f;
        /// <summary>From the one who was hit the current goes on to somebody nearer than this, to everybody once.</summary>
        [field: SerializeField] public float shockJumpRange { get; internal set; } = 3.5f;
        /// <summary>The price of C04: times the damage for somebody with bare feet.</summary>
        [field: SerializeField] public float shockBarefootScale { get; internal set; } = 2f;
        /// <summary>How long it stands and twitches when it has no health left, before the last discharge.</summary>
        [field: SerializeField] public float dyingSeconds { get; internal set; } = 0.6f;
        /// <summary>The last discharge hits everybody this near, and goes on from each of them as usual.</summary>
        [field: SerializeField] public float shockBurstRadius { get; internal set; } = 3f;

        // Porter. The pole lies across the way it walks, and a basket hangs at each end. The measures are those of the model.
        /// <summary>Degrees from the walking direction to the basket in front; the one behind hangs on the opposite side.</summary>
        [field: SerializeField] public float poleAngle { get; internal set; } = 35f;
        /// <summary>Where the pole lies on the shoulder: to the right of the feet and ahead of them, because it stoops.</summary>
        [field: SerializeField] public float poleRight { get; internal set; } = 0.096f;
        [field: SerializeField] public float poleAhead { get; internal set; } = 0.158f;
        /// <summary>While it braces the pole turns to this angle within so many seconds, and everything sinks and moves ahead by so many metres.</summary>
        [field: SerializeField] public float braceAngle { get; internal set; } = 5f;
        [field: SerializeField] public float braceTurnSeconds { get; internal set; } = 0.43f;
        [field: SerializeField] public float braceLean { get; internal set; } = 0.12f;
        /// <summary>From the shoulder to the middle of a basket, on the ground.</summary>
        [field: SerializeField] public float basketReach { get; internal set; } = 1.15f;
        /// <summary>Middle of a basket above the feet.</summary>
        [field: SerializeField] public float basketHeight { get; internal set; } = 0.62f;
        /// <summary>A bullet this near to the middle of a basket hits it.</summary>
        [field: SerializeField] public float basketRadius { get; internal set; } = 0.34f;
        /// <summary>Times the damage of a bullet in the body while one basket is left.</summary>
        [field: SerializeField] public float loadedDamageScale { get; internal set; } = 0.5f;
        /// <summary>Somebody this near makes it brace, and everybody this near at the end is hit.</summary>
        [field: SerializeField] public float sweepRange { get; internal set; } = 2.6f;
        /// <summary>How far the sweep throws somebody when no wall is in the way, and how long that takes.</summary>
        [field: SerializeField] public float throwDistance { get; internal set; } = 3f;
        [field: SerializeField] public float throwSeconds { get; internal set; } = 0.35f;

        internal SpecialConfig Copy() => (SpecialConfig)MemberwiseClone();

        public SpecialKindConfig Of(SpecialKind kind)
        {
            switch (kind)
            {
                case SpecialKind.Helmet: return Helmet;
                case SpecialKind.Speaker: return Speaker;
                case SpecialKind.Mannequin: return Mannequin;
                case SpecialKind.Guard: return Guard;
                case SpecialKind.Showman: return Showman;
                case SpecialKind.Cable: return Cable;
                case SpecialKind.Porter: return Porter;
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        void ICheckedConfig.Check(string path, List<string> errors)
        {
            ConfigValidator.Ordered(path + ".gap", gapMinSeconds, gapMaxSeconds, errors);
            ConfigValidator.Ordered(path + ".keepDistance", keepDistanceMin, keepDistanceMax, errors);
            ConfigValidator.Ordered(path + ".wakeRange", wakeRange, stalkRange, errors);
            ConfigValidator.Ordered(path + ".Helmet", Helmet.windupSeconds, Helmet.attackInterval, errors);
            ConfigValidator.Ordered(path + ".Mannequin", Mannequin.windupSeconds, Mannequin.attackInterval, errors);
            ConfigValidator.Ordered(path + ".Guard", Guard.windupSeconds, Guard.attackInterval, errors);
            ConfigValidator.Ordered(path + ".guardNearRange", guardNearRange, guardSightRange, errors);
            ConfigValidator.Ordered(path + ".Cable", Cable.windupSeconds, Cable.attackInterval, errors);
            ConfigValidator.Ordered(path + ".Porter", Porter.windupSeconds, Porter.attackInterval, errors);
            if (Speaker.partHealth == 0) errors.Add(path + ".Speaker needs a partHealth.");
            if (Porter.partHealth == 0) errors.Add(path + ".Porter needs a partHealth.");
        }
    }
}
