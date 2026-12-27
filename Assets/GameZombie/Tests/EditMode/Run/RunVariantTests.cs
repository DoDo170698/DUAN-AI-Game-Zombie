using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GameZombie.Net;
using GameZombie.Sim;
using NUnit.Framework;

namespace GameZombie.Tests
{
    /// <summary>RP-01, RP-02, RP-06 and RP-12: the kind of night and the cards of a run (07-ly-do-quay-lai.md, section 1).</summary>
    public class RunVariantTests
    {
        private static readonly CardId[] Locked = { CardId.C02, CardId.C03, CardId.C05, CardId.C14, CardId.D3, CardId.D4, CardId.D6, CardId.D7, CardId.D8 };

        private static readonly CardId[] LockedLate = { CardId.C09, CardId.C10, CardId.C11, CardId.C16 };

        /// <summary>The numbers the table of the design was written for, whatever they are tuned to by now. Its chorus on the easy night was measured to be too small and is ×0.98 instead of ×0.8; the sizes are
        /// those of 5.5, because with smaller ones two per cent are lost in the rounding.</summary>
        private static MatchConfig Original()
        {
            var config = new MatchConfig();
            config.Roguelite.spawnMultiplier = 1.15f;
            config.Run.safeAmmoShare = 0.7f;
            config.Run.stages = new[] { (6, 100, 220), (12, 110, 200), (18, 120, 210), (6, 90, 70) }.Select(s => new StageNumbers { specialBudget = s.Item1, maxAlive = s.Item2, wayZombies = s.Item3 }).ToArray();
            config.Boss.chorusSize = new[] { 36, 45, 54 };
            config.Boss.waveWarningSeconds = 0.7f;
            (config.Specials.Helmet.windupSeconds, config.Specials.Mannequin.windupSeconds, config.Specials.Guard.windupSeconds) = (0.45f, 0.5f, 1.5f);
            return AllCards(config);
        }

        internal static MatchConfig AllCards(MatchConfig config)
        {
            foreach (CardDef card in config.Cards.cards) card.enabled = true;
            return config;
        }

        /// <summary>What somebody has who has never played.</summary>
        internal static uint NewPool => CardUnlocks.PoolOf(AllCards(new MatchConfig()).Cards, default);

        [Test]
        public void RP01_EachDifficultyGivesTheNumbersOfTheTable()
        {
            Check(RunVariant.Easy, 0.92f, new[] { 4, 7, 11, 4 }, new[] { 176, 160, 168, 56 }, new[] { 100, 110, 120, 90 }, 1f, new[] { 35, 44, 53 }, new[] { 0.585f, 0.65f, 1.95f }, 0.91f);
            Check(RunVariant.Normal, 1.15f, new[] { 6, 12, 18, 6 }, new[] { 220, 200, 210, 70 }, new[] { 100, 110, 120, 90 }, 0.7f, new[] { 36, 45, 54 }, new[] { 0.45f, 0.5f, 1.5f }, 0.7f);
            Check(RunVariant.Hard, 1.265f, new[] { 8, 17, 25, 8 }, new[] { 242, 220, 231, 77 }, new[] { 115, 126, 138, 103 }, 0.5f, new[] { 43, 54, 65 }, new[] { 0.45f, 0.5f, 1.5f }, 0.7f);
        }

        private static void Check(byte difficulty, float spawns, int[] budgets, int[] way, int[] alive, float ammo, int[] chorus, float[] windups, float wave)
        {
            MatchConfig config = new RunVariant(difficulty, RunVariant.EveryCard).Apply(Original());
            Assert.AreEqual(spawns, config.Roguelite.spawnMultiplier, 0.0001f);
            CollectionAssert.AreEqual(budgets, config.Run.stages.Select(s => s.specialBudget));
            CollectionAssert.AreEqual(way, config.Run.stages.Select(s => s.wayZombies));
            CollectionAssert.AreEqual(alive, config.Run.stages.Select(s => s.maxAlive));
            Assert.AreEqual(ammo, config.Run.safeAmmoShare);
            CollectionAssert.AreEqual(chorus, config.Boss.chorusSize);
            var seconds = new[] { config.Specials.Helmet.windupSeconds, config.Specials.Mannequin.windupSeconds, config.Specials.Guard.windupSeconds };
            for (int i = 0; i < seconds.Length; i++) Assert.AreEqual(windups[i], seconds[i], 0.0001f);
            Assert.AreEqual(wave, config.Boss.waveWarningSeconds, 0.0001f);
        }

