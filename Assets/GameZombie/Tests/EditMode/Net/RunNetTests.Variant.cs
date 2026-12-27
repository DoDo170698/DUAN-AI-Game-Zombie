using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Net;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>RP-05 and RP-14: everybody in a room plays the night and the cards of the host.</summary>
    public partial class RunNetTests
    {
        private static void AssertSameRules(Party party, Guest guest)
        {
            Assert.AreEqual(ClientState.Playing, guest.Net.State);
            Assert.AreEqual(ConfigHash.Of(((IMatchView)party.Sim).Config, null), ConfigHash.Of(guest.View.Config, null));
            Assert.AreEqual(party.Host.State.Run, guest.Room.Room.Run);
        }

        [Test]
        public void RP05_GuestsUseTheNumbersOfTheHostAlsoThoseWhoComeLater([Values(0, 2)] int difficulty)
        {
            var party = new Party();
            RunVariantTests.AllCards(party.Config);
            ulong original = ConfigHash.Of(party.Config, null);
            var variant = new RunVariant((byte)difficulty, RunVariantTests.NewPool);
            Guest first = party.Enter("Mai");
            party.Until(() => party.Host.State.People == 2, 3f);
            party.Start(RunCarry.Begin(7, variant));
            party.Until(() => party.AllSee(view => true), 5f);
            party.Run(2f);
            Guest late = party.Enter("Sơn");
            party.Until(() => party.AllSee(view => true), 5f);
            party.Run(1f);
            foreach (Guest guest in new[] { first, late })
            {
                AssertSameRules(party, guest);
                Assert.AreEqual(variant, guest.Room.Room.Run.Variant);
                Assert.AreEqual(((IMatchView)party.Sim).Config.Roguelite.spawnMultiplier, guest.View.Config.Roguelite.spawnMultiplier);
            }
            Assert.AreNotEqual(original, ConfigHash.Of(first.View.Config, null));
            Assert.AreEqual(original, ConfigHash.Of(party.Config, null), "Every machine keeps the original for the next run.");
        }

        /// <summary>Whoever has asked for longer warnings on his own machine gets those of the host, and sees every blow when it comes.</summary>
        [Test]
        public void LongerWarningsAreForTheWholeRoom([Values(false, true)] bool longer)
        {
            var party = new Party();
            Guest guest = party.Enter("Mai");
            party.Until(() => party.Host.State.People == 2, 3f);
            party.Start(RunCarry.Begin(7, RunVariant.Usual.With(longer)));
            party.Until(() => party.AllSee(view => true), 5f);
            party.Run(1f);
            AssertSameRules(party, guest);
            Assert.AreEqual(party.Config.Specials.Guard.windupSeconds * (longer ? 1.5f : 1f), guest.View.Config.Specials.Guard.windupSeconds, 0.0001f);
        }

        /// <summary>The same machine with other numbers in its head would see another match than the host.</summary>
        [Test]
        public void RP05_AnotherNightThanThatOfTheHostIsRefused()
        {
            var party = new Party(0f, 0f);
            party.Enter("Mai", loadSeconds: 60f);
            party.Until(() => party.Host.State.People == 2, 3f);
            var hard = new RunVariant(RunVariant.Hard, RunVariant.EveryCard);
            party.Start(RunCarry.Begin(7, hard));
            party.Until(() => party.Sim != null, 5f);
            RunStage stage = party.Host.State.Run;
            (ClientState, RejectCode) Try(RunStage chosen)
            {
                LevelData level = NetFixture.CreateRogueStreet();
                Guest guest = party.Guests[0];
                var net = new NetClient(party.Config, level, (packet, length) => guest.Wire.Send(0, packet, length), guest.Room.Ticket, round: guest.Room.Room.Round, stage: chosen);
                guest.Room.Match = net;
                for (int i = 0; i < 60 && net.State == ClientState.Connecting; i++)
                {
                    party.Host.Update(Frame);
                    guest.Room.Update(Frame);
                    net.Update(Frame);
                }
                return (net.State, net.RejectCode);
            }
            var refused = (ClientState.Rejected, RejectCode.Config);
            Assert.AreEqual(refused, Try(new RunStage(stage.Seed, stage.Stage, stage.Choices)));
            Assert.AreEqual(refused, Try(new RunStage(stage.Seed, stage.Stage, stage.Choices, new RunVariant(RunVariant.Hard, RunVariantTests.NewPool))));
            Assert.AreEqual(ClientState.Playing, Try(stage).Item1);
        }

        [Test]
        public void RP14_AGuestWithEveryCardGetsThoseOfTheHostAndStillMeetsHisOwnChallenges()
        {
            var party = new Party();
            RunVariantTests.AllCards(party.Config);
            CardId[] locked = { CardId.C02, CardId.C03, CardId.C05, CardId.C14 };
            Guest guest = party.Enter("Mai");
            party.Until(() => party.Host.State.People == 2, 3f);
            party.Start(RunCarry.Begin(11, new RunVariant(RunVariant.Normal, RunVariantTests.NewPool)));
            party.Until(() => party.AllSee(view => true), 5f);
            for (int id = 0; id < 6; id++) party.Pinned[id] = new Vector3(id * 1.5f, 0f, 0f);
            int seat = guest.Net.SurvivorId;
            var counter = new ChallengeCounter(guest.View, guest.Net.BodyId);
            var seen = new HashSet<CardId>();
            int offers = 0;
            for (int turn = 0; turn < 4; turn++)
            {
                for (int id = 0; id < 6; id++)
                {
                    ref HandState hand = ref party.Sim.Context.Cards.HandOf(id);
                    if (hand.Turns == 0) party.Sim.Context.Cards.OpenCabinet(id, turn % 2);
                }
                party.Run(0.5f);
                CardOffer offer = guest.View.Cards.Hand(seat).Offer;
                Assert.AreEqual(party.Sim.Cards.Hand(seat).Offer.Number, offer.Number);
                if (offer.Number != 0) offers++;
                seen.UnionWith(offer.Cards());
                guest.Brain.Command = new SurvivorCommand { Card = CardAction.Take1, CardOffer = offer.Number };
                party.Run(0.3f);
                guest.Brain.Command = default;
                party.Run(0.2f);
            }
            Assert.GreaterOrEqual(offers, 2);
            CollectionAssert.IsEmpty(seen.Intersect(locked));
            Assert.AreEqual(0u, locked.Aggregate(0u, (bits, card) => bits | CardKit.Bit(card)) & guest.Room.Room.Run.Variant.CardPool);

            // His own shot, his own profile.
            IZombieHordeCombat horde = party.Sim.Context.Horde;
            int fed = 0;
            for (int kill = 0; kill < 3; kill++)
            {
                Assert.IsTrue(horde.TrySpawn(new SpawnRequest { Position = new Vector3(0f, 0f, 60f), ChaseSpeed = 4.4f, Kind = SpawnKind.Group, Variant = 1 }, out ZombieHandle zombie));
                party.Run(0.2f);
                party.Sim.Damage.DamageZombie(zombie, new DamageInfo
                {
                    Source = DamageSource.Survivor, SourceId = kill == 2 ? 0 : seat, Amount = 1000, Zone = HitZone.Head, Point = party.Sim.Context.Eye(kill == 2 ? 0 : seat) + Vector3.forward * 4f
                });
                party.Run(1f);
            }
            for (; fed < guest.Events.Count; fed++) counter.OnEvent(guest.Events[fed], seat);
            ChallengeProgress done = counter.Take();
            Assert.AreEqual((2, 2), (done.Headshots, done.CloseKills));
        }

        /// <summary>The lobby says what is played next before anybody is ready for it.</summary>
        [Test]
        public void TheChoiceOfTheHostReachesEveryLobby()
        {
            var party = new Party(0.05f, 0.1f);
            Guest guest = party.Enter("Mai"), other = party.Enter("Sơn");
            party.Until(() => party.Guests.All(g => g.Room.State == RoomClientState.Inside), 5f);
            Assert.AreEqual((false, RunVariant.Usual), (guest.Room.Room.NextIsRun, guest.Room.Room.Next));
            guest.Room.Ready = true;
            party.Until(() => party.Host.State.Seats[guest.Room.Seat].Ready, 3f);

            var before = new RoomState();
            var news = new List<RoomNews>();
            int[] Difficulties(RoomState now, int seat)
            {
                RoomNews.Compare(before, now, seat, news);
                return news.Where(n => n.Kind == RoomNewsKind.Difficulty).Select(n => (int)n.Difficulty).ToArray();
            }
            before.CopyFrom(guest.Room.Room);
            var hard = new RunVariant(RunVariant.Hard, RunVariantTests.NewPool);
            party.Host.SetNext(true, hard);
            party.Until(() => party.Guests.All(g => g.Room.Room.NextIsRun), 3f);
            Assert.IsTrue(party.Guests.All(g => g.Room.Room.Next.Equals(hard)));
            Assert.IsTrue(party.Host.State.Seats[guest.Room.Seat].Ready, "Whoever is ready stays ready.");
            CollectionAssert.AreEqual(new[] { 2 }, Difficulties(guest.Room.Room, guest.Room.Seat));
            CollectionAssert.IsEmpty(Difficulties(party.Host.State, party.Host.State.HostSeat), "He knows.");

            // Another card is no news, another night is.
            before.CopyFrom(guest.Room.Room);
            party.Host.SetNext(true, new RunVariant(RunVariant.Hard, RunVariant.EveryCard));
            party.Until(() => guest.Room.Room.Next.CardPool == RunVariant.EveryCard, 3f);
            CollectionAssert.IsEmpty(Difficulties(guest.Room.Room, guest.Room.Seat));
            party.Host.SetNext(true, new RunVariant(RunVariant.Easy, RunVariant.EveryCard));
            party.Until(() => guest.Room.Room.Next.Difficulty == RunVariant.Easy, 3f);
            CollectionAssert.AreEqual(new[] { 0 }, Difficulties(guest.Room.Room, guest.Room.Seat));
            before.CopyFrom(guest.Room.Room);
            party.Host.SetNext(false, RunVariant.Usual);
            party.Until(() => !other.Room.Room.NextIsRun && !guest.Room.Room.NextIsRun, 3f);
            CollectionAssert.IsEmpty(Difficulties(guest.Room.Room, guest.Room.Seat));

            // Longer warnings stand in every lobby, also before a match that is no run.
            Assert.IsFalse(guest.Room.Room.Next.LongWarnings);
            party.Host.SetNext(false, RunVariant.Usual.With(true));
            party.Until(() => party.Guests.All(g => g.Room.Room.Next.LongWarnings), 3f);
            CollectionAssert.IsEmpty(Difficulties(guest.Room.Room, guest.Room.Seat), "They are no part of the difficulty.");
        }
    }
}
