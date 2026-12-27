#if QA_KEYS
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameZombie.Client;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;

namespace GameZombie.Qa
{
    /// <summary>
    /// Build 5.3, the page where the player puts his keys: every row, a key that is taken, one that cannot be used, a change of mind, all
    /// twenty at once, back to the defaults, and after a second start. Playing with other keys is the work of the other scenarios with
    /// -qa-hands other. "rows" tries every row of the settings, old and new ones, without a list of them here.
    /// </summary>
    public sealed partial class QaAgent
    {
        /// <summary>Keys and mouse buttons that are down as they are, whatever they mean to this player.</summary>
        private readonly HashSet<string> _raw = new HashSet<string>();

        private void AddRaw(ref KeyboardState keys, ref MouseState mouse)
        {
            foreach (string path in _raw)
                if (KeyOf(path, out Key key)) keys.Set(key, true);
                else mouse = mouse.WithButton(ButtonOf(path));
        }

        private IEnumerator RawTap(string path, float seconds = 0.08f)
        {
            _raw.Add(path);
            yield return Seconds(seconds);
            _raw.Remove(path);
            yield return Seconds(0.12f);
        }

        // The page ----------------------------------------------------------------------------------------------------------

        private VisualElement RowOf(string title) =>
            Shell.Menu.Top.Query(className: "gz-setting").ToList().FirstOrDefault(row => Labels(row).Any(l => Plain(l.text) == Plain(title)));

        private string SignOn(KeyAction action) => RowOf(UiText.ActionName(action))?.Q<KeySign>()?.Sign;

        private VisualElement FocusedNow => Shell.Menu.Top.focusController?.focusedElement as VisualElement;

        /// <summary>From the main menu with the keyboard alone.</summary>
        private IEnumerator OpenControls()
        {
            yield return WalkTo(UiText.Settings);
            yield return Press(Key.Enter);
            yield return Until(() => Shell.Menu.Top is SettingsScreen, 3f, "the settings");
            yield return WalkTo(UiText.ControlSettings, Key.UpArrow);
            yield return Press(Key.Enter);
            yield return Until(() => Shell.Menu.Top is ControlsScreen, 3f, "the page with the keys");
            yield return Seconds(0.3f);
        }

        private IEnumerator StandOn(KeyAction action)
        {
            bool There() => FocusedNow != null && RowOf(UiText.ActionName(action)) is VisualElement row && row.Contains(FocusedNow);
            int from = FocusedNow == null ? 0 : KeyRows().FindIndex(r => r.Contains(FocusedNow));
            for (int i = 0; i < 45 && !There(); i++) yield return Press(from > (int)action ? Key.UpArrow : Key.DownArrow);
            if (!There()) throw new InvalidOperationException("No way with the arrows to the row of " + action);
        }

        private List<VisualElement> KeyRows() => Enumerable.Range(0, KeyMap.Count).Select(i => RowOf(UiText.ActionName((KeyAction)i))).ToList();

        private IEnumerator OpenCapture(KeyAction action)
        {
            yield return StandOn(action);
            yield return Press(Key.Enter);
            yield return Until(() => Shell.Menu.Top is KeyCapture, 2f, "the question for a new key of " + action);
            yield return Seconds(0.1f);
        }

        private string NewsOfThePage() => string.Join(" / ", Labels(Shell.Menu.Top).Where(l => l.ClassListContains("is-warn")).Select(l => Plain(l.text)));

