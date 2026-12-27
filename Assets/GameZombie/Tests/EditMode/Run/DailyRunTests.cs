using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;

namespace GameZombie.Tests
{
    /// <summary>RP-07, RP-08 and RP-10: the run of a day and its points (07-ly-do-quay-lai.md, section 2).</summary>
    public class DailyRunTests
    {
        [Test]
        public void RP07_TheSeedOfADayIsTheSameEverywhere()
        {
            Assert.AreEqual(0x36627a8ab383e570ul, DailyRun.SeedOf(20261227, 1));
            Assert.AreEqual(0xd860538a7ea0f07dul, DailyRun.SeedOf(20261228, 1));
            Assert.AreNotEqual(DailyRun.SeedOf(20261227, 1), DailyRun.SeedOf(20261227, 2));
        }

        [Test]
        public void RP07_TheDayChangesAtMidnightInVietNam()
        {
            var last = new DateTime(2026, 12, 27, 16, 59, 59, DateTimeKind.Utc);
            Assert.AreEqual((20261227, 20261228), (DailyRun.DayOf(last), DailyRun.DayOf(last.AddSeconds(1))));
            Assert.AreEqual((TimeSpan.FromSeconds(1), TimeSpan.FromDays(1)), (DailyRun.LeftOf(last), DailyRun.LeftOf(last.AddSeconds(1))));
            Assert.AreEqual(20270101, DailyRun.DayOf(new DateTime(2026, 12, 31, 17, 0, 0, DateTimeKind.Utc)));
            Assert.IsTrue(DailyRun.TryDate(20261227, out DateTime date));
            Assert.AreEqual(new DateTime(2026, 12, 27), date);
            foreach (int none in new[] { 0, -5, 20261327, 20260230, 99999999, int.MaxValue }) Assert.IsFalse(DailyRun.TryDate(none, out _), none.ToString());
        }

        /// <summary>What two players have unlocked must not matter: the variant of the day is no question to a profile.</summary>
        [Test]
        public void RP08_TwoPlayersGetTheSameRun()
        {
            MatchConfig original = RunVariantTests.AllCards(new MatchConfig()), rules = DailyRun.Variant.Apply(original);
            Assert.AreEqual(original.Cards.cards.Count, rules.Cards.cards.Count(c => c.enabled));
            for (int day = 20261201; day <= 20261231; day++)
            {
                List<string> Play()
                {
                    var seen = new List<string>();
                    RunCarry carry = RunCarry.Begin(DailyRun.SeedOf(day, RunContent.Version), DailyRun.Variant);
                    uint owned = 0u, team = 0u;
                    for (byte stage = 0; stage < 4; stage++)
                    {
                        byte choices = (byte)((day >> stage & 1) << stage);
                        carry.Stage = stage;
                        StagePlan plan = RunStage.Of(carry).Plan(rules.Run);
                        SpecialPlan specials = SpecialPlan.Choose(plan.Seed, rules, plan);
                        CardOffer mine = CardOffers.Personal(carry.RunSeed, 0, stage, 0, owned, rules.Cards), ours = CardOffers.Team(carry.RunSeed, stage, team, rules.Cards);
                        seen.Add(string.Join(" ", plan.First, plan.Second, plan.Mark, plan.Doors, plan.Seed, specials.Helmets, specials.Speakers, specials.Mannequins, specials.Guards, specials.Cables, specials.Porters,
                            mine.A, mine.B, mine.C, ours.A, ours.B, ours.C));
                        owned |= CardKit.Bit(mine.B);
                        team |= CardKit.Bit(ours.A);
                        if (stage < 3) carry.Choices |= choices;
                    }
                    return seen;
                }
                CollectionAssert.AreEqual(Play(), Play());
            }
            Assert.AreEqual(DailyRun.Variant, RunVariant.Usual);
        }

        [Test]
        public void RP10_ThePointsOfTheTwoExamples()
        {
            var won = new RunScore(4, true, 5, 6, 1590.4, 8);
            Assert.AreEqual((4000, 1000, 300, 418, 400, 5318), (won.Stages, won.Escaped, won.Countered, won.Seconds, won.Downs, won.Total));
            Assert.AreEqual(850, new RunScore(1, false, 0, 0, 500.0, 3).Total);
        }

        [Test]
        public void PointsNeverFallBelowZeroAndOnlyARescueCountsTimeAndPlaces()
        {
            Assert.AreEqual(0, new RunScore(0, false, 0, 0, 100.0, 9).Total);
            var lost = new RunScore(3, false, 6, 2, 900.0, 1);
            Assert.AreEqual((0, 0, 3050), (lost.Escaped, lost.Seconds, lost.Total));
            Assert.AreEqual(0, new RunScore(4, true, 0, 0, 1800.5, 0).Seconds);
            Assert.AreEqual(0, new RunScore(4, true, 0, 0, 1799.5, 0).Seconds, "Half a second is none.");
            Assert.AreEqual(2, new RunScore(4, true, 0, 0, 1799.0, 0).Seconds);
        }
    }
}