        [Test]
        public void RP01_TheResultIsValidAndTheOriginalStaysAsItIs([Values(0, 1, 2)] int difficulty)
        {
            foreach (MatchConfig original in new[] { Original(), new MatchConfig(), AllCards(new MatchConfig()) })
            {
                ulong before = ConfigHash.Of(original, null);
                foreach (uint pool in new[] { RunVariant.EveryCard, NewPool })
                {
                    var variant = new RunVariant((byte)difficulty, pool);
                    MatchConfig once = variant.Apply(original), again = variant.Apply(original);
                    var errors = new List<string>();
                    ConfigValidator.Validate(once, errors);
                    CollectionAssert.IsEmpty(errors);
                    Assert.AreEqual(ConfigHash.Of(once, null), ConfigHash.Of(again, null));
                    Assert.AreEqual(before, ConfigHash.Of(original, null));
                    bool usual = difficulty == RunVariant.Normal && pool == RunVariant.EveryCard;
                    if (usual) Assert.AreEqual(before, ConfigHash.Of(once, null), "The usual night with every card is the game itself.");
                }
                Assert.AreEqual(difficulty == RunVariant.Normal, ConfigHash.Of(new RunVariant((byte)difficulty, RunVariant.EveryCard).Apply(original), null) == before);
            }
        }

        [Test]
        public void RP01_NothingElseChanges()
        {
            var allowed = new[]
            {
                "Roguelite.spawnMultiplier", "Run.safeAmmoShare", "Run.stages.specialBudget", "Run.stages.wayZombies", "Run.stages.maxAlive", "Boss.chorusSize", "Boss.waveWarningSeconds",
                "Specials.Helmet.windupSeconds", "Specials.Mannequin.windupSeconds", "Specials.Guard.windupSeconds", "Specials.Cable.windupSeconds", "Specials.Porter.windupSeconds"
            };
            Dictionary<string, string> original = Flat(Original());
            var seen = new HashSet<string>();
            foreach (byte difficulty in new[] { RunVariant.Easy, RunVariant.Hard }) seen.UnionWith(Changed(original, Flat(new RunVariant(difficulty, RunVariant.EveryCard).Apply(Original()))));
            CollectionAssert.AreEquivalent(allowed, seen);
            CollectionAssert.AreEqual(new[] { "Cards.cards.enabled" }, Changed(original, Flat(new RunVariant(RunVariant.Normal, NewPool).Apply(Original()))));
        }

        private static readonly string[] Warnings =
        {
            "Boss.waveWarningSeconds", "Specials.Helmet.windupSeconds", "Specials.Mannequin.windupSeconds", "Specials.Guard.windupSeconds",
            "Specials.Cable.windupSeconds", "Specials.Porter.windupSeconds"
        };

        /// <summary>"Báo trước lâu hơn" (04-game-design.md section 8.2) is no part of the difficulty: it touches nothing but the warnings.</summary>
        [Test]
        public void LongerWarningsAreHalfAsLongAgainOnEveryNight()
        {
            foreach (byte difficulty in new[] { RunVariant.Easy, RunVariant.Normal, RunVariant.Hard })
            {
                var night = new RunVariant(difficulty, RunVariant.EveryCard);
                MatchConfig usual = night.Apply(Original()), longer = night.With(true).Apply(Original());
                CollectionAssert.AreEquivalent(Warnings, Changed(Flat(usual), Flat(longer)));
                float[] Of(MatchConfig c) => new[] { c.Boss.waveWarningSeconds, c.Specials.Helmet.windupSeconds, c.Specials.Mannequin.windupSeconds, c.Specials.Guard.windupSeconds, c.Specials.Cable.windupSeconds, c.Specials.Porter.windupSeconds };
                float[] before = Of(usual), after = Of(longer);
                for (int i = 0; i < before.Length; i++) Assert.AreEqual(before[i] * 1.5f, after[i], 0.0001f);
                var errors = new List<string>();
                ConfigValidator.Validate(longer, errors);
                CollectionAssert.IsEmpty(errors);
                Assert.AreEqual(ConfigHash.Of(usual, null), ConfigHash.Of(night.With(true).With(false).Apply(Original()), null));
            }
        }

