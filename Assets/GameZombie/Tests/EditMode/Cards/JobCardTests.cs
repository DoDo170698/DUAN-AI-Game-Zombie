using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>The card of a job: there from the first moment, whatever is locked, and never lost.</summary>
    public class JobCardTests
    {
        private static MatchFixture Jobs(MatchSetup setup = null, bool locked = false) => CardKit.Match(setup ?? new MatchSetup { Seed = 5 }, change: f =>
        {
            f.Config.Roguelite.jobs = true;
            if (locked) f.Config.Cards.cards = f.Config.Cards.cards.Select(card => new[] { CardId.C15, CardId.C06, CardId.C09 }.Contains(card.id) ? card.SwitchedOff() : card).ToArray();
        });

        private static MatchConfig On()
        {
            var config = new MatchConfig();
            config.Roguelite.jobs = true;
            return config;
        }

        [Test]
        public void EveryJobHasTwoCardsOfItsOwn()
        {
            MatchConfig config = On();
            var seen = new HashSet<CardId>();
            for (int id = 0; id < MatchSimulation.TeamSize; id++)
                foreach (bool second in new[] { false, true })
                {
                    CardId card = JobCards.Card(config, id, second);
                    Assert.IsFalse(config.Cards.Find(card).team);
                    Assert.IsTrue(seen.Add(card), card + " twice");
                }
            Assert.AreEqual((JobCards.Count, 12), (MatchSimulation.TeamSize, seen.Count));
            Assert.AreEqual((Job.Doctor, 2, CardId.C09, CardId.C10), (JobCards.Of(2), JobCards.SurvivorOf(Job.Doctor), JobCards.Card(config, 2), JobCards.Card(config, 2, true)));
            Assert.AreEqual(CardId.None, JobCards.Card(new MatchConfig(), 2), "Off until the config says so.");
            config.Roguelite.enabled = false;
            Assert.AreEqual(CardId.None, JobCards.Card(config, 2));
        }

        [Test]
        public void EverybodyStartsWithHisOwnAndHasNothingToPick([Values(false, true)] bool locked)
        {
            MatchFixture m = Jobs(locked: locked);
            m.Ticks(1);
            for (int id = 0; id < 6; id++)
                Assert.AreEqual((CardKit.Bit(JobCards.Card(m.Config, id)), 0, 0, 1), (m.Hand(id).Owned, (int)m.Hand(id).Turns, (int)m.Hand(id).Offer.Number, (int)m.Hand(id).RerollsLeft));
            Assert.AreEqual(0, m.Log.Count(e => e.Type == GameplayEventType.CardTaken || e.Type == GameplayEventType.CardTurnGranted));

            m.OpenCabinet(0);
            m.Ticks(1);
            for (int id = 0; id < 6; id++)
            {
                CollectionAssert.AreEqual(CardOffers.Personal(5, id, 1, 0, CardKit.Bit(JobCards.Card(m.Config, id)), m.Sim.Config.Cards).Cards(), m.Hand(id).Offer.Cards());
                CollectionAssert.DoesNotContain(m.Hand(id).Offer.Cards(), JobCards.Card(m.Config, id));
            }
        }

        [Test]
        public void OnlyTheTwoOfTheJobCanBeAskedFor()
        {
            var start = new StartCard[6];
            start[0].Card = CardId.C08;
            start[1].Card = CardId.C08;
            start[2].Card = CardId.D1;
            start[3].Card = (CardId)99;
            start[4].Card = CardId.C03;
            MatchFixture m = Jobs(new MatchSetup { Seed = 5, StartCards = start });
            CollectionAssert.AreEqual(new[] { CardId.C08, CardId.C06, CardId.C09, CardId.C12, CardId.C03, CardId.C13 }.Select(CardKit.Bit), Enumerable.Range(0, 6).Select(id => m.Hand(id).Owned));
        }

        [Test]
        public void DyingCostsTheNewestCardAndNeverTheOneOfTheJob()
        {
            MatchFixture m = Jobs();
            CardId job = JobCards.Card(m.Config, 0);
            Assert.AreEqual(CardId.None, m.Sim.Context.Cards.LoseNewest(0));
            m.OpenCabinet(0);
            m.Ticks(1);
            CardId taken = m.Hand(0).Offer.A;
            m.Press(0, CardAction.Take1);
            Assert.AreEqual(taken, m.Sim.Context.Cards.LoseNewest(0));
            Assert.AreEqual(CardKit.Bit(job), m.Hand(0).Owned);

            // The same between two stages, for somebody who has nothing else.
            var carry = new RunCarry { RunSeed = 7, Stage = 1, Team = RunCarryTests.Fresh() };
            m.Sim.Context.Cards.Pack(0, ref carry.Team[0]);
            carry.Team[0].Dead = true;
            RunRules.Rest(carry, m.Config);
            Assert.AreEqual((CardKit.Bit(job), CardId.None, 2), (carry.Team[0].Cards, carry.Team[0].Newest, (int)carry.Team[0].TurnsDone));
        }

        [Test]
        public void WhoTakesOverABodyFindsTheCardsOfItsJob()
        {
            MatchFixture m = Jobs();
            m.Ticks(60);
            m.Sim.SetBrain(4, new ScriptedBrain { Human = true });
            m.Ticks(60);
            Assert.IsTrue(m.Sim.Survivor(4).IsHuman);
            Assert.AreEqual(CardKit.Bit(CardId.C01), m.Hand(4).Owned);
        }

        [Test]
        public void ALaterStageKeepsWhatWasBroughtAlong()
        {
            var config = On();
            RunCarry carry = RunShortcut.To(7, 3, WeaponId.Rifle, config, RunVariant.Usual);
            Assert.IsTrue(RunRules.IsValid(carry, config));
            for (int id = 0; id < 6; id++)
            {
                Assert.AreNotEqual(0u, carry.Team[id].Cards & CardKit.Bit(JobCards.Card(config, id)));
                Assert.AreEqual(4, carry.Team[id].TurnsDone);
            }
            var start = new StartCard[6];
            start[0].Card = CardId.C08;
            MatchFixture m = Jobs(new MatchSetup { Seed = 1, Carry = carry, StartCards = start });
            for (int id = 0; id < 6; id++) Assert.AreEqual(carry.Team[id].Cards, m.Hand(id).Owned);
        }

        [Test]
        public void TheRunKnowsWhoThePlayerIs()
        {
            MatchConfig config = On();
            RunCarry carry = RunCarry.Begin(7, RunVariant.Usual, 4);
            Assert.AreEqual(4, carry.Player);
            MatchFixture m = Jobs(new MatchSetup { Carry = carry, HumanSurvivorId = 4 });
            m.Ticks(1);
            RunCarry next = RunRules.Leave(m.Sim, carry, m.Sim.Context.Cards, new Bounds());
            Assert.AreEqual(4, next.Player);
            next = RunShortcut.To(7, 1, WeaponId.Rifle, config, RunVariant.Usual);
            next.Player = 5;
            Assert.IsTrue(RunRules.IsValid(next, config));
            next.Player = 6;
            Assert.IsFalse(RunRules.IsValid(next, config));
        }

        [Test]
        public void EveryDayHasOneJobAndAllOfThemComeUp()
        {
            var jobs = new Dictionary<Job, int>();
            for (int day = 1; day <= 28; day++)
                for (int month = 1; month <= 12; month++)
                {
                    ulong seed = DailyRun.SeedOf(20270000 + month * 100 + day, RunContent.Version);
                    Assert.AreEqual(DailyRun.JobOf(seed), DailyRun.JobOf(seed));
                    jobs[DailyRun.JobOf(seed)] = jobs.TryGetValue(DailyRun.JobOf(seed), out int before) ? before + 1 : 1;
                }
            Assert.AreEqual(6, jobs.Count);
            Assert.IsFalse(jobs.ContainsKey(Job.None));
            Assert.Greater(jobs.Values.Min(), 30, "Out of 336 days.");
        }

        [Test]
        public void TwoNightsInARowDoNotDealTheSameCards()
        {
            MatchConfig config = On();
            ulong seed = 0ul, last = 0ul;
            for (int i = 0; i < 40; i++)
            {
                ulong next = RunVariety.NextSeed(1000ul, seed, last, 2, config);
                Assert.IsTrue(next != seed && next != last);
                (last, seed) = (seed, next);
            }
        }
    }
}
