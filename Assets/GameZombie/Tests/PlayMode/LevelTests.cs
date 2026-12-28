using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GameZombie.Tests
{
    /// <summary>The real level with its real colliders and NavMesh, stepped by hand. Any logged error fails a test.</summary>
    public class LevelTests
    {
        private sealed class ScriptedBrain : ISurvivorBrain
        {
            public SurvivorCommand Command;
            public bool IsHuman => true;
            public void OnAttached(int survivorId) { }
            public void OnDetached() { }
            public SurvivorCommand Think(in BrainContext ctx) => Command;
        }

        private readonly List<GameplayEvent> _log = new List<GameplayEvent>();
        private readonly ScriptedBrain[] _brains = new ScriptedBrain[MatchSimulation.TeamSize];
        private MatchRunner _runner;
        private LevelDefinition _level;
        private readonly Vector3[] _corners = new Vector3[64];

        private MatchSimulation Sim => _runner.Simulation;

        private IEnumerator Load(bool zombies)
        {
            // Between Awake and Start, so the session never starts its own match.
            void RemoveSession(Scene scene, LoadSceneMode mode) => Object.DestroyImmediate(Object.FindAnyObjectByType<MatchSession>());
            SceneManager.sceneLoaded += RemoveSession;
            SceneManager.LoadScene("Level_M1");
            yield return null;
            SceneManager.sceneLoaded -= RemoveSession;

            _runner = Object.FindAnyObjectByType<MatchRunner>();
            _level = Object.FindAnyObjectByType<LevelDefinition>();
            if (!zombies) _level.ZombieSpawns = new ZombieSpawnPoint[0];
            _log.Clear();
            _runner.Paused = true;
            _runner.GameplayEventRaised += _log.Add;
            _runner.StartMatch(new MatchSetup { Seed = 7, HumanPrimary = WeaponId.Rifle });
            while (!_runner.Prepared) yield return null;
            for (int i = 0; i < _brains.Length; i++) _runner.SetBrain(i, _brains[i] = new ScriptedBrain());
            _runner.StepTicks(1);
        }

        private void Seconds(float seconds) => _runner.StepTicks(Mathf.RoundToInt(seconds * SimTime.TicksPerSecond));

        private void Place(int id, Vector3 position)
        {
            Sim.Context.Motors[id].Teleport(position);
            ref SurvivorState s = ref Sim.Context.Survivors[id];
            s.Position = s.PrevPosition = position;
            s.Velocity = Vector3.zero;
        }

        private void HoldGate(int id, int gate, float distance)
        {
            Vector3 position = _level.Gates[gate].SwitchPosition + Vector3.back * distance;
            position.y = 0f;
            Place(id, position);
            _brains[id].Command = new SurvivorCommand { Buttons = CommandButtons.Interact, InteractKind = InteractKind.OpenGate, InteractTargetId = gate };
        }

        private void Release(int id)
        {
            _brains[id].Command = default;
            _runner.StepTicks(1);
        }

        private bool PathThrough(int gate) =>
            Sim.Context.Nav.TryPath(_level.RegionAnchors[gate], _level.RegionAnchors[gate + 1], _corners, out _, out bool complete) && complete;

        private float Front(int from) => Enumerable.Range(from, _brains.Length - from).Max(id => Sim.Survivor(id).Position.z);

        [UnityTest]
        public IEnumerator MatchStartsWithSixSurvivorsAndWanderersOnTheNavMesh()
        {
            yield return Load(zombies: true);
            for (int a = 0; a < Sim.SurvivorCount; a++)
            {
                Assert.IsTrue(Sim.Context.Nav.TrySample(Sim.Survivor(a).Position, 0.3f, out _));
                for (int b = 0; b < a; b++) Assert.Greater(Vector3.Distance(Sim.Survivor(a).Position, Sim.Survivor(b).Position), 1f);
            }
            // Mannequins that wait for somebody to come by are zombies too, but not wanderers.
            int waiting = Enumerable.Range(0, Sim.Specials.Capacity).Count(i => Sim.Specials.Get(i).Kind != SpecialKind.None);
            Assert.AreEqual(Sim.Config.Director.initialWanderers, Sim.Zombies.AliveCount - waiting);
            Seconds(10f);
            for (int id = 0; id < Sim.SurvivorCount; id++) Assert.Less(Mathf.Abs(Sim.Survivor(id).Position.y), 0.2f, "Standing on the ground.");
            for (int slot = 0; slot < Sim.Zombies.Capacity; slot++)
                if (Sim.Zombies.Get(slot).Mode != ZombieMode.Inactive)
                    Assert.IsTrue(Sim.Context.Nav.TrySample(Sim.Zombies.Get(slot).Position, 0.3f, out _));
            yield return null;
        }

        [UnityTest]
        public IEnumerator AC31_GateHoldsTheTeamBackUntilThereIsRoomToWalkUnderIt([Values(0, 1)] int gate)
        {
            yield return Load(zombies: false);
            GateDef def = _level.Gates[gate];
            // Survivors 1 to 5 keep walking into the gate the whole time; survivor 0 works the switch.
            for (int id = 1; id < 6; id++)
            {
                Place(id, new Vector3(def.Center.x + (id - 3) * 0.72f, 0f, def.Center.z - 2f));
                _brains[id].Command = new SurvivorCommand { Move = Vector2.up };
            }
            Assert.IsFalse(PathThrough(gate));

            HoldGate(0, gate, 2.5f);
            Seconds(3f);
            Assert.AreEqual(GateMode.Closed, Sim.Gate(gate).Mode, "Too far away.");
            Release(0);
            HoldGate(0, gate, 0.8f);
            Seconds(1.4f);
            Release(0);
            Seconds(1f);
            Assert.AreEqual(GateMode.Closed, Sim.Gate(gate).Mode, "Released too early.");
            Assert.Less(Front(1), def.Center.z - 0.5f);

            HoldGate(0, gate, 0.8f);
            Seconds(1.6f);
            Assert.AreEqual(GateMode.Opening, Sim.Gate(gate).Mode);
            Seconds(5f);
            float progress = Sim.Gate(gate).Progress;
            Release(0);
            HoldGate(0, gate, 0.8f);
            Seconds(2f);
            Assert.Greater(Sim.Gate(gate).Progress, progress, "A second press does not start over.");
            Assert.AreEqual(1, _log.Count(e => e.Type == GameplayEventType.GateActivated));

            for (int tick = 0; !GateRules.LetsWalk(Sim, gate); tick++)
            {
                Assert.Less(tick, 60 * 40);
                Assert.IsFalse(PathThrough(gate));
                // It is the edge that holds them, so the first may slip through a little before the way counts as free.
                if (def.Size.y * Sim.Gate(gate).Progress < Sim.Config.Survivor.capsuleHeight - 0.1f) Assert.Less(Front(1), def.Center.z - 0.5f);
                _runner.StepTicks(1);
            }
            Assert.AreEqual(GateMode.Opening, Sim.Gate(gate).Mode, "It is still on its way up.");
            Assert.IsTrue(PathThrough(gate), "The path opens in the same step.");
            for (int tick = 0; Sim.Gate(gate).Mode == GateMode.Opening; tick++)
            {
                Assert.Less(tick, 60 * 40);
                Assert.IsTrue(PathThrough(gate));
                _runner.StepTicks(1);
            }
            for (int id = 1; id < 6; id++) Assert.Greater(Sim.Survivor(id).Position.z, def.Center.z + 1f, "Survivor " + id + " did not wait for the last bit.");
            Assert.AreEqual(GateMode.Open, Sim.Gate(gate).Mode);
            Assert.IsTrue(PathThrough(gate));
            Assert.AreEqual(GateMode.Closed, Sim.Gate(1 - gate).Mode);

            Place(0, new Vector3(def.Center.x, 0f, def.Center.z - 3.5f));
            _brains[0].Command = new SurvivorCommand { Move = Vector2.up };
            Seconds(3f);
            for (int id = 0; id < 6; id++) Assert.Greater(Sim.Survivor(id).Position.z, def.Center.z + 1f, "Survivor " + id + " walked through.");

            Seconds(30f);
            Assert.AreEqual(GateMode.Open, Sim.Gate(gate).Mode);
            Assert.IsTrue(PathThrough(gate));
            Assert.IsFalse(_level.GateBlockers[gate].enabled);
            yield return null;
        }

        [UnityTest]
        public IEnumerator GatesAreClosedAgainInTheNextMatch()
        {
            yield return Load(zombies: false);
            HoldGate(0, 0, 0.8f);
            Seconds(23f);
            Assert.AreEqual(GateMode.Open, Sim.Gate(0).Mode);
            _runner.StartMatch(new MatchSetup { Seed = 8, HumanPrimary = WeaponId.Rifle });
            _runner.StepTicks(1);
            Assert.AreEqual(GateMode.Closed, Sim.Gate(0).Mode);
            Assert.IsFalse(PathThrough(0));
            Assert.IsTrue(_level.GateBlockers[0].enabled);
            Assert.AreEqual(_level.Gates[0].Center.y, _level.GatePanels[0].position.y, 0.001f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator BulletsAndSightStopAtWallsAndClosedGates()
        {
            yield return Load(zombies: false);
            Vector3 eye = new Vector3(27f, 1.6f, 57f);
            Assert.IsFalse(Sim.Context.World.HasLineOfSight(eye, new Vector3(27f, 1.6f, 63f)));
            Assert.IsFalse(Sim.Context.World.HasLineOfSight(eye, new Vector3(35f, 1.6f, 57f)));
            Assert.IsTrue(Sim.Context.World.HasLineOfSight(eye, new Vector3(27f, 1.6f, 45f)));
            yield return null;
        }

        [UnityTest]
        public IEnumerator NoAlcoveSpawnIsInSightOfTheRoute()
        {
            yield return Load(zombies: true);
            ZombieSpawnPoint[] alcoves = _level.ZombieSpawns.Where(s => s.Group <= 17).ToArray();
            Assert.AreEqual(17 * 4, alcoves.Length);
            foreach (RouteNode node in _level.Route)
            foreach (ZombieSpawnPoint spawn in alcoves)
                Assert.IsFalse(Sim.Context.World.HasLineOfSight(node.Position + Vector3.up * 1.6f, spawn.Position + Vector3.up * 1.65f),
                    "Spawn " + spawn.Position + " seen from " + node.Position);
            yield return null;
        }
    }
}
