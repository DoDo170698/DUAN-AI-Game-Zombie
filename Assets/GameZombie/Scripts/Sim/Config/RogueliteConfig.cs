using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>How cards come into a match. The numbers of the cards themselves are in <see cref="CardConfig"/>.</summary>
    [Serializable]
    public sealed class RogueliteConfig
    {
        /// <summary>Off gives the plain match: no cards, no special zombies, the same items every time.</summary>
        [field: SerializeField] public bool enabled { get; internal set; } = true;
        /// <summary>
        /// Cards make a team stronger, so more zombies come: groups, hordes and waves alike. Set by matches of six bots, who
        /// shall win about half of them.
        /// </summary>
        [field: SerializeField] public float spawnMultiplier { get; internal set; } = 1.15f;
        [field: SerializeField] [MayBeZero] public int rerollsPerMatch { get; internal set; } = 1;
        /// <summary>Counted from the first vote for a card of the team.</summary>
        [field: SerializeField] public float voteSeconds { get; internal set; } = 20f;
        /// <summary>
        /// A player alone in the safe room who has all his own cards: the team gets the card a bot would take when he has not
        /// voted for this long. The countdown shows for the second number.
        /// </summary>
        [field: SerializeField] public float aloneVoteSeconds { get; internal set; } = 45f;
        [field: SerializeField] public float aloneVoteWarnSeconds { get; internal set; } = 15f;
        /// <summary>Bots pick this long after the last player did, but wait no longer than the second number.</summary>
        [field: SerializeField] [MayBeZero] public float botPickDelay { get; internal set; } = 2f;
        [field: SerializeField] public float botPickMaxWait { get; internal set; } = 30f;
        [field: SerializeField] [MayBeZero] public int botScoreLikeHuman { get; internal set; } = 3;
        [field: SerializeField] [MayBeZero] public int botScoreLikeSelf { get; internal set; } = 2;
        /// <summary>Taken off for a card that is not made for bots.</summary>
        [field: SerializeField] [MayBeZero] public int botPenaltyRefused { get; internal set; } = 5;
        /// <summary>
        /// A bot changes its three cards when the best of them scores less than the second number, once in a safe room and only
        /// out of the changes it has like everybody else. Off: it takes what comes. The change belongs to the body, so a player who
        /// comes later would find it used up, and bots win no more often with it (320 runs each: 27 % with, 30 % without).
        /// </summary>
        [field: SerializeField] public bool botRerolls { get; internal set; }
        [field: SerializeField] [MayBeZero] public int botRerollBelow { get; internal set; } = 1;
        /// <summary>Somebody has to call the boss: a bot leaves C06 alone when fewer teammates than this could still whistle.</summary>
        [field: SerializeField] [MayBeZero] public int botWhistlersLeft { get; internal set; } = 3;
        /// <summary>The whistle belongs to the voice, not to the cards, and works without them too.</summary>
        [field: SerializeField] [MayBeZero] public float whistleCooldown { get; internal set; } = 3f;

        // Jobs
        /// <summary>Everybody starts with a card of his job. Off: the first card is picked from three.</summary>
        [field: SerializeField] public bool jobs { get; internal set; }
        public IReadOnlyList<JobDef> jobCards { get => _jobCards; internal set => _jobCards = value?.ToArray(); }
        [SerializeField] private JobDef[] _jobCards =
        {
            new JobDef { job = Job.Worker, first = CardId.C15, second = CardId.C08 },
            new JobDef { job = Job.Nurse, first = CardId.C06, second = CardId.C07 },
            new JobDef { job = Job.Doctor, first = CardId.C09, second = CardId.C10 },
            new JobDef { job = Job.Guard, first = CardId.C12, second = CardId.C16 },
            new JobDef { job = Job.Vendor, first = CardId.C01, second = CardId.C03 },
            new JobDef { job = Job.Mechanic, first = CardId.C13, second = CardId.C14 }
        };

        // Guns that lie about: at most one of each kind in a stage, in a place its seed leaves empty
        /// <summary>Off: there are none, and nothing else changes. The editor switches it on once their models are there.</summary>
        [field: SerializeField] public bool foundGuns { get; internal set; }
        [field: SerializeField] [MayBeZero] public float smgChance { get; internal set; } = 0.6f;
        [field: SerializeField] [MayBeZero] public float macheteChance { get; internal set; } = 0.5f;
        /// <summary>Share of the most rounds it can have besides the full magazine.</summary>
        [field: SerializeField] [MayBeZero] public float foundAmmoShare { get; internal set; } = 0.5f;

        // Marks, which work without cards too
        [field: SerializeField] public float markRange { get; internal set; } = 60f;
        [field: SerializeField] public float markSeconds { get; internal set; } = 2.5f;
        /// <summary>For one whose owner speaks or whistles this long before or after the press.</summary>
        [field: SerializeField] public float markCalledSeconds { get; internal set; } = 6f;
        [field: SerializeField] public float markCallWindow { get; internal set; } = 1f;
        [field: SerializeField] [MayBeZero] public float markCooldown { get; internal set; } = 0.5f;

        internal RogueliteConfig Copy() => (RogueliteConfig)MemberwiseClone();
    }
}
