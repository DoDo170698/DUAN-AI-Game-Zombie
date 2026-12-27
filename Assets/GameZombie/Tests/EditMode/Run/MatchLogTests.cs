using System.IO;
using System.Linq;
using GameZombie.Host;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>The lines from which the balance of a run is measured (04-game-design.md of the roguelite run, section 8.3).</summary>
    public class MatchLogTests
    {
        private static readonly Vector3 Breaker = new Vector3(20f, 0f, 59f), Inside = new Vector3(0f, 0f, 60f);

        private MatchFixture _m;
        private StringWriter _text;
        private MatchLogger _log;

        [SetUp]
        public void SetUp()
        {
            _text = new StringWriter();
            _log = new MatchLogger(() => _m.Sim, _text);
        }

        private void Begin(RunCarry carry) => _m = CardKit.Match(new MatchSetup { Seed = 1, Carry = carry }, true, f =>
        {
            f.Config.Director.initialWanderers = 0;
        });

        /// <summary>Hands the events over that came since the last time.</summary>
        private string[] Lines(string name)
        {
            foreach (GameplayEvent e in _m.Log) _log.OnEvent(e);
            _m.Log.Clear();
            return _text.ToString().Split('\n').Where(line => line.StartsWith("{\"event\":\"" + name + "\"")).Select(line => line.Trim()).ToArray();
        }

        private static string Field(string line, string key)
        {
            int at = line.IndexOf("\"" + key + "\":", System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(at, 0, key + " in " + line);
            at += key.Length + 3;
            return line.Substring(at, line.IndexOfAny(new[] { ',', '}' }, at) - at).Trim('"');
        }

        private void Emit(GameplayEvent e)
        {
            _m.Sim.Context.Events.Emit(e);
            _m.Ticks(1);
        }

        [Test]
        public void AStageIsToldFromItsStartToTheRoadBehindIt()
        {
            Begin(RunCarry.Begin(7));
            _m.Ticks(1);
            Assert.AreEqual(("0", "7", "Familiar"), (Field(Lines("stageStarted").Single(), "stage"), Field(Lines("stageStarted").Single(), "run"), Field(Lines("stageStarted").Single(), "mark")));
            string offered = Lines("cardOffered").Single(line => Field(line, "survivor") == "0");
            _m.Press(0, CardAction.Take1);
            string picked = Lines("cardPicked").Single(line => Field(line, "survivor") == "0");
            Assert.AreEqual((Field(offered, "a"), Field(offered, "offer")), (Field(picked, "card"), Field(picked, "offer")));

            _m.Place(0, Breaker);
            _m.HoldInteract(0, InteractKind.HoldBreaker, 0);
            _m.Seconds(2.1f);
            _m.Release(0);
            _m.Sim.Context.Debug.Invulnerable = true;
            _m.Seconds(60f);
            _m.Sim.Context.Debug.Invulnerable = false;
            _m.Kill(5);
            _m.Ticks(1);
            for (int id = 0; id < 5; id++) _m.Place(id, Inside + new Vector3(id % 3, 0f, id / 3));
            _m.Place(4, Inside + Vector3.forward * 20f);
            _m.Down(4);
            _m.HoldInteract(0, InteractKind.CloseSafeDoor, 0);
            _m.Seconds(2.1f);
            _m.Release(0);
            Assert.AreEqual("0", Field(Lines("safeRoomClosed").Single(), "by"));
            CollectionAssert.AreEquivalent(new[] { "4 true", "5 false" }, Lines("survivorReturned").Select(line => Field(line, "survivor") + " " + Field(line, "leftOutside")));
            Assert.IsTrue(Lines("cardOffered").Any(line => Field(line, "survivor") == "-1"), "The team has an offer too.");

            _m.Place(0, Inside + new Vector3(1.5f, 0f, 1.5f));
            _m.HoldInteract(0, InteractKind.TakeRoad, 1);
            _m.Ticks(2);
            _m.Release(0);
            (StagePlan a, StagePlan b) = RunPlanner.Offer(7, 1, 0, _m.Config.Run);
            string road = Lines("routeChosen").Single();
            Assert.AreEqual(("B", b.Mark.ToString(), a.Mark.ToString()), (Field(road, "road"), Field(road, "mark"), Field(road, "other")));
            for (int round = 0; round < 4; round++)
            {
                for (int id = 0; id < 6; id++) if (_m.Hand(id).Turns > 0) _m.Press(id, CardAction.Take1);
                if (_m.TeamCards().Turns > 0) _m.Press(0, CardAction.Vote1);
            }
            string ended = Lines("stageEnded").Single();
            Assert.AreEqual("0", Field(ended, "stage"));
            Assert.AreEqual(1, Lines("cardPicked").Count(line => Field(line, "survivor") == "-1"));

            RunCarry carry = _m.Sim.Carry;
            Begin(carry);
            _m.Ticks(1);
            Assert.AreEqual("1", Field(Lines("stageStarted").Last(), "stage"));
            for (int id = 0; id < 6; id++) _m.Down(id);
            _m.Ticks(1);
            string over = Lines("runEnded").Single();
            Assert.AreEqual(("1", "Lost"), (Field(over, "stage"), Field(over, "result")));
            Assert.GreaterOrEqual(Number(over, "runSeconds"), Number(ended, "runSeconds"));
            foreach (string line in _text.ToString().Split('\n').Where(line => line.Length > 1))
                Assert.IsTrue(line.StartsWith("{") && line.TrimEnd().EndsWith("}") && line.Count(c => c == '"') % 2 == 0, line);
        }

        private static float Number(string line, string key) => float.Parse(Field(line, key), System.Globalization.CultureInfo.InvariantCulture);

        [Test]
        public void ASpecialIsToldWithItsAgeAndTheWayItDied()
        {
            _m = SpecialKit.Match(null, 0);
            int slot = _m.Special(SpecialKind.Helmet, new Vector3(0f, 0f, 60f));
            _m.Ticks(1);
            Assert.AreEqual("Helmet", Field(Lines("specialSpawned").Single(), "kind"));
            _m.Seconds(1f);
            _m.Place(0, _m.Z(slot).Position + Vector3.back * 10f);
            Emit(new GameplayEvent { Type = GameplayEventType.WeaponSwitched });
            Lines("");
            _m.Seconds(1f);
            Emit(new GameplayEvent { Type = GameplayEventType.SpecialPartBroken, ActorId = 0, TargetId = slot, Param = (byte)SpecialKind.Helmet });
            Emit(new GameplayEvent { Type = GameplayEventType.SpecialKilled, ActorId = 0, TargetId = slot, Param = (byte)SpecialKind.Helmet, Param2 = 1 });
            Assert.AreEqual("helmetOff", Field(Lines("specialCountered").Single(), "how"));
            string killed = Lines("specialKilled").Single();
            Assert.AreEqual("helmetOff", Field(killed, "how"));
            Assert.AreEqual(2f, Number(killed, "lifeSeconds"), 0.2f);
            Assert.AreEqual(1f, Number(killed, "nearSeconds"), 0.2f);
            Assert.AreEqual(0, Lines("specialLeft").Length);

            int second = _m.Special(SpecialKind.Speaker, new Vector3(0f, 0f, 60f));
            _m.Ticks(1);
            Emit(new GameplayEvent { Type = GameplayEventType.ZombieRemoved, ActorId = -1, TargetId = second });
            Assert.AreEqual("Speaker", Field(Lines("specialLeft").Single(), "kind"));
        }

        [Test]
        public void VoicesCallsAndTheBossAreTold()
        {
            Begin(null);
            _m.Ticks(1);
            Vector3 there = _m.S(2).Position + Vector3.forward * 8f;
            Emit(new GameplayEvent { Type = GameplayEventType.ZombieAlerted, ActorId = 2, TargetId = 9, Position = there, Param = (byte)NoiseKind.Voice });
            Emit(new GameplayEvent { Type = GameplayEventType.ZombieAlerted, ActorId = 2, TargetId = 9, Position = there });
            Assert.AreEqual(("2", "8"), (Field(Lines("voiceNoise").Single(), "survivor"), Field(Lines("voiceNoise").Single(), "distance")));
            Emit(new GameplayEvent { Type = GameplayEventType.MarkPlaced, ActorId = 1, Param = (byte)MarkKind.Zombie, Param2 = 1 });
            Emit(new GameplayEvent { Type = GameplayEventType.MarkPlaced, ActorId = 1, Param = (byte)MarkKind.Zombie });
            Assert.AreEqual("Zombie", Field(Lines("targetCalled").Single(), "kind"));
            Emit(new GameplayEvent { Type = GameplayEventType.BossArrived, ActorId = -1, Param = 1 });
            for (byte speaker = 1; speaker <= 3; speaker++) Emit(new GameplayEvent { Type = GameplayEventType.BossSpeakerBroken, ActorId = 3, Param = speaker });
            Emit(new GameplayEvent { Type = GameplayEventType.BossKilled, ActorId = 3, Param = 3 });
            CollectionAssert.AreEqual(new[] { "1", "2", "3", "killed" }, Lines("bossPhase").Select(line => Field(line, "phase")));
            Assert.AreEqual(0, Lines("runEnded").Length + Lines("stageStarted").Length, "No run.");
        }
    }
}
