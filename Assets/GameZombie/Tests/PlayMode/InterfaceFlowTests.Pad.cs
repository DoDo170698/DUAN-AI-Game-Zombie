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
    /// <summary>The game in the hands of somebody with a gamepad, and of somebody who has changed his keys.</summary>
    public partial class InterfaceFlowTests
    {
        private VirtualPad _pad;

        [TearDown]
        public void PutThePadAway()
        {
            _pad?.Dispose();
            _pad = null;
        }

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++) yield return null;
        }

        /// <summary>
        /// One press. UI Toolkit reads no device while another window is in front, so its controls then get what the button would
        /// have become.
        /// </summary>
        private IEnumerator Tap(GameShell shell, PadButtons button, bool menu = false)
        {
            if (!Application.isFocused && !menu && shell.Menu.Top?.focusController?.focusedElement is VisualElement focused && Become(button) is EventBase e)
            {
                using (e)
                {
                    e.target = focused;
                    focused.SendEvent(e);
                }
                yield return Frames(2);
                yield break;
            }
            _pad.Hold(button, menu: menu);
            yield return Frames(3);
            _pad.Hold(PadButtons.None);
            yield return Frames(3);
        }

        private static EventBase Become(PadButtons button)
        {
            switch (button)
            {
                case PadButtons.A: return NavigationSubmitEvent.GetPooled();
                case PadButtons.Up: return NavigationMoveEvent.GetPooled(NavigationMoveEvent.Direction.Up);
                case PadButtons.Down: return NavigationMoveEvent.GetPooled(NavigationMoveEvent.Direction.Down);
                case PadButtons.Left: return NavigationMoveEvent.GetPooled(NavigationMoveEvent.Direction.Left);
                case PadButtons.Right: return NavigationMoveEvent.GetPooled(NavigationMoveEvent.Direction.Right);
                default: return null;
            }
        }

        private static bool HasSign(VisualElement root, string sign) => root.Query<KeySign>().ToList().Any(k => k.Sign == sign && Visible(k));

        [UnityTest, Timeout(600000)]
        public IEnumerator AGamepadIsEnoughFromTheMenuToThePause()
        {
            SceneManager.LoadScene("MainMenu");
            yield return Frames(2);
            var shell = Object.FindAnyObjectByType<GameShell>();
            _pad = new VirtualPad();
            shell.Profile.Edit(p => (p.lastJob, p.lastSecond, p.jobWins[0]) = (0, false, 0));
            // Means nothing in a menu, but says what the player holds.
            yield return Tap(shell, PadButtons.RightTrigger);
            Assert.IsTrue(UiText.ForPad, "The signs show the gamepad once it is used.");
            Assert.IsInstanceOf<MainMenuScreen>(shell.Menu.Top);
            yield return Tap(shell, PadButtons.A);
            if (shell.PlaysRuns)
            {
                Assert.IsInstanceOf<DifficultyScreen>(shell.Menu.Top);
                yield return new WaitForSecondsRealtime(0.3f);
                yield return Picture(shell, "pad-nights");
                yield return Tap(shell, PadButtons.A);
            }
            Assert.IsInstanceOf<JobScreen>(shell.Menu.Top);
            int level = shell.Menu.Count;
            Assert.IsTrue(HasSign(shell.Menu.Top, UiText.PadTakes), "Below the card where one stands.");
            yield return Picture(shell, "pad-jobs");
            yield return Tap(shell, PadButtons.B);
            Assert.AreEqual(level - 1, shell.Menu.Count, "B goes back one level.");
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Tap(shell, PadButtons.A);
            Assert.IsInstanceOf<JobScreen>(shell.Menu.Top);
            yield return new WaitForSecondsRealtime(0.3f);
            CardId Shown() => shell.Menu.Top.Query<CardFace>().ToList()[0].Card;
            yield return Tap(shell, PadButtons.Left);
            Assert.AreEqual(CardId.C15, Shown());
            yield return Tap(shell, PadButtons.Down);
            Assert.AreEqual(CardId.C06, Shown(), "The cards follow the cross.");
            yield return Picture(shell, "pad-jobs-nurse");
            yield return Tap(shell, PadButtons.Up);
            yield return Tap(shell, PadButtons.Right);
            yield return Tap(shell, PadButtons.Right);
            yield return Tap(shell, PadButtons.A);
            Assert.IsInstanceOf<JobScreen>(shell.Menu.Top, "The second card is not open yet.");
            yield return Tap(shell, PadButtons.Left);
            yield return Tap(shell, PadButtons.A);
            float started = Time.realtimeSinceStartup;
            while ((shell.IsLoading || (_session = Object.FindAnyObjectByType<MatchSession>()) == null || Runner.View == null) && Time.realtimeSinceStartup - started < 180f) yield return null;
            Assert.IsNotNull(_session, "The match begins.");
            yield return Frames(3);
            Assert.AreEqual(1u << (int)CardId.C15, Runner.View.Cards.Hand(0).Owned, "With the card of the job the cross went to.");
            yield return InTheMatch();
        }

        private IEnumerator InTheMatch()
        {
            VisualElement hud = _session.Hud.Root;
            Assert.IsTrue(HasSign(hud, "Y") && HasSign(hud, UiText.CrossSign.ToString()), "The other gun and the medkit.");
            yield return Picture(Shell, "pad-hud");
            Vector3 from = Runner.View.Survivor(0).Position;
            float yaw = _session.Eyes.transform.eulerAngles.y;
            _pad.Hold(PadButtons.None, left: Vector2.up, right: Vector2.right);
            yield return new WaitForSecondsRealtime(0.5f);
            _pad.Hold(PadButtons.None);
            yield return Frames(3);
            Assert.Greater(Vector3.Distance(from, Runner.View.Survivor(0).Position), 0.3f, "The left stick walks.");
            Assert.Greater(Mathf.DeltaAngle(yaw, _session.Eyes.transform.eulerAngles.y), 10f, "The right stick turns to the right.");

            yield return Tap(Shell, PadButtons.View);
            Assert.IsTrue(_session.Hud.Board.IsOpen, "View opens the cards.");
            yield return Picture(Shell, "pad-board");
            yield return Tap(Shell, PadButtons.B);
            Assert.IsFalse(_session.Hud.Board.IsOpen, "B closes them.");
            Assert.AreEqual(0, Shell.Menu.Count);
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.IsFalse(Runner.View.Survivor(0).Crouching, "And does not crouch as well.");

            Vector2 shaken = Vector2.zero;
            _pad.Hold(PadButtons.RightTrigger);
            for (int i = 0; i < 20; i++)
            {
                yield return null;
                shaken = Vector2.Max(shaken, Shell.Rumble.Sent);
            }
            // Behind another window nothing may shake, and a test run often is.
            if (Application.isFocused) Assert.Greater(shaken.magnitude, 0f, "A shot is felt.");
            Shell.Rumble.Levels.Stomp(1f);
            yield return Tap(Shell, PadButtons.RightTrigger, menu: true);
            Assert.IsInstanceOf<PauseScreen>(Shell.Menu.Top);
            Assert.IsTrue(Runner.Paused);
            Assert.AreEqual(Vector2.zero, Shell.Rumble.Sent, "A match that stands still does not shake.");
            Assert.IsTrue(HasSign(Shell.Menu.Top, "LB") && HasSign(Shell.Menu.Top, UiText.CrossSign.ToString()), "The table names the buttons.");
            yield return Picture(Shell, "pad-pause");
            Fits(Shell.Menu.Top, "pad-pause");
            yield return Tap(Shell, PadButtons.B);
            Assert.AreEqual(0, Shell.Menu.Count);
            Assert.IsFalse(Runner.Paused);

            yield return new WaitForSecondsRealtime(0.5f);
            yield return Tap(Shell, PadButtons.B);
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.IsTrue(Runner.View.Survivor(0).Crouching);
            _pad.Unplug();
            yield return Frames(3);
            Assert.IsFalse(UiText.ForPad);
            Assert.IsInstanceOf<PauseScreen>(Shell.Menu.Top, "Nobody plays while the gamepad is gone.");
            Assert.IsTrue(Runner.Paused && Says(Shell.Menu.Top, UiText.PadUnplugged));
            Assert.IsTrue(HasSign(Shell.Menu.Top, UiText.Key(KeyAction.Shove)), "The table names keys again.");
            yield return Picture(Shell, "pad-unplugged");
            Fits(Shell.Menu.Top, "pad-unplugged");
            Shell.Menu.CloseTop();
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.IsFalse(Runner.View.Survivor(0).Crouching, "Without the gamepad nothing would let him get up.");
        }

        private static void Fits(GzScreen screen, string where)
        {
            var wrong = new List<string>();
            Inspect(screen, screen.worldBound, where, wrong);
            CollectionAssert.IsEmpty(wrong);
        }

        [UnityTest]
        public IEnumerator AKeyChangesPlacesWithTheOneItReplaces()
        {
            yield return Load();
            Shell.Settings.Reset();
            Shell.Settings.Edit(s => s.keys = "");
            Shell.Menu.Open(new PauseScreen(Shell));
            var screen = new ControlsScreen(Shell);
            Shell.Menu.Open(screen);
            yield return Picture(Shell, "controls");
            GzButton Row(KeyAction action) => screen.Query<Label>().Where(l => l.text == UiText.ActionName(action)).First().parent.parent.Q<GzButton>();
            string Sign(KeyAction action) => Row(action).Q<KeySign>().Sign;
            foreach (KeyAction action in System.Enum.GetValues(typeof(KeyAction))) Assert.AreEqual(UiText.Key(action), Sign(action), action.ToString());

            GzButton reload = Row(KeyAction.Reload);
            reload.Focus();
            Submit(reload);
            yield return null;
            Assert.IsInstanceOf<KeyCapture>(Shell.Menu.Top);
            yield return Picture(Shell, "controls-new-key");
            Fits(Shell.Menu.Top, "controls-new-key");
            var capture = (KeyCapture)Shell.Menu.Top;
            capture.Take("<Keyboard>/escape");
            yield return null;
            Assert.IsTrue(Says(capture, UiText.KeyIsTaken));
            Assert.AreSame(capture, Shell.Menu.Top);
            string before = Sign(KeyAction.Reload), taken = Sign(KeyAction.Shove);
            capture.Take(Shell.Devices.Keys[KeyAction.Shove]);
            yield return Frames(3);
            Assert.AreSame(screen, Shell.Menu.Top, "One key is enough.");
            Assert.AreEqual((taken, before), (Sign(KeyAction.Reload), Sign(KeyAction.Shove)));
            Assert.IsTrue(Says(screen, UiText.KeysSwapped(KeyAction.Reload, KeyAction.Shove)));
            Assert.AreEqual(reload, screen.focusController.focusedElement, "The focus is back where it was.");
            yield return Picture(Shell, "controls-swapped");
            Fits(screen, "controls-swapped");
            Shell.Menu.CloseTop();
            yield return Frames(2);
            Assert.IsTrue(HasSign(Shell.Menu.Top, taken));
            yield return Picture(Shell, "pause-swapped");
            Fits(Shell.Menu.Top, "pause-swapped");

            Shell.Settings.Edit(s => s.keys = "Reload=<Keyboard>/nothing");
            Assert.IsTrue(Shell.Devices.Keys.IsDefault, "A key that does not exist leaves the usual ones.");
            Shell.Settings.Reset();
        }

        /// <summary>Whoever takes up a gamepad while he reads has no Esc.</summary>
        [UnityTest]
        public IEnumerator TheNoteOfTheBrightnessNamesTheKeyOfTheDevice()
        {
            yield return Load();
            var settings = new SettingsScreen(Shell);
            Shell.Menu.Open(settings);
            yield return Frames(2);
            _pad = new VirtualPad();
            string before = UiText.BrightnessNote;
            Assert.IsTrue(Says(settings, before));
            yield return Tap(Shell, PadButtons.Down, true);
            yield return Frames(2);
            Assert.AreNotEqual(before, UiText.BrightnessNote);
            Assert.IsTrue(Says(settings, UiText.BrightnessNote) && !Says(settings, before));
        }

        /// <summary>The keys are changed on a panel above the settings, and there one of them is named as well.</summary>
        [UnityTest]
        public IEnumerator TheSettingsBelowNameTheNewKeyToTalk()
        {
            yield return Load();
            Shell.Settings.Edit(s => s.keys = "");
            var settings = new SettingsScreen(Shell);
            Shell.Menu.Open(settings);
            yield return Frames(2);
            string before = UiText.MicModes[(int)MicMode.Hold];
            Assert.IsTrue(Says(settings, before));
            Shell.Settings.Edit(s => s.keys = "Talk=<Keyboard>/k");
            yield return Frames(2);
            Assert.AreNotEqual(before, UiText.MicModes[(int)MicMode.Hold]);
            Assert.IsTrue(Says(settings, UiText.MicModes[(int)MicMode.Hold]) && !Says(settings, before));
            Shell.Settings.Edit(s => s.keys = "");
        }

        /// <summary>Every row can be reached and read, in the usual window and in a low one, with the longest names there are.</summary>
        [UnityTest]
        public IEnumerator EveryKeyHasARow([Values(false, true)] bool compact)
        {
            yield return Load();
            VisualElement root = Shell.GetComponent<UIDocument>().rootVisualElement;
            Shell.Settings.Edit(s => s.keys = "Reload=<Keyboard>/rightShift;Shove=<Mouse>/forwardButton;Interact=<Mouse>/backButton;UseMedkit=<Keyboard>/capsLock;Talk=<Keyboard>/numpadEnter;Whistle=<Keyboard>/downArrow");
            yield return Picture(Shell, "hud-long-keys" + (compact ? "-720p" : ""));
            var screen = new ControlsScreen(Shell);
            Shell.Menu.Open(screen);
            yield return Compact(root, compact);
            Assert.AreEqual(4, screen.Query(className: "gz-control").Where(c => c is IAdjustable || c is GzToggle).ToList().Count, "Speed, axis, help and rumble.");
            Assert.AreEqual(KeyMap.Count, screen.Q<ScrollView>().Query<GzButton>().ToList().Count);
            Rect view = screen.Q<ScrollView>().contentViewport.worldBound;
            foreach (VisualElement control in screen.Query(className: "gz-control").ToList())
            {
                control.Focus();
                yield return Frames(2);
                Assert.LessOrEqual(control.worldBound.yMax, screen.worldBound.yMax, "A control is below the edge of the screen.");
                if (control.GetFirstAncestorOfType<ScrollView>() == null) continue;
                Assert.LessOrEqual(control.worldBound.yMax, view.yMax + 0.5f, "The focus is below what the rows show.");
                Assert.GreaterOrEqual(control.worldBound.yMin, view.yMin - 0.5f, "The focus is above what the rows show.");
                KeySign sign = control.Q<KeySign>();
                if (sign == null) continue;
                Assert.LessOrEqual(sign.worldBound.xMax, control.worldBound.xMax + 0.5f, sign.Sign + " is wider than its button.");
                Assert.GreaterOrEqual(sign.worldBound.xMin, control.worldBound.xMin - 0.5f, sign.Sign + " is wider than its button.");
            }
            yield return Picture(Shell, "controls-end" + (compact ? "-720p" : ""));
            Shell.Settings.Edit(s => s.keys = "");
        }
    }
}
