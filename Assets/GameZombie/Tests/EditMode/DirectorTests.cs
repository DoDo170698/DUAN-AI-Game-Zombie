using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>Pacing decisions, the spawn queue and the spawn rules on the flat world.</summary>
    public class DirectorTests
    {
        private static readonly DirectorConfig Config = new DirectorConfig();
        private static readonly HoldoutConfig Holdout = new HoldoutConfig();

        private sealed class Session
        {
            public readonly Director Director = new Director(Config, Holdout);
            public readonly DirectorInput Input = new DirectorInput { Dt = 0.5f, Match = MatchPhase.Advancing, HumanCount = 1 };
            public readonly List<SpawnOrder> Orders = new List<SpawnOrder>();
            public readonly List<string> Trace = new List<string>();
            private SimRandom _random;

            public Session(ulong seed = 1)
            {
                _random = new SimRandom(seed, RandomStream.Director);
                Input.Survivors[0].IsHuman = true;
            }

            public void Step()
            {
                Input.Elapsed += Input.Dt;
                int before = Orders.Count;
                Director.Tick(Input, ref _random, Orders);
                for (int i = before; i < Orders.Count; i++)
                    Trace.Add(Input.Elapsed + " " + Orders[i].Kind + " " + Orders[i].Count + " " + Orders[i].Directions);
                Input.GateActivated = false;
                for (int i = 0; i < 6; i++) Input.Survivors[i].DamageTaken = 0;
            }

            public void Until(PacingPhase phase, float limit = 200f)
            {
                for (float t = 0f; Director.Phase != phase; t += Input.Dt)
                {
                    Assert.Less(t, limit, "Never reached " + phase);
                    Step();
                }
            }

            public void Seconds(float seconds) { for (float t = 0f; t < seconds - 0.01f; t += Input.Dt) Step(); }
        }

        private static List<string> Play(ulong seed)
        {
            var session = new Session(seed);
            var fake = new SimRandom(99, RandomStream.Bot);
            for (int i = 0; i < 1200; i++)
            {
                session.Input.Survivors[i % 6].DamageTaken = fake.Range(0, 100) < 6 ? 12 : 0;
                session.Input.Survivors[(i + 2) % 6].NearChasers = fake.Range(0, 5);
                session.Input.GateActivated = i == 300;
                session.Step();
            }
            return session.Trace;
        }

        [Test]
        public void AC07_SameSeedAndInputGiveTheSameOrders()
        {
            List<string> first = Play(5);
            Assert.Greater(first.Count, 20);
            CollectionAssert.AreEqual(first, Play(5));
            CollectionAssert.AreNotEqual(first, Play(6));
        }

        [Test]
        public void PhasesFollowTheirTimes()
        {
            var session = new Session();
            session.Seconds(24.5f);
            Assert.AreEqual(PacingPhase.Opening, session.Director.Phase);
            Assert.IsEmpty(session.Orders);
            session.Seconds(0.5f);
            Assert.AreEqual(PacingPhase.BuildUp, session.Director.Phase);
            session.Seconds(74.5f);
            Assert.AreEqual(PacingPhase.BuildUp, session.Director.Phase, "A calm team gets the longest build-up.");
            Assert.IsTrue(session.Orders.All(o => o.Kind == SpawnKind.Group && o.Count >= 3 && o.Count <= 6 && o.Directions == 1));
            session.Seconds(0.5f);
            Assert.AreEqual(PacingPhase.Peak, session.Director.Phase);
            SpawnOrder horde = session.Orders.Last();
            Assert.AreEqual(SpawnKind.Horde, horde.Kind);
            Assert.AreEqual(Mathf.RoundToInt(Director.Difficulty(Config.difficultyCurve, session.Input.Elapsed).hordeSize), horde.Count);
            Assert.AreEqual(3f, horde.DelaySeconds);
            session.Seconds(35f);
            Assert.AreEqual(PacingPhase.Rest, session.Director.Phase);
            int before = session.Orders.Count;
            session.Seconds(19.5f);
            Assert.AreEqual(PacingPhase.Rest, session.Director.Phase);
            Assert.AreEqual(before, session.Orders.Count, "Nothing is ordered while resting.");
            session.Seconds(0.5f);
            Assert.AreEqual(PacingPhase.BuildUp, session.Director.Phase, "A calm team rests only the minimum.");
        }

        [Test]
        public void TensionShortensBuildUpAndPeakAndLengthensRest()
        {
            var session = new Session();
            session.Until(PacingPhase.BuildUp);
            session.Input.Survivors[0].Life = LifeState.Downed;
            session.Input.Survivors[1].Life = LifeState.Downed;
            session.Seconds(39.5f);
            Assert.AreEqual(PacingPhase.BuildUp, session.Director.Phase);
            Assert.AreEqual(0.5f * 100f * 1.5f / 3.5f + 50f, session.Director.TeamIntensity, 0.01f);
            session.Seconds(1f);
            Assert.AreEqual(PacingPhase.Peak, session.Director.Phase);
            for (int i = 0; i < 6; i++) session.Input.Survivors[i].Life = LifeState.Downed;
            session.Until(PacingPhase.Rest, 16f);
            session.Seconds(34.5f);
            Assert.AreEqual(PacingPhase.Rest, session.Director.Phase, "Still tense.");
            session.Seconds(0.5f);
            Assert.AreEqual(PacingPhase.BuildUp, session.Director.Phase);
        }

        [Test]
        public void IntensityRisesWithDamageAndDecaysAfterAPause()
        {
            var session = new Session();
            session.Input.Survivors[2].DamageTaken = 30;
            session.Step();
            Assert.AreEqual(30f, session.Director.Intensity(2), 0.001f);
            session.Seconds(3f);
            Assert.AreEqual(30f, session.Director.Intensity(2), 0.001f, "Three seconds of grace.");
            session.Seconds(2f);
            Assert.AreEqual(20f, session.Director.Intensity(2), 0.001f);
            session.Input.Survivors[3].NearChasers = 40;
            session.Seconds(2f);
            Assert.AreEqual(10f, session.Director.Intensity(3), 0.001f, "Capped at 5 per second.");
            for (int i = 0; i < 6; i++) session.Input.Survivors[i].Life = LifeState.Dead;
            session.Step();
            Assert.AreEqual(0f, session.Director.TeamIntensity);
        }

        [Test]
        public void AGateBringsThePeakForwardButNeverBreaksARest()
        {
            var session = new Session();
            session.Input.GateActivated = true;
            session.Step();
            Assert.AreEqual(PacingPhase.Opening, session.Director.Phase);
            session.Until(PacingPhase.Peak, 26f);
            session.Input.GateActivated = true;
            session.Step();
            Assert.AreEqual(1, session.Orders.Count(o => o.Kind == SpawnKind.Horde), "A gate during a peak adds nothing.");
            session.Until(PacingPhase.Rest);
            session.Input.GateActivated = true;
            session.Step();
            Assert.AreEqual(PacingPhase.Rest, session.Director.Phase);
            session.Seconds(25f);
            Assert.AreEqual(PacingPhase.Peak, session.Director.Phase, "The remembered request skips the build-up.");

            session = new Session();
            session.Until(PacingPhase.BuildUp);
            session.Seconds(2f);
            session.Input.GateActivated = true;
            session.Step();
            Assert.AreEqual(PacingPhase.Peak, session.Director.Phase);
        }

        [Test]
        public void HoldoutOrdersItsWavesOnTime()
        {
            var session = new Session();
            session.Seconds(5f);
            session.Input.Match = MatchPhase.Holdout;
            session.Input.HoldoutSeconds = 150f;
            for (float left = 150f; left > 0f; left -= 0.5f)
            {
                session.Input.PhaseTimeLeft = left;
                session.Step();
            }
            Assert.AreEqual(PacingPhase.Holdout, session.Director.Phase);
            CollectionAssert.AreEqual(new[] { 18, 24, 30, 36 }, session.Orders.Where(o => o.Kind == SpawnKind.HoldoutWave).Select(o => o.Count));
            Assert.IsTrue(session.Orders.Where(o => o.Kind == SpawnKind.HoldoutWave).All(o => o.Directions >= 2 && o.Directions <= 3));
            SpawnOrder final = session.Orders.Single(o => o.Kind == SpawnKind.FinalWave);
            Assert.AreEqual((48, 3, 3f), (final.Count, final.Directions, final.DelaySeconds));
            Assert.AreEqual(75, session.Orders.Where(o => o.Kind == SpawnKind.Trickle).Sum(o => o.Count), 1);
            int before = session.Orders.Count;
            session.Input.Match = MatchPhase.Boarding;
            session.Seconds(30f);
            Assert.AreEqual(24, session.Orders.Skip(before).Sum(o => o.Count), 1);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void WhatWasLeftBehindComesBeforeTheStand(bool boss)
        {
            var hold = new StageHold { seconds = 60f, trickleRate = 0.5f, waves = new[] { new HoldWave { at = 5f, size = 18 }, new HoldWave { at = 35f, size = 34 } } };
            var director = new Director(Config, Holdout, 1f, hold);
            float late = 3f * Config.leftBehindWaveSeconds;
            var input = new DirectorInput { Dt = 0.5f, Match = MatchPhase.Holdout, HumanCount = 1, Boss = boss, LeftBehind = 3, HoldoutSeconds = late + (boss ? 0f : 60f) };
            var random = new SimRandom(1, RandomStream.Director);
            var orders = new List<SpawnOrder>();
            var waves = new List<(float at, SpawnKind kind, int count)>();
            float trickleFrom = -1f;
            for (float time = 0f; time < late + 60f; time += 0.5f)
            {
                input.PhaseTimeLeft = Mathf.Max(0f, input.HoldoutSeconds - time);
                orders.Clear();
                director.Tick(input, ref random, orders);
                foreach (SpawnOrder order in orders)
                    if (order.Kind == SpawnKind.Trickle) trickleFrom = trickleFrom < 0f ? time : trickleFrom;
                    else waves.Add((time, order.Kind, order.Count));
            }
            float each = Config.leftBehindWaveSeconds;
            var first = new[] { (0f, SpawnKind.HoldoutWave, Config.leftBehindWave), (each, SpawnKind.HoldoutWave, Config.leftBehindWave), (2f * each, SpawnKind.HoldoutWave, Config.leftBehindWave) };
            if (boss)
            {
                CollectionAssert.AreEqual(first, waves, "After them he comes with his own.");
                return;
            }
            CollectionAssert.AreEqual(first.Concat(new[] { (late + 5f, SpawnKind.HoldoutWave, 18), (late + 32f, SpawnKind.FinalWave, 34) }), waves);
            Assert.GreaterOrEqual(trickleFrom, late);
        }

        /// <summary>The breaker is thrown in the middle of a horde: the stand does not come on top of it.</summary>
        [TestCase(0, 18)]
        [TestCase(7, 11)]
        [TestCase(40, 0)]
        public void WhoIsAlreadyComingIsTheBeginningOfTheFirstWave(int early, int first)
        {
            var hold = new StageHold { seconds = 60f, trickleRate = 0f, waves = new[] { new HoldWave { at = 5f, size = 18 }, new HoldWave { at = 35f, size = 34 } } };
            var director = new Director(Config, Holdout, 1f, hold);
            var input = new DirectorInput { Dt = 0.5f, Match = MatchPhase.Holdout, HumanCount = 1, HoldoutSeconds = 60f, Early = early };
            var random = new SimRandom(1, RandomStream.Director);
            var orders = new List<SpawnOrder>();
            for (float time = 0f; time < 60f; time += 0.5f)
            {
                input.PhaseTimeLeft = 60f - time;
                director.Tick(input, ref random, orders);
            }
            CollectionAssert.AreEqual(new[] { first, 34 }, orders.Select(o => o.Count));
        }

        [Test]
        public void HoldoutScheduleIsAFunctionOfTheTime()
        {
            Assert.AreEqual(0, HoldoutSchedule.WavesDue(Holdout, 150f, 146f));
            Assert.AreEqual(1, HoldoutSchedule.WavesDue(Holdout, 150f, 145f));
            Assert.AreEqual(4, HoldoutSchedule.WavesDue(Holdout, 150f, 0f));
            Assert.AreEqual(7, HoldoutSchedule.WavesDue(Holdout, 240f, 0f));
            Assert.AreEqual(42, HoldoutSchedule.WaveSize(Holdout, 6));
            Assert.IsFalse(HoldoutSchedule.FinalWaveDue(Holdout, 28.5f));
            Assert.IsTrue(HoldoutSchedule.FinalWaveDue(Holdout, 28f));
        }

        // Spawning ------------------------------------------------------------------------------------------------------

        /// <summary>Alcoves around the start, each behind a wall; bots stand still.</summary>
        internal static MatchFixture Arena(bool walls = true, System.Action<MatchFixture> before = null, MatchSetup setup = null) => new MatchFixture(setup, realHorde: true, beforeStart: f =>
        {
            f.Level.Gates = new GateDef[0];
            f.Level.RegionAnchors = new[] { Vector3.zero };
            var points = new List<ZombieSpawnPoint>();
            for (byte group = 0; group < 6; group++)
            {
                Vector3 direction = Quaternion.Euler(0f, 60f * group, 0f) * Vector3.forward;
                Vector3 middle = new Vector3(12f, 0f, 0f) + direction * 34f;
                for (int i = 0; i < 4; i++) points.Add(new ZombieSpawnPoint { Group = group, Position = middle + new Vector3(i % 2 * 1.5f, 0f, i / 2 * 1.5f) });
                if (walls) f.World.Walls.Add(new Bounds(new Vector3(12f, 2f, 0f) + direction * 30f, new Vector3(9f, 4f, 9f) - new Vector3(1f, 0f, 1f)));
            }
            f.Level.ZombieSpawns = points.ToArray();
            // The tests count what the plain numbers give.
            f.Config.Roguelite.spawnMultiplier = 1f;
            before?.Invoke(f);
        });

        [Test]
        public void AC17_AC19_SpawnsKeepTheRulesAndTheCap()
        {
            MatchFixture f = Arena();
            f.Config.Director.initialWanderers = 0;
            f.Config.Director.buildUpMaxSeconds = 100000f;
            f.Config.Director.peakEnterIntensity = 1000f;
            f.Config.Director.difficultyCurve = new[] { new DifficultyPoint(0f, 5f, 30f, 60f, 1f) };
            var random = new SimRandom(3, RandomStream.Bot);
            int spawned = 0;
            for (int tick = 0; spawned < 1000; tick++)
            {
                Assert.Less(tick, 60 * 900, "Only " + spawned + " zombies in 15 minutes.");
                if (tick % 120 == 0)
                    for (int id = 0; id < 6; id++) f.Brains[id].Command.Yaw = random.Range(0f, 360f);
                f.Ticks(1);
                foreach (GameplayEvent e in f.Sim.Events)
                {
                    if (e.Type != GameplayEventType.ZombieSpawned) continue;
                    spawned++;
                    Assert.AreEqual(-1, e.ActorId);
                    Assert.IsFalse(VisibilityCheck.AnyoneSees(f.Sim, f.World, e.Position), "In sight at " + e.Position);
                    for (int id = 0; id < 6; id++) Assert.GreaterOrEqual(Vector3.Distance(f.S(id).Position, e.Position), 18f);
                }
                Assert.LessOrEqual(f.Sim.Zombies.AliveCount, 60);
                // The horde never reaches anyone and never fills up for good.
                for (int slot = 0; slot < f.Sim.Zombies.Capacity; slot++)
                    if (f.Z(slot).Mode != ZombieMode.Inactive && (f.Z(slot).ModeTime > 4f || f.Z(slot).TargetSurvivorId >= 0)) f.RealHorde.Despawn(f.Handle(slot));
            }
        }

        [Test]
        public void AC17_NothingAppearsWhileEveryPointIsInSight()
        {
            MatchFixture f = Arena(walls: false);
            f.Config.Director.initialWanderers = 0;
            for (int id = 0; id < 6; id++) f.Brains[id].Command.Yaw = id * 60f;
            f.Ticks(1);
            Assert.IsTrue(f.Level.ZombieSpawns.All(p => VisibilityCheck.AnyoneSees(f.Sim, f.World, p.Position)));
            f.Seconds(120f);
            Assert.AreEqual(0, f.Count(GameplayEventType.ZombieSpawned));
            Assert.AreEqual((byte)DeferReason.NoValidPoint, f.Last(GameplayEventType.SpawnDeferred).Param);
        }

        [Test]
        public void AC16_AHordeIsAnnouncedOnceAndKnowsOnlyWhereTheTeamWas()
        {
            MatchFixture f = Arena();
            f.Config.Director.initialWanderers = 0;
            f.Config.Director.openingGraceSeconds = 1f;
            f.Config.Director.buildUpMinSeconds = 1f;
            f.Config.Director.buildUpMaxSeconds = 1f;
            f.Config.Director.hordeDirectionsMin = f.Config.Director.hordeDirectionsMax = 2;
            f.Seconds(3f);
            GameplayEvent warning = f.Last(GameplayEventType.HordeWarning);
            Assert.AreEqual((2, 16, -1), ((int)warning.Param, warning.Amount, warning.ActorId));
            Assert.AreEqual(0, f.Count(GameplayEventType.ZombieSpawned));
            byte first = f.Level.ZombieSpawns.OrderBy(p => Vector3.Distance(p.Position, warning.Position)).First().Group;
            f.Seconds(12f);
            Assert.AreEqual(1, f.Count(GameplayEventType.HordeWarning));
            Assert.AreEqual(1, f.Count(GameplayEventType.HordeStarted));
            GameplayEvent[] spawns = f.Log.Where(e => e.Type == GameplayEventType.ZombieSpawned && e.Param == (byte)SpawnKind.Horde).ToArray();
            Assert.AreEqual(16, spawns.Length);
            byte[] groups = spawns.Select(e => f.Level.ZombieSpawns.OrderBy(p => Vector3.Distance(p.Position, e.Position)).First().Group).Distinct().ToArray();
            Assert.AreEqual(2, groups.Length);
            Assert.AreEqual(groups.Min(), first, "The warning points at the lowest of two equal groups.");
            Assert.AreEqual(8, spawns.Count(e => f.Level.ZombieSpawns.OrderBy(p => Vector3.Distance(p.Position, e.Position)).First().Group == first));
        }

        /// <summary>It howls when the first of it can be there in a few seconds. When and where it comes out does not depend on that.</summary>
        [Test]
        public void AHordeHowlsWhenItIsNearAndComesOutAsEver()
        {
            (List<GameplayEvent> early, List<GameplayEvent> late) = (Horde(100f), Horde(4f));
            CollectionAssert.AreEqual(Spawns(early), Spawns(late));
            Assert.AreEqual(3f, SimTime.ToSeconds(First(early, GameplayEventType.ZombieSpawned) - First(early, GameplayEventType.HordeWarning)), 0.05f);
            Assert.AreEqual(First(early, GameplayEventType.ZombieSpawned), First(early, GameplayEventType.HordeStarted));
            // Some thirty metres are seven seconds on foot.
            Assert.That(SimTime.ToSeconds(First(late, GameplayEventType.HordeWarning) - First(late, GameplayEventType.ZombieSpawned)), Is.InRange(1.5f, 5f));
            Assert.AreEqual(3f, SimTime.ToSeconds(First(late, GameplayEventType.HordeStarted) - First(late, GameplayEventType.HordeWarning)), 0.05f, "The drums.");

            static uint First(List<GameplayEvent> log, GameplayEventType type) => log.First(e => e.Type == type).Tick;
            static List<(uint, Vector3)> Spawns(List<GameplayEvent> log) => log.Where(e => e.Type == GameplayEventType.ZombieSpawned).Select(e => (e.Tick, e.Position)).ToList();

            static List<GameplayEvent> Horde(float arrival)
            {
                // Everybody looks north, so there is room behind them.
                MatchFixture f = Arena(walls: false, before: m =>
                {
                    m.Config.Specials.budget = 0;
                    m.Config.Director.initialWanderers = 0;
                    m.Config.Director.openingGraceSeconds = m.Config.Director.buildUpMinSeconds = m.Config.Director.buildUpMaxSeconds = 1f;
                    m.Config.Director.hordeArrivalSeconds = arrival;
                });
                f.Sim.Context.Debug.Invulnerable = true;
                f.Seconds(16f);
                return f.Log.ToList();
            }
        }

        /// <summary>Cards make the team stronger, so more is sent against it.</summary>
        [TestCase(true, 24)]
        [TestCase(false, 16)]
        public void MoreZombiesComeWithTheRogueliteRules(bool roguelite, int expected)
        {
            MatchFixture f = Arena(before: m =>
            {
                m.Config.Roguelite.enabled = roguelite;
                m.Config.Roguelite.spawnMultiplier = 1.5f;
                m.Config.Specials.budget = 0;
                m.Config.Director.initialWanderers = 0;
                m.Config.Director.openingGraceSeconds = m.Config.Director.buildUpMinSeconds = m.Config.Director.buildUpMaxSeconds = 1f;
            });
            f.Seconds(3f);
            Assert.AreEqual(expected, f.Last(GameplayEventType.HordeWarning).Amount);
        }

        [Test]
        public void EnteringRestDropsWhatIsStillWaiting()
        {
            MatchFixture f = Arena();
            f.Config.Director.initialWanderers = 0;
            f.Config.Director.openingGraceSeconds = f.Config.Director.buildUpMinSeconds = f.Config.Director.buildUpMaxSeconds = 1f;
            f.Config.Director.difficultyCurve = new[] { new DifficultyPoint(0f, 0.3f, 40f, 10f, 1f) };
            int waiting = 0;
            for (int i = 0; i < 60 * 40 && f.Sim.Pacing != PacingPhase.Rest; i++)
            {
                waiting = f.Sim.PacingSystem.Queue.PendingCount;
                f.Ticks(1);
            }
            Assert.AreEqual(PacingPhase.Rest, f.Sim.Pacing);
            Assert.Greater(waiting, 0);
            Assert.AreEqual((byte)DeferReason.AliveCap, f.Last(GameplayEventType.SpawnDeferred).Param);
            Assert.AreEqual(0, f.Sim.PacingSystem.Queue.PendingCount);
            GameplayEvent pacing = f.Last(GameplayEventType.PacingChanged);
            Assert.AreEqual(((byte)PacingPhase.Rest, -1), (pacing.Param, pacing.ActorId));
        }
    }
}