        [Test]
        public void AMatchOnItsOwnMayHaveThemToo()
        {
            MatchConfig original = Original();
            Assert.AreEqual(default(RunStage), RunStage.Alone(false));
            Assert.AreSame(original, RunStage.Alone(false).RulesOf(original));
            RunStage alone = RunStage.Alone(true);
            Assert.IsFalse(alone.Exists || alone.Equals(RunStage.Alone(false)));
            Assert.IsTrue(alone.IsValid(original));
            CollectionAssert.AreEquivalent(Warnings, Changed(Flat(original), Flat(alone.RulesOf(original))));

            var m = new MatchFixture(new MatchSetup { Seed = 1, LongWarnings = true });
            Assert.AreEqual(m.Config.Boss.waveWarningSeconds * 1.5f, m.Sim.Config.Boss.waveWarningSeconds, 0.0001f);
            Assert.AreEqual(0, m.Sim.Run.State.StageCount, "It is still no run.");
            Assert.AreEqual(ConfigHash.Of(m.Sim.Config, null), ConfigHash.Of(alone.RulesOf(m.Config), null), "What a guest makes of it.");
            var plain = new MatchFixture(new MatchSetup { Seed = 1 });
            Assert.AreEqual(plain.Config.Boss.waveWarningSeconds, plain.Sim.Config.Boss.waveWarningSeconds);
        }

        [Test]
        public void TheyGoAlongAndTheHostMayChangeHisMindBeforeAnyStage()
        {
            RunVariant night = new RunVariant(RunVariant.Hard, NewPool).With(true);
            MatchFixture m = CardKit.Match(new MatchSetup { Seed = 1, Carry = RunCarry.Begin(7, night) });
            Assert.AreEqual(m.Config.Specials.Guard.windupSeconds * 1.5f, m.Sim.Config.Specials.Guard.windupSeconds, 0.0001f);
            RunCarry next = RunRules.Leave(m.Sim, m.Sim.Context.Stage.Before, m.Sim.Context.Cards, new UnityEngine.Bounds(UnityEngine.Vector3.zero, UnityEngine.Vector3.one * 100f));
            Assert.AreEqual(night, RunStage.Of(next).Variant);
            next.LongWarnings = false;
            Assert.AreEqual(night.With(false), RunStage.Of(next).Variant);
            Assert.IsTrue(RunRules.IsValid(next, m.Config));
        }

        /// <summary>Every number of a config by its path, without the places in lists.</summary>
        private static Dictionary<string, string> Flat(object config)
        {
            var values = new Dictionary<string, string>();
            void Add(string path, object value)
            {
                if (value == null || value is IConvertible) values[path] = Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture);
                else if (value is IEnumerable list)
                {
                    int i = 0;
                    foreach (object item in list) Add(path + "[" + i++ + "]", item);
                }
                else
                    foreach (FieldInfo field in value.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                        Add((path.Length > 0 ? path + "." : "") + field.Name.Replace("<", "").Replace(">k__BackingField", "").TrimStart('_'), field.GetValue(value));
            }
            Add("", config);
            return values;
        }

        private static IEnumerable<string> Changed(Dictionary<string, string> a, Dictionary<string, string> b)
        {
            CollectionAssert.AreEquivalent(a.Keys, b.Keys);
            return a.Keys.Where(path => a[path] != b[path]).Select(path => System.Text.RegularExpressions.Regex.Replace(path, @"\[\d+\]", "")).Distinct().OrderBy(path => path).ToArray();
        }

        [Test]
        public void TheMostAliveStaysBelowTheLimitOfTheHorde()
        {
            MatchConfig config = Original();
            config.Director.hardMaxAlive = 120;
            CollectionAssert.AreEqual(new[] { 115, 120, 120, 103 }, new RunVariant(RunVariant.Hard, RunVariant.EveryCard).Apply(config).Run.stages.Select(s => s.maxAlive));
            // A limit below the config is no business of the difficulty.
            config.Director.hardMaxAlive = 95;
            CollectionAssert.AreEqual(new[] { 100, 110, 120, 90 }, RunVariant.Usual.Apply(config).Run.stages.Select(s => s.maxAlive));
        }

