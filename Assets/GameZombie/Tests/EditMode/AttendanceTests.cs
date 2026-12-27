using GameZombie.Client;
using GameZombie.Net;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>What a player sees who leaves the keyboard for a while, and how the first key brings them back.</summary>
    public class AttendanceTests
    {
        private const float Frame = 0.1f;

        private static readonly RoomSeat Here = new RoomSeat { Holder = SeatHolder.Person }, Leaving = new RoomSeat { Holder = SeatHolder.Person, Leaving = true },
            Gone = new RoomSeat { Holder = SeatHolder.Idle };

        private static void Update(Attendance attendance, RoomSeat seat, bool key = false, bool touched = false, bool reads = false, bool inMenu = false, float seconds = Frame)
        {
            for (float left = seconds; left > Frame / 2f; left -= Frame) attendance.Update(seat, key, key || touched, reads, inMenu, Frame);
        }

        [Test]
        public void TheWarningCountsDownToTheBot()
        {
            var attendance = new Attendance();
            Update(attendance, Here, seconds: 15f);
            Assert.AreEqual(0, attendance.WarnSeconds);
            foreach (int left in new[] { 5, 4, 3, 2, 1 })
            {
                Update(attendance, Leaving, seconds: 0.5f);
                Assert.AreEqual(left, attendance.WarnSeconds);
                Update(attendance, Leaving, seconds: 0.5f);
            }
            Update(attendance, Leaving, seconds: 2f);
            Assert.AreEqual(1, attendance.WarnSeconds, "The word of the host is late.");
            Assert.IsFalse(attendance.Away || attendance.Shows);
            Update(attendance, Gone);
            Assert.IsTrue(attendance.Away);
            Assert.AreEqual(0, attendance.WarnSeconds);
        }

        [Test]
        public void AnyTouchEndsTheWarningAtOnce()
        {
            var attendance = new Attendance();
            Update(attendance, Leaving, seconds: 3f);
            Assert.AreEqual(3, attendance.WarnSeconds);
            Update(attendance, Leaving, touched: true);
            Assert.AreEqual(0, attendance.WarnSeconds);
            Update(attendance, Leaving, seconds: 0.8f);
            Assert.AreEqual(0, attendance.WarnSeconds, "The host has not answered yet.");
            Update(attendance, Leaving, seconds: 0.4f);
            Assert.AreEqual(4, attendance.WarnSeconds, "The host has not heard of it.");
        }

        [Test]
        public void TheFirstKeyCountsUntilTheHostKnowsOfIt()
        {
            var attendance = new Attendance();
            Update(attendance, Gone, seconds: 2f);
            Assert.IsTrue(attendance.Away && !attendance.Shows);
            Update(attendance, Gone, touched: true, seconds: 5f);
            Assert.IsTrue(attendance.Away && !attendance.Shows, "Somebody has bumped into the table.");
            Update(attendance, Gone, key: true);
            Assert.IsTrue(!attendance.Away && attendance.Shows, "Not a frame later.");
            Update(attendance, Gone, seconds: 3f);
            Assert.IsTrue(!attendance.Away && attendance.Shows, "Packets get lost, so it is said until there is an answer.");
            Update(attendance, Here);
            Assert.IsFalse(attendance.Away || attendance.Shows);
            Update(attendance, Here, seconds: 20f);
            Update(attendance, Gone);
            Assert.IsTrue(attendance.Away, "The next time is a new one.");
        }

        [Test]
        public void ATouchThatCrossesTheWordOfTheHostCounts()
        {
            var attendance = new Attendance();
            Update(attendance, Leaving, seconds: 4.5f);
            Update(attendance, Leaving, touched: true);
            Update(attendance, Leaving, seconds: 0.3f);
            Update(attendance, Gone);
            Assert.IsTrue(!attendance.Away && attendance.Shows);
        }

        [Test]
        public void TheMenuLeavesTheBotAloneUntilItIsClosed()
        {
            var attendance = new Attendance();
            Update(attendance, Here, inMenu: true, seconds: 20f);
            Update(attendance, Gone, inMenu: true, seconds: 5f);
            Assert.IsTrue(attendance.Away && !attendance.Shows);
            Update(attendance, Gone);
            Assert.IsTrue(!attendance.Away && attendance.Shows, "Whoever closes it wants to play on.");

            attendance = new Attendance();
            Update(attendance, Leaving, inMenu: true, seconds: 3f);
            Assert.AreEqual(3, attendance.WarnSeconds);
            Update(attendance, Leaving);
            Assert.IsTrue(attendance.Shows && attendance.WarnSeconds == 0);
        }

        [Test]
        public void WhoWasAwayInTheLastStageIsStillAway()
        {
            var attendance = new Attendance();
            Update(attendance, Gone);
            Assert.IsTrue(attendance.Away && !attendance.Shows);
        }

        [Test]
        public void ReadingCardsCountsForAWhile()
        {
            var attendance = new Attendance();
            Update(attendance, Here, key: true);
            Update(attendance, Here, reads: true, seconds: Attendance.ReadingSeconds - 1f);
            Assert.IsTrue(attendance.Shows);
            Update(attendance, Here, reads: true, seconds: 2f);
            Assert.IsFalse(attendance.Shows, "Nobody reads three cards that long.");
            Update(attendance, Here, reads: true, touched: true);
            Assert.IsTrue(attendance.Shows);
        }

        // With the match and the brain of the real player --------------------------------------------------------------------

        /// <summary>The host's own machine, a frame every two steps: keys, brain, match, seat.</summary>
        private sealed class Desk
        {
            public readonly MatchFixture Match = new MatchFixture();
            public readonly HumanBrain Brain = new HumanBrain(0f, 0f);
            public readonly Attendance Attendance = new Attendance();
            public readonly NetHost Host;
            public PlayerInput Input;
            public bool Reads;

            public Desk()
            {
                Match.Sim.SetBrain(0, Brain);
                Match.Horde.SpecialPlaces = 0;
                Host = new NetHost(Match.Sim, Match.Sim.SetBrain, (peer, packet, length) => { }, 0, own: Brain) { MindsIdle = true };
            }

            public bool BotPlays => !Match.S(0).IsHuman;
            public RoomSeat Seat => Host.OwnAttention == Attention.Gone ? Gone : Host.OwnAttention == Attention.Leaving ? Leaving : Here;

            public void Frames(int count)
            {
                for (int i = 0; i < count; i++)
                {
                    Attendance.Update(Seat, Input.AnyKey, Input.Any, Reads, false, 2f * SimTime.TickSeconds);
                    if (Brain.Blocked != Attendance.Away) Brain.Blocked = Attendance.Away;
                    Brain.Sample(Input);
                    if (Attendance.Shows) Brain.Touch();
                    for (int step = 0; step < 2; step++)
                    {
                        Match.Ticks(1);
                        Host.AfterTick();
                    }
                    Input = default;
                }
            }

            public void Seconds(float seconds) => Frames(Mathf.RoundToInt(seconds * SimTime.TicksPerSecond / 2f));
        }

        [Test]
        public void AKeyWithoutAMeaningBringsThePlayerBackInTheNextFrame()
        {
            var desk = new Desk();
            desk.Seconds(14.9f);
            Assert.AreEqual(0, desk.Attendance.WarnSeconds);
            desk.Seconds(0.2f);
            Assert.AreEqual(5, desk.Attendance.WarnSeconds);
            desk.Seconds(4.7f);
            Assert.IsTrue(!desk.BotPlays && desk.Attendance.WarnSeconds == 1);
            desk.Seconds(0.3f);
            Assert.IsTrue(desk.BotPlays && desk.Attendance.Away);
            for (int i = 0; i < 30; i++)
            {
                desk.Input.Look = Vector2.one;
                desk.Frames(1);
            }
            Assert.IsTrue(desk.BotPlays && desk.Attendance.Away, "The mouse alone does nothing.");
            desk.Input.AnyKey = true;
            desk.Frames(1);
            Assert.IsFalse(desk.BotPlays || desk.Attendance.Away);
            desk.Frames(1);
            Assert.IsFalse(desk.BotPlays || desk.Attendance.Away || desk.Attendance.Shows);
        }

        [Test]
        public void TheClickThatBringsThePlayerBackDoesNotFire()
        {
            var desk = new Desk();
            desk.Seconds(21f);
            Assert.IsTrue(desk.BotPlays);
            int shots = desk.Match.Count(GameplayEventType.ShotFired);
            for (int i = 0; i < 10; i++)
            {
                desk.Input = new PlayerInput { Held = CommandButtons.Fire, Pressed = i == 0 ? CommandButtons.Fire : CommandButtons.None, AnyKey = i == 0 };
                desk.Frames(1);
            }
            Assert.IsFalse(desk.BotPlays);
            Assert.AreEqual(shots, desk.Match.Count(GameplayEventType.ShotFired));
            desk.Frames(5);
            desk.Input = new PlayerInput { Held = CommandButtons.Fire, Pressed = CommandButtons.Fire, AnyKey = true };
            desk.Frames(2);
            Assert.Greater(desk.Match.Count(GameplayEventType.ShotFired), shots);
        }

        [Test]
        public void WhoReadsTheCardsKeepsTheSurvivorButNotForEver()
        {
            var desk = new Desk();
            desk.Input.AnyKey = desk.Reads = true;
            desk.Frames(1);
            desk.Seconds(Attendance.ReadingSeconds + 14.5f);
            Assert.IsTrue(!desk.BotPlays && desk.Attendance.WarnSeconds == 0);
            desk.Seconds(1f);
            Assert.IsTrue(!desk.BotPlays && desk.Attendance.WarnSeconds > 0);
            desk.Seconds(5f);
            Assert.IsTrue(desk.BotPlays, "A board that somebody left open kept the team at the door.");
        }

        [Test]
        public void TheHumanBrainTellsOfAKeyOnce()
        {
            var match = new MatchFixture();
            var context = new BrainContext(match.Sim, 0, SimTime.TickSeconds);
            var brain = new HumanBrain(0f, 0f);
            brain.Sample(new PlayerInput { AnyKey = true });
            Assert.AreEqual(CommandButtons.Present, brain.Think(context).Buttons);
            Assert.AreEqual(CommandButtons.None, brain.Think(context).Buttons);
            brain.Blocked = true;
            brain.Sample(new PlayerInput { AnyKey = true });
            Assert.AreEqual(CommandButtons.None, brain.Think(context).Buttons, "The key was meant for a menu.");
        }
    }
}