        private IEnumerator Rebind()
        {
            yield return TheMenu();
            Shell.Settings.Edit(s => s.keys = "");
            yield return OpenControls();
            var usual = new KeyMap();

            // Every action has its row, and on it stands its key.
            var wrong = new List<string>();
            for (int i = 0; i < KeyMap.Count; i++)
            {
                var action = (KeyAction)i;
                string sign = SignOn(action), wanted = UiText.KeySign(usual[action]);
                if (sign != wanted) wrong.Add(action + ": " + (sign ?? "no row") + " instead of " + wanted);
            }
            Check("KEYS page", "all " + KeyMap.Count + " actions have a row with their key", wrong.Count == 0, wrong);
            yield return JudgeAtAllSizes("keys");
            yield return ToTheEnd("keys");
            yield return Shell_TopOfThePage();

            // Whatever stands in the file, every action has a key of its own.
            var without = new List<string>();
            foreach (string text in new[] { null, "", "Reload", "=;=;", "Reload=<Keyboard>/escape", "Jump=<Gamepad>/buttonSouth;Aim=", "3=<Keyboard>/k", "reload=<Keyboard>/k", "Reload=<Keyboard>/k;Shove=<Keyboard>/k;Mark=<Keyboard>/k",
                         "Forward=<Keyboard>/s;Back=<Keyboard>/w", "Attack=<Keyboard>/space;Jump=<Mouse>/leftButton;Jump=<Keyboard>/r", new string('x', 20000) })
            {
                KeyMap map = KeyMap.Parse(text);
                List<string> paths = Enumerable.Range(0, KeyMap.Count).Select(i => map[(KeyAction)i]).ToList();
                if (paths.Any(p => !KeyMap.MayBind(p)) || paths.Distinct().Count() != KeyMap.Count || KeyMap.Parse(map.ToText()).ToText() != map.ToText()) without.Add(text + " gives " + map.ToText());
            }
            Check("KEYS page", "whatever stands in settings.json, every action has a key and no two have the same", without.Count == 0, without);

            // A change of mind.
            yield return OpenCapture(KeyAction.Reload);
            Check("KEYS page", "the question names the action and the key it has now", MenuSays(Plain(UiText.PressNewKey(KeyAction.Reload))) && MenuSays(Plain(UiText.PressNewKeyNote(KeyAction.Reload))), MenuTexts());
            yield return Judge("keys-question");
            yield return Tap(Key.Escape, 0.06f);
            yield return Seconds(0.2f);
            Check("KEYS page", "Esc leaves the key as it is and goes back to the page, not further", Shell.Menu.Top is ControlsScreen && Shell.Devices.Keys.IsDefault && Focused().Length >= 0 && RowOf(UiText.ActionName(KeyAction.Reload)).Contains(FocusedNow), Shell.Menu.Top.GetType().Name);

            // Keys that nobody may take.
            var kept = new List<string>();
            foreach (string path in new[] { "<Keyboard>/printScreen", "<Keyboard>/leftMeta", "<Keyboard>/scrollLock", "<Keyboard>/contextMenu", "<Keyboard>/numLock", "<Keyboard>/pause" })
            {
                yield return OpenCapture(KeyAction.Reload);
                yield return RawTap(path);
                if (!(Shell.Menu.Top is KeyCapture) || !MenuSays(Plain(UiText.KeyIsTaken)) || !Shell.Devices.Keys.IsDefault) kept.Add(path + ": " + Shell.Menu.Top.GetType().Name + ", " + Shell.Devices.Keys.ToText());
                if (path == "<Keyboard>/printScreen") yield return Judge("keys-refused");
                if (Shell.Menu.Top is KeyCapture) yield return Tap(Key.Escape, 0.06f);
                yield return Seconds(0.15f);
            }
            Check("KEYS page", "a key of Windows is refused in words, and the question stays", kept.Count == 0, kept);

            // One that is taken: they change places, and the page says so.
            yield return OpenCapture(KeyAction.Interact);
            yield return RawTap(usual[KeyAction.Reload]);
            yield return Until(() => Shell.Menu.Top is ControlsScreen, 2f, "the page after the new key");
            yield return Seconds(0.2f);
            KeyMap now = Shell.Devices.Keys;
            Check("KEYS page", "a key that is taken: both change places, both rows show it, and the page says it in words",
                now[KeyAction.Interact] == usual[KeyAction.Reload] && now[KeyAction.Reload] == usual[KeyAction.Interact] && SignOn(KeyAction.Interact) == "R" && SignOn(KeyAction.Reload) == "E" &&
                NewsOfThePage().Contains(Plain(UiText.KeysSwapped(KeyAction.Interact, KeyAction.Reload))), new Map { ["keys"] = now.ToText(), ["said"] = NewsOfThePage() });
            yield return Judge("keys-swapped");

            // Keys that mean something to the page itself: the press that is taken must not open the next question or leave.
            var restless = new List<string>();
            foreach (string path in new[] { "<Keyboard>/enter", "<Keyboard>/space", "<Keyboard>/downArrow", "<Keyboard>/tab", "<Keyboard>/numpadEnter", "<Mouse>/leftButton", "<Mouse>/rightButton", "<Mouse>/backButton" })
            {
                yield return OpenCapture(KeyAction.Whistle);
                yield return RawTap(path, 0.25f);
                yield return Seconds(0.3f);
                bool taken = Shell.Devices.Keys[KeyAction.Whistle] == path, stays = Shell.Menu.Top is ControlsScreen && FocusedNow != null && RowOf(UiText.ActionName(KeyAction.Whistle)).Contains(FocusedNow);
                if (!taken || !stays) restless.Add(path + ": key " + Shell.Devices.Keys[KeyAction.Whistle] + ", now on " + Shell.Menu.Top.GetType().Name + " at \"" + Focused() + "\"");
                while (Shell.Menu.Top is KeyCapture) yield return Tap(Key.Escape, 0.06f);
            }
            Check("KEYS page", "a key that also moves or presses in menus is taken and does nothing else", restless.Count == 0, restless);

            // Everything on another key, one after the other.
            Shell.Settings.Edit(s => s.keys = "");
            yield return Seconds(0.2f);
            var lost = new List<string>();
            foreach ((KeyAction action, string path) in OtherKeys)
            {
                yield return OpenCapture(action);
                yield return RawTap(path);
                yield return Until(() => Shell.Menu.Top is ControlsScreen, 2f, "the page after the new key of " + action);
                yield return Frames(2);
                if (SignOn(action) != UiText.KeySign(path)) lost.Add(action + " shows " + SignOn(action) + " instead of " + UiText.KeySign(path));
            }
            Check("KEYS page", "all " + KeyMap.Count + " actions take another key, and their rows show it", lost.Count == 0 && Shell.Devices.Keys.ToText() == OtherMap().ToText(), new Map { ["wrong"] = lost, ["keys"] = Shell.Devices.Keys.ToText() });
            yield return JudgeAtAllSizes("keys-other");
            yield return ToTheEnd("keys-other");
            string file = SettingsStore.DefaultPath, written = File.Exists(file) ? File.ReadAllText(file) : "";
            if (KeepsFiles) Check("KEYS page", "settings.json has them", written.Contains(OtherMap().ToText()), written);
            _here["keys"] = Shell.Devices.Keys.ToText();

            // The other pages name them as well. What follows is read along by ReadTheScreen.
            _hands = Hands.Other;
            yield return Tap(Key.Escape, 0.06f);
            yield return Seconds(0.2f);
            yield return Tap(Key.Escape, 0.06f);
            yield return Until(() => Shell.Menu.Top is MainMenuScreen, 3f, "the menu");
            yield return OldKeysDoNothing();
            yield return Seconds(0.3f);
            yield return Tap(Key.Escape, 0.06f);
            yield return Until(() => Shell.Menu.Top is PauseScreen, 3f, "the pause");
            List<string> listed = Shell.Menu.Top.Query<KeySign>().ToList().Select(s => s.Sign).ToList();
            string[] missing = new[] { KeyAction.Attack, KeyAction.Reload, KeyAction.Interact, KeyAction.UseMedkit, KeyAction.Cards, KeyAction.Whistle, KeyAction.Mark }.Where(a => !listed.Contains(UiText.Key(a))).Select(a => a.ToString()).ToArray();
            Check("KEYS labels", "the pause menu lists the new keys", missing.Length == 0, new Map { ["missing"] = missing, ["listed"] = listed });
            yield return JudgeAtAllSizes("keys-pause");
            yield return ToTheMenu();

            if (!KeepsFiles)
            {
                yield return OpenControls();
                yield return BackToTheDefaults();
            }
        }

