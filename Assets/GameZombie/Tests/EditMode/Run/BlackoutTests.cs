using System.Collections.Generic;
using System.Linq;
using GameZombie.Host;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>The road "Cúp Điện" (04-game-design.md of the roguelite run, section 1.5).</summary>
    public class BlackoutTests
    {
        private static RoutePair PairOf(StagePlan plan) => new RoutePair(plan.First, plan.Second);
        private static int Dark(StagePlan plan) => plan.Mark == RouteMark.Blackout ? 1 : 0;

        /// <summary>The rules of a game that has every dark scene.</summary>
        private static MatchConfig Everywhere()
        {
            var config = new MatchConfig();
            config.Run.darkPairs = RunBlackout.All;
            return config;
        }

        private static RunCarry Way(RouteMark road, int stage = 1, ulong seed = 7) => RunShortcut.To(seed, stage, WeaponId.Rifle, Everywhere(), RunVariant.Usual, road);

        private static MatchFixture Match(RunCarry carry, bool realHorde = false) =>
            CardKit.Match(new MatchSetup { Seed = 1, Carry = carry }, realHorde, f =>
            {
                f.Config.Run.darkPairs = RunBlackout.All;
                RunVariantTests.AllCards(f.Config);
            });

        [Test]
        public void ItTakesOnlyAPlainRoadToAPlaceWithADarkScene()
        {
            RunConfig none = new RunConfig(), usual = new RunConfig { darkPairs = RunBlackout.All }, one = new RunConfig { darkPairs = 1, darkChance = 1f },
                always = new RunConfig { darkPairs = RunBlackout.All, darkChance = 1f };
            Assert.IsTrue(none.darkPairs == 0 && none.darkChance > 0f, "Without the scenes there is no such road, whatever the chance.");
            var seen = new HashSet<RoutePair>();
            int possible = 0, dark = 0, both = 0, onB = 0;
            for (ulong seed = 0; seed < 4000; seed++)
            for (int index = 1; index < 4; index++)
            {
                var choices = (byte)(seed % 4);
                (StagePlan a, StagePlan b) = RunPlanner.Offer(seed, index, choices, none);
                Assert.AreEqual(0, Dark(a) + Dark(b));
                (StagePlan darkA, StagePlan darkB) = RunPlanner.Offer(seed, index, choices, always);
                bool mayA = a.Mark < RouteMark.Rain && RunBlackout.Pairs.Contains(PairOf(a)), mayB = b.Mark < RouteMark.Rain && RunBlackout.Pairs.Contains(PairOf(b));
                Assert.AreEqual(index < 3 && (mayA || mayB) ? 1 : 0, Dark(darkA) + Dark(darkB), "One board at most, never into the last stage, seed " + seed);
                Assert.IsTrue(Dark(darkA) == 0 || mayA);
                Assert.IsTrue(Dark(darkB) == 0 || mayB);

                (StagePlan oneA, StagePlan oneB) = RunPlanner.Offer(seed, index, choices, one);
                Assert.IsTrue((Dark(oneA) == 0 || PairOf(oneA).Equals(RunBlackout.Pairs[0])) && (Dark(oneB) == 0 || PairOf(oneB).Equals(RunBlackout.Pairs[0])));

                if (index < 3 && (mayA || mayB))
                {
                    possible++;
                    (StagePlan nowA, StagePlan nowB) = RunPlanner.Offer(seed, index, choices, usual);
                    dark += Dark(nowA) + Dark(nowB);
                    seen.Add(PairOf(Dark(darkA) == 1 ? darkA : darkB));
                }
                if (index < 3 && mayA && mayB)
                {
                    both++;
                    onB += Dark(darkB);
                }
                if (Dark(darkA) == 1) darkA.Mark = a.Mark;
                if (Dark(darkB) == 1) darkB.Mark = b.Mark;
                Assert.AreEqual((a, b), (darkA, darkB), "the place, the doors, the seed, the rain and the jam stay");
            }
            Assert.Greater(possible, 3000, "Every second time or so.");
            Assert.AreEqual(usual.darkChance, dark / (float)possible, 0.03f);
            Assert.AreEqual(0.5f, onB / (float)both, 0.06f);
            CollectionAssert.AreEquivalent(RunBlackout.Pairs, seen, "A scene nobody ever sees.");
        }

        [Test]
        public void EveryDarkPairIsOneOfTheListAndHasASceneOfItsOwn()
        {
            CollectionAssert.IsSubsetOf(RunBlackout.Pairs, RunPairs.All);
            CollectionAssert.AllItemsAreUnique(RunBlackout.Pairs);
            foreach (RoutePair pair in RunBlackout.Pairs)
            {
                var plan = new StagePlan { Index = 1, First = pair.First, Second = pair.Second, Mark = RouteMark.Quiet };
                string usual = RunDirector.SceneFor(plan);
                plan.Mark = RouteMark.Blackout;
                Assert.AreEqual("Stage_" + pair, usual);
                Assert.AreEqual(usual + "_Dark", RunDirector.SceneFor(plan));
            }
            var errors = new List<string>();
            MatchConfig config = Everywhere();
            ConfigValidator.Validate(config, errors);
            CollectionAssert.IsEmpty(errors);
            config.Run.darkPairs = RunBlackout.All + 1;
            ConfigValidator.Validate(config, errors);
            Assert.IsTrue(errors.Any(e => e.Contains("darkPairs")));
        }

        [TestCase(RouteMark.Familiar, 20f, true)]
        [TestCase(RouteMark.Blackout, 20f, false)]
        [TestCase(RouteMark.Blackout, 13f, true)]
        public void TheDeadSeeLessFarInTheDark(RouteMark road, float distance, bool sees)
        {
            MatchFixture m = Match(Way(road), realHorde: true);
            int slot = m.Spawn(new Vector3(0f, 0f, -distance));
            m.Seconds(1f);
            Assert.AreEqual(sees, m.Z(slot).TargetSurvivorId >= 0);
            Assert.AreEqual(road == RouteMark.Blackout ? 15f : 25f, RunBlackout.SightRange(m.Sim));
        }

        /// <summary>And the lamp of C16 is seen from as far as ever: that is what it is for.</summary>
        [Test]
        public void TheDarkIsForEyesOnly()
        {
            MatchFixture m = Match(Way(RouteMark.Blackout), realHorde: true);
            int far = m.Spawn(new Vector3(0f, 0f, -36f), yaw: 180f);
            m.Sim.Noise.Emit(new NoiseEvent { Position = m.S(0).Position, Radius = m.Config.Weapons[(int)WeaponId.Rifle].noiseRadius, Kind = NoiseKind.Gunshot, SourceSurvivorId = 0 });
            m.Ticks(60);
            Assert.IsTrue(m.Z(far).Mode != ZombieMode.Wander && m.Z(far).Mode != ZombieMode.Idle);
            StageRules rules = m.Sim.Context.Stage;
            Assert.AreEqual((1f, 0, 1f, 1f, 1), (rules.HordeScale, rules.ExtraRerolls, rules.NoiseScale, rules.RainNoiseScale, rules.RareTeamTurns), "nothing else");
            m.Give(0, CardId.C16);
            m.Hold(0, CommandButtons.Aim);
            m.Ticks(2);
            Assert.AreEqual(m.Config.Cards.lampSeenRange, CardRules.SeenFrom(m.Sim, 0, RunBlackout.SightRange(m.Sim)));
        }

        // The reward ------------------------------------------------------------------------------------------------------

        private static bool IsBetter(CardId card, MatchConfig config) => config.Cards.Find(card).rarity != CardRarity.Common;

        [Test]
        public void TheNextCardOfTheTeamIsRareOrBetterAndOnlyThatOne()
        {
            bool common = false;
            for (ulong seed = 1; seed <= 25; seed++)
            {
                MatchFixture m = Match(Way(RouteMark.Blackout, seed: seed));
                uint before = m.TeamCards().Owned;
                m.OpenCabinet(0);
                m.Ticks(1);
                CardId[] offer = m.TeamCards().Offer.Cards().ToArray();
                Assert.Greater(offer.Length, 1);
                Assert.IsTrue(offer.All(card => IsBetter(card, m.Config) && (before & CardKit.Bit(card)) == 0u), "seed " + seed);
                m.Press(0, CardAction.Vote1);
                Assert.AreEqual(before | CardKit.Bit(offer[0]), m.TeamCards().Owned);

                m.OpenCabinet(1);
                m.Ticks(1);
                CardOffer next = m.TeamCards().Offer, usual = CardOffers.Team(m.Sim.Context.Stage.RunSeed, m.Sim.Context.Cards.TeamTurnsDone, m.TeamCards().Owned, m.Config.Cards);
                CollectionAssert.AreEqual(usual.Cards(), next.Cards(), "The one after it is like any other.");
                common |= next.Cards().Any(card => !IsBetter(card, m.Config));
            }
            Assert.IsTrue(common);
        }

        [Test]
        public void ThePromiseWaitsUntilItIsKept()
        {
            // No cabinet, and nobody voted before the door shut: the team takes it along.
            MatchFixture m = Match(Way(RouteMark.Blackout));
            m.Ticks(1);
            RunCarry next = RunRules.Leave(m.Sim, m.Sim.Context.Stage.Before, m.Sim.Context.Cards, new Bounds(Vector3.zero, Vector3.one * 100f));
            Assert.AreEqual((1, 0), ((int)next.RareTeamTurns, (int)next.TeamTurns));
            RunRules.Rest(next, m.Config);
            Assert.IsTrue(RunRules.IsValid(next, m.Config));
            m = Match(next);
            m.Ticks(1);
            Assert.IsTrue(m.TeamCards().Offer.Cards().Any() && m.TeamCards().Offer.Cards().All(card => IsBetter(card, m.Config)));
            next.RareTeamTurns = 200;
            Assert.IsFalse(RunRules.IsValid(next, m.Config), "Whatever a file says.");
        }

        [Test]
        public void WhenNothingBetterIsLeftTheOfferIsAUsualOne()
        {
            MatchConfig config = Everywhere();
            RunVariantTests.AllCards(config);
            CardId[] better = config.Cards.cards.Where(card => card.team && card.rarity != CardRarity.Common).Select(card => card.id).ToArray();
            uint all = better.Aggregate(0u, (bits, card) => bits | CardKit.Bit(card));
            for (int turn = 0; turn < 20; turn++)
            {
                CollectionAssert.AreEqual(new[] { better[1] }, CardOffers.Team(9, turn, all & ~CardKit.Bit(better[1]), config.Cards, rare: true).Cards(), "One is enough.");
                CollectionAssert.AreEqual(CardOffers.Team(9, turn, all, config.Cards).Cards(), CardOffers.Team(9, turn, all, config.Cards, rare: true).Cards());
            }
        }

        /// <summary>The team that nobody plays, and the one that is put together to try a later stage.</summary>
        [Test]
        public void BotsAndShortcutsGetItToo()
        {
            MatchFixture m = Match(Way(RouteMark.Blackout));
            m.Humans();
            uint before = m.TeamCards().Owned;
            m.OpenCabinet(0);
            m.Seconds(3f);
            uint taken = m.TeamCards().Owned & ~before;
            Assert.IsTrue(taken != 0u && m.Config.Cards.cards.Where(card => (taken & CardKit.Bit(card.id)) != 0u).All(card => card.rarity != CardRarity.Common));

            MatchConfig config = Everywhere();
            RunVariantTests.AllCards(config);
            int found = 0;
            for (ulong seed = 1; seed <= 400 && found < 20; seed++)
            {
                RunCarry carry = RunShortcut.To(seed, 2, WeaponId.Rifle, config, RunVariant.Usual);
                if (RunPlanner.Stage(carry.RunSeed, 1, carry.Choices, config.Run).Mark != RouteMark.Blackout) continue;
                found++;
                Assert.IsTrue(config.Cards.cards.Any(card => (carry.TeamCards & CardKit.Bit(card.id)) != 0u && card.rarity != CardRarity.Common), "seed " + seed);
                Assert.IsTrue(RunRules.IsValid(carry, config));
            }
            Assert.AreEqual(20, found);
        }
    }
}
