using System.Linq;
using GameZombie.Client;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>The moments on the screen with the results, found in what really happens in a match (04-game-design.md section 7).</summary>
    public class MomentTests
    {
        private static readonly Vector3 Breaker = new Vector3(20f, 0f, 59f), Inside = new Vector3(0f, 0f, 60f);

        private MatchFixture _m;
        private MomentLog _log;

        [SetUp] public void SetUp() => _log = new MomentLog();

        private void Begin(MatchFixture match, RunStage stage = default, double before = 0d)
        {
            _m = match;
            _log.Begin(match.Sim, stage, before);
        }

        /// <summary>One frame for every step.</summary>
        private void Ticks(int count)
        {
            for (; count > 0; count--)
            {
                _m.Ticks(1);
                foreach (GameplayEvent e in _m.Sim.Events) _log.OnEvent(e);
                _log.Watch();
            }
        }

        private void Seconds(float seconds) => Ticks(Mathf.RoundToInt(seconds * SimTime.TicksPerSecond));

        private void Release(int id)
        {
            _m.Hold(id, CommandButtons.None);
            Ticks(1);
        }

        private void Happens(GameplayEventType type, int actor = -1, int target = -1, float at = 0f, int amount = 0, byte param = 0, Vector3 where = default) =>
            _log.OnEvent(new GameplayEvent { Type = type, ActorId = actor, TargetId = target, Tick = (uint)(at * SimTime.TicksPerSecond), Amount = amount, Param = param, Position = where });

        private Moment? Of(MomentKind kind)
        {
            Moment[] found = _log.Best().Where(m => m.Kind == kind).ToArray();
            Assert.LessOrEqual(found.Length, 1);
            return found.Length == 0 ? (Moment?)null : found[0];
        }

        private Moment Must(MomentKind kind)
        {
            Moment? found = Of(kind);
            Assert.IsNotNull(found, kind.ToString());
            return found.Value;
        }

        // Revives ----------------------------------------------------------------------------------------

        [TestCase(0.5f, true)]
        [TestCase(21f, false)]
        public void TwoRevivesInARowAreWorthALine(float pause, bool worth)
        {
            Begin(CardKit.Calm());
            _m.Place(1, new Vector3(1.2f, 0f, 0f));
            _m.Place(2, new Vector3(-1.2f, 0f, 0f));
            _m.Down(1);
            Ticks(1);
            Assert.IsNull(Of(MomentKind.Revives));
            void Help(int whom)
            {
                _m.HoldInteract(0, InteractKind.Revive, whom);
                for (int i = 0; i < 600 && _m.S(whom).Life != LifeState.Healthy; i++) Ticks(1);
                Assert.AreEqual(LifeState.Healthy, _m.S(whom).Life);
                Release(0);
            }
            Help(1);
            int first = (int)(_m.Sim.Match.Tick / SimTime.TicksPerSecond);
            Assert.IsNull(Of(MomentKind.Revives), "One alone is what everybody does.");
            Seconds(pause);
            _m.Down(2);
            Ticks(1);
            Help(2);
            if (!worth)
            {
                Assert.IsNull(Of(MomentKind.Revives));
                return;
            }
            Moment both = Must(MomentKind.Revives);
            Assert.AreEqual((0, 2, 2), (both.Who, both.Whom, both.Count));
            Assert.That(both.Seconds, Is.InRange(4, 7));
            Assert.That(both.At, Is.InRange(first - 1, first), "It began with the first one.");
        }

        [Test]
        public void WhoGetsUpByHimselfHelpedNobody()
        {
            Begin(CardKit.Calm());
            for (int i = 0; i < 3; i++) Happens(GameplayEventType.SurvivorRevived, 3, 3, i);
            for (int i = 0; i < 3; i++) Happens(GameplayEventType.SurvivorRevived, -1, i, i);
            CollectionAssert.IsEmpty(_log.Best());
        }

        // Zombies ----------------------------------------------------------------------------------------

        [TestCase(8, true)]
        [TestCase(7, false)]
        public void ABrokenSpeakerThatFreezesACrowdIsWorthALine(int around, bool worth)
        {
            MatchFixture m = SpecialKit.Match(null, 0, 1, 2);
            m.Sim.Context.Debug.Invulnerable = true;
            Begin(m);
            int speaker = m.Special(SpecialKind.Speaker, new Vector3(0f, 0f, 15f));
            Ticks(2);
            Vector3 center = m.Z(speaker).Position;
            for (int i = 0; i < around; i++) m.Spawn(center + SurvivorGeometry.Forward(i * 45f, 0f) * 4f);
            for (int i = 0; i < 5; i++) m.Spawn(center + new Vector3(i - 2f, 0f, 9f));
            m.Shoot(1, speaker, HitZone.Part, 120);
            Ticks(1);
            Assert.AreEqual(1, m.Count(GameplayEventType.SpecialPartBroken));
            if (!worth) Assert.IsNull(Of(MomentKind.HordeFrozen));
            else Assert.AreEqual((1, around), (Must(MomentKind.HordeFrozen).Who, Must(MomentKind.HordeFrozen).Count), "The one that carried it is not counted.");
        }

        [Test]
        public void KillsFromTheGroundAreCountedUntilSomebodyHelps()
        {
            MatchFixture m = SpecialKit.Match(null, 0, 1);
            Begin(m);
            void Kill(int by)
            {
                int slot = m.Spawn(m.S(by).Position + new Vector3(0f, 0f, 30f));
                Assert.AreEqual(DamageResult.Killed, m.Shoot(by, slot, HitZone.Head, 5000));
                Ticks(20);
            }
            for (int i = 0; i < 5; i++) Kill(0);
            m.Down(0);
            Ticks(1);
            Kill(0);
            Kill(0);
            for (int i = 0; i < 3; i++) Kill(1);
            Assert.IsNull(Of(MomentKind.KillsWhileDown), "Two from the ground, five before and three of somebody on his feet.");
            Kill(0);
            Moment three = Must(MomentKind.KillsWhileDown);
            Assert.AreEqual((0, 3), (three.Who, three.Count));
            Assert.That(three.Seconds, Is.InRange(1, 3));

            Happens(GameplayEventType.SurvivorRevived, 1, 0, 60f);
            Kill(0);
            Assert.AreEqual(3, Must(MomentKind.KillsWhileDown).Count);
        }

        [TestCase(7, 12f, 7)]
        [TestCase(5, 12f, 0)]
        [TestCase(7, 40f, 0)]
        public void TheCardThatDrawsThemAwayFromSomebodyOnTheGround(int around, float away, int counted)
        {
            Begin(CardKit.Calm());
            _m.Give(0, CardId.C01);
            _m.Horde.Lured = 12;
            _m.Place(1, _m.S(0).Position + new Vector3(0f, 0f, away));
            for (int i = 0; i < around; i++) _m.Horde.Add(_m.S(1).Position + SurvivorGeometry.Forward(i * 50f, 0f) * 2f);
            for (int i = 0; i < 5; i++) _m.Horde.Add(_m.S(0).Position + new Vector3(-10f - i, 0f, 0f));
            void Whistle()
            {
                _m.Hold(0, CommandButtons.Whistle);
                Ticks(1);
                Release(0);
            }
            Whistle();
            Assert.IsNull(Of(MomentKind.DrawnOff), "Nobody lies there.");
            Seconds(25f);
            _m.Down(1);
            Ticks(1);
            Whistle();
            Assert.AreEqual(2, _m.Count(GameplayEventType.LureStarted));
            if (counted == 0) Assert.IsNull(Of(MomentKind.DrawnOff));
            else Assert.AreEqual((0, 1, counted), (Must(MomentKind.DrawnOff).Who, Must(MomentKind.DrawnOff).Whom, Must(MomentKind.DrawnOff).Count));
        }

        [Test]
        public void AVoiceThatTurnsThemRoundCountsAsWell()
        {
            Begin(CardKit.Calm());
            _m.Down(2);
            Ticks(1);
            Vector3 there = _m.S(2).Position;
            void Turns(int count, float at, Vector3 where)
            {
                for (int i = 0; i < count; i++) Happens(GameplayEventType.ZombieAlerted, 0, i, at + i * 0.1f, param: (byte)NoiseKind.Voice, where: where);
            }
            Turns(5, 10f, there + Vector3.right * 3f);
            Turns(5, 20f, there + Vector3.right * 3f);
            Turns(9, 30f, there + Vector3.right * 9f);
            Assert.IsNull(Of(MomentKind.DrawnOff), "Too few at a time, and then too far from him.");
            Turns(6, 40f, there + Vector3.right * 3f);
            Assert.AreEqual((0, 2, 6, 40), (Must(MomentKind.DrawnOff).Who, Must(MomentKind.DrawnOff).Whom, Must(MomentKind.DrawnOff).Count, Must(MomentKind.DrawnOff).At));
        }

        [Test]
        public void ThePoleHasToSweepThree()
        {
            Begin(CardKit.Calm());
            Happens(GameplayEventType.PorterSweep, amount: 2, at: 5f);
            Assert.IsNull(Of(MomentKind.Swept));
            Happens(GameplayEventType.PorterSweep, amount: 4, at: 6f);
            Happens(GameplayEventType.PorterSweep, amount: 3, at: 7f);
            Assert.AreEqual((-1, 4, 6), (Must(MomentKind.Swept).Who, Must(MomentKind.Swept).Count, Must(MomentKind.Swept).At));
        }

        // The door and the bus -----------------------------------------------------------------------------

        [TestCase(6f, 0f, 3, true, TestName = "He comes with three behind him and the door shuts at once")]
        [TestCase(6f, 4f, 3, false, TestName = "The door stays open for long")]
        [TestCase(2f, 0f, 3, false, TestName = "He comes with the others")]
        [TestCase(6f, 0f, 2, false, TestName = "Nobody is after him")]
        public void TheLastOneThroughTheDoor(float behind, float open, int chasing, bool worth)
        {
            RunCarry carry = RunCarry.Begin(7);
            Begin(CardKit.Match(new MatchSetup { Seed = 1, Carry = carry }), RunStage.Of(carry));
            Ticks(1);
            _m.Place(0, Breaker);
            _m.HoldInteract(0, InteractKind.HoldBreaker, 0);
            Seconds(2.1f);
            Release(0);
            Seconds(60f);
            Assert.IsTrue(RunRules.DoorIsOpen(_m.Sim));
            for (int id = 0; id < 6; id++) if (id != 4) _m.Place(id, Inside + new Vector3(id % 3, 0f, id / 3));
            _m.Place(4, Inside + Vector3.forward * 30f);
            Seconds(behind);
            for (int i = 0; i < chasing; i++) _m.Horde.Add(Inside + Vector3.forward * (8f + i));
            _m.Place(4, Inside + new Vector3(1f, 0f, 1f));
            Ticks(1);
            Seconds(open);
            _m.HoldInteract(0, InteractKind.CloseSafeDoor, 0);
            Seconds(2.1f);
            Release(0);
            Assert.AreEqual(1, _m.Count(GameplayEventType.SafeDoorClosed));
            if (!worth)
            {
                Assert.IsNull(Of(MomentKind.LastThroughDoor));
                return;
            }
            Moment last = Must(MomentKind.LastThroughDoor);
            Assert.AreEqual(4, last.Who);
            Assert.That(last.Seconds, Is.InRange(2, 3));
        }

        [Test]
        public void TheLastOneOnTheBus()
        {
            Begin(new MatchFixture());
            _m.Place(0, new Vector3(19f, 0f, 60f));
            _m.HoldInteract(0, InteractKind.CallRescue, 0);
            Seconds(2.1f);
            Release(0);
            for (int i = 0; i < 60 * 211 && _m.Sim.Match.Phase == MatchPhase.Holdout; i++) Ticks(1);
            Assert.AreEqual(MatchPhase.Boarding, _m.Sim.Match.Phase);
            void Board(int id) => _m.Place(id, _m.Level.RescueZoneCenter + new Vector3(id - 2.5f, 0f, 0f));
            _m.Place(3, new Vector3(50f, 0f, 60f));
            for (int id = 0; id < 6; id++) if (id != 3) Board(id);
            Seconds(6f);
            for (int i = 0; i < 4; i++) _m.Horde.Add(_m.Level.RescueZoneCenter + new Vector3(8f, 0f, i));
            Board(3);
            Seconds(3.2f);
            Assert.AreEqual(MatchResult.Won, _m.Sim.Match.Result);
            Assert.AreEqual((3, 3), (Must(MomentKind.LastOnBus).Who, Must(MomentKind.LastOnBus).Seconds));
        }

        // The whole run --------------------------------------------------------------------------------------

        [Test]
        public void TheyComeFromEveryStageOfTheRunAndNotFromAnotherOne()
        {
            MatchFixture m = CardKit.Calm();
            Begin(m, new RunStage(7ul, 0, 0));
            Happens(GameplayEventType.PorterSweep, amount: 3, at: 100f);
            Begin(m, new RunStage(7ul, 1, 0), 300d);
            Happens(GameplayEventType.PorterSweep, amount: 5, at: 20f);
            Assert.AreEqual((1, 5, 320), ((int)Must(MomentKind.Swept).Stage, Must(MomentKind.Swept).Count, Must(MomentKind.Swept).At), "The better one of the two.");

            Begin(m, new RunStage(7ul, 1, 0), 300d);
            Assert.AreEqual((0, 3, 100), ((int)Must(MomentKind.Swept).Stage, Must(MomentKind.Swept).Count, Must(MomentKind.Swept).At), "The stage begins anew, and what was in it has not happened.");
            _log.End();
            Happens(GameplayEventType.PorterSweep, amount: 6, at: 1f);
            Assert.AreEqual(3, Must(MomentKind.Swept).Count, "The match is gone.");

            Begin(m, new RunStage(8ul, 1, 0), 300d);
            CollectionAssert.IsEmpty(_log.Best(), "Another run, and whoever comes into its second stage knows nothing of the first.");
            Happens(GameplayEventType.BossKilled, 2, at: 9f);
            Begin(m);
            CollectionAssert.IsEmpty(_log.Best(), "A match on its own.");
        }

        [Test]
        public void ThereAreThreeAtMostTheBestOnesInTheOrderTheyHappened()
        {
            Begin(CardKit.Calm());
            _log.Show(new Moment(MomentKind.DrawnOff, 0, 1, 6, 0, 50, 0, 49f), new Moment(MomentKind.Revives, 1, 2, 2, 9, 700, 1, 60f), new Moment(MomentKind.BossDown, 2, -1, 1, 0, 1500, 3, 100f),
                new Moment(MomentKind.HordeFrozen, 3, -1, 20, 0, 400, 1, 60f), new Moment(MomentKind.Revives, 4, 2, 3, 9, 900, 2, 75f));
            CollectionAssert.AreEqual(new[] { (MomentKind.HordeFrozen, 3), (MomentKind.Revives, 4), (MomentKind.BossDown, 2) }, _log.Best().Select(m => (m.Kind, m.Who)));
            _log.Show();
            CollectionAssert.IsEmpty(_log.Best());
        }

        /// <summary>Nothing of it may cost anything in a match that is on.</summary>
        [Test]
        public void ANightOfBotsIsWatchedWithoutHarm()
        {
            MatchFixture m = RogueliteTests.Street(3, true, true, RunCarry.Begin(9));
            Begin(m, RunStage.Of(RunCarry.Begin(9)));
            Seconds(120f);
            Assert.LessOrEqual(_log.Best().Count, MomentLog.Most);
            foreach (Moment moment in _log.Best()) Assert.That(moment.At, Is.InRange(0, 120));
        }
    }
}
