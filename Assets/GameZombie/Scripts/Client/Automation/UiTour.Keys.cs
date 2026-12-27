using System.Collections;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>The gamepad and the screen on which keys are changed. The names of these pictures begin with K.</summary>
    public sealed partial class UiTour
    {
        /// <summary>In the running match, and it leaves everything as it was.</summary>
        private IEnumerator PadAndKeys()
        {
            using (var pad = new VirtualPad())
            {
                yield return InTheMatch(pad);
                yield return InTheMenus(pad);
                pad.Unplug();
                yield return Seconds(0.2f);
                Check(!UiText.ForPad, "without the gamepad the signs show keys again");
                Check(_shell.Menu.Top is PauseScreen && Session.Runner.Paused, "the match waits when the gamepad is unplugged");
                yield return Shot("K-07-unplugged");
                yield return PlayStation();
                yield return Press(Key.Escape);
            }
            yield return ChangeKeys();
            Check(_shell.Menu.Count == 0 && !Session.Runner.Paused, "the match goes on after the keys were changed");
        }

        private IEnumerator InTheMatch(VirtualPad pad)
        {
            MatchSession session = Session;
            CombatHud hud = session.Hud;
            SurvivorState Self() => Session.Runner.View.Survivor(MatchSession.PlayerId);

            Vector3 from = Self().Position;
            float yaw = session.Eyes.transform.eulerAngles.y;
            pad.Hold(PadButtons.None, left: Vector2.up, right: Vector2.right);
            yield return Seconds(0.5f);
            pad.Hold(PadButtons.None);
            yield return Seconds(0.2f);
            Check(UiText.ForPad, "the signs show the gamepad once it is used");
            Check(Vector3.Distance(from, Self().Position) > 0.5f, "the left stick walks");
            Check(Mathf.DeltaAngle(yaw, session.Eyes.transform.eulerAngles.y) > 10f, "the right stick turns to the right");
            yield return Tap(pad, PadButtons.B);
            Check(Self().Crouching, "B crouches without being held");
            yield return Tap(pad, PadButtons.A);
            Check(!Self().Crouching, "A stands up again");
            yield return Tap(pad, PadButtons.Y);
            yield return Seconds(0.2f);
            Check(Self().Active == WeaponSlot.Pistol, "Y switches guns");
            yield return Tap(pad, PadButtons.Y);
            yield return Seconds(0.2f);
            Check(Self().Active == WeaponSlot.Primary, "Y switches back");

            session.Runner.Paused = true;
            IMatchView real = session.Runner.View;
            var s = new HudStage(real);
            s.Give(0, CardId.C01, CardId.C07);
            s.Offer(0, CardId.C14, CardId.C08, CardId.C12, turns: 2);
            s.OfferTeam(CardId.D1, CardId.D2, CardId.D5);
            s.Survivors[0].Health = 45;
            yield return Pose(hud, s, "K-01-pad-hud");
            yield return Tap(pad, PadButtons.View);
            Check(hud.Board.IsOpen, "View opens the cards");
            yield return Tap(pad, PadButtons.Right);
            Check(hud.Board.Chosen == 1, "the cross goes to the second card");
            yield return Shot("K-02-pad-board");
            yield return Tap(pad, PadButtons.Down);
            Check(hud.Board.Page == BoardPage.Vote, "the cross turns the pages");
            yield return Shot("K-02-pad-board-team");
            yield return Tap(pad, PadButtons.B);
            Check(!hud.Board.IsOpen && _shell.Menu.Count == 0, "B closes the cards and nothing else");

            s = new HudStage(real);
            s.Place(0, real.Level.Gates[0].SwitchPosition + new Vector3(0.8f, -1.2f, -0.6f));
            Vector3 aim = real.Level.Gates[0].SwitchPosition - (s.Survivors[0].Position + Vector3.up * 1.6f);
            s.Survivors[0].Yaw = Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg;
            yield return Pose(hud, s, "K-03-pad-prompt");
            hud.Staged = null;
            session.Runner.Paused = false;
        }

        private IEnumerator InTheMenus(VirtualPad pad)
        {
            pad.Hold(PadButtons.None, menu: true);
            yield return Seconds(0.06f);
            pad.Hold(PadButtons.None);
            yield return Seconds(0.12f);
            Check(_shell.Menu.Top is PauseScreen && Session.Runner.Paused, "Menu pauses the match");
            yield return Shot("K-04-pad-pause");
            yield return Tap(pad, PadButtons.Down);
            yield return Tap(pad, PadButtons.A);
            Check(_shell.Menu.Top is SettingsScreen, "the cross and A lead to the settings");
            GzButton controls = _shell.Menu.Top.Query<GzButton>().Where(b => b.Title == UiText.ControlSettings).First();
            for (int i = 0; i < 3 && _shell.Menu.Top.focusController?.focusedElement != controls; i++) yield return Tap(pad, PadButtons.Up);
            yield return Shot("K-05-settings");
            yield return Tap(pad, PadButtons.A);
            Check(_shell.Menu.Top is ControlsScreen, "above the settings stands the way to the controls");
            yield return Tap(pad, PadButtons.Right);
            Check(Mathf.Approximately(_shell.Settings.Current.padSensitivity, 1.1f), "the cross turns the sensitivity of the gamepad up");
            yield return Shot("K-06-controls-pad");
            yield return Tap(pad, PadButtons.Left);
            foreach (string left in new[] { "controls", "settings", "pause" })
            {
                int before = _shell.Menu.Count;
                yield return Tap(pad, PadButtons.B);
                Check(_shell.Menu.Count == before - 1, "B closes only the " + left);
            }
        }

        /// <summary>The pause is open, and its table has every button on it.</summary>
        private IEnumerator PlayStation()
        {
            using (var pad = new VirtualPad(playStation: true))
            {
                yield return Seconds(DeviceChoice.Pause);
                // Means nothing in a menu, but says what the player holds.
                yield return Tap(pad, PadButtons.RightTrigger);
                Check(UiText.Key(KeyAction.Interact) == ((char)(UiText.ShapeSign + 2)).ToString(), "a PlayStation gamepad has a square where the other has an X");
                yield return Shot("K-12-playstation");
            }
            yield return Seconds(0.2f);
            Check(!UiText.ForPad && _shell.Menu.Count == 1, "it is gone, and the pause is still the only screen");
        }

        /// <summary>Reloading goes to the key that shoves, and then both go back.</summary>
        private IEnumerator ChangeKeys()
        {
            yield return Press(Key.Escape);
            _shell.Menu.Open(new ControlsScreen(_shell));
            yield return Shot("K-08-controls-keys");
            string name = UiText.ActionName(KeyAction.Reload);
            _shell.Menu.Top.Query<Label>().Where(l => l.text == name).First()?.parent.parent.Q<GzButton>()?.Focus();
            yield return Press(Key.Enter);
            Check(_shell.Menu.Top is KeyCapture, "enter asks for the new key");
            yield return Shot("K-09-new-key");
            yield return Tap(Key.F);
            KeyMap keys = _shell.Devices.Keys;
            Check(_shell.Menu.Top is ControlsScreen && keys[KeyAction.Reload] == "<Keyboard>/f" && keys[KeyAction.Shove] == "<Keyboard>/r", "two actions changed places");
            yield return Shot("K-10-swapped");
            yield return Press(Key.Escape);
            Check(_shell.Menu.Top is PauseScreen, "Esc goes back to the pause");
            yield return Shot("K-11-pause-new-keys");
            _shell.Settings.Edit(s => s.keys = "");
            Check(_shell.Devices.Keys.IsDefault, "the usual keys are back");
            yield return Press(Key.Escape);
        }

        private IEnumerator Tap(VirtualPad pad, PadButtons button)
        {
            Key same = button == PadButtons.A ? Key.Enter : button == PadButtons.Up ? Key.UpArrow : button == PadButtons.Down ? Key.DownArrow : button == PadButtons.Left ? Key.LeftArrow
                : button == PadButtons.Right ? Key.RightArrow : Key.None;
            // See Press: the interface does not listen while another window is in front.
            if (!Application.isFocused && _shell.Menu.Count > 0 && same != Key.None)
            {
                yield return Press(same);
                yield break;
            }
            pad.Hold(button);
            yield return Seconds(0.06f);
            pad.Hold(PadButtons.None);
            yield return Seconds(0.12f);
        }
    }
}
