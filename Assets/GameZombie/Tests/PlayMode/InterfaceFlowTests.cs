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
using UnityEngine.UIElements;
using GraphicsTier = GameZombie.Client.GraphicsTier;

namespace GameZombie.Tests
{
    /// <summary>The game with its real session, shell, HUD and sound, but without anybody at the keyboard.</summary>
    public partial class InterfaceFlowTests
    {
        private sealed class HeldBrain : ISurvivorBrain
        {
            public CommandButtons Buttons;
            public bool IsHuman => true;
            public void OnAttached(int survivorId) { }
            public void OnDetached() { }
            public SurvivorCommand Think(in BrainContext ctx) => new SurvivorCommand { Buttons = Buttons };
        }

        /// <summary>A test must never open the microphone of the machine.</summary>
        private sealed class QuietMicrophone : IMicrophone
        {
            public string[] Names { get; } = { "Test" };
            public int Length => 16000;
            public int Position { get; private set; }
            public bool Open(string name) => true;
            public void Close() => Position = 0;
            public void Read(float[] block, int from) { }
        }

        private MatchSession _session;

        private GameShell Shell => _session.Shell;
        private MatchRunner Runner => _session.Runner;

        private PlayerFiles _files;
        /// <summary>A test that looks at both languages sets it before it opens anything.</summary>
        private bool _english;

        [SetUp]
        public void PutFilesAside() => _files = new PlayerFiles();