        private IEnumerator Shell_TopOfThePage()
        {
            for (int i = 0; i < 45 && !(FocusedNow != null && KeyRows()[0].Contains(FocusedNow)); i++) yield return Press(Key.UpArrow);
        }

        private IEnumerator BackToTheDefaults()
        {
            Shell.Settings.Edit(s => (s.padSensitivity, s.padInvertY, s.aimAssist, s.rumble) = (1.5f, true, false, false));
            yield return WalkTo(UiText.ResetKeys);
            for (int i = 0; i < 30 && Focused() != UiText.ResetKeys; i++) yield return Press(Key.DownArrow);
            yield return Press(Key.Enter);
            Check("KEYS page", "going back to the defaults asks first and stands on the harmless answer", Shell.Menu.Top is ConfirmDialog && MenuSays(Plain(UiText.ResetKeysAsk)) && Focused() == UiText.Cancel, MenuTexts());
            yield return Judge("keys-reset");
            yield return Press(Key.RightArrow);
            yield return Press(Key.Enter);
            yield return Seconds(0.3f);
            GameSettings s2 = Shell.Settings.Current;
            Check("KEYS page", "then all keys and everything of the gamepad are as delivered, and the rows show it", Shell.Devices.Keys.IsDefault && s2.padSensitivity == 1f && !s2.padInvertY && s2.aimAssist && s2.rumble && SignOn(KeyAction.Interact) == "E" && FocusedNow != null,
                new Map { ["keys"] = s2.keys, ["speed"] = s2.padSensitivity, ["invert"] = s2.padInvertY, ["help"] = s2.aimAssist, ["rumble"] = s2.rumble });
        }

