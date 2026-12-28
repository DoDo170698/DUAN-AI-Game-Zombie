using System.Collections;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GameZombie.Tests
{
    /// <summary>
    /// A roller gate holds back only what its edge still reaches: whoever crouches gets through early, upright a little later, and
    /// nobody waits until it is all the way up. In the real level with the real bodies, as a player reported it.
    /// </summary>
    public class GateWalkTests
    {
        private const int Walker = 0, Opener = 1, GateId = 0;
        /// <summary>The body is thicker than a point and moves on while the edge rises.</summary>
        private const float Slack = 0.25f;

        private sealed class HeldBrain : ISurvivorBrain
        {
            public SurvivorCommand Command;
            public bool IsHuman => true;
            public void OnAttached(int survivorId) { }
            public void OnDetached() { }
            public SurvivorCommand Think(in BrainContext ctx) => Command;
        }

        private readonly HeldBrain[] _brains = new HeldBrain[MatchSimulation.TeamSize];
        private readonly Vector3[] _corners = new Vector3[32];
        private MatchRunner _runner;
        private GateDef _gate;

        private MatchSimulation Sim => _runner.Simulation;
        private GateState Gate => _runner.View.Gate(GateId);
        /// <summary>From the ground to the lower edge of the gate.</summary>
        private float Opening => _gate.Size.y * Gate.Progress;
        private Vector3 Threshold => _gate.Center + Vector3.down * (_gate.Size.y * 0.5f);

        [UnityTest, Timeout(180000)]
        public IEnumerator ASurvivorGetsThroughAsSoonAsTheBodyFits([Values(true, false)] bool crouched)
        {
            yield return Load();
            SurvivorConfig body = Sim.Config.Survivor;
            float height = crouched ? body.crouchCapsuleHeight : body.capsuleHeight;
            Assert.Greater(_gate.Size.y, height + 0.5f, "Otherwise this proves nothing.");
            Put(Walker, Threshold + Vector3.back * 1.2f);
            CommandButtons stance = crouched ? CommandButtons.Crouch : CommandButtons.None;
            _brains[Walker].Command = new SurvivorCommand { Move = Vector2.up, Buttons = stance };

            float beyond = _gate.Center.z + _gate.Size.z * 0.5f + body.capsuleRadius;
            for (int tick = 0; Sim.Survivor(Walker).Position.z < beyond; tick++)
            {
                Assert.AreNotEqual(GateMode.Open, Gate.Mode, "Still held back when the gate is all the way up.");
                Assert.Less(tick, SimTime.TicksPerSecond * 60);
                if (Opening < height - 0.1f) Assert.Less(Sim.Survivor(Walker).Position.z, _gate.Center.z, "Goes through the gate itself.");
                _runner.StepTicks(1);
                if (tick % 30 == 0) yield return null;
            }
            Assert.That(Opening, Is.InRange(height - 0.1f, height + Slack), "Metres of the way that are free when the body is through.");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator BotsTakeTheWayBeforeTheGateIsAllTheWayUp()
        {
            yield return Load();
            Vector3 before = Threshold + Vector3.back * 2f, after = Threshold + Vector3.forward * 2f;
            Assert.IsFalse(Leads(before, after), "Shut.");
            for (int tick = 0; !Leads(before, after); tick++)
            {
                Assert.AreNotEqual(GateMode.Open, Gate.Mode, "Their way is only free when the gate is all the way up.");
                Assert.Less(tick, SimTime.TicksPerSecond * 60);
                _runner.StepTicks(1);
                if (tick % 30 == 0) yield return null;
            }
            Assert.That(Opening, Is.InRange(Sim.Config.Survivor.capsuleHeight, GateRules.WalkHeight + 0.1f));
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator WhoeverCrouchesUnderTheEdgeStandsUpOnlyWhenThereIsRoom()
        {
            yield return Load();
            SurvivorConfig body = Sim.Config.Survivor;
            _brains[Walker].Command = new SurvivorCommand { Buttons = CommandButtons.Crouch };
            for (int tick = 0; Opening < body.crouchCapsuleHeight + 0.15f; tick++)
            {
                Assert.Less(tick, SimTime.TicksPerSecond * 60);
                _runner.StepTicks(1);
            }
            Put(Walker, Threshold);
            _runner.StepTicks(2);
            _brains[Walker].Command = default;
            for (int tick = 0; Sim.Survivor(Walker).Crouching; tick++)
            {
                Assert.Less(tick, SimTime.TicksPerSecond * 60);
                _runner.StepTicks(1);
                if (tick % 30 == 0) yield return null;
            }
            Assert.That(Opening, Is.InRange(body.capsuleHeight - 0.1f, body.capsuleHeight + Slack));
        }

        private bool Leads(Vector3 from, Vector3 to) =>
            Sim.Context.Nav.TryPath(from, to, _corners, out int count, out bool complete) && complete && count > 0 && Length(count) < 6f;

        private float Length(int count)
        {
            float length = 0f;
            for (int i = 1; i < count; i++) length += Vector3.Distance(_corners[i - 1], _corners[i]);
            return length;
        }

        /// <summary>Nobody but the one who opens the gate does anything, and no zombie comes.</summary>
        private IEnumerator Load()
        {
            void RemoveSession(Scene scene, LoadSceneMode mode) => Object.DestroyImmediate(Object.FindAnyObjectByType<MatchSession>());
            SceneManager.sceneLoaded += RemoveSession;
            SceneManager.LoadScene("Level_M1");
            yield return null;
            SceneManager.sceneLoaded -= RemoveSession;

            _runner = Object.FindAnyObjectByType<MatchRunner>();
            Object.FindAnyObjectByType<LevelDefinition>().ZombieSpawns = new ZombieSpawnPoint[0];
            _runner.Paused = true;
            _runner.StartMatch(new MatchSetup { Seed = 7, HumanPrimary = WeaponId.Rifle });
            for (int i = 0; i < _brains.Length; i++) _runner.SetBrain(i, _brains[i] = new HeldBrain());
            while (!_runner.Prepared) yield return null;
            _runner.StepTicks(1);
            _gate = _runner.View.Level.Gates[GateId];

            Vector3 hand = _gate.SwitchPosition;
            Put(Opener, new Vector3(hand.x, Threshold.y, hand.z - 0.7f));
            _brains[Opener].Command = new SurvivorCommand { Buttons = CommandButtons.Interact, InteractKind = InteractKind.OpenGate, InteractTargetId = GateId };
            for (int tick = 0; Gate.Mode == GateMode.Closed; tick++)
            {
                Assert.Less(tick, SimTime.TicksPerSecond * 10, "The gate does not open.");
                _runner.StepTicks(1);
            }
            _brains[Opener].Command = default;
        }

        private void Put(int id, Vector3 feet)
        {
            feet += Vector3.up * 0.02f;
            Sim.Context.Motors[id].Teleport(feet);
            ref SurvivorState s = ref Sim.Context.Survivors[id];
            s.Position = s.PrevPosition = feet;
            s.Velocity = Vector3.zero;
        }
    }
}
