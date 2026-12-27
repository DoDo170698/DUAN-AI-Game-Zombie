using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>RP-13: what opens the cards nobody has at the start, and whose deeds count for it (07-ly-do-quay-lai.md, section 3).</summary>
    public class CardUnlockTests
    {
        private static readonly (CardId Card, ChallengeKind Kind, int Count)[] Table =
        {
            (CardId.C03, ChallengeKind.Helmets, 5), (CardId.C02, ChallengeKind.Speakers, 3), (CardId.C14, ChallengeKind.Headshots, 120), (CardId.C05, ChallengeKind.CloseKills, 150),
            (CardId.D3, ChallengeKind.Gates, 8), (CardId.D4, ChallengeKind.Specials, 12), (CardId.D6, ChallengeKind.Speakers, 5), (CardId.D7, ChallengeKind.Finds, 30), (CardId.D8, ChallengeKind.Stands, 6)
        };

        /// <summary>The personal cards of 5.4.</summary>
        private static readonly (CardId Card, ChallengeKind Kind, int Count)[] Late =
        {
            (CardId.C09, ChallengeKind.Revives, 10), (CardId.C10, ChallengeKind.HurtKills, 40), (CardId.C11, ChallengeKind.DownedKills, 10), (CardId.C16, ChallengeKind.WatchSeconds, 60)
        };

        private static ChallengeProgress Done(ChallengeKind kind, int count)
        {
            var done = new ChallengeProgress();
            switch (kind)
            {
                case ChallengeKind.Revives: done.Revives = count; break;
                case ChallengeKind.HurtKills: done.HurtKills = count; break;
                case ChallengeKind.DownedKills: done.DownedKills = count; break;
                case ChallengeKind.WatchSeconds: done.WatchSeconds = count; break;
                case ChallengeKind.Helmets: done.Helmets = count; break;
                case ChallengeKind.Speakers: done.Speakers = count; break;
                case ChallengeKind.Headshots: done.Headshots = count; break;
                case ChallengeKind.Gates: done.Gates = count; break;
                case ChallengeKind.Specials: done.Specials = count; break;
                case ChallengeKind.Finds: done.Finds = count; break;
                case ChallengeKind.Stands: done.Stands = count; break;
                default: done.CloseKills = count; break;
            }
            return done;
        }

        [Test]
        public void RP13_OneLessIsNotEnough()
        {
            CardConfig config = RunVariantTests.AllCards(new MatchConfig()).Cards;
            Assert.AreEqual(Table.Length + Late.Length, config.unlocks.Count);
            var all = new ChallengeProgress();
            foreach ((CardId card, ChallengeKind kind, int count) in Table.Concat(Late))
            {
                CardUnlock unlock = CardUnlocks.Of(card, config);
                Assert.AreEqual((kind, count), (unlock.challenge, unlock.count));
                Assert.IsFalse(CardUnlocks.IsOpen(card, config, Done(kind, count - 1)));
                // One kind of deed may open one card after the other.
                uint sooner = Table.Where(row => row.Kind == kind && row.Count < count).Aggregate(RunVariantTests.NewPool, (bits, row) => bits | CardKit.Bit(row.Card));
                Assert.AreEqual(sooner, CardUnlocks.PoolOf(config, Done(kind, count - 1)));
                Assert.IsTrue(CardUnlocks.IsOpen(card, config, Done(kind, count)));
                Assert.AreEqual(sooner | CardKit.Bit(card), CardUnlocks.PoolOf(config, Done(kind, count)), card.ToString());
                all += Done(kind, count + 7);
            }
            Assert.AreEqual(config.cards.Aggregate(0u, (bits, card) => bits | CardKit.Bit(card.id)), CardUnlocks.PoolOf(config, all));
            config.Find(CardId.C05).enabled = false;
            Assert.AreEqual(0u, CardUnlocks.PoolOf(config, all) & CardKit.Bit(CardId.C05), "What the game has switched off nobody has.");
        }

        [Test]
        public void ProgressNeverRunsOver()
        {
            ChallengeProgress sum = Done(ChallengeKind.Headshots, int.MaxValue - 1) + Done(ChallengeKind.Headshots, 5);
            Assert.AreEqual((int.MaxValue, 0), (sum.Headshots, sum.Helmets));
            Assert.IsTrue(default(ChallengeProgress).IsNothing && !sum.IsNothing);
        }

        [Test]
        public void AChallengeNamesACardOnce()
        {
            string Errors(System.Action<CardConfig> change)
            {
                var config = new MatchConfig();
                change(config.Cards);
                var errors = new List<string>();
                ConfigValidator.Validate(config, errors);
                return string.Join("\n", errors);
            }
            Assert.AreEqual("", Errors(cards => { }));
            StringAssert.Contains("unlocks", Errors(cards => cards.unlocks = new[] { new CardUnlock { card = CardId.C02 }, new CardUnlock { card = CardId.C02 } }));
            StringAssert.Contains("unlocks", Errors(cards => cards.unlocks = cards.cards.Where(card => card.team).Skip(2).Select(card => new CardUnlock { card = card.id }).ToArray()));
            Assert.AreEqual("", Errors(cards => cards.unlocks = new[] { new CardUnlock { card = CardId.D8 } }));
            StringAssert.Contains("unlocks", Errors(cards => cards.unlocks = new[] { new CardUnlock { card = CardId.C02, count = 0 } }));
        }

        // Whose deeds ---------------------------------------------------------------------------------------------------

        /// <summary>A stage of a run on an endless floor, and somebody who counts for the player in seat 0.</summary>
        private sealed class Counting
        {
            public readonly MatchFixture M = new MatchFixture(new MatchSetup { Seed = 1, Carry = RunCarry.Begin(7) }, true, m =>
            {
                m.Level.Gates = new GateDef[0];
                m.Level.RegionAnchors = new[] { new Vector3(0f, 0f, 5f) };
            });
            private readonly ChallengeCounter _counter;
            private int _fed;

            public Counting() => _counter = new ChallengeCounter(M.Sim, 0);

            public int Body => _counter.Body;
            /// <summary>What happens now never reaches him, as while his line is broken.</summary>
            public bool Deaf { get; set; }

            public void Ticks(int count)
            {
                for (int i = 0; i < count; i++)
                {
                    M.Ticks(1);
                    for (; _fed < M.Log.Count; _fed++) if (!Deaf) _counter.OnEvent(M.Log[_fed], 0);
                }
            }

            public void Give(int id, bool toPlayer) => M.Sim.SetBrain(id, new ScriptedBrain { Human = toPlayer });

            /// <summary>A zombie dies by the hand of a survivor, this far from his eyes.</summary>
            public void Kill(int by, float distance, HitZone zone = HitZone.Body)
            {
                int slot = M.Spawn(new Vector3(0f, 0f, 60f));
                Assert.AreEqual(DamageResult.Killed, M.Sim.Damage.DamageZombie(M.Handle(slot), new DamageInfo
                {
                    Source = DamageSource.Survivor, SourceId = by, Amount = 1000, Zone = zone, Point = M.Sim.Context.Eye(by) + Vector3.forward * distance
                }));
                Ticks(1);
            }

            public void AddStats(int id, int helmets, int speakers)
            {
                M.Sim.Context.Survivors[id].Stats.HelmetsKnocked += helmets;
                M.Sim.Context.Survivors[id].Stats.SpeakersBroken += speakers;
            }

            public ChallengeProgress TakeAll() => _counter.Take();

            public (int Helmets, int Speakers, int Headshots, int CloseKills) Take()
            {
                ChallengeProgress done = _counter.Take();
                return (done.Helmets, done.Speakers, done.Headshots, done.CloseKills);
            }
        }

        [Test]
        public void AKillCountsAsCloseBelowEightMetres()
        {
            var c = new Counting();
            c.Ticks(2);
            c.Kill(0, 7.9f);
            c.Kill(0, 8.1f, HitZone.Head);
            c.Kill(1, 3f, HitZone.Head);
            c.AddStats(0, 1, 2);
            c.AddStats(1, 5, 5);
            Assert.AreEqual((1, 2, 1, 1), c.Take());
            Assert.AreEqual((0, 0, 0, 0), c.Take(), "Everything counts once.");
        }

        [Test]
        public void HelpKillsNearDeathAndSecondsOfWatchingCount()
        {
            var c = new Counting();
            c.Ticks(2);
            ref SurvivorState s = ref c.M.Sim.Context.Survivors[0];
            s.Health = 30;
            c.Kill(0, 20f);
            s.Health = 29;
            c.Kill(0, 20f);
            c.Kill(1, 20f);
            s.Stats.RevivesDone += 2;
            s.Stats.WatchTicks += 150;
            ChallengeProgress done = c.TakeAll();
            Assert.AreEqual((2, 1, 0, 2), (done.Revives, done.HurtKills, done.DownedKills, done.WatchSeconds));
            c.M.Down(0);
            c.Kill(0, 20f);
            s.Stats.WatchTicks += 30;
            done = c.TakeAll();
            Assert.AreEqual((0, 0, 1, 1), (done.Revives, done.HurtKills, done.DownedKills, done.WatchSeconds), "On the ground it is the other challenge, and half a second is not lost.");
            Assert.IsTrue(c.TakeAll().IsNothing);
        }

        /// <summary>"With your team": somebody who never gets to the switch first still learns the card.</summary>
        [Test]
        public void AGateCountsForTheWholeTeam()
        {
            var c = new Counting();
            c.Ticks(2);
            var counter = new ChallengeCounter(c.M.Sim, 0);
            c.Ticks(2);
            uint now = c.M.Sim.Match.Tick;
            foreach ((GameplayEventType type, int actor) in new[] { (GameplayEventType.GateActivated, 1), (GameplayEventType.StageHoldStarted, 4), (GameplayEventType.GateActivated, 0), (GameplayEventType.PickupTaken, 1) })
                counter.OnEvent(new GameplayEvent { Type = type, ActorId = actor, Tick = now }, 0);
            ChallengeProgress done = counter.Take();
            Assert.AreEqual((3, 0), (done.Gates, done.Finds));
        }

        /// <summary>He dies, goes on in the body of a bot, dies again and gets his own back.</summary>
        [Test]
        public void RP13_WhatABotDoesInTheSameBodyIsNotHis()
        {
            var c = new Counting();
            c.Ticks(2);
            c.Kill(0, 5f);
            for (int id = 1; id < 6; id++)
            {
                c.Kill(id, 5f, HitZone.Head);
                c.AddStats(id, 4, 2);
            }
            c.M.Kill(0);
            c.Ticks(15 * SimTime.TicksPerSecond + 5);
            int body = c.M.Sim.Stage.TakeBody(0);
            Assert.Greater(body, 0);
            c.Ticks(2);
            Assert.AreEqual((0, 0, 0, 1), c.Take(), "Only his own kill, nothing of what the bot had done.");

            c.Kill(body, 5f, HitZone.Head);
            c.Kill(body, 20f, HitZone.Head);
            c.AddStats(body, 1, 1);
            for (int id = 1; id < 6; id++) if (id != body) c.Kill(id, 5f, HitZone.Head);
            Assert.AreEqual((1, 1, 2, 1), c.Take());

            c.AddStats(body, 0, 1);
            c.Kill(body, 5f, HitZone.Head);
            c.M.Sim.Stage.Vacate(body);
            c.Ticks(2);
            c.Kill(body, 5f, HitZone.Head);
            c.AddStats(body, 3, 3);
            Assert.AreEqual((0, 1, 1, 1), c.Take(), "Up to the moment he left it.");
        }

        /// <summary>He does nothing for long or his line breaks, and a bot plays for him until he is back.</summary>
        [Test]
        public void WhatABotDoesWhileHeIsAwayIsNotHis([Values(false, true)] bool lineBroken)
        {
            var c = new Counting();
            c.Ticks(2);
            c.AddStats(0, 1, 0);
            c.Kill(0, 5f, HitZone.Head);

            c.Deaf = lineBroken;
            c.Give(0, toPlayer: false);
            c.Ticks(2);
            c.Kill(0, 5f, HitZone.Head);
            c.AddStats(0, 3, 3);
            c.Ticks(2);
            c.Deaf = false;
            // The first he hears of it again is what the bot does.
            c.Kill(0, 5f, HitZone.Head);
            Assert.AreEqual(lineBroken ? 0 : -1, c.Body);
            c.Give(0, toPlayer: true);
            c.Ticks(2);

            Assert.AreEqual(0, c.Body);
            c.Kill(0, 5f, HitZone.Head);
            c.Kill(0, 20f, HitZone.Head);
            c.AddStats(0, 0, 1);
            Assert.AreEqual((1, 1, 3, 2), c.Take());
        }

        /// <summary>A player who has died goes on in the body of the one who is away, until that one is back.</summary>
        [Test]
        public void AnotherPlayerInHisBodyIsNotHim()
        {
            var c = new Counting();
            c.Give(2, toPlayer: true);
            foreach (int id in new[] { 1, 3, 4, 5 }) c.M.Kill(id);
            c.Give(0, toPlayer: false);
            c.Ticks(2);
            c.M.Kill(2);
            c.Ticks(15 * SimTime.TicksPerSecond + 5);
            Assert.AreEqual(0, c.M.Sim.Stage.TakeBody(2), "Only his is left.");
            c.Ticks(2);
            Assert.AreEqual(-1, c.Body);
            c.Kill(0, 5f, HitZone.Head);
            Assert.AreEqual((0, 0, 0, 0), c.Take());

            c.Give(0, toPlayer: true);
            c.Ticks(2);
            c.Kill(0, 5f, HitZone.Head);
            Assert.AreEqual((0, 0, 1, 1), c.Take());
        }

        /// <summary>The picture a guest has of himself is newer than the one of the others, and sometimes he gets that one.</summary>
        [Test]
        public void AnOlderPictureLetsNothingCountTwice()
        {
            var c = new Counting();
            c.Ticks(2);
            c.AddStats(0, 2, 0);
            Assert.AreEqual((2, 0, 0, 0), c.Take());
            c.AddStats(0, -1, 0);
            Assert.AreEqual((0, 0, 0, 0), c.Take());
            c.AddStats(0, 2, 0);
            Assert.AreEqual((1, 0, 0, 0), c.Take());
        }

        [Test]
        public void AStageBeginsWithoutTheNumbersOfTheOnesBefore()
        {
            RunCarry carry = RunCarry.Begin(7);
            carry.Team = RunCarryTests.Fresh();
            carry.Stage = 1;
            carry.Team[0].Stats.Headshots = 80;
            carry.Team[0].Stats.HelmetsKnocked = 9;
            var m = new MatchFixture(new MatchSetup { Seed = 1, Carry = carry }, true);
            var counter = new ChallengeCounter(m.Sim, 0);
            Assert.AreEqual(80, m.S(0).Stats.Headshots);
            m.Ticks(5);
            Assert.IsTrue(counter.Take().IsNothing);
        }
    }
}
