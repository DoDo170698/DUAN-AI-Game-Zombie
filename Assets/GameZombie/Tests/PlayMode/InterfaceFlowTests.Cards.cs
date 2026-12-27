using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace GameZombie.Tests
{
    /// <summary>Cards and special zombies on the screen (roguelite-run/04-ui-spec.md). Leaves a picture of each for the eye.</summary>
    public partial class InterfaceFlowTests
    {
        /// <summary>All cards side by side.</summary>
        private sealed class CardWall : GzScreen
        {
            public readonly List<CardFace> Faces = new List<CardFace>();

            public CardWall(MatchConfig config, bool tall)
            {
                style.backgroundColor = Palette.Line;
                style.flexDirection = FlexDirection.Row;
                style.flexWrap = Wrap.Wrap;
                style.alignContent = Align.FlexStart;
                int number = 0;
                foreach (CardDef card in config.Cards.cards)
                {
                    var face = new CardFace(tall, tall ? null : (++number % 3 + 1).ToString());
                    face.style.marginRight = tall ? 0f : 20f;
                    face.style.marginBottom = tall ? 0f : 40f;
                    face.Set(card.id, config);
                    Add(face);
                    Faces.Add(face);
                }
            }
        }

        private static Rect Box(VisualElement from, string part) => from.Q(className: part).worldBound;

        private static bool HasPicture(VisualElement element)
        {
            Background background = element.resolvedStyle.backgroundImage;
            return background.texture != null || background.sprite != null;
        }

        /// <summary>The small print grows in low windows; a test window may be one.</summary>
        private static IEnumerator Compact(VisualElement root, bool compact)
        {
            do
            {
                root.EnableInClassList("gz-compact", compact);
                yield return null;
                yield return null;
            } while (root.ClassListContains("gz-compact") != compact);
        }

        [UnityTest]
        public IEnumerator EverySentenceFitsOnItsCard([Values(true, false)] bool tall, [Values(false, true)] bool compact, [Values(false, true)] bool english)
        {
            SceneManager.LoadScene("MainMenu");
            yield return null;
            yield return null;
            var shell = Object.FindAnyObjectByType<GameShell>();
            if (english) shell.Speak(GameLanguage.En);
            var wall = new CardWall(shell.Config, tall);
            shell.Menu.Open(wall);
            yield return Compact(shell.GetComponent<UIDocument>().rootVisualElement, compact);
            foreach (CardFace face in wall.Faces)
            {
                string card = face.Card.ToString();
                Rect paper = face.worldBound, strip = Box(face, "gz-card__strip"), price = Box(face, "gz-card__price"), effect = Box(face, "gz-card__effect");
                Rect name = Box(face, "gz-card__name"), cost = Box(face, "gz-card__cost"), head = Box(face, "gz-card__head"), picture = Box(face, "gz-card__picture");
                float unit = paper.width / (tall ? 360f : 330f), margin = 12f * unit;
                Assert.LessOrEqual(effect.yMax, strip.yMin + unit, card + ": the sentence reaches into the price.");
                Assert.LessOrEqual(cost.height, price.height + unit, card + ": the price has too many lines.");
                Assert.LessOrEqual(cost.xMax, paper.xMax - margin, card + ": price");
                Assert.LessOrEqual(name.xMax, paper.xMax - margin, card + ": name");
                Assert.GreaterOrEqual(effect.yMin, (tall ? name.yMax : head.yMax) - unit, card + ": the sentence begins inside what is above it.");
                if (tall) Assert.GreaterOrEqual(name.yMin, picture.yMax - 8f * unit, card + ": the name covers the picture.");
                foreach (Label label in face.Query<Label>().ToList().Where(Visible))
                    Assert.IsTrue(label.text.Length > 0 && label.worldBound.width > 1f && label.worldBound.height > 1f, card + ": an empty label");
                foreach (string part in new[] { "gz-print", "gz-card__paper", "gz-card__strip" })
                    Assert.IsTrue(face.Query(className: part).ToList().Where(Visible).All(HasPicture), card + " has no " + part);
            }
            yield return Picture(shell, "cards-" + (tall ? "tall" : "small") + (compact ? "-720p" : ""));
        }

        [UnityTest]
        public IEnumerator TheJobPickedBeforeAMatchIsTheOneThatIsPlayed()
        {
            SceneManager.LoadScene("MainMenu");
            yield return null;
            yield return null;
            var shell = Object.FindAnyObjectByType<GameShell>();
            GzScreen menu = shell.Menu.Top;
            // A run would ask first, and throw away the one that whoever works on this machine has kept.
            shell.QuickMatch = true;
            shell.Profile.Edit(p => (p.lastJob, p.lastSecond, p.jobWins[2]) = (0, false, 0));
            CardId[] Shown() => shell.Menu.Top.Query<CardFace>().ToList().Select(f => f.Card).ToArray();
            shell.Play();
            yield return null;
            Assert.IsInstanceOf<JobScreen>(shell.Menu.Top);
            VisualElement[] Rows() => shell.Menu.Top.Query(className: "gz-job").ToList().ToArray();
            Assert.AreEqual(JobCards.Count, Rows().Length);
            CollectionAssert.AreEqual(new[] { CardId.C15, CardId.C08 }, Shown());
            Assert.AreEqual(shell.Menu.Top.Q(className: "gz-card-button"), shell.Menu.Top.focusController.focusedElement);
            yield return Picture(shell, "jobs");

            for (int id = 0; id < JobCards.Count; id++)
            {
                Rows()[id].Focus();
                yield return null;
                CollectionAssert.AreEqual(new[] { JobCards.Card(shell.Config, id), JobCards.Card(shell.Config, id, true) }, Shown(), UiText.JobName(id));
            }
            const int doctor = 2;
            Rows()[doctor].Focus();
            yield return new WaitForSecondsRealtime(0.3f);
            Submit(shell.Menu.Top.Query(className: "gz-card-button").AtIndex(1));
            yield return null;
            Assert.IsFalse(shell.IsLoading, "The second card needs a run that was won.");
            yield return Picture(shell, "jobs-locked");
            Assert.IsTrue(shell.Menu.OnPausePressed());
            Assert.AreSame(menu, shell.Menu.Top);

            shell.Profile.Edit(p => p.jobWins[doctor] = 1);
            shell.Play();
            Rows()[doctor].Focus();
            Submit(shell.Menu.Top.Query(className: "gz-card-button").AtIndex(1));
            yield return null;
            Assert.IsFalse(shell.IsLoading, "The second half of a double click picks nothing.");
            yield return Picture(shell, "jobs-open");
            yield return new WaitForSecondsRealtime(0.3f);
            Submit(shell.Menu.Top.Query(className: "gz-card-button").AtIndex(1));
            for (int i = 0; i < 2000 && (shell.IsLoading || Object.FindAnyObjectByType<MatchSession>()?.Runner.View == null); i++) yield return null;
            IMatchView view = Object.FindAnyObjectByType<MatchSession>().Runner.View;
            HandState hand = view.Cards.Hand(doctor);
            Assert.IsTrue(view.Survivor(doctor).IsHuman && !view.Survivor(0).IsHuman, "Who has another job is somebody else.");
            Assert.AreEqual((doctor, true), (shell.Profile.Current.lastJob, shell.Profile.Current.lastSecond));
            Assert.AreEqual((1u << (int)CardId.C10, 0, 1), (hand.Owned, (int)hand.Turns, (int)hand.RerollsLeft));
        }

        [UnityTest]
        public IEnumerator TheBoardStandsBelowTheAimAndShowsWhatIsOffered([Values(false, true)] bool english)
        {
            _english = english;
            yield return Load();
            Runner.Paused = true;
            CombatHud hud = _session.Hud;
            CardBoardLogic board = hud.Board;
            var stage = new HudStage(Runner.View);
            stage.Give(0, CardId.C01, CardId.C07, CardId.D1);
            stage.Hands[0].LureCooldownLeft = 13.2f;
            stage.Hands[0].RerollsLeft = 1;
            stage.Offer(0, CardId.C14, CardId.C08, CardId.C12, turns: 2);
            stage.OfferTeam(CardId.D2, CardId.D5, CardId.None);
            hud.Staged = stage;
            yield return null;
            yield return null;
            Assert.IsTrue(Shows(UiText.ChooseCard) && Shows("14"), "The reminder, and the seconds of the whistle.");
            yield return Picture(Shell, "hud-reminder-and-cooldown");

            void Tap()
            {
                board.Update(new PlayerInput { BoardHeld = true, BoardPressed = true }, stage, 0, true, 0.01f);
                board.Update(new PlayerInput(), stage, 0, true, 0.01f);
            }
            Tap();
            yield return null;
            yield return null;
            Assert.IsTrue(board.IsOpen);
            Assert.IsTrue(Shows(UiText.YourCards + UiText.TurnsLeft(2)) && Shows(UiText.Card(CardId.C14)) && Shows(UiText.ChangeCardsLeft(1)));
            Assert.IsFalse(Shows(UiText.ChooseCard), "The board says it itself.");
            Rect screen = hud.Root.worldBound;
            foreach (CardFace face in hud.Root.Query<CardFace>().ToList().Where(Visible))
            {
                Rect card = face.worldBound;
                float unit = screen.height / 1080f;
                Assert.Greater(card.yMin, screen.center.y + 180f * unit, "The circle around the aim stays free.");
                Assert.LessOrEqual(card.yMax, screen.yMax);
                Assert.IsTrue(card.xMin >= 0f && card.xMax <= screen.xMax);
            }
            yield return Picture(Shell, "board-own");

            stage.Hands[0].Offer = default;
            stage.Hands[0].Turns = 0;
            stage.Survivors[1].IsHuman = stage.Survivors[2].IsHuman = true;
            stage.Vote(0, 1);
            stage.Vote(1, 0);
            stage.Vote(2, 0);
            stage.TeamCards.VoteLeft = 14.2f;
            board.Close();
            Tap();
            yield return null;
            yield return null;
            Assert.IsTrue(Shows(UiText.TeamCards) && Shows(UiText.VoteLeft(15)) && Shows(UiText.Name(1) + ", " + UiText.Name(2)));
            yield return Picture(Shell, "board-vote");

            stage.TeamCards.Offer = default;
            stage.TeamCards.Turns = 0;
            // As many as a whole run gives, and one less for whoever still has a card to pick.
            stage.Give(3, CardId.C13, CardId.C15, CardId.C08, CardId.C07, CardId.C01, CardId.C12, CardId.C04);
            stage.Give(5, CardId.C13, CardId.C15, CardId.C08, CardId.C07, CardId.C01, CardId.C12);
            // At the start of a match every bot still has its first card to pick.
            for (int id = 1; id < stage.Hands.Length; id++) stage.Hands[id].Turns = (byte)(id == 5 ? 1 : 0);
            board.Close();
            Tap();
            yield return null;
            yield return null;
            Assert.IsTrue(Shows(UiText.TeamHas(UiText.Card(CardId.D1))));
            // With the professions on, everybody starts with a card.
            Assert.AreNotEqual(JobCards.AreOn(Runner.View.Config), Shows(UiText.NoCards));
            Assert.IsTrue(Shows(UiText.Choosing) && Shows(UiText.Card(CardId.C15)));
            foreach (bool compact in new[] { false, true })
            {
                yield return Compact(hud.Root, compact);
                List<Label> names = hud.Root.Query<Label>(className: "gz-card__short").ToList().Where(Visible).ToList();
                Assert.AreEqual(2 + 7 + 6 + (JobCards.AreOn(Runner.View.Config) ? 5 : 0), names.Count, "Every card of everybody.");
                foreach (Label text in names.Concat(hud.Root.Query<Label>().ToList().Where(l => l.text == UiText.Choosing && Visible(l))))
                {
                    VisualElement box = text;
                    while (!box.ClassListContains("gz-panel")) box = box.parent;
                    Assert.LessOrEqual(text.worldBound.yMax, box.worldBound.yMax + 2f * screen.height / 1080f, text.text + " stands below its box.");
                }
                yield return Picture(Shell, "board-team" + (compact ? "-720p" : ""));
            }
            Assert.IsTrue(_session.CloseBoard());
            yield return null;
            Assert.IsFalse(Shows(UiText.TeamHas(UiText.Card(CardId.D1))));
        }

        [UnityTest]
        public IEnumerator SpecialZombiesAreExplainedOnceAndMannequinsAreMarked([Values(false, true)] bool english)
        {
            _english = english;
            yield return Load();
            Runner.Paused = true;
            CombatHud hud = _session.Hud;
            Transform eyes = _session.Eyes.transform;
            Vector3 place = Runner.View.Survivor(0).Position + Vector3.ProjectOnPlane(eyes.forward, Vector3.up).normalized * 4f;
            HudStage With(SpecialKind kind, SpecialPhase phase, int watchers)
            {
                var stage = new HudStage(Runner.View);
                stage.AddSpecial(kind, place, phase, watchers, 2f);
                return stage;
            }
            hud.Staged = With(SpecialKind.Mannequin, SpecialPhase.Dormant, 1);
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.IsFalse(Shows(UiText.Special(SpecialKind.Mannequin)) || Shows(UiText.OnlyYouWatch), "Nothing gives away the one that plays dead.");

            hud.Staged = With(SpecialKind.Mannequin, SpecialPhase.Active, 1);
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.IsTrue(Shows(UiText.OnlyYouWatch));
            Assert.IsTrue(Shows(UiText.SpecialHints[(int)SpecialKind.Mannequin]));
            yield return Picture(Shell, "eye-only-you");
            hud.Staged = With(SpecialKind.Mannequin, SpecialPhase.Active, 0);
            yield return null;
            yield return null;
            Assert.IsTrue(Shows(UiText.NobodyWatches));
            yield return Picture(Shell, "eye-nobody");
            hud.Staged = With(SpecialKind.Mannequin, SpecialPhase.Cracked, 0);
            yield return null;
            yield return null;
            Assert.IsTrue(Shows(UiText.ShellCracked));
            yield return Picture(Shell, "eye-cracked");

            hud.Staged = new HudStage(Runner.View);
            hud.OnGameplayEvent(new GameplayEvent { Type = GameplayEventType.SpecialPartHit, ActorId = 0, Param = (byte)SpecialKind.Helmet });
            hud.OnGameplayEvent(new GameplayEvent { Type = GameplayEventType.SpecialPartBroken, ActorId = 0, Param = (byte)SpecialKind.Speaker, Position = place });
            yield return null;
            yield return null;
            Assert.IsTrue(Shows(UiText.HelmetStops) && Shows(UiText.AlertSpeaker));
            yield return Picture(Shell, "helmet-and-speaker");
        }

        [UnityTest]
        public IEnumerator TheResultsNameCardsAndTitles([Values(false, true)] bool english)
        {
            _english = english;
            yield return Load();
            Runner.Paused = true;
            var stage = new HudStage(Runner.View);
            stage.Now.Phase = MatchPhase.Ended;
            stage.Now.Result = MatchResult.Won;
            stage.Now.EscapedCount = 5;
            stage.Now.Elapsed = 1234f;
            for (int id = 0; id < 6; id++)
                stage.Survivors[id].Stats = new SurvivorStats { Kills = id == 1 ? 312 : 40 + 11 * id, TimesDowned = id % 3, RevivesDone = id, ShotsFired = 200, ShotsHit = 150, Outcome = id == 4 ? SurvivorOutcome.Dead : SurvivorOutcome.Escaped };
            stage.Give(0, CardId.C01, CardId.C07, CardId.C14, CardId.D1, CardId.D5);
            // As many as a whole run gives.
            stage.Give(1, CardId.C08, CardId.C12, CardId.C13, CardId.C15, CardId.C07, CardId.C04, CardId.C05);
            var results = new ResultsScreen(Shell, stage, 0, default);
            Shell.Menu.Open(results);
            yield return null;
            yield return null;
            bool Says(string text) => results.Query<Label>().ToList().Any(l => l.text == text);
            string List(params CardId[] cards) => string.Join(" · ", cards.Select(UiText.Card));
            Assert.IsTrue(Says(UiText.TeamCardList(List(CardId.D1, CardId.D5))));
            Assert.AreEqual(3 + 7 + (JobCards.AreOn(Runner.View.Config) ? 6 : 0), results.Query<CardCell>().ToList().Count);
            Label kills = results.Query<Label>().ToList().Single(l => l.text == "312");
            float digits = kills.MeasureTextSize(kills.text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x;
            Assert.Less(results.Query<CardCell>().ToList().Max(c => results.WorldToLocal(c.worldBound).xMax) + 12f, results.WorldToLocal(kills.worldBound).xMax - digits, "The cards reach the number behind them.");
            Assert.AreEqual(JobCards.AreOn(Runner.View.Config) ? 0 : 4, results.Query<Label>().ToList().Count(l => l.text == UiText.None), "Four without a card.");
            Assert.IsTrue(Says(UiText.Title(RunTitle.Sweeper)) || Says(UiText.Title(RunTitle.Doctor)));
            Assert.IsTrue(results.OnRow(1));
            Assert.IsTrue(Says(UiText.CardList(UiText.Name(0), UiText.CardList(stage.Hands[0].Owned, Runner.View.Config.Cards))));
            results.OnRow(-1);
            Assert.IsTrue(Says(UiText.TeamCardList(List(CardId.D1, CardId.D5))));
            yield return new WaitForSecondsRealtime(0.6f);
            foreach (GzButton button in results.Query<GzButton>().ToList()) Assert.IsTrue(button.enabledSelf);
            yield return Picture(Shell, "results-cards");
        }
    }
}
