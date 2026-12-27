using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GameZombie.Sim
{
    [Serializable]
    public sealed class CardDef
    {
        [field: SerializeField] public CardId id { get; internal set; }
        [field: SerializeField] public CardGroup group { get; internal set; }
        [field: SerializeField] public CardRarity rarity { get; internal set; }
        /// <summary>For the whole team, picked by vote.</summary>
        [field: SerializeField] public bool team { get; internal set; }
        [field: SerializeField] public bool botRefuses { get; internal set; }
        /// <summary>Off takes the card out of every offer.</summary>
        [field: SerializeField] public bool enabled { get; internal set; } = true;

        /// <summary>The same card for a run in which it does not come.</summary>
        internal CardDef SwitchedOff()
        {
            var card = (CardDef)MemberwiseClone();
            card.enabled = false;
            return card;
        }
    }

    /// <summary>04-game-design.md of the roguelite run, section 3: the cards and every number of their rules.</summary>
    [Serializable]
    public sealed class CardConfig : ICheckedConfig
    {
        public IReadOnlyList<CardDef> cards { get => _cards; internal set => _cards = value?.ToArray(); }
        [SerializeField] private CardDef[] _cards =
        {
            new CardDef { id = CardId.C01, group = CardGroup.On },
            new CardDef { id = CardId.C02, group = CardGroup.On, rarity = CardRarity.Rare, enabled = false },
            new CardDef { id = CardId.C03, group = CardGroup.On, enabled = false },
            new CardDef { id = CardId.C04, group = CardGroup.Im, enabled = false },
            new CardDef { id = CardId.C05, group = CardGroup.Im, rarity = CardRarity.Rare, enabled = false },
            new CardDef { id = CardId.C06, group = CardGroup.Im, enabled = false },
            new CardDef { id = CardId.C07, group = CardGroup.Ke },
            new CardDef { id = CardId.C08, group = CardGroup.Ke },
            new CardDef { id = CardId.C09, group = CardGroup.Ke, rarity = CardRarity.Rare, enabled = false },
            new CardDef { id = CardId.C10, group = CardGroup.Lieu, rarity = CardRarity.Rare, botRefuses = true, enabled = false },
            new CardDef { id = CardId.C11, group = CardGroup.Lieu, rarity = CardRarity.Unique, enabled = false },
            new CardDef { id = CardId.C12, group = CardGroup.Lieu },
            new CardDef { id = CardId.C13, group = CardGroup.Kheo },
            new CardDef { id = CardId.C14, group = CardGroup.Kheo, rarity = CardRarity.Rare },
            new CardDef { id = CardId.C15, group = CardGroup.Kheo },
            new CardDef { id = CardId.C16, group = CardGroup.Kheo, rarity = CardRarity.Rare, enabled = false },
            new CardDef { id = CardId.D1, group = CardGroup.Ke, team = true },
            new CardDef { id = CardId.D2, group = CardGroup.Ke, team = true },
            new CardDef { id = CardId.D5, group = CardGroup.Lieu, rarity = CardRarity.Rare, team = true },
            new CardDef { id = CardId.D3, group = CardGroup.Kheo, team = true, enabled = false },
            new CardDef { id = CardId.D4, group = CardGroup.Im, rarity = CardRarity.Rare, team = true, enabled = false },
            new CardDef { id = CardId.D6, group = CardGroup.On, rarity = CardRarity.Rare, team = true, enabled = false },
            new CardDef { id = CardId.D7, group = CardGroup.Kheo, team = true, enabled = false },
            new CardDef { id = CardId.D8, group = CardGroup.Lieu, rarity = CardRarity.Unique, team = true, enabled = false }
        };

        /// <summary>Cards a new player does not have yet. All others are there from the start, three of the team among them.</summary>
        public IReadOnlyList<CardUnlock> unlocks { get => _unlocks; internal set => _unlocks = value?.ToArray(); }
        [SerializeField] private CardUnlock[] _unlocks =
        {
            new CardUnlock { card = CardId.C09, challenge = ChallengeKind.Revives, count = 10 },
            new CardUnlock { card = CardId.C10, challenge = ChallengeKind.HurtKills, count = 40 },
            new CardUnlock { card = CardId.C11, challenge = ChallengeKind.DownedKills, count = 10 },
            new CardUnlock { card = CardId.C16, challenge = ChallengeKind.WatchSeconds, count = 60 },
            new CardUnlock { card = CardId.C03, challenge = ChallengeKind.Helmets, count = 5 },
            new CardUnlock { card = CardId.C02, challenge = ChallengeKind.Speakers, count = 3 },
            new CardUnlock { card = CardId.C14, challenge = ChallengeKind.Headshots, count = 120 },
            new CardUnlock { card = CardId.C05, challenge = ChallengeKind.CloseKills, count = 150 },
            new CardUnlock { card = CardId.D3, challenge = ChallengeKind.Gates, count = 8 },
            new CardUnlock { card = CardId.D4, challenge = ChallengeKind.Specials, count = 12 },
            new CardUnlock { card = CardId.D6, challenge = ChallengeKind.Speakers, count = 5 },
            new CardUnlock { card = CardId.D7, challenge = ChallengeKind.Finds, count = 30 },
            new CardUnlock { card = CardId.D8, challenge = ChallengeKind.Stands, count = 6 }
        };
        /// <summary>From the eye to where it was hit, for ChallengeKind.CloseKills.</summary>
        [field: SerializeField] public float closeKillRange { get; internal set; } = 8f;

        /// <summary>Shares of an offer. A rarity without a card left gives its share to the others.</summary>
        [field: SerializeField] [MayBeZero] public float commonWeight { get; internal set; } = 60f;
        [field: SerializeField] [MayBeZero] public float rareWeight { get; internal set; } = 30f;
        [field: SerializeField] [MayBeZero] public float uniqueWeight { get; internal set; } = 10f;

        // Limits no combination of cards may pass.
        [field: SerializeField] public float reviveFloorSeconds { get; internal set; } = 2f;
        [field: SerializeField] public float reloadFloorScale { get; internal set; } = 0.5f;
        [field: SerializeField] public float shoveFloorCooldown { get; internal set; } = 0.6f;
        /// <summary>Times the damage of a bullet, without the factor for the head.</summary>
        [field: SerializeField] public float damageCeilingScale { get; internal set; } = 3f;

        // C01
        [field: SerializeField] public float lureRadius { get; internal set; } = 25f;
        [field: SerializeField] public float lureSeconds { get; internal set; } = 4f;
        [field: SerializeField] public float lureCooldown { get; internal set; } = 20f;
        // C02
        [field: SerializeField] public float beatRange { get; internal set; } = 8f;
        [field: SerializeField] public float beatSeconds { get; internal set; } = 3f;
        [field: SerializeField] public float beatVoiceScale { get; internal set; } = 1.5f;
        // C03
        /// <summary>The key of the shove, held for so long.</summary>
        [field: SerializeField] public float lidHoldSeconds { get; internal set; } = 0.5f;
        [field: SerializeField] public float lidRange { get; internal set; } = 15f;
        [field: SerializeField] public float lidRingSeconds { get; internal set; } = 3f;
        [field: SerializeField] public float lidNoiseRadius { get; internal set; } = 25f;
        [field: SerializeField] public float lidCooldown { get; internal set; } = 25f;
        /// <summary>No shot leaves the gun meanwhile.</summary>
        [field: SerializeField] [MayBeZero] public float lidHandsSeconds { get; internal set; } = 1f;
        // C04. Its price is in BossConfig.
        [field: SerializeField] public float surpriseScale { get; internal set; } = 2f;
        // C05
        [field: SerializeField] public float muffledNoiseRadius { get; internal set; } = 15f;
        [field: SerializeField] public float muffledFalloffScale { get; internal set; } = 0.5f;
        // C06
        [field: SerializeField] public float hideSeconds { get; internal set; } = 2f;
        /// <summary>Whoever is nearer than this is not fooled.</summary>
        [field: SerializeField] public float hideRange { get; internal set; } = 4f;
        // C07. Half angles, measured from straight behind the survivor.
        [field: SerializeField] public float blockRange { get; internal set; } = 2f;
        [field: SerializeField] public float blockCooldown { get; internal set; } = 6f;
        [field: SerializeField] public float blockMateAngle { get; internal set; } = 75f;
        [field: SerializeField] public float blockHitAngle { get; internal set; } = 90f;
        // C08
        [field: SerializeField] public float swapRange { get; internal set; } = 3f;
        [field: SerializeField] public float swapReloadScale { get; internal set; } = 0.6f;
        [field: SerializeField] [MayBeZero] public int swapRounds { get; internal set; } = 5;
        // C09
        [field: SerializeField] public float shieldRange { get; internal set; } = 5f;
        /// <summary>Of the blow, for the one who takes it over. The rest still reaches the teammate.</summary>
        [field: SerializeField] public float shieldShare { get; internal set; } = 0.5f;
        // C10
        /// <summary>Below that much health. The kills of ChallengeKind.HurtKills count from there too.</summary>
        [field: SerializeField] public int hotBloodHealth { get; internal set; } = 30;
        [field: SerializeField] public int hotBloodMostHealth { get; internal set; } = 60;
        /// <summary>So many pellets of one shell make a head hit.</summary>
        [field: SerializeField] public int hotBloodPellets { get; internal set; } = 4;
        // C11
        [field: SerializeField] public float notDoneSecondsPerKill { get; internal set; } = 1.5f;
        [field: SerializeField] public float notDoneMostSeconds { get; internal set; } = 40f;
        [field: SerializeField] public float notDoneReviveSeconds { get; internal set; } = 6f;
        // C12
        /// <summary>Bots take it when at least this many of them carry a card of the group Ke.</summary>
        [field: SerializeField] [MayBeZero] public int tauntBotCloseCards { get; internal set; } = 2;
        // C13
        [field: SerializeField] public float quickHoldSeconds { get; internal set; } = 0.5f;
        [field: SerializeField] [MayBeZero] public float quickHoldNoiseRadius { get; internal set; } = 20f;
        // C14
        [field: SerializeField] public int lastRounds { get; internal set; } = 5;
        [field: SerializeField] public int lastRoundsShotgun { get; internal set; } = 2;
        // C15
        [field: SerializeField] public float dominoShoveCooldown { get; internal set; } = 1.6f;
        // C16
        [field: SerializeField] public float lampRange { get; internal set; } = 25f;
        /// <summary>Half the angle of the light that counts: its bright core.</summary>
        [field: SerializeField] public float lampAngle { get; internal set; } = 8f;
        [field: SerializeField] public float lampSeconds { get; internal set; } = 1.5f;
        [field: SerializeField] public float lampSlowScale { get; internal set; } = 0.6f;
        [field: SerializeField] public float lampSlowSeconds { get; internal set; } = 3f;
        /// <summary>From here zombies see whoever has it lit.</summary>
        [field: SerializeField] public float lampSeenRange { get; internal set; } = 40f;
        // D1
        [field: SerializeField] public int shareHealUser { get; internal set; } = 40;
        [field: SerializeField] public int shareHealOthers { get; internal set; } = 25;
        [field: SerializeField] public float shareHealRange { get; internal set; } = 4f;
        // D2
        [field: SerializeField] public float shareAmmoTaker { get; internal set; } = 0.5f;
        [field: SerializeField] public float shareAmmoOthers { get; internal set; } = 0.35f;
        [field: SerializeField] public int shareAmmoCount { get; internal set; } = 2;
        [field: SerializeField] public float shareAmmoRange { get; internal set; } = 10f;
        // D5
        [field: SerializeField] public float rescueReviveSeconds { get; internal set; } = 2.5f;
        [field: SerializeField] public float rescueReloadScale { get; internal set; } = 1f / 1.5f;
        [field: SerializeField] public float rescueBleedoutSeconds { get; internal set; } = 25f;
        // D3
        [field: SerializeField] public float gateOpenScale { get; internal set; } = 0.5f;
        [field: SerializeField] public float gateHordeScale { get; internal set; } = 1.3f;
        // D4
        /// <summary>So long before a horde comes out of its holes the team knows of it, and from where.</summary>
        [field: SerializeField] public float bellSeconds { get; internal set; } = 8f;
        [field: SerializeField] public float bellRestSeconds { get; internal set; } = 12f;
        /// <summary>Special zombies are heard this far through walls.</summary>
        [field: SerializeField] public float bellHearRange { get; internal set; } = 40f;
        // D6
        [field: SerializeField] public float hornRadius { get; internal set; } = 35f;
        [field: SerializeField] public float hornSeconds { get; internal set; } = 12f;
        [field: SerializeField] public float hornWaveScale { get; internal set; } = 1.2f;
        /// <summary>A zombie with a survivor nearer than this does not listen to it.</summary>
        [field: SerializeField] public float hornBlindRange { get; internal set; } = 6f;
        /// <summary>From what the team defends to the loudspeaker, more or less.</summary>
        [field: SerializeField] public float hornDistance { get; internal set; } = 11f;
        // D7
        /// <summary>Three at most.</summary>
        [field: SerializeField] public int stashItems { get; internal set; } = 3;
        [field: SerializeField] public int stashZombiesMin { get; internal set; } = 4;
        [field: SerializeField] public int stashZombiesMax { get; internal set; } = 6;
        // D8
        [field: SerializeField] public float spreeSeconds { get; internal set; } = 20f;
        [field: SerializeField] [MayBeZero] public int spreeBoxes { get; internal set; } = 2;

        internal CardConfig Copy() => (CardConfig)MemberwiseClone();

        public float WeightOf(CardRarity rarity) =>
            rarity == CardRarity.Common ? commonWeight : rarity == CardRarity.Rare ? rareWeight : uniqueWeight;

        /// <summary>Null for a card this build does not have.</summary>
        public CardDef Find(CardId id)
        {
            for (int i = 0; i < _cards.Length; i++) if (_cards[i].id == id) return _cards[i];
            return null;
        }

        void ICheckedConfig.Check(string path, List<string> errors)
        {
            uint seen = 0u;
            foreach (CardDef card in _cards)
            {
                if (card.id == CardId.None || !Enum.IsDefined(typeof(CardId), card.id)) errors.Add(path + " has an entry without a card.");
                else if ((seen & (1u << (int)card.id)) != 0u) errors.Add(path + " holds " + card.id + " twice.");
                else seen |= 1u << (int)card.id;
            }
            uint locked = 0u;
            foreach (CardUnlock unlock in _unlocks)
            {
                CardDef card = Find(unlock.card);
                if (card == null) errors.Add(path + ".unlocks names " + unlock.card + ", which is no card.");
                else if ((locked & CardOffers.Bit(card.id)) != 0u) errors.Add(path + ".unlocks names " + card.id + " twice.");
                else locked |= CardOffers.Bit(card.id);
            }
            int early = 0;
            foreach (CardDef card in _cards) if (card.team && (locked & CardOffers.Bit(card.id)) == 0u) early++;
            if (early < 3) errors.Add(path + ".unlocks leaves a new player less than the three team cards of an offer.");
            if (commonWeight + rareWeight + uniqueWeight <= 0f) errors.Add(path + " needs a rarity with a weight.");
            ConfigValidator.Ordered(path + ".shieldShare", shieldShare, 1f, errors);
            ConfigValidator.Ordered(path + ".hotBlood", hotBloodHealth, hotBloodMostHealth, errors);
            ConfigValidator.Ordered(path + ".lampSlowScale", lampSlowScale, 1f, errors);
            ConfigValidator.Ordered(path + ".lampSeconds", lampSeconds, lampSlowSeconds, errors);
            ConfigValidator.Ordered(path + ".lure", lureSeconds, lureCooldown, errors);
            ConfigValidator.Ordered(path + ".swapReloadScale", reloadFloorScale, swapReloadScale, errors);
            ConfigValidator.Ordered(path + ".swapReloadScale", swapReloadScale, 1f, errors);
            ConfigValidator.Ordered(path + ".rescueReloadScale", rescueReloadScale, 1f, errors);
            ConfigValidator.Ordered(path + ".rescueReviveSeconds", reviveFloorSeconds, rescueReviveSeconds, errors);
            ConfigValidator.Ordered(path + ".dominoShoveCooldown", shoveFloorCooldown, dominoShoveCooldown, errors);
            ConfigValidator.Ordered(path + ".beatVoiceScale", 1f, beatVoiceScale, errors);
            ConfigValidator.Ordered(path + ".lid", lidRingSeconds, lidCooldown, errors);
            ConfigValidator.Ordered(path + ".surpriseScale", 1f, surpriseScale, errors);
            ConfigValidator.Ordered(path + ".surpriseScale", surpriseScale, damageCeilingScale, errors);
            ConfigValidator.Ordered(path + ".muffledFalloffScale", muffledFalloffScale, 1f, errors);
            ConfigValidator.Ordered(path + ".gateOpenScale", gateOpenScale, 1f, errors);
            ConfigValidator.Ordered(path + ".gateHordeScale", 1f, gateHordeScale, errors);
            ConfigValidator.Ordered(path + ".hornWaveScale", 1f, hornWaveScale, errors);
            ConfigValidator.Ordered(path + ".hornBlindRange", hornBlindRange, hornDistance, errors);
            ConfigValidator.Ordered(path + ".stashItems", stashItems, 3, errors);
            ConfigValidator.Ordered(path + ".stashZombies", stashZombiesMin, stashZombiesMax, errors);
        }
    }
}
