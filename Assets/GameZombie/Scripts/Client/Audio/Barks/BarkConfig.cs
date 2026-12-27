using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>How one occasion competes with the others.</summary>
    [Serializable]
    public struct BarkRule
    {
        public Bark bark;
        /// <summary>3 has to be heard, 2 is important, 1 is good to know, 0 is small talk that waits for silence.</summary>
        public int priority;
        /// <summary>Until anybody speaks about it again, and until the same person does.</summary>
        public float restSeconds, ownRestSeconds;
        /// <summary>Share of the occasions somebody speaks about.</summary>
        public float chance;
        /// <summary>How long it may wait for somebody else to finish. 0: at once or never.</summary>
        public float waitSeconds;
        /// <summary>Nobody hears one of these lines twice in a run.</summary>
        public bool oncePerRun;
    }

    /// <summary>
    /// Who may speak when (roguelite-run/06-loi-thoai.md, section 5). Presentation only: none of it may change match state.
    /// It must be the same on all machines of a room, or they hear different lines.
    /// </summary>
    [Serializable]
    public sealed class BarkConfig
    {
        /// <summary>From Important on a line also comes through with "Quan trọng".</summary>
        public const int Important = 2, Urgent = 3;
        /// <summary>Longer than any match.</summary>
        private const float Once = 3600f;

        private static readonly BarkRule[] Design = Defaults();
        [SerializeField] private BarkRule[] _rules = Defaults();
        public IReadOnlyList<BarkRule> rules => _rules;

        // Between lines -----------------------------------------------------------------------------------
        /// <summary>Between two lines of the team, or two of the others.</summary>
        [field: SerializeField] public float gapSeconds { get; internal set; } = 0.6f;
        /// <summary>The same in a crowd before small news of the team, unless it is an answer. However hard the fight, it leaves some air.</summary>
        [field: SerializeField] public float breathSeconds { get; internal set; } = 2f;
        /// <summary>Small talk begins when nobody at all has spoken for so long.</summary>
        [field: SerializeField] public float silenceSeconds { get; internal set; } = 2f;
        [field: SerializeField] public float personRestSeconds { get; internal set; } = 6f;
        /// <summary>Nobody repeats a line sooner, as long as he knows another one. After it machines that missed something agree again.</summary>
        [field: SerializeField] public float lineRestSeconds { get; internal set; } = 180f;
        /// <summary>A line cuts one off that is at least so much less important. The others it lets finish.</summary>
        [field: SerializeField] public int cutsFrom { get; internal set; } = 2;

        // Who ---------------------------------------------------------------------------------------------
        /// <summary>Distances to an occasion that differ by less count as the same, so all machines pick the same speaker.</summary>
        [field: SerializeField] public float nearBand { get; internal set; } = 8f;
        /// <summary>Whoever stands this near to a player speaks rather than somebody further away.</summary>
        [field: SerializeField] public float companyRange { get; internal set; } = 15f;
        /// <summary>How often the survivor of a player speaks of himself, compared with a bot.</summary>
        [field: SerializeField] public float playerShare { get; internal set; } = 0.5f;

        // When --------------------------------------------------------------------------------------------
        /// <summary>A reload is only worth a word with a zombie this near.</summary>
        [field: SerializeField] public float reloadRange { get; internal set; } = 15f;
        [field: SerializeField] public int lowHealth { get; internal set; } = 30;
        /// <summary>Share of all the ammunition a survivor can carry.</summary>
        [field: SerializeField] public float lowAmmoShare { get; internal set; } = 0.15f;
        [field: SerializeField] public float seeRange { get; internal set; } = 25f;
        /// <summary>While a guard who has noticed nobody is this near, only whispers are left, and what has to be said.</summary>
        [field: SerializeField] public float hushRange { get; internal set; } = 30f;
        /// <summary>So many zombies that notice nobody, this near, make people whisper.</summary>
        [field: SerializeField] public int quietCrowd { get; internal set; } = 3;
        [field: SerializeField] public float quietRange { get; internal set; } = 20f;
        [field: SerializeField] public float quietAfterSeconds { get; internal set; } = 6f;
        /// <summary>Without a fight this long, people joke.</summary>
        [field: SerializeField] public float jokeAfterSeconds { get; internal set; } = 25f;
        /// <summary>From the fall to the first call for help, and from one call to the next.</summary>
        [field: SerializeField] public float helpFirstSeconds { get; internal set; } = 2.5f;
        [field: SerializeField] public float helpEverySeconds { get; internal set; } = 9f;
        /// <summary>How often somebody answers a call for help or the news of a horde, when nobody was called by name.</summary>
        [field: SerializeField] public float answerShare { get; internal set; } = 0.5f;
        /// <summary>What a survivor sees again is less urgent, and only said this often.</summary>
        [field: SerializeField] public float seenBeforeShare { get; internal set; } = 0.6f;

        // The story of the ward ---------------------------------------------------------------------------
        [field: SerializeField] public float wardStartSeconds { get; internal set; } = 6f;
        [field: SerializeField] public float wardGateSeconds { get; internal set; } = 5f;
        [field: SerializeField] public float wardBreakerRange { get; internal set; } = 25f;
        [field: SerializeField] public float wardRadioRange { get; internal set; } = 30f;

        // How ---------------------------------------------------------------------------------------------
        /// <summary>Metres. Somebody of the team further away is heard over his radio.</summary>
        [field: SerializeField] public float clearRange { get; internal set; } = 30f;
        [field: SerializeField] public float ownVolume { get; internal set; } = 0.5f;
        [field: SerializeField] public float mateVolume { get; internal set; } = 1f;
        [field: SerializeField] public float radioVolume { get; internal set; } = 0.42f;
        [field: SerializeField] public float speakerVolume { get; internal set; } = 0.9f;
        /// <summary>What an urgent line does to somebody who speaks at the same time. Decibels.</summary>
        [field: SerializeField] public float talkedOverDb { get; internal set; } = -9f;

        public BarkRule RuleOf(Bark bark)
        {
            foreach (BarkRule rule in _rules) if (rule.bark == bark) return rule;
            // An asset that was saved before there was such an occasion.
            foreach (BarkRule rule in Design) if (rule.bark == bark) return rule;
            return Rule(bark, 1, 15f, 1f);
        }

        private static BarkRule[] Defaults() => new[]
        {
            // In a fight.
            Rule(Bark.HordeComing, 3, 20f, 1f),
            Rule(Bark.Reload, 1, 5f, 0.5f, own: 16f),
            Rule(Bark.LowAmmo, 1, 0f, 0.8f, own: 45f),
            Rule(Bark.OutOfAmmo, 2, 0f, 1f, own: 45f),
            Rule(Bark.LowHealth, 2, 0f, 0.6f, own: 40f),
            Rule(Bark.FriendlyFire, 1, 25f, 0.5f),
            Rule(Bark.SeeHelmet, 3, 20f, 1f),
            Rule(Bark.SeeSpeaker, 3, 20f, 1f),
            Rule(Bark.SeeMannequin, 3, 20f, 1f),
            Rule(Bark.SeeGuard, 3, 20f, 1f),
            Rule(Bark.HelmetOff, 2, 6f, 0.9f),
            Rule(Bark.SpeakerBroken, 2, 6f, 0.9f),
            // The two that drive the team apart. A warning is worth nothing after the blow, so it is at once or never. What
            // keeps coming back is no news, and everybody has only one line about it: long rests.
            Rule(Bark.SeeCable, 3, 30f, 1f),
            Rule(Bark.CableCharge, 3, 12f, 1f, 0f),
            Rule(Bark.Shocked, 1, 30f, 0.8f, 1.5f, own: 45f),
            Rule(Bark.CableDead, 1, 90f, 0.6f, 2.5f),
            Rule(Bark.SeePorter, 3, 30f, 1f),
            Rule(Bark.PorterWindup, 3, 12f, 1f, 0f),
            Rule(Bark.BasketBroken, 2, 60f, 0.7f),
            Rule(Bark.BasketsGone, 2, 60f, 1f, 2.5f),
            Rule(Bark.Thrown, 1, 20f, 0.8f, 2f, own: 45f),
            Rule(Bark.PorterDead, 1, 90f, 0.6f, 2.5f),
            // One another.
            Rule(Bark.Downed, 3, 3f, 1f),
            Rule(Bark.HelpMe, 2, 0f, 1f, own: 8f),
            Rule(Bark.Reviving, 2, 6f, 0.8f),
            Rule(Bark.Revived, 1, 10f, 0.5f),
            Rule(Bark.Thanks, 1, 10f, 0.7f, 1.5f),
            Rule(Bark.HealingYou, 1, 15f, 0.8f),
            Rule(Bark.MateDied, 3, 5f, 1f),
            Rule(Bark.LastAlive, 3, Once, 1f),
            Rule(Bark.Answer, 1, 10f, 0.8f, 1f),
            // Things and roads.
            Rule(Bark.FoundAmmo, 1, 8f, 1f, 1.5f),
            Rule(Bark.FoundMedkit, 1, 8f, 1f, 1.5f),
            Rule(Bark.GateOpening, 2, 0f, 1f, 3f),
            Rule(Bark.CabinetOpen, 1, 20f, 0.8f, 2.5f),
            Rule(Bark.CardPicked, 0, 8f, 0.7f, 6f),
            Rule(Bark.HoldTheLine, 2, 30f, 0.8f, 3f),
            Rule(Bark.AlmostThere, 2, Once, 1f, 4f),
            Rule(Bark.SafeRoom, 1, Once, 1f, 3f),
            Rule(Bark.CloseTheDoor, 2, 8f, 1f),
            Rule(Bark.RouteChoice, 0, Once, 1f, 10f),
            Rule(Bark.RadioFound, 1, Once, 1f, 3f),
            Rule(Bark.RescueHere, 3, Once, 1f, 4f),
            Rule(Bark.RunToIt, 3, 8f, 1f),
            // When it is calm.
            Rule(Bark.Relief, 1, 5f, 1f, 3f, once: true),
            Rule(Bark.QuietNow, 0, 25f, 1f, once: true),
            Rule(Bark.Joke, 0, 30f, 1f, once: true),
            // The boss, as the team sees him.
            Rule(Bark.SeeShowman, 3, 0f, 1f, 6f),
            Rule(Bark.BossLure, 2, 12f, 0.7f, own: 30f),
            Rule(Bark.BossSwitch, 3, 6f, 1f),
            Rule(Bark.BossShoot, 3, 0f, 1f),
            Rule(Bark.BossLidded, 2, 20f, 1f),
            Rule(Bark.BossEnraged, 2, 0f, 1f, 4f),
            Rule(Bark.BossDead, 3, 0f, 1f, 4f),
            // The ward and the radio.
            Rule(Bark.Announce, 2, 0f, 1f, 10f),
            Rule(Bark.RadioAnswer, 3, 0f, 1f, 5f),
            Rule(Bark.RadioWait, 2, 0f, 1f, 4f),
            Rule(Bark.RadioHalf, 1, Once, 1f, 6f),
            Rule(Bark.RadioNear, 2, Once, 1f, 6f),
            Rule(Bark.RadioArrive, 3, Once, 1f, 4f),
            Rule(Bark.RadioLost, 3, Once, 1f),
            // The boss himself.
            Rule(Bark.Greeting, 3, Once, 1f, 6f),
            Rule(Bark.Taunt, 1, 14f, 0.6f),
            Rule(Bark.Lottery, 1, 28f, 0.7f),
            Rule(Bark.LureVoice, 1, 25f, 0.8f),
            Rule(Bark.Hurt, 3, 0f, 1f),
            Rule(Bark.SpeakerDown, 3, 0f, 1f),
            Rule(Bark.Rage, 3, 0f, 1f, 6f),
            Rule(Bark.Chorus, 2, 0f, 1f),
            Rule(Bark.Death, 3, Once, 1f)
        };

        /// <param name="wait">Unless told otherwise what is urgent outlasts one line of somebody else, and what is less than important does not wait.</param>
        private static BarkRule Rule(Bark bark, int priority, float rest, float chance, float wait = -1f, float own = 0f, bool once = false) => new BarkRule
        {
            bark = bark, priority = priority, restSeconds = rest, ownRestSeconds = own, chance = chance, oncePerRun = once,
            waitSeconds = wait >= 0f ? wait : priority == Urgent ? 2.5f : priority == Important ? 1.5f : priority == 1 ? 1.2f : 0f
        };
    }
}
