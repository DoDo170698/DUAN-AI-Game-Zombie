using System.Linq;
using GameZombie.Host;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    public class GateAndRescueTests
    {
        private MatchFixture _m;
        [SetUp] public void SetUp() => _m = new MatchFixture();

        private void HoldGate(int id, int gate)
        {
            Vector3 position = _m.Level.Gates[gate].SwitchPosition + Vector3.left;
            position.y = 0f;
            _m.Place(id, position);
            _m.HoldInteract(id, InteractKind.OpenGate, gate);
        }

        [TestCase(0, 20f)]
        [TestCase(1, 30f)]
        public void AC31_GateOpensAfterItsTimeAndStaysOpen(int gate, float openSeconds)
        {
            HoldGate(0, gate);
            _m.Seconds(1.4f);
            Assert.AreEqual(GateMode.Closed, _m.Sim.Gate(gate).Mode);
            _m.Seconds(0.2f);
            Assert.AreEqual(GateMode.Opening, _m.Sim.Gate(gate).Mode);
            _m.Seconds(openSeconds - 0.3f);
            Assert.AreEqual(GateMode.Opening, _m.Sim.Gate(gate).Mode);
            Assert.Less(_m.Sim.Gate(gate).Progress, 1f);
            _m.Seconds(0.4f);
            Assert.AreEqual(GateMode.Open, _m.Sim.Gate(gate).Mode);
            Assert.AreEqual(1f, _m.Sim.Gate(gate).Progress);
            Assert.AreEqual(GateMode.Closed, _m.Sim.Gate(1 - gate).Mode);
            _m.Seconds(30f);
            Assert.AreEqual(GateMode.Open, _m.Sim.Gate(gate).Mode);
            Assert.AreEqual(1, _m.Count(GameplayEventType.GateActivated));
            Assert.AreEqual(1, _m.Count(GameplayEventType.GateOpened));
            Assert.AreEqual(GateMode.Open, _m.World.AppliedGates.Last(g => g.Id == gate).Mode);
        }

        [Test]
        public void AC31_ReleasingOrLeavingKeepsGateClosed()
        {
            HoldGate(0, 0);
            _m.Seconds(1.4f);
            _m.Release(0);
            Assert.AreEqual(0f, _m.S(0).ActionProgress);
            _m.HoldInteract(0, InteractKind.OpenGate, 0);
            _m.Seconds(1.4f);
            _m.Place(0, new Vector3(-10f, 0f, 5f));
            _m.Seconds(5f);
            Assert.AreEqual(GateMode.Closed, _m.Sim.Gate(0).Mode);
        }

        [Test]
        public void AC31_SecondPressDoesNotRestart()
        {
            HoldGate(0, 0);
            _m.Seconds(6.5f);
            float progress = _m.Sim.Gate(0).Progress;
            HoldGate(1, 0);
            _m.Seconds(3f);
            Assert.Greater(_m.Sim.Gate(0).Progress, progress);
            Assert.AreEqual(1, _m.Count(GameplayEventType.GateActivated));
            Assert.AreEqual(1, _m.Rejections(RejectReason.WrongState));
            Assert.AreEqual(HoldAction.None, _m.S(1).Action);
        }

        /// <summary>The gate rises for twenty seconds, and nobody has to wait for the last of them.</summary>
        [Test]
        public void AC31_NobodyPassesUntilThereIsRoomToWalkUnderIt()
        {
            HoldGate(0, 0);
            _m.Place(1, new Vector3(0f, 0f, 18f));
            _m.Brains[1].Command.Move = Vector2.up;
            while (!GateRules.LetsWalk(_m.Sim, 0))
            {
                _m.Ticks(1);
                Assert.Less(_m.Sim.Match.Tick, 60 * 25);
                if (!GateRules.LetsWalk(_m.Sim, 0)) Assert.Less(_m.S(1).Position.z, 19.6f);
            }
            _m.Seconds(1f);
            Assert.Greater(_m.S(1).Position.z, 21f);
            Assert.AreEqual(GateMode.Opening, _m.Sim.Gate(0).Mode, "It is still on its way up.");
        }

        [Test]
        public void AC31_GateMakesNoiseOnlyWhileOpening()
        {
            HoldGate(0, 0);
            var probe = new NoiseProbe();
            _m.Sim.Context.Horde = probe;
            probe.Bus = _m.Sim.Context.Noise;
            _m.Seconds(40f);
            foreach (NoiseEvent noise in probe.Heard.Where(n => n.Kind == NoiseKind.Gate))
            {
                Assert.AreEqual(40f, noise.Radius);
                Assert.AreEqual(_m.Level.Gates[0].Center, noise.Position);
                Assert.AreEqual(-1, noise.SourceSurvivorId, "No survivor is the source, so its region comes from the position.");
            }
            Assert.AreEqual(4, probe.Heard.Count(n => n.Kind == NoiseKind.Gate));
        }

        [Test]
        public void NoiseReachesZombiesOnceAndCarriesItsSource()
        {
            var probe = new NoiseProbe { Bus = _m.Sim.Context.Noise };
            _m.Sim.Context.Horde = probe;
            _m.Sim.Noise.Emit(new NoiseEvent { Kind = NoiseKind.Voice, Radius = 9f, SourceSurvivorId = 2 });
            _m.Hold(1, CommandButtons.Fire);
            _m.Ticks(3);
            Assert.AreEqual(1, probe.Heard.Count(n => n.Kind == NoiseKind.Voice));
            Assert.AreEqual(1, probe.Heard.Single(n => n.Kind == NoiseKind.Gunshot).SourceSurvivorId);
        }

        [TestCase(0f, 210f)]
        [TestCase(300f, 200f)]
        [TestCase(400f, 150f)]
        public void HoldoutLengthDependsOnArrivalTime(float elapsed, float expected) =>
            Assert.AreEqual(expected, MatchFlow.HoldoutSeconds(new RescueConfig(), elapsed));

        private void CallRescue()
        {
            _m.Place(0, new Vector3(19f, 0f, 60f));
            _m.HoldInteract(0, InteractKind.CallRescue, 0);
            _m.Seconds(2.1f);
            Assert.AreEqual(MatchPhase.Holdout, _m.Sim.Match.Phase);
            _m.Release(0);
        }

        private void ReachBoarding()
        {
            CallRescue();
            for (int i = 0; i < 60 * 211 && _m.Sim.Match.Phase == MatchPhase.Holdout; i++) _m.Ticks(1);
            Assert.AreEqual(MatchPhase.Boarding, _m.Sim.Match.Phase);
        }

        private void PlaceInZone(int id) => _m.Place(id, _m.Level.RescueZoneCenter + new Vector3(id - 2.5f, 0f, 0f));

        [Test]
        public void AC22_SecondCallDoesNotRestartTheClock()
        {
            CallRescue();
            float length = _m.Sim.Match.HoldoutSeconds;
            Assert.AreEqual(210f, length);
            _m.Seconds(10f);
            float left = _m.Sim.Match.PhaseTimeLeft;
            _m.HoldInteract(0, InteractKind.CallRescue, 0);
            _m.Seconds(3f);
            Assert.AreEqual(left - 3f, _m.Sim.Match.PhaseTimeLeft, 0.02f);
            Assert.AreEqual(length, _m.Sim.Match.HoldoutSeconds);
            Assert.AreEqual(1, _m.Count(GameplayEventType.RescueCalled));
            Assert.AreEqual(1, _m.Rejections(RejectReason.WrongState));
        }

        [Test]
        public void AC22_ZoneClosesAfterThirtySecondsAndHealthyInsideWins()
        {
            ReachBoarding();
            Assert.AreEqual(210f, (_m.Last(GameplayEventType.RescueArrived).Tick - _m.Last(GameplayEventType.RescueCalled).Tick) / 60f);
            PlaceInZone(0);
            PlaceInZone(1);
            _m.Down(1);
            _m.Kill(2);
            _m.Seconds(29.9f);
            Assert.AreEqual(MatchPhase.Boarding, _m.Sim.Match.Phase, "Living survivors outside prevent an early close.");
            _m.Seconds(0.2f);
            Assert.AreEqual(MatchResult.Won, _m.Sim.Match.Result);
            Assert.AreEqual(2, _m.Sim.Match.EscapedCount);
            Assert.AreEqual(SurvivorOutcome.Escaped, _m.S(0).Stats.Outcome);
            Assert.AreEqual(SurvivorOutcome.Escaped, _m.S(1).Stats.Outcome);
            Assert.AreEqual(SurvivorOutcome.Dead, _m.S(2).Stats.Outcome);
            Assert.AreEqual(SurvivorOutcome.LeftBehind, _m.S(3).Stats.Outcome);
            Assert.AreEqual(1800, (int)(_m.Last(GameplayEventType.ZoneClosed).Tick - _m.Last(GameplayEventType.RescueArrived).Tick));
        }

        [Test]
        public void AC22_ClosesEarlyWhenEveryLivingSurvivorIsInside()
        {
            ReachBoarding();
            _m.Kill(5);
            for (int id = 0; id < 5; id++) PlaceInZone(id);
            _m.Down(4);
            _m.Seconds(2f);
            _m.Place(3, new Vector3(50f, 0f, 60f));
            _m.Ticks(1);
            PlaceInZone(3);
            _m.Seconds(2.9f);
            Assert.AreEqual(MatchPhase.Boarding, _m.Sim.Match.Phase, "Leaving restarts the three seconds.");
            _m.Seconds(0.2f);
            Assert.AreEqual(MatchResult.Won, _m.Sim.Match.Result);
            Assert.AreEqual(5, _m.Sim.Match.EscapedCount);
        }

        [Test]
        public void AC23_WholeTeamDownLosesAndResultIsFinal()
        {
            _m.Ticks(1);
            for (int id = 0; id < 5; id++) _m.Down(id);
            _m.Kill(4);
            _m.Ticks(1);
            Assert.AreEqual(MatchResult.None, _m.Sim.Match.Result);
            _m.Down(5);
            _m.Ticks(1);
            Assert.AreEqual(MatchResult.Lost, _m.Sim.Match.Result);
            Assert.AreEqual(LossReason.TeamDown, _m.Sim.Match.Reason);
            Assert.AreEqual(SurvivorOutcome.LeftBehind, _m.S(0).Stats.Outcome);
            Assert.AreEqual(SurvivorOutcome.Dead, _m.S(4).Stats.Outcome);
            MatchState final = _m.Sim.Match;
            _m.Seconds(60f);
            Assert.AreEqual(final, _m.Sim.Match);
            Assert.AreEqual(1, _m.Count(GameplayEventType.MatchEnded));
        }

        [Test]
        public void AC23_EmptyZoneLoses()
        {
            ReachBoarding();
            PlaceInZone(1);
            _m.Down(1);
            _m.Seconds(30.1f);
            Assert.AreEqual(MatchResult.Lost, _m.Sim.Match.Result);
            Assert.AreEqual(LossReason.ZoneEmpty, _m.Sim.Match.Reason);
            Assert.AreEqual(0, _m.Sim.Match.EscapedCount);
        }

        [Test]
        public void AC23_TieIsALoss()
        {
            ReachBoarding();
            PlaceInZone(0);
            uint closing = _m.Last(GameplayEventType.RescueArrived).Tick + 1800;
            while (_m.Sim.Match.Tick < closing - 1) _m.Ticks(1);
            Assert.AreEqual(MatchResult.None, _m.Sim.Match.Result);
            for (int id = 0; id < 6; id++) _m.Down(id);
            _m.Ticks(1);
            Assert.AreEqual(MatchResult.Lost, _m.Sim.Match.Result);
            Assert.AreEqual(LossReason.TeamDown, _m.Sim.Match.Reason);
        }

        [Test]
        public void RunnerStepsMatchRaisesEventsAndDetachesBrains()
        {
            var owner = new GameObject("runner");
            try
            {
                var runner = owner.AddComponent<MatchRunner>();
                Assert.Throws<System.InvalidOperationException>(() => runner.StartMatch(new MatchSetup()));
                var world = new FlatWorld();
                runner.Configure(new MatchWorld
                {
                    Config = new MatchConfig(), Level = MatchFixture.CreateLevel(), World = world, Nav = world, Gates = world,
                    Motors = Enumerable.Range(0, 6).Select(_ => (ISurvivorMotor)new FakeMotor(world)).ToArray()
                });
                runner.StartMatch(new MatchSetup { Seed = 9 });
                var brain = new ScriptedBrain { Human = true };
                runner.SetBrain(0, brain);
                int started = 0, brainChanged = 0;
                runner.GameplayEventRaised += e =>
                {
                    if (e.Type == GameplayEventType.MatchStarted) started++;
                    if (e.Type == GameplayEventType.BrainChanged) brainChanged++;
                };
                runner.StepTicks(120);
                Assert.AreEqual(120u, runner.View.Match.Tick);
                Assert.AreEqual(2f, runner.View.Match.Elapsed, 1e-4f);
                Assert.AreEqual(9UL, runner.View.Match.Seed);
                Assert.AreEqual(1, started);
                Assert.AreEqual(1, brainChanged);
                runner.SetBrain(0, null);
                Assert.IsFalse(brain.Attached);
                runner.AbortMatch();
                Assert.IsNull(runner.View);
            }
            finally
            {
                Object.DestroyImmediate(owner);
            }
        }

        /// <summary>Records the noises a horde would hear.</summary>
        private sealed class NoiseProbe : IZombieHordeCombat
        {
            public int UndisturbedCount => 0;
            private readonly EmptyHorde _empty = new EmptyHorde();
            public readonly System.Collections.Generic.List<NoiseEvent> Heard = new System.Collections.Generic.List<NoiseEvent>();
            public NoiseBus Bus;

            public void Tick(uint tick, float dt)
            {
                for (int i = 0; i < Bus.Count; i++) Heard.Add(Bus[i]);
            }

            public int Capacity => 0;
            public int AliveCount => 0;
            public ref readonly ZombieState Get(int slot) => ref _empty.Get(slot);
            public bool TrySpawn(in SpawnRequest request, out ZombieHandle handle) => _empty.TrySpawn(request, out handle);
            public void Despawn(ZombieHandle handle) { }
            public int QueryRadius(Vector3 center, float radius, int[] slots) => 0;
            public DamageResult ApplyDamage(ZombieHandle zombie, in DamageInfo info) => DamageResult.Ignored;
            public void ApplyShove(ZombieHandle zombie, Vector3 direction, float knockback, float stunSeconds) { }
            public int RaycastNearest(Vector3 origin, Vector3 dir, float maxDist, out HitZone zone, out float dist) =>
                _empty.RaycastNearest(origin, dir, maxDist, out zone, out dist);
            public int RaycastNearest(Vector3 origin, Vector3 dir, float maxDist, int[] ignoredSlots, int ignoredCount,
                out HitZone zone, out float dist) => _empty.RaycastNearest(origin, dir, maxDist, out zone, out dist);
        }
    }
}