        /// <summary>After all keys were changed none of the old ones may do anything in a match, and one of the new ones does.</summary>
        private IEnumerator OldKeysDoNothing()
        {
            yield return Fresh(1, quietBots: true, noZombies: true);
            FindRoom(View.Level.Route[Mathf.Min(1, View.Level.Route.Count - 1)].Position, 12f, 12f, out Vector3 room, out float yaw);
            Put(_me, room);
            yield return Face(yaw);
            var alive = new List<string>();
            var usual = new KeyMap();
            Sim.Context.Survivors[_me].Primary.Magazine = 11;
            for (int i = 0; i < KeyMap.Count; i++)
            {
                var action = (KeyAction)i;
                Hurt(_me, 5);
                yield return Seconds(0.1f);
                SurvivorState before = Me;
                int events = _events.Count;
                _raw.Add(usual[action]);
                yield return Seconds(0.35f);
                SurvivorState after = Me;
                bool board = Session.Hud.Context.BoardOpen, talks = Shell.Devices.Talks(false);
                _raw.Remove(usual[action]);
                yield return Seconds(0.15f);
                if (Flat(before.Position, after.Position) > 0.02f || after.Position.y > before.Position.y + 0.02f || after.Crouching || after.Active != before.Active || after.Primary.Magazine != before.Primary.Magazine || after.Reloading ||
                    after.Action != HoldAction.None || after.Aiming || board || talks || Shell.Menu.Count > 0 || _events.Skip(events).Any(e => e.ActorId == _me && e.Type != GameplayEventType.SurvivorDamaged)) alive.Add(action + " on " + usual[action]);
                while (Shell.Menu.Count > 0) yield return Tap(Key.Escape, 0.06f);
            }
            Check("KEYS", "after all keys were changed the old ones do nothing any more", alive.Count == 0, alive);
            Restore(_me);
            int from = _events.Count;
            _left = true;
            yield return Seconds(0.3f);
            LetGo();
            yield return Seconds(0.3f);
            Vector3 stood = Me.Position;
            Hold(Key.W);
            yield return Seconds(0.5f);
            LetGo();
            Check("KEYS", "and the new ones shoot and walk", Count(GameplayEventType.ShotFired, from, e => e.ActorId == _me) > 0 && Flat(Me.Position, stood) > 0.8f, new Vector2(Count(GameplayEventType.ShotFired, from, e => e.ActorId == _me), Flat(Me.Position, stood)));
        }