        [Test]
        public void ThePoolOnlySwitchesCardsOff()
        {
            MatchConfig original = Original();
            original.Cards.Find(CardId.C07).enabled = false;
            CardConfig cards = new RunVariant(RunVariant.Normal, NewPool).Apply(original).Cards;
            CollectionAssert.AreEquivalent(Locked.Concat(LockedLate).Append(CardId.C07), cards.cards.Where(c => !c.enabled).Select(c => c.id));
            CollectionAssert.AreEqual(new[] { CardId.C07 }, original.Cards.cards.Where(c => !c.enabled).Select(c => c.id));
            CollectionAssert.AreEqual(original.Cards.cards.Select(c => (c.id, c.group, c.rarity, c.team, c.botRefuses)), cards.cards.Select(c => (c.id, c.group, c.rarity, c.team, c.botRefuses)));
        }

        [Test]
        public void ARunNeedsADifficultyAndThreeCardsOfBothKinds()
        {
            MatchConfig config = Original();
            uint Bits(params CardId[] cards) => cards.Aggregate(0u, (all, card) => all | CardKit.Bit(card));
            uint team = Bits(CardId.D1, CardId.D2, CardId.D5), three = Bits(CardId.C01, CardId.C07, CardId.C08);
            Assert.IsTrue(RunVariant.Usual.IsValid(config) && new RunVariant(RunVariant.Hard, team | three).IsValid(config) && new RunVariant(RunVariant.Easy, NewPool).IsValid(config));
            Assert.IsFalse(new RunVariant(3, RunVariant.EveryCard).IsValid(config));
            Assert.IsFalse(default(RunVariant).IsValid(config));
            Assert.IsFalse(new RunVariant(RunVariant.Normal, team | Bits(CardId.C01, CardId.C07)).IsValid(config));
            Assert.IsFalse(new RunVariant(RunVariant.Normal, three | Bits(CardId.D1, CardId.D2)).IsValid(config));
            config.Cards.Find(CardId.C08).enabled = false;
            Assert.IsFalse(new RunVariant(RunVariant.Normal, team | three).IsValid(config), "A card that is off is none.");

            Assert.IsTrue(new RunStage(7, 1, 1, new RunVariant(RunVariant.Hard, NewPool)).IsValid(Original()));
            Assert.IsFalse(new RunStage(7, 1, 1, new RunVariant(3, NewPool)).IsValid(Original()));
            Assert.IsTrue(default(RunStage).IsValid(Original()), "A match on its own.");
            Assert.IsFalse(new RunStage(7, 1, 1).Equals(new RunStage(7, 1, 1, new RunVariant(RunVariant.Hard, RunVariant.EveryCard))));
        }

        [Test]
        public void TheUsualNightMustNotChangeAnything()
        {
            var config = new MatchConfig();
            config.Run.difficulties = new[] { new DifficultyNumbers(), new DifficultyNumbers { aliveScale = 1.1f }, new DifficultyNumbers() };
            var errors = new List<string>();
            ConfigValidator.Validate(config, errors);
            StringAssert.Contains("difficulties[1]", string.Join("\n", errors));
            config.Run.difficulties = new[] { new DifficultyNumbers(), new DifficultyNumbers() };
            errors.Clear();
            ConfigValidator.Validate(config, errors);
            StringAssert.Contains("must hold 3 entries", string.Join("\n", errors));
        }

