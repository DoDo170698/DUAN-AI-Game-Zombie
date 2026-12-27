using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Net;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace GameZombie.Tests
{
    /// <summary>
    /// The way of a player through a run: menu, first card, map, stage, map, stage, menu. The six survivors are bots that cannot
    /// be hurt, faster than real time. Any error in the log fails a test by itself.
    /// </summary>
    public class RunFlowTests
    {
        private const int TicksPerFrame = 600, StageLimitSeconds = 1500;

        private GameShell _shell;
        private PlayerFiles _files;

        private static string RunFile => PlayerFiles.PathOf("run.json");
        private static string DailyFile => PlayerFiles.PathOf("run-daily.json");
        private static string ProfileFile => PlayerFiles.PathOf("profile.json");
        private static MatchSession Session => Object.FindAnyObjectByType<MatchSession>();

        [UnitySetUp]
        public IEnumerator OpenMenu()
        {
            _files = new PlayerFiles();
            SceneManager.LoadScene(GameShell.MenuScene);
            yield return null;
            yield return null;
            _shell = Object.FindAnyObjectByType<GameShell>();
            _shell.Config.Run.enabled = true;
            _shell.ShowMainMenu();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Close()
        {
            if (_shell != null)
            {
                _shell.Settings.KeepFile();
                _shell.Menu.Clear();
                Object.Destroy(_shell.gameObject);
            }
            yield return null;
            SceneManager.LoadScene("PerfHorde");
            yield return null;
            _files.Restore();
            foreach (var session in Object.FindObjectsByType<PerfHordeSession>()) Object.Destroy(session.gameObject);
            yield return null;
        }

        private static IEnumerator Until(Func<bool> done, string what, float seconds = 120f)
        {
            float started = Time.realtimeSinceStartup;
            while (!done())
            {
                Assert.Less(Time.realtimeSinceStartup - started, seconds, what);
                yield return null;
            }
        }

        private void Press(string text)
        {
            GzButton button = _shell.Menu.Top.Query<GzButton>().Where(b => b.Title == text).First();
            Assert.IsNotNull(button, "No button \"" + text + "\"");
            Submit(button);
        }

        private static void Submit(VisualElement element)
        {
            using NavigationSubmitEvent e = NavigationSubmitEvent.GetPooled();
            e.target = element;
            element.SendEvent(e);
        }

        /// <param name="night">The kind of night to choose in between; below zero for a match without that question.</param>
        private IEnumerator PickCardAndLoad(string button, int night = -1)
        {
            Press(button);
            yield return null;
            if (night >= 0)
            {
                Assert.IsInstanceOf<DifficultyScreen>(_shell.Menu.Top);
                yield return new WaitForSecondsRealtime(0.3f);
                Submit(_shell.Menu.Top.Query(className: "gz-board").AtIndex(night));
                yield return null;
            }
            yield return PickCard();
        }

        private IEnumerator PickCard()
        {
            Assert.IsInstanceOf<JobScreen>(_shell.Menu.Top);
            _shell.PlayAs(MatchSession.PlayerId, false);
            yield return Arrive(null);
        }

        private IEnumerator Arrive(MatchSession before)
        {
            yield return Until(() => !_shell.IsLoading && Session != null && Session != before && Session.Runner.View != null, "the level is there");
            MatchRunner runner = Session.Runner;
            yield return Until(() => runner.Prepared, "the obstacles are ready", 10f);
            runner.Paused = true;
        }

        private IEnumerator LeaveToMenu()
        {
            _shell.OpenPause();
            yield return null;
            Assert.IsInstanceOf<PauseScreen>(_shell.Menu.Top);
            _shell.AbandonMatch();
            yield return Until(() => !_shell.IsLoading && _shell.Menu.Top is MainMenuScreen, "back in the menu");
            // What the old scene had is destroyed at the end of a frame.
            yield return null;
            yield return Resources.UnloadUnusedAssets();
        }

        /// <summary>Everything in any scene, also what survives a change of scenes.</summary>
        private static Dictionary<string, int> Things() =>
            Resources.FindObjectsOfTypeAll<GameObject>().Where(o => o.scene.IsValid()).GroupBy(o => o.scene.name + "/" + o.name).ToDictionary(g => g.Key, g => g.Count());

        private static int Listeners(object source, string name)
        {
            FieldInfo field = source.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.IsNotNull(field, name);
            return (field.GetValue(source) as Delegate)?.GetInvocationList().Length ?? 0;
        }

        private void NothingIsThereTwice()
        {
            Assert.AreEqual(1, Object.FindObjectsByType<GameShell>().Length);
            Assert.AreEqual(1, Object.FindObjectsByType<AudioListener>().Length);
            Assert.LessOrEqual(Object.FindObjectsByType<MatchSession>().Length, 1);
            Assert.IsFalse(AudioListener.pause);
        }

        private IEnumerator PlayStage()
        {
            MatchRunner runner = Session.Runner;
            runner.SetBrain(MatchSession.PlayerId, null);
            runner.Simulation.Context.Debug.Invulnerable = true;
            while (runner.View.Match.Phase != MatchPhase.Ended)
            {
                Assert.Less(runner.View.Match.Elapsed, StageLimitSeconds, "The team is stuck in " + SceneManager.GetActiveScene().name + ", phase " + runner.View.Match.Phase);
                runner.StepTicks(TicksPerFrame);
                yield return null;
            }
            Assert.AreEqual(MatchResult.StageCleared, runner.View.Match.Result);
        }

        /// <summary>-gz-stage 3 of somebody at the keyboard. The run he has kept is not touched.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator AStageIsEnteredDirectly()
        {
            var prefab = (GameShell)typeof(MainMenuSession).GetField("_shellPrefab", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(Object.FindAnyObjectByType<MainMenuSession>());
            Object.Destroy(_shell.gameObject);
            yield return null;
            File.WriteAllText(RunFile, "kept");
            _shell = GameShell.GetOrCreate(prefab, AutomationOptions.Parse(new[] { "-gz-stage", "3", "-gz-seed", "11" }));
            string scene = GameShell.SceneOf(_shell.Run.Plan);
            _shell.LoadStage(_shell.Run.Stage);
            yield return Arrive(null);
            Assert.AreEqual(scene, SceneManager.GetActiveScene().name);
            Assert.AreEqual((2, 11ul), ((int)Session.Runner.View.Run.State.Stage, Session.Runner.View.Run.State.Seed));
            Assert.AreNotEqual(0u, Session.Runner.View.Cards.Hand(0).Owned);
            Assert.AreEqual("kept", File.ReadAllText(RunFile));
        }

        [UnityTest, Timeout(1800000)]
        public IEnumerator TwoStagesAndBackToACleanMenu()
        {
            // The first match makes what is made once and kept.
            yield return PickCardAndLoad(UiText.Single);
            Assert.AreEqual(0, Session.Runner.View.Run.State.StageCount, "A match on its own.");
            Assert.AreEqual(GameShell.MatchScene, SceneManager.GetActiveScene().name);
            yield return LeaveToMenu();
            Assert.IsNull(_shell.Run.Carry);
            Dictionary<string, int> before = Things();
            int settings = Listeners(_shell.Settings, "Changed");

            yield return PickCardAndLoad(UiText.Run(_shell.Config.Run.stages.Count), RunVariant.Normal);
            int heard = 0;
            for (int stage = 0; stage < 2; stage++)
            {
                NothingIsThereTwice();
                MatchSession session = Session;
                Assert.AreEqual((stage, 4), ((int)session.Runner.View.Run.State.Stage, (int)session.Runner.View.Run.State.StageCount));
                Assert.AreEqual(0, _shell.Menu.Count);
                Assert.IsFalse(session.Hud.Board.IsOpen);
                int now = Listeners(session.Runner, "GameplayEventRaised");
                if (stage == 0) heard = now;
                Assert.AreEqual(heard, now, "Who listens to a match listens once, in every stage.");
                yield return PlayStage();

                yield return Until(() => _shell.IsLoading, "the way to the next stage begins", 5f);
                float started = Time.realtimeSinceStartup;
                RunMap map = _shell.GetComponent<UIDocument>().rootVisualElement.Q<RunMap>();
                yield return null;
                yield return null;
                Assert.AreEqual(1500f, map.resolvedStyle.width, 300f, "The map is shown, and wide enough to read.");
                Assert.AreEqual(map.resolvedStyle.width * 0.5f, map.resolvedStyle.height, 2f);
                yield return Arrive(session);
                Assert.GreaterOrEqual(Time.realtimeSinceStartup - started, 2.4f, "The map stays long enough.");
                Assert.AreEqual(stage + 1, _shell.Run.Carry.Stage);
                Assert.IsTrue(File.Exists(RunFile), "The run is kept at every safe room.");
            }
            NothingIsThereTwice();

            yield return LeaveToMenu();
            NothingIsThereTwice();
            Assert.IsNotNull(_shell.Run.Kept(out _), "Leaving is not losing.");
            Assert.IsNotNull(_shell.Menu.Top.Query<GzButton>().Where(b => b.Title == UiText.ContinueRun(RunVariant.Normal, 2, 4)).First());
            Assert.AreEqual(settings, Listeners(_shell.Settings, "Changed"));
            Dictionary<string, int> after = Things();
            string[] left = after.Where(t => t.Value > (before.TryGetValue(t.Key, out int count) ? count : 0)).Select(t => t.Key + " x" + t.Value).ToArray();
            Assert.IsEmpty(left, "Left behind: " + string.Join(", ", left));

            Press(UiText.ContinueRun(RunVariant.Normal, 2, 4));
            yield return Arrive(null);
            Assert.AreEqual(2, Session.Runner.View.Run.State.Stage);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator ALostRunShowsItsResultsAndTheNextOneBeginsAnew()
        {
            yield return PickCardAndLoad(UiText.Run(_shell.Config.Run.stages.Count), RunVariant.Normal);
            MatchRunner runner = Session.Runner;
            for (int id = 0; id < 6; id++)
                runner.Simulation.Damage.DamageSurvivor(id, new DamageInfo { Source = DamageSource.Debug, SourceId = -1, Amount = 1000 });
            runner.StepTicks(2);
            Assert.AreEqual(MatchPhase.Ended, runner.View.Match.Phase);
            yield return Until(() => _shell.Menu.Top is ResultsScreen, "the results", 5f);
            yield return null;
            Assert.IsNotNull(_shell.Menu.Top.Q<RunMap>());
            Assert.IsNull(_shell.Run.Carry);
            MatchSession old = Session;
            yield return new WaitForSecondsRealtime(0.6f);
            Press(UiText.PlayAgain);
            yield return null;
            Assert.IsInstanceOf<JobScreen>(_shell.Menu.Top);
            _shell.PlayAs(JobCards.SurvivorOf(Job.Vendor), false);
            yield return Arrive(old);
            RunViewState run = Session.Runner.View.Run.State;
            Assert.AreEqual((0, 4), ((int)run.Stage, (int)run.StageCount));
            int vendor = JobCards.SurvivorOf(Job.Vendor);
            Assert.AreEqual((vendor, vendor), (Session.Hud.PlayerId, (int)_shell.Run.Carry.Player), "Another job is another survivor.");
            Assert.IsTrue(Session.Runner.View.Survivor(vendor).IsHuman);
            Assert.IsFalse(Session.Runner.View.Survivor(0).IsHuman);
            Assert.AreEqual(1u << (int)CardId.C01, Session.Runner.View.Cards.Hand(vendor).Owned);
            NothingIsThereTwice();
        }

        /// <summary>From the board in the menu to the numbers of the match and the file of the player.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator TheNightThatWasChosenIsTheOneThatIsPlayed()
        {
            yield return PickCardAndLoad(UiText.Run(_shell.Config.Run.stages.Count), RunVariant.Easy);
            var night = new RunVariant(RunVariant.Easy, _shell.OwnCards);
            Assert.AreEqual(night, Session.Stage.Variant);
            Assert.AreEqual(ConfigHash.Of(night.Apply(_shell.Config), null), ConfigHash.Of(Session.Runner.View.Config, null));
            Assert.AreNotEqual(ConfigHash.Of(_shell.Config, null), ConfigHash.Of(Session.Runner.View.Config, null));
            StringAssert.Contains("\"lastDifficulty\": 0", File.ReadAllText(ProfileFile));
            yield return LeaveToMenu();
            yield return PickCardAndLoad(UiText.Single);
            Assert.AreEqual(ConfigHash.Of(_shell.Config, null), ConfigHash.Of(Session.Runner.View.Config, null), "A match on its own is the same for everybody.");
        }

        /// <summary>RP-09: the run of the day counts once, however it ends. Then it is practice.</summary>
        [UnityTest, Timeout(1800000)]
        public IEnumerator TheRunOfTheDayCountsOnce()
        {
            // Not at midnight.
            var noon = new DateTime(2026, 12, 27, 5, 0, 0, DateTimeKind.Utc);
            _shell.UtcNow = () => noon;
            _shell.ShowMainMenu();
            yield return null;
            Submit(_shell.Menu.Top.Q<DailySheet>());
            yield return null;
            Press(UiText.DailyGo);
            yield return null;
            Assert.IsFalse(File.Exists(ProfileFile), "Looking at the cards costs nothing.");
            yield return PickCard();
            StringAssert.Contains("\"day\": 20261227", File.ReadAllText(ProfileFile), "The turn is used before the level is there.");
            Assert.AreEqual((DailyRun.SeedOf(20261227, RunContent.Version), DailyRun.Variant), (Session.Runner.View.Run.State.Seed, Session.Stage.Variant));
            MatchSession before = Session;
            yield return PlayStage();
            yield return Arrive(before);
            DailyRow row = _shell.Daily.OfToday;
            Assert.AreEqual((1, false), (row.stages, row.closed));
            Assert.IsTrue(File.Exists(DailyFile) && !File.Exists(RunFile), "Beside the other run, not in its place.");
            yield return LeaveToMenu();
            Assert.AreEqual((true, true, false), (row.closed, row.left, File.Exists(DailyFile)), "Whoever leaves in the middle of a stage has lost.");
            (int points, int stages) = (row.score, row.stages);

            Submit(_shell.Menu.Top.Q<DailySheet>());
            yield return null;
            Press(UiText.DailyAgain);
            yield return null;
            yield return PickCard();
            Assert.IsTrue(_shell.Daily.Practice);
            MatchRunner runner = Session.Runner;
            Assert.AreEqual(DailyRun.SeedOf(20261227, RunContent.Version), runner.View.Run.State.Seed, "The same run.");
            for (int id = 0; id < 6; id++)
                runner.Simulation.Damage.DamageSurvivor(id, new DamageInfo { Source = DamageSource.Debug, SourceId = -1, Amount = 1000 });
            runner.StepTicks(2);
            yield return Until(() => _shell.Menu.Top is ResultsScreen, "the results", 5f);
            Assert.AreEqual(UiText.ScoreParts(_shell.Daily.Score, practice: true), _shell.Menu.Top.Q<Label>(className: "gz-score-line").text);
            Assert.AreEqual((points, stages, 1), (row.score, row.stages, _shell.Profile.Current.daily.Count), "Practice changes nothing in the list.");
            yield return new WaitForSecondsRealtime(0.6f);
            Press(UiText.ToMenu);
            yield return Until(() => !_shell.IsLoading && _shell.Menu.Top is MainMenuScreen, "back in the menu");
            Assert.IsFalse(_shell.PlaysDaily);
        }
    }
}