        private IEnumerator Load()
        {
            SceneManager.LoadScene("Level_M1");
            yield return null;
            yield return null;
            _session = Object.FindAnyObjectByType<MatchSession>();
            Assert.IsNotNull(Runner.View);
            if (!_english) yield break;
            Shell.Speak(GameLanguage.En);
            // The HUD sees it by itself.
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator CloseShell()
        {
            var shell = Object.FindAnyObjectByType<GameShell>();
            if (shell != null)
            {
                shell.Settings.KeepFile();
                shell.Menu.Clear();
                Object.Destroy(shell.gameObject);
            }
            SceneManager.LoadScene("PerfHorde");
            yield return null;
            _files.Restore();
            foreach (var session in Object.FindObjectsByType<PerfHordeSession>()) Object.Destroy(session.gameObject);
            yield return null;
        }

        internal static bool Visible(VisualElement element)
        {
            for (; element != null; element = element.parent)
                if (element.resolvedStyle.display == DisplayStyle.None) return false;
            return true;
        }

        private bool Shows(string text) => _session.Hud.Root.Query<Label>().ToList().Any(l => l.text.Contains(text) && Visible(l));

        [UnityTest]
        public IEnumerator EscGoesBackExactlyOneLevel()
        {
            yield return Load();
            MenuStack menu = Shell.Menu;
            Assert.IsTrue(menu.OnPausePressed());
            yield return null;
            Assert.IsInstanceOf<PauseScreen>(menu.Top);
            Assert.IsTrue(Runner.Paused);
            menu.Open(new SettingsScreen(Shell));
            yield return null;
            Assert.AreEqual(2, menu.Count);
            menu.OnPausePressed();
            yield return null;
            Assert.AreEqual(1, menu.Count);
            Assert.IsTrue(Runner.Paused);
            menu.OnPausePressed();
            yield return null;
            Assert.AreEqual(0, menu.Count);
            Assert.IsFalse(Runner.Paused);
            menu.OnPausePressed();
            yield return null;
            Assert.AreEqual(1, menu.Count, "The third Esc opens the pause menu again.");
            menu.OnPausePressed();
        }

        internal static void Submit(VisualElement element)
        {
            using NavigationSubmitEvent e = NavigationSubmitEvent.GetPooled();
            e.target = element;
            element.SendEvent(e);
        }

        /// <summary>The panel as a picture for the eye, since a test run has no window.</summary>
        internal static IEnumerator Picture(GameShell shell, string name)
        {
            PanelSettings panel = shell.GetComponent<UIDocument>().panelSettings;
            var target = new RenderTexture(1920, 1080, 24);
            panel.targetTexture = target;
            for (int i = 0; i < 4; i++) yield return null;
            var picture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            RenderTexture.active = target;
            picture.ReadPixels(new Rect(0f, 0f, target.width, target.height), 0, 0);
            RenderTexture.active = null;
            panel.targetTexture = null;
            Directory.CreateDirectory(".tmp/test-results/pictures");
            File.WriteAllBytes(".tmp/test-results/pictures/" + name + (UiText.English ? "-en" : "") + ".png", picture.EncodeToPNG());
            Object.Destroy(picture);
            target.Release();
            Object.Destroy(target);
        }

        [UnityTest]
        public IEnumerator AC35_TheMenuOpensTheCredits()
        {
            SceneManager.LoadScene("MainMenu");
            yield return null;
            yield return null;
            var shell = Object.FindAnyObjectByType<GameShell>();
            GzButton open = shell.Menu.Top.Query<GzButton>().Where(b => b.Q<Label>().text == UiText.Credits).First();
            open.Focus();
            Submit(open);
            yield return null;
            Assert.IsInstanceOf<CreditsScreen>(shell.Menu.Top);
            yield return Picture(shell, "credits");
            string[] shown = shell.Menu.Top.Query<Label>(className: "gz-credit").ToList().Select(l => l.text.Replace("\u200B", "")).ToArray();
            CollectionAssert.AreEqual(CreditsFile.Read(shell.Credits), shown);
            var scroll = shell.Menu.Top.Q<ScrollView>();
            foreach (Label line in scroll.Query<Label>().ToList())
                Assert.LessOrEqual(line.worldBound.xMax, scroll.contentViewport.worldBound.xMax + 0.5f, line.text);
            Assert.IsTrue(shell.Menu.Top.OnMove(1));
            Assert.Greater(scroll.scrollOffset.y, 0f);
            scroll.scrollOffset = new Vector2(0f, 1e6f);
            yield return Picture(shell, "credits-end");
            Assert.IsTrue(shell.Menu.OnPausePressed());
            Assert.IsInstanceOf<MainMenuScreen>(shell.Menu.Top);
            Assert.AreEqual(open, shell.Menu.Top.focusController.focusedElement);
            yield return Picture(shell, "menu");
            shell.Menu.Open(new SettingsScreen(shell));
            yield return Picture(shell, "settings");
        }

        /// <summary>Every row changes its own value with the keyboard, and a reset brings all of them back.</summary>
        [UnityTest]
        public IEnumerator EverySettingHasARowThatChangesIt([Values(false, true)] bool english)
        {
            _english = english;
            yield return Load();
            GameSettings Now() => Shell.Settings.Current;
            Shell.Voice.Use(new QuietMicrophone());
            Shell.Settings.Reset();
            var screen = new SettingsScreen(Shell);
            Shell.Menu.Open(screen);
            yield return null;
            int level = QualitySettings.GetQualityLevel();
            // The first one makes the screen again: TheLanguageChangesInTheMiddleOfAMatch.
            VisualElement[] Rows() => screen.Query(className: "gz-control").Where(c => c is IAdjustable).ToList().Skip(1).ToArray();
            VisualElement[] rows = Rows();
            Assert.AreEqual(17, rows.Length);
            // The lines and the teammates are as loud as they get; the subtitles, the player's own lines and the flashlight are on by default. The other switches are off.
            for (int i = 0; i < rows.Length; i++) ((IAdjustable)rows[i]).Adjust(i >= 2 && i <= 4 || i == 7 || i == 14 ? -1 : 1);
            Assert.AreEqual(1.1f, Now().mouseSensitivity, 1e-4f);
            Assert.AreEqual(85, Now().masterVolume);
            Assert.AreEqual(95, Now().speechVolume);
            Assert.AreEqual(95, Now().voiceVolume);
            Assert.IsFalse(Now().subtitles);
            Assert.IsTrue(Now().soundCaptions);
            Assert.IsNotNull(_session.Hud.Captions, "They are there at once.");
            Assert.AreEqual(TeamTalk.Important, Now().teamTalk);
            Assert.IsFalse(Now().ownTalk);
            Assert.IsTrue(Now().longWarnings);
            Assert.IsTrue(Now().reduceFlashes);
            Assert.IsTrue(Now().reduceCameraShake);
            Assert.AreEqual(GraphicsTier.Ultra, Now().qualityTier);
            Assert.IsTrue(Now().motionBlur);
            Assert.AreEqual(55, Now().brightness);
            Assert.IsFalse(Now().flashlight);
            Assert.IsTrue(Now().reduceGore);
            Assert.AreEqual(MicMode.Hold, Now().micMode);
            rows = Rows();
            Assert.AreEqual(20, rows.Length, "A microphone that is on has a switch for the team, a device and a threshold.");
            bool Says(string text) => screen.Query<Label>().ToList().Any(l => l.text == text && Visible(l));
            Assert.IsTrue(Says(UiText.MicPrivacy) && Says(UiText.MicPrivacyCoop));
            for (int i = 17; i < rows.Length; i++) ((IAdjustable)rows[i]).Adjust(1);
            Assert.IsTrue(Now().voiceToTeam);
            Assert.IsTrue(Says(UiText.MicPrivacyTeam) && Says(UiText.MicPrivacyTeamLine) && !Says(UiText.MicPrivacy), "It says what is true now.");
            Assert.AreEqual("Test", Now().micDevice);
            Assert.AreEqual(35, Now().micThreshold);
            yield return null;
            foreach (Label name in screen.Query(className: "gz-segment__cell").Descendents<Label>().ToList()) Assert.IsTrue(IsWhole(name), "Cut off beside its tick: " + name.text);
            yield return Picture(Shell, "settings-changed");
            // Two frames for the row to grow and to scroll.
            Rect view = screen.Q<ScrollView>().contentViewport.worldBound;
            foreach (VisualElement control in screen.Query(className: "gz-control").ToList())
            {
                control.Focus();
                yield return null;
                yield return null;
                Assert.LessOrEqual(control.worldBound.yMax, screen.worldBound.yMax, "A control is below the edge of the screen.");
                if (!(control is IAdjustable)) continue;
                Assert.LessOrEqual(control.worldBound.yMax, view.yMax + 0.5f, "The focus is below what the rows show.");
                Assert.GreaterOrEqual(control.worldBound.yMin, view.yMin - 0.5f, "The focus is above what the rows show.");
            }
            yield return Picture(Shell, "settings-microphone");
            string defaults = new GameSettings { language = Now().language }.ToJson();
            Shell.Settings.Reset();
            Assert.AreEqual(defaults, Now().ToJson());
            Shell.Settings.KeepFile();
            QualitySettings.SetQualityLevel(level, true);
        }

        [UnityTest]
        public IEnumerator TheHudShowsHowLoudThePlayerIsAndWhetherZombiesHear()
        {
            yield return Load();
            Shell.Voice.Use(new QuietMicrophone());
            var alerted = new GameplayEvent { Type = GameplayEventType.ZombieAlerted, ActorId = MatchSession.PlayerId, Param = (byte)NoiseKind.Voice };
            Shell.Voice.Staged = new VoiceView { Mode = MicMode.Open, State = MicState.Listening, Level = 255 };
            _session.Hud.OnGameplayEvent(alerted);
            yield return null;
            yield return null;
            Assert.IsFalse(Shows(UiText.Loudness[3]) || Shows(UiText.VoiceHeard), "Not in a match, or switched off.");

            Shell.Voice.Staged = new VoiceView { Mode = MicMode.Open, State = MicState.Listening, Level = 255, InMatch = true };
            yield return null;
            yield return null;
            Assert.IsTrue(Shows(UiText.Loudness[3]));
            var other = alerted;
            other.ActorId = 3;
            _session.Hud.OnGameplayEvent(other);
            other = alerted;
            other.Param = 0;
            _session.Hud.OnGameplayEvent(other);
            yield return null;
            yield return null;
            Assert.IsFalse(Shows(UiText.VoiceHeard), "Somebody else, or a zombie that saw the player.");
            _session.Hud.OnGameplayEvent(alerted);
            yield return null;
            yield return null;
            Assert.IsTrue(Shows(UiText.VoiceHeard));
            Assert.IsFalse(Shows(UiText.Loudness[3]));

            Shell.Voice.Staged = null;
            yield return null;
            yield return null;
            Assert.IsFalse(Shows(UiText.VoiceHeard), "The microphone is off again.");
        }

        [UnityTest]
        public IEnumerator TheHudShowsWhoSpeaksAndWhetherTheTeamHearsThePlayer()
        {
            yield return Load();
            Shell.Voice.Use(new QuietMicrophone());
            int Signs() => _session.Hud.Root.Q<TeamPanel>().Query<GzIcon>().ToList().Count(i => Visible(i) && i.resolvedStyle.visibility == Visibility.Visible);
            yield return null;
            yield return null;
            int before = Signs();
            Assert.IsFalse(Shows(UiText.TeamHearsTag));
            _session.Hud.StagedMates = (1 << 2, 1 << 4);
            Shell.Voice.Staged = new VoiceView { Mode = MicMode.Hold, State = MicState.Listening, InMatch = true, KeyHeld = true, Level = 172, ToTeam = true, Sending = true };
            yield return null;
            yield return null;
            Assert.AreEqual(before + 2, Signs(), "One stands near by, the other one has a radio.");
            Assert.IsTrue(Shows(UiText.TeamHearsTag));
            yield return Picture(Shell, "voice-team");
            Shell.Menu.Open(new SettingsScreen(Shell));
            yield return null;
            yield return null;
            Assert.IsTrue(Visible(Shell.GetComponent<UIDocument>().rootVisualElement.Q<OnAirSign>()), "Behind a menu he still has to know it.");
            yield return Picture(Shell, "voice-on-air");
            Shell.Menu.CloseTop();
            _session.Hud.StagedMates = null;
            Shell.Voice.Staged = null;
            yield return null;
            yield return null;
            Assert.AreEqual(before, Signs());
            Assert.IsFalse(Shows(UiText.TeamHearsTag) || Visible(Shell.GetComponent<UIDocument>().rootVisualElement.Q<OnAirSign>()));
        }

        [UnityTest]
        public IEnumerator GraphicsSettingsActAtOnce()
        {
            yield return Load();
            int level = QualitySettings.GetQualityLevel();
            Shell.Settings.Edit(s => s.qualityTier = GraphicsTier.Low);
            Assert.AreEqual("low", GraphicsTierApplier.CurrentName);
            // A test run may not have drawn anything yet, and the pipeline sets the volumes up when it draws.
            Camera eyes = Camera.main;
            var target = new RenderTexture(64, 36, 24);
            eyes.targetTexture = target;
            eyes.Render();
            eyes.targetTexture = null;
            target.Release();
            Object.Destroy(target);
            UnityEngine.Rendering.VolumeManager volumes = UnityEngine.Rendering.VolumeManager.instance;
            UnityEngine.Rendering.VolumeStack stack = volumes.CreateStack();
            foreach ((int brightness, float exposure) in new[] { (0, -1f), (100, 1f), (75, 0.5f), (50, 0f), (55, 0.1f), (45, -0.1f) })
            {
                Shell.Settings.Edit(s => s.brightness = brightness);
                Assert.AreEqual(exposure, Shell.Brightness.Exposure, 1e-5f);
                yield return null;
                volumes.Update(stack, eyes.transform, eyes.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().volumeLayerMask);
                // The setting must add to the grade: at 50 the grade alone, and from there no jump to either side.
                Assert.AreEqual(BrightnessVolume.GradeExposure + exposure,
                    stack.GetComponent<UnityEngine.Rendering.Universal.ColorAdjustments>().postExposure.value, 1e-5f, "Another volume decides the exposure.");
            }
            volumes.DestroyStack(stack);
            QualitySettings.SetQualityLevel(level, true);
        }

        [UnityTest]
        public IEnumerator SecondShoveInARowSaysNothing()
        {
            yield return Load();
            var brain = new HeldBrain { Buttons = CommandButtons.Shove };
            Runner.SetBrain(0, brain);
            int rejected = 0;
            void Count(GameplayEvent e) => rejected += e.Type == GameplayEventType.CommandRejected && e.Param == (byte)RejectReason.Busy ? 1 : 0;
            Runner.GameplayEventRaised += Count;
            for (int i = 0; i < 12; i++)
            {
                brain.Buttons ^= CommandButtons.Shove;
                Runner.StepTicks(2);
                yield return null;
                Assert.IsFalse(Shows("Đã có người cứu"));
                Assert.IsFalse(Shows("!  "));
            }
            Assert.Greater(rejected, 0, "The test must really provoke the refusal.");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator AC23_ALostMatchShowsTheResultsWithTheNumbersOfTheMatch()
        {
            yield return Load();
            for (int id = 0; id < 6; id++) Runner.SetBrain(id, new HeldBrain());
            for (int id = 0; id < 6; id++)
                Runner.Simulation.Damage.DamageSurvivor(id, new DamageInfo { Source = DamageSource.Debug, SourceId = -1, Amount = 1000 });
            float started = Time.realtimeSinceStartup;
            while (!Shell.Menu.Contains<ResultsScreen>() && Time.realtimeSinceStartup - started < 5f) yield return null;
            Assert.IsInstanceOf<ResultsScreen>(Shell.Menu.Top);
            Assert.LessOrEqual(Time.realtimeSinceStartup - started, 2.2f);
            Assert.IsNotNull(Shell.Menu.Top.Query<Label>().Where(l => l.text == UiText.TeamDown).First());
            Assert.IsFalse(Shell.Menu.OnPausePressed(), "Esc neither closes the results nor opens the pause menu.");
            Assert.AreEqual(1, Shell.Menu.Count);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator AC02_FiveReplaysStartFromTheBeginning()
        {
            yield return Load();
            CardId chosen = CardId.None;
            for (int round = 0; round < 5; round++)
            {
                IMatchView view = Runner.View;
                Assert.Less(view.Match.Elapsed, 3f);
                Assert.AreEqual(0, view.Match.ZombiesKilled);
                for (int id = 0; id < 6; id++)
                {
                    SurvivorState s = view.Survivor(id);
                    Assert.AreEqual(LifeState.Healthy, s.Life);
                    Assert.AreEqual(view.Config.Survivor.maxHealth, s.Health);
                    Assert.AreEqual(0, s.Stats.Kills + s.Stats.ShotsFired + s.Stats.TimesDowned);
                    Assert.AreEqual(view.Config.Weapons[(int)s.Primary.Id].magazineSize, s.Primary.Magazine);
                }
                bool[] lie = MatchLayout.Choose(view.Match.Seed, view.Level, view.Config).PickupActive;
                CollectionAssert.AreEqual(lie, Enumerable.Range(0, view.PickupCount).Select(i => view.Pickup(i).Available), "Everything the seed puts down lies there.");
                Assert.AreEqual(GateMode.Closed, view.Gate(0).Mode);
                if (chosen == CardId.None) chosen = JobCards.Card(view.Config, 0);
                Assert.AreEqual(1u << (int)chosen, view.Cards.Hand(0).Owned, "The card picked before this match and none of an earlier one.");
                Assert.AreEqual(0u, view.Cards.Team.Owned);

                Runner.StepTicks(300);
                for (int id = 0; id < 6; id++)
                    Runner.Simulation.Damage.DamageSurvivor(id, new DamageInfo { Source = DamageSource.Debug, SourceId = -1, Amount = 1000 });
                Runner.StepTicks(2);
                Assert.AreEqual(MatchPhase.Ended, Runner.View.Match.Phase);
                MatchSession old = _session;
                Shell.Play();
                Assert.IsInstanceOf<JobScreen>(Shell.Menu.Top);
                chosen = JobCards.Card(Shell.Config, 0, round % 2 == 0);
                Shell.PlayAs(0, round % 2 == 0);
                for (int i = 0; i < 2000 && (Shell.IsLoading || _session == old || _session == null || Runner.View == null); i++)
                {
                    yield return null;
                    _session = Object.FindAnyObjectByType<MatchSession>();
                }
                Assert.AreEqual(1, Object.FindObjectsByType<GameShell>().Length);
            }
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator AC24_AfterDeathTheCameraWatchesATeammate()
        {
            yield return Load();
            Runner.SetBrain(0, new HeldBrain());
            for (int i = 0; i < 80 && Runner.View.Survivor(0).Life != LifeState.Dead; i++)
                Runner.Simulation.Damage.DamageSurvivor(0, new DamageInfo { Source = DamageSource.Debug, SourceId = -1, Amount = 100 });
            float started = Time.realtimeSinceStartup;
            yield return null;
            yield return null;
            Assert.IsTrue(Shows(UiText.SelfDead));
            while (!_session.Eyes.Spectating && Time.realtimeSinceStartup - started < 5f) yield return null;
            Assert.LessOrEqual(Time.realtimeSinceStartup - started, 3f);
            yield return null;
            Assert.AreNotEqual(0, _session.Hud.Context.WatchedId);
            Assert.IsTrue(Shows("Đang theo dõi"));
            Assert.IsFalse(Shows(UiText.SelfDead));
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator AFullHordeStaysInsideTheVoiceLimits()
        {
            yield return Load();
            AudioPool pool = _session.GetComponent<MatchAudio>().Pool;
            Runner.SetBrain(0, null);
            var groups = (VoiceGroup[])System.Enum.GetValues(typeof(VoiceGroup));
            for (int i = 0; i < 400; i++)
            {
                Runner.StepTicks(8);
                yield return null;
                if (Runner.View.Match.Phase == MatchPhase.Ended) break;
                foreach (VoiceGroup group in groups) Assert.LessOrEqual(pool.BusyIn(group), AudioPool.Limit(group), group.ToString());
            }
        }

        [UnityTest]
        public IEnumerator AccessibilityReachesTheMatchAtOnce()
        {
            yield return Load();
            Shell.Settings.Edit(s => s.reduceFlashes = s.reduceCameraShake = true);
            Assert.AreEqual(0.25f, _session.Eyes.ShakeScale);
            Assert.AreEqual(0.3f, Object.FindAnyObjectByType<CombatVfx>().FlashScale);
            Assert.AreEqual(0.3f, Object.FindAnyObjectByType<ZombieRenderer>().FlashScale);
            Shell.Settings.Reset();
            Assert.AreEqual(1f, _session.Eyes.ShakeScale);
            Assert.AreEqual(1f, Object.FindAnyObjectByType<CombatVfx>().FlashScale);
        }
    }
}