        [Test]
        public void RP02_TheSameNightTwiceIsTheSameMatch()
        {
            const int twoMinutes = 120 * SimTime.TicksPerSecond;
            var hashes = new HashSet<ulong>();
            foreach (byte difficulty in new[] { RunVariant.Easy, RunVariant.Normal, RunVariant.Hard })
            {
                MatchFixture Begin() => RogueliteTests.Street(1, true, true, RunCarry.Begin(9, new RunVariant(difficulty, RunVariant.EveryCard)));
                MatchFixture first = Begin(), second = Begin();
                ulong hash = RogueliteTests.Play(first, twoMinutes);
                Assert.AreEqual(hash, RogueliteTests.Play(second, twoMinutes), "Difficulty " + difficulty);
                Assert.IsTrue(hashes.Add(hash), "Each night is another one.");
                Assert.AreEqual(new RunVariant(difficulty, RunVariant.EveryCard), first.Sim.Context.Stage.Before.Variant);
            }
            // The run as it was before there were difficulties.
            Assert.IsTrue(hashes.Contains(RogueliteTests.Play(RogueliteTests.Street(1, true, true, RunCarry.Begin(9)), twoMinutes)));
        }

        [Test]
        public void RP06_TheNightGoesAlongFromStageToStage()
        {
            var variant = new RunVariant(RunVariant.Hard, NewPool);
            MatchFixture m = CardKit.Match(new MatchSetup { Seed = 1, Carry = RunCarry.Begin(7, variant) });
            Assert.AreEqual(0.5f, m.Sim.Config.Run.safeAmmoShare);
            Assert.AreEqual(new RunConfig().safeAmmoShare, m.Config.Run.safeAmmoShare, "The one he began with stays as it is.");
            RunCarry next = RunRules.Leave(m.Sim, m.Sim.Context.Stage.Before, m.Sim.Context.Cards, new UnityEngine.Bounds(UnityEngine.Vector3.zero, UnityEngine.Vector3.one * 100f));
            Assert.AreEqual((1, variant), ((int)next.Stage, next.Variant));
            Assert.AreEqual(variant, RunStage.Of(next).Variant);
        }

        [Test]
        public void RP12_ANewPlayerHasElevenCardsAndAlwaysThreeToChooseFrom()
        {
            CardConfig rules = new RunVariant(RunVariant.Normal, NewPool).Apply(AllCards(new MatchConfig())).Cards;
            CollectionAssert.AreEquivalent(new[] { CardId.C01, CardId.C04, CardId.C06, CardId.C07, CardId.C08, CardId.C12, CardId.C13, CardId.C15, CardId.D1, CardId.D2, CardId.D5 },
                rules.cards.Where(c => c.enabled).Select(c => c.id));
            for (ulong seed = 1; seed <= 1000; seed++)
            {
                uint owned = 0u;
                for (int turn = 0; turn < 4; turn++)
                {
                    CardOffer Checked(int reroll)
                    {
                        CardOffer offer = CardOffers.Personal(seed, (int)(seed % 6), turn, reroll, owned, rules);
                        var cards = new[] { offer.A, offer.B, offer.C };
                        CollectionAssert.DoesNotContain(cards, CardId.None);
                        Assert.AreEqual(3, cards.Distinct().Count());
                        CollectionAssert.IsEmpty(cards.Intersect(Locked.Concat(LockedLate)));
                        Assert.AreEqual(0u, CardOffers.Bits(offer) & owned);
                        return offer;
                    }
                    Checked(1);
                    owned |= CardKit.Bit(Checked(0)[(int)(seed + (ulong)turn) % 3]);
                }
                Assert.AreEqual(3, new[] { CardOffers.Team(seed, 0, 0u, rules).A, CardOffers.Team(seed, 0, 0u, rules).B, CardOffers.Team(seed, 0, 0u, rules).C }.Where(c => c != CardId.None).Distinct().Count());
            }
        }

        [Test]
        public void TheShortcutKeepsToTheCardsAndTheAmmunitionOfTheNight()
        {
            MatchConfig config = AllCards(new MatchConfig());
            for (ulong seed = 1; seed <= 30; seed++)
            {
                RunCarry carry = RunShortcut.To(seed, 3, WeaponId.Rifle, config, new RunVariant(RunVariant.Easy, NewPool));
                Assert.IsTrue(RunRules.IsValid(carry, config));
                foreach (CarriedSurvivor s in carry.Team)
                {
                    Assert.AreEqual(0u, s.Cards & ~NewPool);
                    Assert.AreEqual(config.Weapons[(int)s.Primary.Id].reserveMax, s.Primary.Reserve, "Full on an easy night.");
                }
            }
        }
    }
}
