using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameZombie.Client;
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
    /// The nights, the run of the day, the collection, what was unlocked and the picture of a trip (roguelite-run/04-ui-spec.md
    /// section 7) in a wide, a low and a narrow window. Leaves a picture of each for the eye.
    /// </summary>
    public partial class InterfaceFlowTests
    {
        private static readonly (string Name, int Width, int Height)[] Windows = { ("1080p", 1920, 1080), ("720p", 1280, 720), ("16x10", 1280, 800), ("4x3", 1440, 1080), ("5x4", 1280, 1024) };
        /// <summary>20:00 on 27/12 in Viet Nam.</summary>
        private static readonly DateTime Evening = new DateTime(2026, 12, 27, 13, 0, 0, DateTimeKind.Utc);
        private const int Today = 20261227;

        private DateTime _now;

        [TearDown]
        public void LeaveTheRoom()
        {
            UiText.Room = null;
            UiText.English = _english = false;
        }

        // Looking at it -----------------------------------------------------------------------------------

        private static string Plain(string text) => text.Replace('\u00A0', ' ');

        private static bool Says(VisualElement on, string text) => on.Query<Label>().ToList().Any(l => Visible(l) && Plain(l.text).Contains(text));

        private static GzButton Named(VisualElement on, string title) => on.Query<GzButton>().Where(b => b.Title == title && Visible(b)).First();

        private static Focusable Focused(GameShell shell) => shell.Menu.Top.focusController.focusedElement;

        /// <summary>Nothing leaves the sheet, no words are cut off, and nothing lies on something else.</summary>
        private static void Inspect(VisualElement on, Rect sheet, string where, List<string> wrong)
        {
            bool Inside(Rect box) => box.xMin >= sheet.xMin - 1f && box.xMax <= sheet.xMax + 1f && box.yMin >= sheet.yMin - 1f && box.yMax <= sheet.yMax + 1f;
            bool Shown(VisualElement e) => Visible(e) && e.resolvedStyle.visibility == Visibility.Visible && e.GetFirstAncestorOfType<ScrollView>() == null;
            Label[] words = on.Query<Label>().Where(l => l.text.Length > 0 && Shown(l)).ToList().ToArray();
            foreach (Label label in words)
            {
                Rect room = label.contentRect;
                bool wraps = label.resolvedStyle.whiteSpace == WhiteSpace.Normal;
                // A label is as wide as its only line, give or take a rounding error that must not count as a second one.
                Vector2 needs = label.MeasureTextSize(label.text, wraps ? room.width + 1f : 0f, wraps ? VisualElement.MeasureMode.AtMost : VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined);
                if (!Inside(label.worldBound)) wrong.Add(where + ": outside: " + label.text + " " + label.worldBound);
                if (needs.x > room.width + 1.5f || needs.y > room.height + 1.5f) wrong.Add(where + ": cut off: " + label.text + " needs " + needs + ", has " + room.size);
            }
            // Lines are higher than their letters.
            Rect Core(Rect box, float share) => new Rect(box.x + 2f, box.y + box.height * share, box.width - 4f, box.height * (1f - 2f * share));
            for (int i = 0; i < words.Length; i++)
                for (int j = i + 1; j < words.Length; j++)
                    if (Core(words[i].worldBound, 0.25f).Overlaps(Core(words[j].worldBound, 0.25f))) wrong.Add(where + ": on each other: " + words[i].text + " / " + words[j].text);
            VisualElement[] controls = on.Query(className: "gz-control").Where(Shown).ToList().ToArray();
            for (int i = 0; i < controls.Length; i++)
            {
                if (!Inside(controls[i].worldBound)) wrong.Add(where + ": a control outside: " + controls[i].worldBound);
                for (int j = i + 1; j < controls.Length; j++)
                    if (Core(controls[i].worldBound, 0.02f).Overlaps(Core(controls[j].worldBound, 0.02f))) wrong.Add(where + ": controls on each other: " + controls[i].worldBound + " / " + controls[j].worldBound);
            }
        }

        private static void Keep(RenderTexture target, string name)
        {
            var picture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = target;
            picture.ReadPixels(new Rect(0f, 0f, target.width, target.height), 0, 0);
            RenderTexture.active = before;
            Directory.CreateDirectory(".tmp/test-results/pictures");
            File.WriteAllBytes(".tmp/test-results/pictures/" + name + ".png", picture.EncodeToPNG());
            Object.Destroy(picture);
        }

        /// <summary>The uppermost panel in every window.</summary>
        private static IEnumerator Draw(GameShell shell, string name)
        {
            var document = shell.GetComponent<UIDocument>();
            var wrong = new List<string>();
            foreach ((string window, int width, int height) in Windows)
            {
                string where = name + (UiText.English ? "-en-" : "-") + window;
                var target = new RenderTexture(width, height, 24);
                document.panelSettings.targetTexture = target;
                // The new size first, then the classes for it, then what they change.
                yield return null;
                yield return null;
                UiKit.Fit(document.rootVisualElement);
                for (int i = 0; i < 4; i++) yield return null;
                (bool, bool) classes = (document.rootVisualElement.ClassListContains("gz-compact"), document.rootVisualElement.ClassListContains("gz-narrow"));
                if (classes != (height < 900, width * 2 < height * 3)) wrong.Add(where + ": compact, narrow: " + classes);
                Inspect(shell.Menu.Top, document.rootVisualElement.worldBound, where, wrong);
                Keep(target, where);
                document.panelSettings.targetTexture = null;
                target.Release();
                Object.Destroy(target);
            }
            yield return null;
            UiKit.Fit(document.rootVisualElement);
            yield return null;
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
        }

        /// <summary>The menu of somebody who has never played, with runs to choose.</summary>
        private IEnumerator OpenMenu(Action<GameShell> then)
        {
            SceneManager.LoadScene("MainMenu");
            yield return null;
            yield return null;
            var shell = Object.FindAnyObjectByType<GameShell>();
            WithRuns(shell);
            if (_english) shell.Speak(GameLanguage.En);
            shell.ShowMainMenu();
            yield return null;
            then(shell);
        }

        private void WithRuns(GameShell shell)
        {
            shell.Config.Run.enabled = true;
            _now = Evening;
            shell.UtcNow = () => _now;
        }

        // The menu and the nights ----------------------------------------------------------------------------

        [UnityTest]
        public IEnumerator TheMenuHasOneMainButtonAndTheRunOfTheDayBesideIt([Values(false, true)] bool english)
        {
            _english = english;
            GameShell shell = null;
            yield return OpenMenu(s => shell = s);
            GzScreen menu = shell.Menu.Top;
            var sheet = menu.Q<DailySheet>();
            GzButton run = Named(menu, UiText.Run(4)), cards = Named(menu, UiText.Collection), settings = Named(menu, UiText.Settings);
            Assert.AreSame(run, Focused(shell));
            Assert.AreSame(run, menu.Query<GzButton>(className: "is-primary").ToList().Single(), "One thing to do first.");
            VisualElement[] stops = menu.Query(className: "gz-control").ToList().ToArray();
            Assert.AreSame(sheet, stops[stops.Length - 2], "Tab comes to the sheet after the column.");
            Assert.AreSame(Named(menu, UiText.SwitchLanguage), stops[stops.Length - 1], "And to the other language at the end.");
            Assert.IsTrue(Says(sheet, UiText.T("Chủ nhật, 27/12", "Sunday, 27 Dec")) && Says(sheet, UiText.T("Chưa đi · còn 4 giờ 0 phút", "Not played yet · 4 h 0 min left")) && Says(sheet, UiText.DailyShared));
            Assert.IsFalse(Visible(menu.Q(className: "gz-badge")), "Nothing is new to somebody who has just come.");
            menu.OnSide(1);
            Assert.AreSame(sheet, Focused(shell));
            menu.OnSide(-1);
            Assert.AreSame(run, Focused(shell));
            cards.Focus();
            menu.OnSide(1);
            Assert.AreSame(settings, Focused(shell));
            menu.OnSide(1);
            Assert.AreSame(sheet, Focused(shell));
            yield return Draw(shell, "menu-new");

            shell.Run.Begin(5, RunVariant.Usual);
            shell.Run.StageEnded(MatchResult.StageCleared, RunShortcut.To(5, 1, WeaponId.Rifle, shell.Config, RunVariant.Usual));
            shell.Profile.Edit(p =>
            {
                p.progress.Headshots = 120;
                p.Add(new DailyRow { day = Today, version = RunContent.Version, score = 5318, stages = 4, won = true, closed = true });
            });
            shell.ShowMainMenu();
            yield return null;
            menu = shell.Menu.Top;
            Assert.AreSame(Named(menu, UiText.ContinueRun(RunVariant.Normal, 1, 4)), menu.Query<GzButton>(className: "is-primary").ToList().Single());
            Assert.IsNotNull(Named(menu, UiText.Run(4)));
            Assert.IsTrue(Says(menu.Q<DailySheet>(), UiText.T("Đã đi · 5.318 điểm", "Done · 5,318 pts")));
            Assert.IsTrue(Visible(menu.Q(className: "gz-badge")) && Says(menu.Q(className: "gz-badge"), "1"));
            yield return Draw(shell, "menu-used");
        }

        /// <summary>The host chooses the night in the lobby. That screen and the one before it reach up to the right margin of a 16:9 window.</summary>
        [UnityTest]
        public IEnumerator TheRoomFitsEveryWindow([Values(false, true)] bool english)
        {
            _english = english;
            GameShell shell = null;
            yield return OpenMenu(s => shell = s);
            shell.QuickMatch = false;
            shell.Menu.Open(new CoopScreen(shell));
            yield return null;
            yield return Draw(shell, "coop");
            Assert.IsTrue(shell.Rooms.Create(localNetwork: false));
            yield return null;
            Assert.IsInstanceOf<LobbyScreen>(shell.Menu.Top);
            Assert.IsTrue(Says(shell.Menu.Top, UiText.Nights[RunVariant.Hard]));
            yield return Draw(shell, "lobby-host");
            shell.Rooms.Leave();
        }

        [UnityTest]
        public IEnumerator TheHardNightsAreClosedUntilAUsualOneIsWon([Values(false, true)] bool english)
        {
            _english = english;
            GameShell shell = null;
            yield return OpenMenu(s => shell = s);
            VisualElement Board(int night) => shell.Menu.Top.Query(className: "gz-night").AtIndex(night);
            shell.PlayAs(quick: false);
            yield return null;
            GzScreen nights = shell.Menu.Top;
            Assert.IsInstanceOf<DifficultyScreen>(nights);
            Assert.AreSame(Board(RunVariant.Easy), Focused(shell), "The mild night until a run is won.");
            nights.OnSide(1);
            nights.OnSide(1);
            Assert.AreSame(Board(RunVariant.Hard), Focused(shell), "It can be read.");
            Submit(Board(RunVariant.Hard));
            Assert.IsFalse(Board(RunVariant.Hard).Query<Label>(className: "is-bold").ToList().Any(), "The second half of a double click is no answer.");
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.IsTrue(Says(Board(RunVariant.Easy), UiText.GoodForFirst), "Where to begin.");
            yield return Draw(shell, "nights-closed");
            Submit(Board(RunVariant.Hard));
            yield return null;
            Assert.AreSame(nights, shell.Menu.Top);
            Assert.AreEqual(UiText.HardLocked, Board(RunVariant.Hard).Query<Label>(className: "is-bold").First().text, "The line that says why gets louder.");
            nights.OnRow(1);
            Assert.AreSame(Named(nights, UiText.Back), Focused(shell));
            nights.OnRow(-1);
            Assert.AreSame(Board(RunVariant.Hard), Focused(shell));
            Assert.IsTrue(shell.Menu.OnPausePressed());
            Assert.IsInstanceOf<MainMenuScreen>(shell.Menu.Top);

            // He plays a usual one and does not win it.
            shell.Profile.Edit(p => p.lastDifficulty = RunVariant.Normal);
            shell.PlayAs(quick: false);
            yield return null;
            Assert.AreSame(Board(RunVariant.Easy), Focused(shell), "Still nothing won.");
            Assert.IsTrue(shell.Menu.OnPausePressed());

            shell.Profile.Edit(p => p.wins[RunVariant.Normal] = 1);
            shell.PlayAs(quick: false);
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.AreSame(Board(RunVariant.Normal), Focused(shell), "The one of last time.");
            yield return Draw(shell, "nights-open");
            Submit(Board(RunVariant.Hard));
            yield return null;
            Assert.IsInstanceOf<JobScreen>(shell.Menu.Top);
            Assert.AreEqual(new RunVariant(RunVariant.Hard, shell.OwnCards), shell.NextVariant);
            Assert.AreEqual(2, shell.Menu.Top.Query<CardFace>().ToList().Count, "Both cards of the job, whether the player has them or not.");
            shell.Menu.OnPausePressed();
            shell.Menu.OnPausePressed();
            Assert.IsInstanceOf<MainMenuScreen>(shell.Menu.Top);
            shell.PlayAs(quick: false);
            yield return null;
            Assert.AreSame(Board(RunVariant.Hard), Focused(shell), "Whoever plays the same again only presses enter.");
        }

        // The run of the day ------------------------------------------------------------------------------------

        private HudStage End(MatchResult result, float elapsed)
        {
            var stage = new HudStage(Runner.View);
            (stage.Now.Phase, stage.Now.Result, stage.Now.Reason, stage.Now.Elapsed) = (MatchPhase.Ended, result, result == MatchResult.Lost ? LossReason.TeamDown : LossReason.None, elapsed);
            stage.Now.EscapedCount = result == MatchResult.Won ? 5 : 0;
            for (int id = 0; id < stage.Survivors.Length; id++)
                stage.Survivors[id].Stats = new SurvivorStats
                {
                    Kills = 80 + 21 * id, TimesDowned = id % 2, RevivesDone = id, ShotsFired = 400, ShotsHit = 300,
                    Outcome = result == MatchResult.Lost || id == 4 ? SurvivorOutcome.Dead : id == 5 ? SurvivorOutcome.LeftBehind : SurvivorOutcome.Escaped
                };
            stage.Give(0, CardId.C01, CardId.C07, CardId.C14, CardId.D1, CardId.D5);
            stage.Give(1, CardId.C02, CardId.C03, CardId.C04, CardId.C05, CardId.C06, CardId.C08);
            stage.Give(3, CardId.C13);
            return stage;
        }

        /// <summary>The first stage of the run that was chosen is behind the team, and the rest waits for the player.</summary>
        private void PlayFirstStageOfTheDay()
        {
            Shell.Choose(daily: true);
            Shell.Daily.Choose();
            Shell.Daily.Begin();
            Shell.Daily.StageEnded(End(MatchResult.StageCleared, 380f), 2);
            Shell.Daily.Run.StageEnded(MatchResult.StageCleared, RunShortcut.To(Shell.Daily.Seed, 1, WeaponId.Rifle, Shell.Config, DailyRun.Variant));
            Shell.Daily.Run.Leave();
            Shell.Daily.Check();
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheRunOfTheDaySaysWhatIsLeftToDoWithIt([Values(false, true)] bool english)
        {
            _english = english;
            yield return Load();
            Runner.Paused = true;
            WithRuns(Shell);
            IEnumerator Open(string name)
            {
                Shell.Menu.Clear();
                Shell.Menu.Open(new DailyScreen(Shell));
                yield return null;
                yield return Draw(Shell, "daily-" + name);
            }
            GzButton Main() => Shell.Menu.Top.Query<GzButton>(className: "is-primary").First();
            GzButton GiveUp() => Named(Shell.Menu.Top, UiText.DailyGiveUp);
            bool Tells(string text) => Says(Shell.Menu.Top, text);

            yield return Open("fresh");
            Assert.AreEqual(UiText.DailyGo, Main().Title);
            Assert.AreSame(Main(), Focused(Shell));
            Assert.IsTrue(Tells(UiText.DailyFresh) && Tells(UiText.NoScores) && Tells(UiText.T("Chuyến mới sau 4 giờ 0 phút", "Next run in 4 h 0 min")) && Tells(UiText.T("đủ 24 thẻ", "all 24 cards")) && Tells(UiText.DailyShared) && Tells(Plain(UiText.Scoring)));

            PlayFirstStageOfTheDay();
            yield return Open("waiting");
            Assert.AreEqual(UiText.DailyGoOn, Main().Title);
            Assert.IsTrue(Tells(UiText.T("Bạn đang ở chặng 2/4.", "You're on stage 2/4.")) && Tells(UiText.ScoreOpen) && Tells(UiText.T("(hôm nay)", "(today)")));
            Assert.IsNull(GiveUp(), "It is the one of today.");

            // Midnight comes while the player looks at it.
            _now = Evening.AddHours(4);
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.IsTrue(Tells(UiText.T("Thứ hai, 28/12", "Monday, 28 Dec")) && Tells(UiText.T("Chuyến ngày 27/12 đang dở, chặng 2/4.", "Your run of 27 Dec is unfinished, stage 2/4.")));
            yield return Draw(Shell, "daily-older");
            Submit(GiveUp());
            yield return null;
            Assert.IsInstanceOf<ConfirmDialog>(Shell.Menu.Top);
            Assert.AreSame(Named(Shell.Menu.Top, UiText.Stay), Focused(Shell), "Nothing brings the run back, so enter alone does not throw it away.");
            Assert.IsTrue(Tells(UiText.T("Bỏ chuyến ngày 27/12?", "Drop the run of 27 Dec?")) && Tells(UiText.T("Lượt của hôm nay vẫn còn.", "You still have today's try.")));
            yield return Draw(Shell, "daily-give-up");
            Submit(Named(Shell.Menu.Top, UiText.Stay));
            yield return null;
            Assert.AreEqual((true, DailyState.Waiting), (Shell.Menu.Top is DailyScreen, Shell.Daily.State));
            Submit(GiveUp());
            yield return null;
            Submit(Named(Shell.Menu.Top, UiText.DailyGiveUp));
            yield return null;
            Assert.IsNull(GiveUp());
            Assert.AreSame(Main(), Focused(Shell));
            Assert.AreEqual(UiText.DailyGo, Main().Title);
            Assert.IsTrue(Tells(UiText.DailyFresh) && Tells(UiText.ScoreLeft));
            yield return Draw(Shell, "daily-one-row");

            // The file of a run disappears.
            PlayFirstStageOfTheDay();
            File.Delete(PlayerFiles.PathOf("run-daily.json"));
            Shell.Daily.Check();
            yield return Open("lost");
            Assert.AreEqual(UiText.DailyAgain, Main().Title);
            Assert.IsTrue(Tells(UiText.T("Không mở lại được chuyến dở. Đã chốt ở", "Your unfinished run couldn't be opened again. Its score stays at")) && Tells(UiText.DailyPractice));

            _now = Evening.AddDays(40);
            Shell.Profile.Edit(p =>
            {
                for (int i = 0; i < 30; i++)
                    p.Add(new DailyRow
                    {
                        day = DailyRun.DayOf(_now.AddDays(-i)), version = RunContent.Version, score = 5318 - 431 * (i % 9), stages = i % 9 == 0 ? 4 : i % 4, won = i % 9 == 0, left = i % 5 == 1,
                        seconds = 1590 - 30 * i, downs = i % 13, closed = true
                    });
            });
            yield return Open("full");
            var table = Shell.Menu.Top.Q<ScoreTable>();
            Assert.AreEqual(30, table.Query(className: "gz-scores__row").ToList().Count);
            Assert.AreEqual(UiText.DailyAgain, Main().Title);
            Assert.IsTrue(Tells(UiText.T("Điểm của bạn: 5.318 · Qua 4/4 chặng", "Your score: 5,318 · 4/4 stages cleared")) && Tells(UiText.DailyPractice));
            Assert.AreEqual(1, table.Query<Label>().Where(l => l.text == UiText.ScoreBest).ToList().Count, "The highest one, and the earliest of several.");
            table.Focus();
            for (int i = 0; i < 20; i++) Assert.IsTrue(Shell.Menu.Top.OnRow(1), "Row " + i);
            Assert.IsFalse(Shell.Menu.Top.OnRow(1), "At the end the arrows leave the table.");
            VisualElement last = table.Query(className: "gz-scores__row").Last();
            yield return null;
            Assert.LessOrEqual(last.worldBound.yMax, table.worldBound.yMax + 1f);
            yield return Draw(Shell, "daily-full-end");

            string file = PlayerFiles.PathOf("profile.json");
            File.SetAttributes(file, FileAttributes.ReadOnly);
            try
            {
                Shell.Profile.Edit(p => p.daily[0].score++);
            }
            finally
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }
            yield return Open("not-written");
            Assert.IsTrue(Tells(UiText.ScoresFailed) && !Tells(Plain(UiText.Scoring)), "Room for one of them.");
        }

        // The collection -------------------------------------------------------------------------------------------

        [UnityTest]
        public IEnumerator TheCollectionShowsWhatIsOpenAndWhatIsLeftToDo([Values(false, true)] bool english)
        {
            _english = english;
            GameShell shell = null;
            yield return OpenMenu(s => shell = s);
            shell.Profile.Edit(p => p.progress = new ChallengeProgress { Helmets = 2, Headshots = 87, CloseKills = 149 });
            shell.Menu.Open(new CollectionScreen(shell));
            yield return null;
            GzScreen screen = shell.Menu.Top;
            var grid = screen.Q<CardGrid>();
            CardId Chosen() => screen.Q<CardFace>().Card;
            Assert.AreSame(grid, Focused(shell));
            Assert.IsTrue(Says(screen, UiText.CardsOpen(11, 24)) && Says(screen, UiText.CardOpen));
            Assert.AreEqual((24, 13, 0), (screen.Query(className: "gz-tile").ToList().Count, screen.Query(className: "is-locked").ToList().Count, screen.Query(className: "gz-tile__stamp").ToList().Count));
            Assert.AreEqual(CardId.C01, Chosen());
            yield return Draw(shell, "collection-new");
            grid.Adjust(1);
            Assert.AreEqual(CardId.C02, Chosen());
            Assert.IsTrue(Says(screen, UiText.T("Bắn vỡ 3 cục loa của zombie Kẹo Kéo.", "Shoot out 3 speakers (Taffy Man).")) && Says(screen, "0/3") && Says(screen, UiText.ChallengeNote));
            yield return Draw(shell, "collection-locked");
            foreach ((int direction, bool moves, CardId card) in new[] { (1, true, CardId.C10), (1, true, CardId.D2), (1, false, CardId.D2), (-1, true, CardId.C10), (-1, true, CardId.C02), (-1, false, CardId.C02) })
                Assert.AreEqual((moves, card), (screen.OnRow(direction), Chosen()));

            shell.Menu.CloseTop();
            shell.Profile.Edit(p => p.progress = new ChallengeProgress { Helmets = 5, Speakers = 9, Headshots = 120, CloseKills = 150, Gates = 8, Specials = 12, Finds = 30, Stands = 6, Revives = 10, HurtKills = 40, DownedKills = 10, WatchSeconds = 60 });
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.IsTrue(Says(shell.Menu.Top.Q(className: "gz-badge"), "13"), "The menu counts what is new.");
            shell.Menu.Open(new CollectionScreen(shell));
            yield return null;
            screen = shell.Menu.Top;
            grid = screen.Q<CardGrid>();
            Assert.AreEqual(CardId.C02, Chosen(), "A new one first.");
            Assert.IsTrue(Says(screen, UiText.CardsOpen(24, 24)) && Says(screen, UiText.CardNew));
            Assert.AreEqual((0, 12), (screen.Query(className: "is-locked").ToList().Count, screen.Query(className: "gz-tile__stamp").ToList().Count));
            yield return Draw(shell, "collection-all");
            for (int i = 0; i < 23; i++) grid.Adjust(1);
            Assert.AreEqual((CardId.D8, 0, 0u), (Chosen(), screen.Query(className: "gz-tile__stamp").ToList().Count, shell.NewCards), "He has seen them all.");
        }

        // The results --------------------------------------------------------------------------------------------------

        [UnityTest, Timeout(600000)]
        public IEnumerator TheResultsShowThePointsAndWhatWasUnlocked([Values(false, true)] bool english)
        {
            _english = english;
            yield return Load();
            Runner.Paused = true;
            WithRuns(Shell);
            Shell.Choose(daily: true);
            for (int turn = 0; turn < 2; turn++)
            {
                bool practice = turn == 1;
                Shell.Daily.Choose();
                Shell.Daily.Begin();
                if (!practice) Shell.Daily.Run.BeginAt(Shell.Daily.Seed, 4, WeaponId.Rifle, DailyRun.Variant);
                RunStage stage = Shell.Daily.Run.Stage;
                double before = Shell.Daily.Run.Carry.Elapsed;
                Shell.NoteStart(stage);
                Shell.Profile.Edit(p =>
                {
                    p.progress = practice ? new ChallengeProgress { Helmets = 5, Speakers = 3, Headshots = 120, CloseKills = 150 } : new ChallengeProgress { Helmets = 5 };
                    p.wins[RunVariant.Normal] = turn;
                });
                HudStage end = End(practice ? MatchResult.Lost : MatchResult.Won, 490f);
                Shell.Daily.StageEnded(end, 6);
                Shell.ShowResults(end, 0, stage);
                yield return null;
                GzScreen results = Shell.Menu.Top;
                Assert.AreEqual(practice, Shell.Daily.Practice);
                Assert.AreEqual(UiText.ScoreParts(Shell.Daily.Score, practice), results.Q<Label>(className: "gz-score-line").text);
                Assert.AreEqual(practice, Says(results, UiText.PracticePlate));
                Assert.IsTrue(Says(results, UiText.MatchTime((int)before + 490)), "The time of the whole run.");
                Assert.IsNotNull(Named(results, UiText.DailyAgain));
                VisualElement strip = results.Q(className: "gz-unlocked");
                Assert.AreEqual(Visibility.Hidden, strip.resolvedStyle.visibility, "The numbers come first.");
                // Somebody may still have something to say; his words stand in the same place.
                for (float t = 0f; strip.resolvedStyle.visibility != Visibility.Visible && t < 12f; t += Time.unscaledDeltaTime) yield return null;
                Assert.AreEqual(Visibility.Visible, strip.resolvedStyle.visibility);
                Assert.IsTrue(Says(strip, practice ? UiText.T("Mở khóa: Bắt Nhịp · Bịt Nòng và 2 món nữa", "Unlocked: On the Beat · Muffled and 2 more") : UiText.T("Mở khóa: Ném Vung", "Unlocked: Pot Lid Toss")), strip.Q<Label>(className: "gz-unlocked__names").text);
                Assert.AreSame(strip, results.Query(className: "gz-control").Where(c => c.enabledInHierarchy).ToList().Last(), "The last stop of the Tab key.");
                yield return Draw(Shell, practice ? "results-practice" : "results-daily");
                strip.Focus();
                Submit(strip);
                yield return null;
                Assert.IsInstanceOf<CollectionScreen>(Shell.Menu.Top);
                Assert.AreEqual(practice ? CardId.C02 : CardId.C03, Shell.Menu.Top.Q<CardFace>().Card);
                Shell.Menu.OnPausePressed();
                Assert.AreSame(results, Shell.Menu.Top);
                Assert.AreSame(strip, Focused(Shell));
            }
            _now = Evening.AddDays(1);
            Shell.ShowResults(End(MatchResult.Lost, 60f), 0, new RunStage(Shell.Daily.Seed, 0, 0));
            yield return new WaitForSecondsRealtime(0.6f);
            Submit(Named(Shell.Menu.Top, UiText.Daily));
            yield return null;
            Assert.IsInstanceOf<DailyScreen>(Shell.Menu.Top, "After midnight another one is due.");
        }

        // The picture ---------------------------------------------------------------------------------------------------

        [UnityTest, Timeout(600000)]
        public IEnumerator ThePictureOfATripIsTheSameInEveryWindow([Values(false, true)] bool english)
        {
            _english = english;
            yield return Load();
            Runner.Paused = true;
            WithRuns(Shell);
            string folder = PictureScreen.Folder;
            bool wasThere = Directory.Exists(folder);
            var titles = new[] { RunTitle.Voice, RunTitle.Sweeper, RunTitle.Doctor, RunTitle.ToTheEnd, RunTitle.NotDoneYet, RunTitle.HelmetsOff };
            var room = new RoomState();
            for (int i = 0; i < 6; i++) room.Seats[i] = new RoomSeat { Holder = i == 5 ? SeatHolder.Away : SeatHolder.Person, Name = "Nguyễn Hoàng Lâm" };
            foreach ((string name, MatchResult result, byte stage, bool inRoom) in new[] { ("won", MatchResult.Won, (byte)3, false), ("lost-first", MatchResult.Lost, (byte)0, false), ("lost-third-room", MatchResult.Lost, (byte)2, true) })
            {
                UiText.Room = inRoom ? room : null;
                TripSummary trip = TripSummary.Of(End(result, 333f), new RunStage(ulong.MaxValue, stage, 2), 0, titles, "Nguyễn Hoàng Lâm", inRoom ? -1d : 1100d, null, Today);
                UiText.Room = null;
                yield return ShowPicture(trip, name);
            }
            Shell.Choose(daily: true);
            for (int turn = 0; turn < 2; turn++)
            {
                Shell.Daily.Choose();
                Shell.Daily.Begin();
                HudStage end = End(MatchResult.Lost, 100f);
                Shell.Daily.StageEnded(end, 1);
                TripSummary trip = TripSummary.Of(end, Shell.Daily.Run.Stage, 0, titles, null, 0d, Shell.Daily, Today);
                yield return ShowPicture(trip, turn == 0 ? "daily" : "practice");
                if (turn == 0) continue;
                Shell.Menu.Open(new PictureScreen(Shell, trip));
                yield return new WaitForSecondsRealtime(0.3f);
                Submit(Named(Shell.Menu.Top, UiText.SavePicture));
                for (float t = 0f; trip.SavedAs == null && t < 5f; t += Time.unscaledDeltaTime) yield return null;
                Assert.IsTrue(File.Exists(trip.SavedAs));
                var read = new Texture2D(2, 2);
                try
                {
                    Assert.AreEqual(folder, Path.GetDirectoryName(trip.SavedAs));
                    Assert.IsTrue(read.LoadImage(File.ReadAllBytes(trip.SavedAs)));
                    Assert.AreEqual((1920, 1080), (read.width, read.height));
                    Submit(Named(Shell.Menu.Top, UiText.PictureSaved));
                    yield return new WaitForSecondsRealtime(0.3f);
                    Assert.IsTrue(Says(Shell.Menu.Top, trip.SavedAs));
                    Assert.AreEqual(1, Directory.GetFiles(folder, trip.FileName + "*").Length, "Once is enough.");
                }
                finally
                {
                    Object.Destroy(read);
                    File.Delete(trip.SavedAs);
                    if (!wasThere && Directory.GetFileSystemEntries(folder).Length == 0) Directory.Delete(folder);
                }
                Shell.Menu.CloseTop();
            }
            yield return null;
            Assert.IsNull(GameObject.Find(TripPainter.HostName), "Nothing of it stays.");
        }

        private IEnumerator ShowPicture(TripSummary trip, string name)
        {
            Shell.Menu.Open(new PictureScreen(Shell, trip));
            yield return Draw(Shell, "picture-" + name);
            var paper = GameObject.Find(TripPainter.HostName).GetComponent<UIDocument>();
            RenderTexture texture = paper.panelSettings.targetTexture;
            Assert.AreEqual((1920, 1080), (texture.width, texture.height));
            var wrong = new List<string>();
            Inspect(paper.rootVisualElement, new Rect(0f, 0f, 1920f, 1080f), "trip-" + name, wrong);
            Keep(texture, "trip-" + name + (UiText.English ? "-en" : ""));
            Assert.Greater(Shades(texture), 40, "There is something in the picture, not only the colour it is cleared with.");
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
            Assert.AreEqual(6, paper.rootVisualElement.Query(className: "gz-trip__person").ToList().Count);
            Assert.IsTrue(Says(paper.rootVisualElement, UiText.TripCode(trip.Stage.Seed)), "Whoever reports a mistake reads the code here.");
            Shell.Menu.CloseTop();
            yield return null;
        }

        /// <summary>Different colours at 32 x 18 places of a texture, coarse enough that noise does not count.</summary>
        private static int Shades(RenderTexture texture)
        {
            var copy = new Texture2D(texture.width, texture.height, TextureFormat.RGB24, false);
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = texture;
            copy.ReadPixels(new Rect(0f, 0f, texture.width, texture.height), 0, 0);
            RenderTexture.active = before;
            var seen = new HashSet<int>();
            for (int x = 0; x < 32; x++)
                for (int y = 0; y < 18; y++)
                {
                    Color32 c = copy.GetPixel((2 * x + 1) * texture.width / 64, (2 * y + 1) * texture.height / 36);
                    seen.Add((c.r >> 3) << 10 | (c.g >> 3) << 5 | c.b >> 3);
                }
            Object.Destroy(copy);
            return seen.Count;
        }
    }
}