        /// <summary>The second start of the game: qa.py has kept the file of the first one.</summary>
        private IEnumerator RebindAfterARestart()
        {
            yield return TheMenu();
            _here["keys"] = Shell.Devices.Keys.ToText();
            Check("KEYS", "after a restart the player still has his keys", Shell.Devices.Keys.ToText() == OtherMap().ToText(), Shell.Devices.Keys.ToText());
            _hands = Hands.Other;
            yield return OldKeysDoNothing();
            yield return ToTheMenu();
            yield return OpenControls();
            yield return BackToTheDefaults();
            string written = File.ReadAllText(SettingsStore.DefaultPath);
            Check("KEYS", "back to the defaults is written down at once", written.Contains("\"keys\": \"\""), written);
        }

        // Every row of the settings --------------------------------------------------------------------------------------------

        private static string[] Lines(string json) => json.Split('\n').Select(l => l.Trim().TrimEnd(',')).Where(l => l.Contains(":")).ToArray();

        /// <summary>
        /// Every control of the settings changes exactly one value of settings.json, says so on its row and can be put back. There is no list of
        /// the rows here, so a new one is tried from the first day on.
        /// </summary>
        private IEnumerator EveryRow()
        {
            yield return TheMenu();
            // The real microphone of whoever sits here stays closed.
            Shell.Voice.Use(null);
            foreach (bool controls in new[] { false, true })
            {
                if (controls) yield return OpenControls();
                else
                {
                    yield return WalkTo(UiText.Settings);
                    yield return Press(Key.Enter);
                }
                yield return Seconds(0.3f);
                string page = Shell.Menu.Top.GetType().Name;
                List<VisualElement> All() => Shell.Menu.Top.Query(className: "gz-setting").ToList().Where(Shown).Select(r => r.Q(className: "gz-control")).Where(c => c is IAdjustable).ToList();
                int count = All().Count;
                var touched = new Map();
                var wrong = new List<string>();
                for (int i = 0; i < count && i < All().Count; i++)
                {
                    VisualElement control = All()[i];
                    string title = Labels(control.parent).Select(l => Plain(l.text)).FirstOrDefault();
                    control.Focus();
                    yield return Seconds(0.1f);
                    string before = Shell.Settings.Current.ToJson(), looked = Look(All()[i]);
                    bool right = true;
                    yield return Press(Key.RightArrow);
                    if (Shell.Settings.Current.ToJson() == before)
                    {
                        right = false;
                        yield return Press(Key.LeftArrow);
                    }
                    yield return Seconds(0.2f);
                    string after = Shell.Settings.Current.ToJson();
                    string[] changed = Lines(after).Except(Lines(before)).ToArray();
                    touched[title ?? "row " + i] = changed;
                    if (changed.Length != 1) wrong.Add(title + " changes " + changed.Length + " values: " + string.Join(", ", changed));
                    if (i < All().Count && Look(All()[i]) == looked) wrong.Add(title + " looks the same as before");
                    List<object> problems = TextProblems(Shell.Menu.Top);
                    if (problems.Count > 0) wrong.Add(title + ": " + problems.Count + " texts do not fit, the first " + Json.Write(problems[0]));
                    // Back the same way. A row that has built the page anew has to be found again.
                    if (i < All().Count) All()[i].Focus();
                    yield return Press(right ? Key.LeftArrow : Key.RightArrow);
                    yield return Seconds(0.15f);
                    if (Shell.Settings.Current.ToJson() != before) wrong.Add(title + " does not go back: " + string.Join(", ", Lines(Shell.Settings.Current.ToJson()).Except(Lines(before))));
                    Shell.Settings.Edit(s => { });
                }
                _here[page] = touched;
                Check("options", page + ": each of the " + count + " rows changes one value, shows it and goes back", wrong.Count == 0 && count >= (controls ? 4 : 14), wrong);
                yield return Tap(Key.Escape, 0.06f);
                yield return Seconds(0.2f);
                if (controls) yield return Tap(Key.Escape, 0.06f);
                yield return Seconds(0.2f);
            }
        }

        /// <summary>What a row shows: its words, which of them are chosen, and how far a slider is.</summary>
        private static string Look(VisualElement control) =>
            string.Join("|", control.Query().ToList().Where(e => !(e is Label)).Select(e => (e.ClassListContains("is-on") ? "on" : "") + Mathf.RoundToInt(e.resolvedStyle.width))) + string.Join("|", Labels(control).Select(l => l.text));
    }
}
#endif
