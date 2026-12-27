using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Net;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>A player who touches nothing: a bot stands in, so that the others need not wait.</summary>
    public partial class RunNetTests
    {
        public enum Sign { Looks, Walks, Speaks, ReadsCards, HoldsCrouch }

        private static readonly Vector3 Street = new Vector3(0f, 0f, 100f);

        /// <summary>A room with the host, Mai in seat 1 and maybe more, in the first stage.</summary>
        /// <param name="rules">Changes numbers. A match keeps those it has begun with.</param>
        private static Party Playing(out Guest mai, string[] others = null, NetSettings settings = null, float delay = 0.05f, float loss = 0.02f, Action<MatchConfig> rules = null)
        {
            var party = new Party(delay, loss, settings);
            rules?.Invoke(party.Config);
            mai = party.Enter("Mai");
            foreach (string name in others ?? new string[0]) party.Enter(name);
            party.Until(() => party.Host.State.People == party.Guests.Count + 1, 3f);
            party.Start(RunCarry.Begin(7));
            party.Until(() => party.Guests.All(guest => guest.Net != null && guest.Net.Begun && party.Sim.Survivor(guest.Room.Seat).IsHuman), 5f);
            return party;
        }

        /// <summary>The host and everybody but this guest keep walking on the spot.</summary>
        private static Action Busy(Party party, params Guest[] still)
        {
            float t = 0f;
            return () =>
            {
                t += Frame;
                party.Me.Command.Yaw = 30f * Mathf.Sin(t);
                foreach (Guest guest in party.Guests) if (!still.Contains(guest)) guest.Brain.Command.Yaw = 30f * Mathf.Sin(t);
            };
        }

        private static RoomSeat SeatOf(Party party, Guest guest) => party.Host.State.Seats[guest.Room.Seat];

        [Test]
        public void WhoTouchesNothingIsToldAndThenABotStandsIn()
        {
            Party party = Playing(out Guest mai, new[] { "Vinh" });
            Guest vinh = party.Guests[1];
            Action busy = Busy(party, mai);
            for (int id = 0; id < 6; id++) party.Place(id, Street + Vector3.right * id * 2f);
            party.Run(1f, busy);
            mai.Brain.Command = new SurvivorCommand { Yaw = 77f, Buttons = CommandButtons.Jump };
            party.Run(0.5f, busy);
            mai.Brain.Command.Buttons = CommandButtons.None;
            uint pressed = party.Sim.Match.Tick;
            SurvivorState before = party.Sim.Survivor(1);
            uint cards = party.Sim.Cards.Hand(1).Owned;
            int turns = party.Sim.Cards.Hand(1).Turns;

            party.Until(() => SeatOf(party, mai).Leaving, 20f, busy);
            Assert.AreEqual(15.15f, (party.Sim.Match.Tick - pressed) * Frame, 0.15f, "Fifteen seconds and the way to the host.");
            Assert.AreEqual((SeatHolder.Person, true), (SeatOf(party, mai).Holder, party.Sim.Survivor(1).IsHuman), "Told, but still playing.");
            party.Run(1.2f, busy);
            Assert.IsTrue(vinh.Room.Room.Seats[1].Leaving && mai.Room.Room.Seats[1].Leaving, "She and the team see it.");
            Assert.IsFalse(party.Host.State.Seats[0].Leaving || party.Host.State.Seats[2].Leaving);

            var news = new List<RoomNews>();
            var known = new RoomState();
            known.CopyFrom(vinh.Room.Room);
            party.Until(() => !party.Sim.Survivor(1).IsHuman, 5f, busy);
            Assert.AreEqual(20.15f, (party.Sim.Match.Tick - pressed) * Frame, 0.15f);
            party.Run(1.2f, busy);
            RoomSeat seat = vinh.Room.Room.Seats[1];
            Assert.AreEqual((SeatHolder.Idle, "Mai", false, 3), (seat.Holder, seat.Name, seat.Leaving, party.Host.State.People), "Still her seat.");
            RoomNews.Compare(known, vinh.Room.Room, 2, news);
            Assert.AreEqual((RoomNewsKind.WentIdle, "Mai"), (news.Single().Kind, news.Single().Name));
            Assert.AreEqual((ClientState.Playing, 1, 1), (mai.Net.State, mai.Net.SurvivorId, mai.Net.BodyId));
            Assert.IsFalse(mai.Net.Prediction.Active, "She watches what the bot does.");
            Assert.AreEqual((before.Health, before.Medkits, before.Primary.Id, cards, turns), (party.Sim.Survivor(1).Health, party.Sim.Survivor(1).Medkits, party.Sim.Survivor(1).Primary.Id, party.Sim.Cards.Hand(1).Owned, (int)party.Sim.Cards.Hand(1).Turns), "The open turn is still hers.");
            Assert.Greater((party.Sim.Survivor(1).Position - before.Position).magnitude, 1f, "The bot goes on with the team.");

            party.Run(30f, busy);
            Assert.IsFalse(party.Sim.Survivor(1).IsHuman);
            known.CopyFrom(vinh.Room.Room);
            uint touched = party.Sim.Match.Tick;
            mai.Brain.Command = new SurvivorCommand { Buttons = CommandButtons.Present };
            party.Until(() => party.Sim.Survivor(1).IsHuman, 1f, busy);
            Assert.LessOrEqual(party.Sim.Match.Tick - touched, 6u, "The way to the host and one step.");
            party.Run(1.2f, busy);
            Assert.AreEqual((SeatHolder.Person, false), (vinh.Room.Room.Seats[1].Holder, vinh.Room.Room.Seats[1].Leaving));
            RoomNews.Compare(known, vinh.Room.Room, 2, news);
            Assert.AreEqual((RoomNewsKind.Returned, "Mai"), (news.Single().Kind, news.Single().Name));
            Assert.IsTrue(mai.Net.Prediction.Active);
        }

        /// <summary>What cards she takes is hers to decide, so the bot leaves them alone at first. It does not leave them for ever.</summary>
        [Test]
        public void TheCardsStayOpenForHerAWhile()
        {
            Party party = Playing(out Guest mai);
            Action busy = Busy(party, mai);
            for (int id = 0; id < 6; id++) party.Pinned[id] = Street + Vector3.right * 3f * id;
            Assert.Greater((int)party.Sim.Cards.Hand(1).Turns, 0, "Everybody begins with cards to pick.");
            party.Until(() => !party.Sim.Survivor(1).IsHuman, 21f, busy);
            uint left = party.Sim.Match.Tick;
            party.Until(() => party.Sim.Cards.Hand(2).Turns == 0, 15f, busy);
            Assert.Greater((int)party.Sim.Cards.Hand(1).Turns, 0, "The other bots have let the players choose first for long enough.");
            party.Until(() => party.Sim.Cards.Hand(1).Turns == 0, 40f, busy);
            Assert.AreEqual(party.Config.Roguelite.botPickMaxWait, (party.Sim.Match.Tick - left) * Frame, 1f);
            Assert.AreEqual(SeatHolder.Idle, SeatOf(party, mai).Holder);
        }

        [Test]
        public void AnySignOfThePlayerCountsButOnlyAKeyTakesTheSurvivorBack([Values(Sign.Looks, Sign.Walks, Sign.Speaks, Sign.ReadsCards, Sign.HoldsCrouch)] Sign sign)
        {
            Party party = Playing(out Guest mai);
            Action busy = Busy(party, mai);
            float t = 0f;
            void Give()
            {
                t += Frame;
                mai.Brain.Command = new SurvivorCommand
                {
                    Yaw = sign == Sign.Looks ? 10f + t % 1f : 10f, Move = sign == Sign.Walks ? new Vector2(0f, 0.2f) : Vector2.zero, Voice = (byte)(sign == Sign.Speaks && t % 10f < 0.5f ? 90 : 0),
                    Buttons = sign == Sign.ReadsCards ? CommandButtons.Present : sign == Sign.HoldsCrouch ? CommandButtons.Crouch : CommandButtons.None
                };
                busy();
            }
            bool everLeft = false;
            party.Run(40f, () =>
            {
                Give();
                everLeft |= SeatOf(party, mai).Leaving || !party.Sim.Survivor(1).IsHuman;
            });
            Assert.IsFalse(everLeft);
            mai.Brain.Command = new SurvivorCommand { Yaw = 10f };
            party.Until(() => SeatOf(party, mai).Holder == SeatHolder.Idle, 21f, busy);
            party.Run(1f, busy);
            party.Run(3f, Give);
            Assert.AreEqual(sign != Sign.Looks && sign != Sign.Speaks, party.Sim.Survivor(1).IsHuman);
        }

        [Test]
        public void AloneNobodyIsReplaced()
        {
            Party party = Playing(out Guest mai);
            // Mai keeps the host company for a while; then the host has been still for almost long enough and is alone.
            party.Run(18f, () => mai.Brain.Command.Yaw = party.Sim.Match.Tick % 90);
            Assert.IsTrue(party.Host.State.Seats[0].Leaving);
            mai.Room.Dispose();
            party.Guests.Clear();
            party.Run(40f);
            Assert.AreEqual((SeatHolder.Person, false, true), (party.Host.State.Seats[0].Holder, party.Host.State.Seats[0].Leaving, party.Sim.Survivor(0).IsHuman));
        }

        [Test]
        public void TheHostIsReplacedLikeAnybodyElse()
        {
            Party party = Playing(out Guest mai);
            Action walks = () => mai.Brain.Command.Yaw = party.Sim.Match.Tick % 90;
            party.Until(() => party.Host.State.Seats[0].Holder == SeatHolder.Idle, 21f, walks);
            Assert.AreEqual((false, 0), (party.Sim.Survivor(0).IsHuman, party.Host.Match.OwnBody));
            party.Run(1.2f, walks);
            Assert.AreEqual((SeatHolder.Idle, "Lan", 2), (mai.Room.Room.Seats[0].Holder, mai.Room.Room.Seats[0].Name, mai.Room.Room.People));
            party.Me.Command.Yaw = 33f;
            party.Run(1f, walks);
            Assert.IsFalse(party.Sim.Survivor(0).IsHuman, "Somebody bumped into the table.");
            party.Me.Command.Buttons = CommandButtons.Present;
            uint touched = party.Sim.Match.Tick;
            party.Until(() => party.Sim.Survivor(0).IsHuman, 1f, walks);
            Assert.AreEqual(1u, party.Sim.Match.Tick - touched, "The host has no line to wait for.");
            party.Me.Command = new SurvivorCommand { Yaw = 33f, Move = new Vector2(0f, 1f) };
            Vector3 from = party.Sim.Survivor(0).Position;
            party.Run(1f, walks);
            Assert.Greater((party.Sim.Survivor(0).Position - from).magnitude, 2f);
        }

        /// <summary>What the testers found: one healthy player asleep in the street keeps five others at the door for ever.</summary>
        [Test]
        public void WhoSleepsInTheStreetIsBroughtInAndTheDoorCanShut()
        {
            Party party = Playing(out Guest mai);
            Action busy = Busy(party, mai);
            ToTheOpenDoor(party, busy);
            for (int id = 0; id < 6; id++) if (id != 1) party.Pinned[id] = Room + new Vector3((id % 3 - 1f) * 0.6f, 0f, 0.8f - 0.6f * (id / 3));
            party.Pinned.Remove(1);
            party.Place(1, Room - Vector3.forward * 18f);
            // The sleep of the way here does not count.
            mai.Brain.Command.Buttons = CommandButtons.Jump;
            party.Run(0.3f, busy);
            mai.Brain.Command.Buttons = CommandButtons.None;
            uint asleep = party.Sim.Match.Tick;
            party.Me.Command = Hold(InteractKind.CloseSafeDoor);
            party.Run(15f, busy);
            Assert.AreEqual((MatchPhase.Holdout, 2), (party.Sim.Match.Phase, (int)((IMatchView)party.Sim).Run.State.Outside), "Nobody shuts the door on her.");
            party.Until(() => ((IMatchView)party.Sim).Run.State.Outside == 0, 20f, busy);
            Console.WriteLine("inside " + (party.Sim.Match.Tick - asleep) * Frame + " s after the last key");
            Assert.IsFalse(party.Sim.Survivor(1).IsHuman);
            party.Me.Command.Buttons = CommandButtons.None;
            party.Run(0.1f, busy);
            party.Me.Command = Hold(InteractKind.CloseSafeDoor);
            party.Until(() => party.Sim.Match.Phase == MatchPhase.SafeRoom, 3f, busy);
            mai.Brain.Command.Buttons = CommandButtons.Present;
            party.Run(0.5f, busy);
            Assert.IsTrue(party.Sim.Survivor(1).IsHuman && RoomOf(party).Contains(party.Sim.Survivor(1).Position));
        }

        private static Bounds RoomOf(Party party) => party.Sim.Level.Exit.Room;

        /// <summary>The breaker is thrown and the time has passed. The guests do nothing for it.</summary>
        private static void ToTheOpenDoor(Party party, Action afterEach)
        {
            for (int id = 0; id < 6; id++) party.Pinned[id] = Radio + new Vector3(0.6f * (id % 3 - 1f), 0f, -0.3f - 0.6f * (id / 3));
            party.Run(0.5f, afterEach);
            float yaw = party.Me.Command.Yaw;
            party.Me.Command = Hold(InteractKind.HoldBreaker);
            party.Until(() => party.Sim.Match.Phase == MatchPhase.Holdout, 5f);
            party.Me.Command = new SurvivorCommand { Yaw = yaw };
            party.Until(() => RunRules.DoorIsOpen(party.Sim), 120f, afterEach);
        }

        /// <summary>The step in which the door shuts is also the one in which she is given up, one more, or one less.</summary>
        [Test]
        public void TheDoorMayShutInTheVeryStepInWhichSheGoes()
        {
            // Her last key needs that many steps to the host and through the queue there.
            const int way = 4;
            var together = new HashSet<int>();
            for (int shift = -2; shift <= 2; shift++)
            {
                Party party = Playing(out Guest mai, delay: 0f, loss: 0f);
                Action busy = Busy(party, mai);
                ToTheOpenDoor(party, busy);
                for (int id = 0; id < 6; id++) party.Pinned[id] = Room + new Vector3((id % 3 - 1f) * 0.6f, 0f, 0.8f - 0.6f * (id / 3));
                mai.Brain.Command.Buttons = CommandButtons.Jump;
                party.Run(0.3f, busy);
                mai.Brain.Command.Buttons = CommandButtons.None;
                int wait = new NetSettings().IdleTicks - (int)SimTime.ToTicks(party.Config.Run.doorHoldSeconds) + way + shift;
                party.Run(wait * Frame, busy);
                party.Me.Command = Hold(InteractKind.CloseSafeDoor);
                uint shut = 0u, gone = 0u;
                party.Until(() => shut != 0u && gone != 0u, 10f, () =>
                {
                    busy();
                    if (shut == 0u && party.Sim.Match.Phase == MatchPhase.SafeRoom) shut = party.Sim.Match.Tick;
                    if (gone == 0u && !party.Sim.Survivor(1).IsHuman) gone = party.Sim.Match.Tick;
                });
                together.Add((int)shut - (int)gone);
                party.Me.Command = default;
                party.Run(3f, busy);
                Assert.AreEqual((MatchPhase.SafeRoom, LifeState.Healthy, false), (party.Sim.Match.Phase, party.Sim.Survivor(1).Life, party.Sim.Survivor(1).IsHuman));
                mai.Brain.Command.Buttons = CommandButtons.Present;
                party.Run(0.3f, busy);
                Assert.AreEqual((true, SeatHolder.Person), (party.Sim.Survivor(1).IsHuman, SeatOf(party, mai).Holder));
            }
            CollectionAssert.IsSubsetOf(new[] { -1, 0, 1 }, together, "Before, in the same step and after.");
        }

        [Test]
        public void SheLiesOnTheGroundWhenSheIsGivenUpAndIsStillHelped()
        {
            Party party = Playing(out Guest mai);
            Action busy = Busy(party, mai);
            party.Run(18f, busy);
            for (int id = 0; id < 6; id++) party.Place(id, Street + new Vector3(id == 1 ? 0f : 12f + id, 0f, 0f));
            // Everybody is held back until the bot has her, or she would be up too soon.
            for (int id = 0; id < 6; id++) if (id != 1) party.Pinned[id] = Street + new Vector3(12f + id, 0f, 0f);
            party.Down(1);
            party.Until(() => SeatOf(party, mai).Holder == SeatHolder.Idle, 5f, busy);
            SurvivorState lies = party.Sim.Survivor(1);
            Assert.AreEqual((LifeState.Downed, false), (lies.Life, lies.IsHuman));
            float left = lies.BleedoutLeft;
            party.Run(1f, busy);
            Assert.AreEqual(left - 1f, party.Sim.Survivor(1).BleedoutLeft, 0.05f, "The time runs on as before.");
            Assert.AreEqual(SeatHolder.Idle, SeatOf(party, mai).Holder);
            party.Pinned.Clear();
            party.Until(() => party.Sim.Survivor(1).Life == LifeState.Healthy, 20f, busy);
            Assert.IsFalse(party.Sim.Survivor(1).IsHuman);

            // The other way round: a key while she lies there gives her the pistol at once.
            party.Run(5f, busy);
            Assert.AreEqual(SeatHolder.Idle, SeatOf(party, mai).Holder);
            party.Down(1);
            mai.Brain.Command = new SurvivorCommand { Yaw = 45f, Buttons = CommandButtons.Fire };
            party.Run(0.5f, busy);
            Assert.AreEqual((LifeState.Downed, true), (party.Sim.Survivor(1).Life, party.Sim.Survivor(1).IsHuman));
            Assert.AreEqual(45f, party.Sim.Survivor(1).Yaw, 1f);
        }

        [Test]
        public void SheMayDieWhileTheBotHasHerAndThenGoesOnLikeAnyDeadPlayer()
        {
            Party party = Playing(out Guest mai);
            Action busy = Busy(party, mai);
            for (int id = 0; id < 6; id++) party.Pinned[id] = Street + Vector3.right * 3f * id;
            party.Until(() => SeatOf(party, mai).Holder == SeatHolder.Idle, 21f, busy);
            party.Kill(1);
            party.Run(0.2f, busy);
            Assert.AreEqual((SeatHolder.Person, true, LifeState.Dead), (SeatOf(party, mai).Holder, party.Sim.Survivor(1).IsHuman, party.Sim.Survivor(1).Life), "Nobody waits for the dead, and no bot can help her.");
            bool everLeft = false;
            party.Run(30f, () =>
            {
                busy();
                everLeft |= SeatOf(party, mai).Leaving || SeatOf(party, mai).Holder != SeatHolder.Person;
            });
            Assert.IsFalse(everLeft, "She is not asked whether she is there: the dead can only watch.");
            mai.Brain.Command = Hold(InteractKind.TakeBody);
            party.Run(1f, busy);
            Assert.AreEqual((2, 1), (mai.Net.BodyId, mai.Net.SurvivorId));

            // She falls asleep again, in the survivor she has borrowed. Its bot takes it back and she watches.
            mai.Brain.Command = default;
            party.Until(() => !party.Sim.Survivor(2).IsHuman, 21f, busy);
            party.Run(0.3f, busy);
            Assert.AreEqual((1, 1, SeatHolder.Person), (mai.Net.BodyId, party.Host.Match.BodyOf(mai.Wire.Number), SeatOf(party, mai).Holder));
            party.Run(25f, busy);
            Assert.AreEqual((SeatHolder.Person, false), (SeatOf(party, mai).Holder, SeatOf(party, mai).Leaving));
            mai.Brain.Command = Hold(InteractKind.TakeBody);
            party.Run(1f, busy);
            Assert.AreEqual(2, mai.Net.BodyId, "And may do so again.");
        }

        [Test]
        public void ADeadPlayerBorrowsHerSurvivorUntilSheIsBack()
        {
            Party party = Playing(out Guest mai, new[] { "Vinh" });
            Guest vinh = party.Guests[1];
            for (int id = 0; id < 6; id++) party.Pinned[id] = Street + Vector3.right * (id == 1 ? 7f : 4f * id);
            Action busy = Busy(party, mai);
            party.Until(() => SeatOf(party, mai).Holder == SeatHolder.Idle, 21f, busy);
            party.Kill(2);
            party.Run(16f, busy);
            vinh.Brain.Command = Hold(InteractKind.TakeBody);
            party.Run(0.5f, busy);
            Assert.AreEqual((1, 1, 1), (vinh.Net.BodyId, party.Host.Match.BodyOf(vinh.Wire.Number), mai.Net.BodyId), "The nearest bot is hers.");
            Assert.AreEqual((SeatHolder.Idle, true), (SeatOf(party, mai).Holder, party.Sim.Survivor(1).IsHuman));

            vinh.Brain.Command = new SurvivorCommand { Move = Vector2.up };
            party.Run(1f, busy);
            mai.Brain.Command = new SurvivorCommand { Yaw = 90f, Buttons = CommandButtons.Crouch };
            party.Run(0.5f, busy);
            Assert.AreEqual((1, 2), (mai.Net.BodyId, vinh.Net.BodyId), "Hers again, and he lies where he died.");
            Assert.AreEqual((SeatHolder.Person, SeatHolder.Person, true), (SeatOf(party, mai).Holder, SeatOf(party, vinh).Holder, party.Sim.Survivor(1).Crouching));
            Assert.AreEqual(party.Host.Match.BrainOf(mai.Wire.Number), party.Sim.Context.Runtime[1].Brain);
            Assert.AreEqual(party.Host.Match.BrainOf(vinh.Wire.Number), party.Sim.Context.Runtime[2].Brain);
        }

        // The safe room -------------------------------------------------------------------------------------------------------

        private static void ToTheSafeRoom(Party party, Action afterEach)
        {
            ToTheOpenDoor(party, afterEach);
            for (int id = 0; id < 6; id++) party.Pinned[id] = Room + new Vector3((id % 3 - 1f) * 0.6f, 0f, 0.8f - 0.6f * (id / 3));
            party.Run(0.3f, afterEach);
            float yaw = party.Me.Command.Yaw;
            party.Me.Command = Hold(InteractKind.CloseSafeDoor);
            party.Until(() => party.Sim.Match.Phase == MatchPhase.SafeRoom, 5f, afterEach);
            party.Me.Command = new SurvivorCommand { Yaw = yaw };
            for (int id = 0; id < 6; id++) party.Pinned[id] = Room + new Vector3(1f + (id % 3 - 1f) * 0.6f, 0f, 1.7f - 0.6f * (id / 3));
            party.Run(0.5f, afterEach);
        }

        /// <summary>Presses what Choose wants for this survivor, half a second on and half a second off.</summary>
        private static void PickAndVote(Party party, Guest guest, Action afterEach, float seconds)
        {
            int frame = 0;
            party.Run(seconds, () =>
            {
                float yaw = guest.Brain.Command.Yaw;
                guest.Brain.Command = Choose(guest.View, guest.Net.SurvivorId, ++frame);
                guest.Brain.Command.Yaw = yaw;
                afterEach();
            });
            guest.Brain.Command = new SurvivorCommand { Yaw = guest.Brain.Command.Yaw };
        }

        [Test]
        public void WhoHasVotedMaySleepAndTheVoteCounts()
        {
            // A vote that nobody hurries: longer than anybody is allowed to sleep.
            Party party = Playing(out Guest mai, rules: config => (config.Run.routeVoteSeconds, config.Run.safeRoomMaxSeconds) = (40f, 200f));
            Action busy = Busy(party, mai);
            ToTheSafeRoom(party, busy);
            PickAndVote(party, mai, busy, 6f);
            RunViewState run = ((IMatchView)party.Sim).Run.State;
            Assert.AreEqual((2, 0), (run.Votes >> 2 & 3, (int)run.Road), "Mai wants road B, the host has not decided.");
            Assert.AreEqual((0, 1), ((int)party.Sim.Cards.Hand(1).Turns, party.Sim.Cards.Team.VoteOf(1)));
            bool everGone = false;
            uint since = party.Sim.Match.Tick;
            party.Until(() => ((IMatchView)party.Sim).Run.State.Road != 0, 60f, () =>
            {
                busy();
                everGone |= SeatOf(party, mai).Leaving || !party.Sim.Survivor(1).IsHuman;
            });
            Assert.Greater((party.Sim.Match.Tick - since) * Frame, 30f);
            Assert.AreEqual((false, 2), (everGone, (int)((IMatchView)party.Sim).Run.State.Road), "Her vote was the only one.");
            Assert.AreEqual(0, party.Sim.Cards.Team.Turns);
            // Now she really has nothing left to do but to wait for the host's cards.
            party.Run(30f, busy);
            Assert.AreEqual((MatchPhase.SafeRoom, true, false), (party.Sim.Match.Phase, party.Sim.Survivor(1).IsHuman, SeatOf(party, mai).Leaving));
        }

        [Test]
        public void WhoSleepsWithoutAVoteDoesNotKeepTheOthersInTheSafeRoom()
        {
            Party party = Playing(out Guest mai, new[] { "Vinh" });
            Guest vinh = party.Guests[1];
            Action busy = Busy(party, mai);
            ToTheSafeRoom(party, busy);
            mai.Brain.Command.Buttons = CommandButtons.Jump;
            party.Run(0.2f, busy);
            mai.Brain.Command.Buttons = CommandButtons.None;
            uint asleep = party.Sim.Match.Tick;
            int stage = 0, frame = 0;
            party.Until(() => stage == 1, 60f, () =>
            {
                busy();
                frame++;
                if (party.Sim == null || party.Host.Holds) return;
                stage = ((IMatchView)party.Sim).Run.State.Stage;
                if (stage != 0) return;
                party.Me.Command = Choose(party.Sim, 0, frame);
                vinh.Brain.Command = Choose(vinh.View, 2, frame);
                if (party.Sim.Match.Result == MatchResult.StageCleared) return;
                asleep = Math.Min(asleep, party.Sim.Match.Tick);
                Assert.Less((party.Sim.Match.Tick - asleep) * Frame, 27f, "Twenty seconds, two for the bot to pick, and the rest.");
            });
            Assert.AreEqual(1, party.Host.State.Run.Choices, "Road B, as the two who were awake wanted.");
            Assert.AreEqual((SeatHolder.Idle, false), (party.Host.State.Seats[1].Holder, party.Sim.Survivor(1).IsHuman), "The next stage does not wait for her either.");
            Assert.AreEqual(0, party.Sim.Cards.Hand(1).Turns);

            // Her machine has long been ready. A key, and she is there.
            party.Until(() => mai.Net != null && mai.Net.Begun, 5f, busy);
            party.Run(5f, busy);
            Assert.AreEqual((SeatHolder.Idle, SeatHolder.Idle), (party.Host.State.Seats[1].Holder, mai.Room.Room.Seats[1].Holder));
            mai.Brain.Command.Buttons = CommandButtons.Present;
            party.Run(0.3f, busy);
            Assert.AreEqual((SeatHolder.Person, true), (party.Host.State.Seats[1].Holder, party.Sim.Survivor(1).IsHuman));
        }

        // The line ------------------------------------------------------------------------------------------------------------

        [Test]
        public void ALineThatBreaksWhileSheIsAwayChangesNothingForHer()
        {
            Party party = Playing(out Guest mai);
            Action busy = Busy(party, mai);
            party.Until(() => SeatOf(party, mai).Holder == SeatHolder.Idle, 21f, busy);
            mai.Wire.Cut = true;
            party.Run(5f, busy);
            Assert.AreEqual(SeatHolder.Away, SeatOf(party, mai).Holder);
            mai.Wire.Cut = false;
            party.Run(1f, busy);
            Assert.AreEqual((SeatHolder.Idle, false), (SeatOf(party, mai).Holder, party.Sim.Survivor(1).IsHuman), "The line is back, she is not.");

            // A break is not a sleep: the time before it does not count.
            mai.Brain.Command.Buttons = CommandButtons.Present;
            party.Run(0.5f, busy);
            mai.Brain.Command.Buttons = CommandButtons.None;
            party.Run(16f, busy);
            Assert.IsTrue(SeatOf(party, mai).Leaving);
            mai.Wire.Cut = true;
            party.Run(5f, busy);
            Assert.AreEqual((SeatHolder.Away, false), (SeatOf(party, mai).Holder, SeatOf(party, mai).Leaving));
            mai.Wire.Cut = false;
            party.Run(5f, busy);
            Assert.AreEqual((SeatHolder.Person, false, true), (SeatOf(party, mai).Holder, SeatOf(party, mai).Leaving, party.Sim.Survivor(1).IsHuman));
        }

        [Test]
        public void ATapIsHeardOnAVeryBadLine()
        {
            for (int round = 0; round < 6; round++)
            {
                Party party = Playing(out Guest mai, delay: 0.15f, loss: 0.25f);
                Action busy = Busy(party, mai);
                party.Until(() => SeatOf(party, mai).Holder == SeatHolder.Idle, 25f, busy);
                party.Run(0.5f + round * 0.11f, busy);
                // Three steps: nobody touches a key for less.
                mai.Brain.Command.Buttons = CommandButtons.Present;
                party.Run(3f * Frame, busy);
                mai.Brain.Command.Buttons = CommandButtons.None;
                party.Until(() => party.Sim.Survivor(1).IsHuman, 0.6f, busy);
            }
        }

        /// <summary>The host decides by the commands alone, so a match that is played again goes the same way.</summary>
        [Test]
        public void TheSameCommandsLeadToTheSameStepAndTheSameMatch()
        {
            string Play()
            {
                Party party = Playing(out Guest mai);
                Action busy = Busy(party, mai);
                for (int id = 0; id < 6; id++) party.Place(id, Street + Vector3.right * id * 2f);
                party.Run(24f, busy);
                mai.Brain.Command = new SurvivorCommand { Yaw = 200f, Move = Vector2.up };
                party.Run(3f, busy);
                mai.Brain.Command.Move = Vector2.zero;
                party.Run(25f, busy);
                string swaps = string.Join(" ", party.Events.Where(e => e.Type == GameplayEventType.BrainChanged).Select(e => e.Tick + ":" + e.ActorId + ":" + e.Param));
                return swaps + " | " + string.Join(" ", Enumerable.Range(0, 6).Select(id => party.Sim.Survivor(id).Position.ToString("F4") + party.Sim.Survivor(id).Yaw.ToString("F3")));
            }
            string first = Play();
            Assert.AreEqual(first, Play());
            StringAssert.IsMatch(@"\d+:1:0 \d+:1:1 \d+:1:0 \|", first);
        }
    }
}
