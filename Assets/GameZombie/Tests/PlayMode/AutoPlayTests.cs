using System.Collections;
using System.IO;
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
    /// <summary>Whole matches of six bots in the real level, stepped faster than real time.</summary>
    public class AutoPlayTests
    {
        private const int TicksPerFrame = 600, MatchLimitSeconds = 1200;

        private MatchRunner _runner;

        private IEnumerator Load()
        {
            void RemoveSession(Scene scene, LoadSceneMode mode) => Object.DestroyImmediate(Object.FindAnyObjectByType<MatchSession>());
            SceneManager.sceneLoaded += RemoveSession;
            SceneManager.LoadScene("Level_M1");
            yield return null;
            SceneManager.sceneLoaded -= RemoveSession;
            _runner = Object.FindAnyObjectByType<MatchRunner>();
            _runner.Paused = true;
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator AC14_AC17_AC18_AC19_AC20_AC32_BotsPlayAWholeMatch([Values(1, 2, 3)] int seed)
        {
            yield return Load();
            _runner.StartMatch(new MatchSetup { Seed = (ulong)seed, HumanPrimary = WeaponId.Rifle, AutoPlay = true });
            // The game waits for the obstacles too. Until they have cut the NavMesh every way leads straight through them.
            while (!_runner.Prepared) yield return null;
            var lines = new StringWriter();
            using var monitor = new MatchMonitor(_runner);
            using var logger = new MatchLogger(_runner, lines);
            while (_runner.View.Match.Phase != MatchPhase.Ended && _runner.View.Match.Elapsed < MatchLimitSeconds)
            {
                _runner.StepTicks(TicksPerFrame);
                yield return null;
            }

            MatchReport report = monitor.Report;
            Directory.CreateDirectory(".tmp/test-results");
            File.WriteAllText(".tmp/test-results/autoplay-" + seed + ".json", JsonUtility.ToJson(report, true));
            File.WriteAllText(".tmp/test-results/autoplay-" + seed + ".jsonl", lines.ToString());
            Assert.AreEqual(MatchPhase.Ended, _runner.View.Match.Phase, "No result after " + MatchLimitSeconds + " s.");
            Assert.AreEqual(0, report.spawnsInSight, "AC-17 sight: " + string.Join(", ", report.spawns.Where(s => s.seen).Select(s => s.kind + " " + s.position + " at " + s.seconds)));
            Assert.AreEqual(0, report.spawnsTooClose, "AC-17 distance");
            Assert.AreEqual(0, report.capViolations, "AC-19");
            Assert.LessOrEqual(report.longestBotBeyondLeashSeconds, 15f, "AC-14");
            Assert.LessOrEqual(report.longestChaserStillSeconds, 10f, "AC-20");
            Assert.AreEqual(0, report.hordesStartedInRest, "AC-18");
            Assert.AreEqual(0, report.botGateOrRadioWithHuman, "AC-32");
            string log = lines.ToString();
            foreach (string name in new[] { "matchStart", "phaseChanged", "hordeSpawned", "zombieKilled", "shotStats", "matchEnded" })
                StringAssert.Contains("\"event\":\"" + name + "\"", log);
            // The first gate opens long before a team of bots can be beaten.
            Assert.GreaterOrEqual(report.gatesOpened, 1, "AC-32");
            foreach (string phase in new[] { "BuildUp", "Peak", "Rest" })
                Assert.IsTrue(report.phases.Any(p => p.EndsWith(phase)), "AC-18 " + phase);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator BotsFightOnAfterTheHumanDies()
        {
            yield return Load();
            _runner.StartMatch(new MatchSetup { Seed = 4, HumanPrimary = WeaponId.Rifle });
            _runner.SetBrain(0, new HumanBrain(0f, 0f));
            while (!_runner.Prepared) yield return null;
            _runner.StepTicks(600);
            Assert.AreEqual(GateMode.Closed, _runner.View.Gate(0).Mode);
            for (int i = 0; i < 60 && _runner.View.Survivor(0).Life != LifeState.Dead; i++)
                _runner.Simulation.Damage.DamageSurvivor(0, new DamageInfo { Source = DamageSource.Debug, SourceId = -1, Amount = 100 });
            Assert.AreEqual(LifeState.Dead, _runner.View.Survivor(0).Life);
            for (int i = 0; i < 200 && _runner.View.Gate(0).Mode == GateMode.Closed && _runner.View.Match.Phase != MatchPhase.Ended; i++)
            {
                _runner.StepTicks(60);
                if (i % 10 == 0) yield return null;
            }
            Assert.AreNotEqual(GateMode.Closed, _runner.View.Gate(0).Mode, "AC-24: the bots go on and open the gate.");
        }
    }
}
