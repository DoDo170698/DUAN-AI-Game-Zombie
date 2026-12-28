#if QA_KEYS
using System;
using System.Collections.Generic;
using GameZombie.Client;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;
using MouseButton = UnityEngine.InputSystem.LowLevel.MouseButton;

namespace GameZombie.Qa
{
    /// <summary>
    /// The scenarios name the keys of a new player: E to use something, R to reload. Here they become what this player presses: another
    /// key for everything (-qa-hands other), or the buttons and sticks of a gamepad (-qa-hands pad). So every scenario that plays with the
    /// keys is a trial of changed keys and of a gamepad as well.
    /// </summary>
    public sealed partial class QaAgent
    {
        private enum Hands { Usual, Other, Pad }

        private Hands _hands;
        private Gamepad _pad;
        private readonly Dictionary<Key, KeyAction> _does = new Dictionary<Key, KeyAction>();
        private readonly HashSet<Key> _padBefore = new HashSet<Key>();
        private readonly Queue<GamepadButton> _clicks = new Queue<GamepadButton>();
        private float _clickEnds, _clickRests;
        private GamepadButton? _clicking;
        private bool _ranBefore;
        /// <summary>Degrees that are left to turn, right and up, while a scenario steers.</summary>
        private Vector2? _want;
        /// <summary>Sticks a scenario holds itself, in what the hand does: 1 is all the way out.</summary>
        private Vector2? _leftStick, _rightStick;

        /// <summary>
        /// None of them has a meaning in a new game, their names are the longest there are, and one gun hangs on the buttons of a thumb. A text
        /// that still says "E" with these was written by hand.
        /// </summary>
        private static readonly (KeyAction Action, string Path)[] OtherKeys =
        {
            (KeyAction.Forward, "<Keyboard>/numpad8"), (KeyAction.Back, "<Keyboard>/numpad5"), (KeyAction.Left, "<Keyboard>/numpad4"), (KeyAction.Right, "<Keyboard>/numpad6"),
            (KeyAction.Sprint, "<Keyboard>/numpad0"), (KeyAction.Crouch, "<Keyboard>/numpadPeriod"), (KeyAction.Jump, "<Keyboard>/numpadEnter"),
            (KeyAction.Attack, "<Mouse>/backButton"), (KeyAction.Aim, "<Mouse>/forwardButton"), (KeyAction.Reload, "<Keyboard>/pageDown"), (KeyAction.Shove, "<Keyboard>/backspace"),
            (KeyAction.SelectPrimary, "<Keyboard>/f1"), (KeyAction.SelectPistol, "<Keyboard>/f2"), (KeyAction.ThirdCard, "<Keyboard>/f3"),
            (KeyAction.Interact, "<Keyboard>/capsLock"), (KeyAction.UseMedkit, "<Keyboard>/insert"), (KeyAction.Whistle, "<Keyboard>/semicolon"), (KeyAction.Mark, "<Keyboard>/end"),
            (KeyAction.Talk, "<Keyboard>/pageUp"), (KeyAction.Cards, "<Keyboard>/backquote"),
#if QA_WORDS
            (KeyAction.Words, "<Keyboard>/home")
#endif
        };

        internal static KeyMap OtherMap()
        {
            var map = new KeyMap();
            foreach ((KeyAction action, string path) in OtherKeys) map.Bind(action, path);
            return map;
        }

        private void ChooseHands()
        {
            var usual = new KeyMap();
            for (int i = 0; i < KeyMap.Count; i++)
                if (KeyOf(usual[(KeyAction)i], out Key key)) _does[key] = (KeyAction)i;
            switch (_args.Text("-qa-hands", "usual"))
            {
                case "usual": break;
                case "other":
                    _hands = Hands.Other;
                    Shell.Settings.Edit(s => s.keys = OtherMap().ToText());
                    break;
                case "pad": TakeThePad(); break;
                default: throw new ArgumentException("-qa-hands usual, other or pad");
            }
            _report["hands"] = _hands;
        }

        private void TakeThePad()
        {
            _pad ??= InputSystem.AddDevice<Gamepad>("QaPad");
            if (Session != null) Session.Controls.RestrictTo(Mine);
            _padBefore.Clear();
            _hands = Hands.Pad;
        }

        private void TakeTheKeyboard() => _hands = Hands.Usual;

        private InputDevice[] Mine => _pad != null ? new InputDevice[] { _keyboard, _mouse, _pad } : new InputDevice[] { _keyboard, _mouse };

        private bool KeyOf(string path, out Key key)
        {
            key = Key.None;
            if (path == null || !path.StartsWith("<Keyboard>/", StringComparison.Ordinal) || !(_keyboard.TryGetChildControl(path.Substring("<Keyboard>/".Length)) is KeyControl control)) return false;
            key = control.keyCode;
            return true;
        }

        private static MouseButton ButtonOf(string path)
        {
            switch (path)
            {
                case "<Mouse>/leftButton": return MouseButton.Left;
                case "<Mouse>/rightButton": return MouseButton.Right;
                case "<Mouse>/middleButton": return MouseButton.Middle;
                case "<Mouse>/backButton": return MouseButton.Back;
                default: return MouseButton.Forward;
            }
        }

        private bool InMenu => Shell != null && Shell.Menu.Count > 0;
        private bool OnBoard => !InMenu && Session != null && Session.Hud != null && Session.Hud.Context.BoardOpen;

        // Other keys --------------------------------------------------------------------------------------------------------

        private void SendOther()
        {
            KeyMap map = Shell.Devices.Keys;
            var keys = new KeyboardState();
            var mouse = new MouseState { delta = _turn, scroll = new Vector2(0f, _scroll) };
            void Down(string path)
            {
                if (path.StartsWith("<Mouse>/", StringComparison.Ordinal)) mouse = mouse.WithButton(ButtonOf(path));
                else if (KeyOf(path, out Key key)) keys.Set(key, true);
            }
            foreach (Key key in _keys)
            {
                // The numbers of the cards and nights in the menus are printed there and stay what they are, as do the keys that move the focus.
                bool menus = InMenu && (key >= Key.Digit1 && key <= Key.Digit3 || key == Key.Tab || key == Key.Space);
                if (!menus && _does.TryGetValue(key, out KeyAction action)) Down(map[action]);
                else keys.Set(key, true);
            }
            if (_left) Down(map[KeyAction.Attack]);
            if (AimButton()) Down(map[KeyAction.Aim]);
            AddRaw(ref keys, ref mouse);
            InputSystem.QueueStateEvent(_keyboard, keys);
            InputSystem.QueueStateEvent(_mouse, mouse);
        }

        // A gamepad ---------------------------------------------------------------------------------------------------------

        private void Click(GamepadButton button) => _clicks.Enqueue(button);

        private void SendPad()
        {
            bool menu = InMenu, board = OnBoard;
            var state = new GamepadState();
            void Down(GamepadButton button) => state = state.WithButton(button);
            bool Began(Key key) => _keys.Contains(key) && !_padBefore.Contains(key);
            bool Ended(Key key) => !_keys.Contains(key) && _padBefore.Contains(key);
            Vector2 walk = Vector2.zero;
            foreach (Key key in _keys)
                switch (key)
                {
                    case Key.W: walk.y += 1f; break;
                    case Key.S: walk.y -= 1f; break;
                    case Key.A: walk.x -= 1f; break;
                    case Key.D: walk.x += 1f; break;
                    case Key.Enter: Down(GamepadButton.South); break;
                    case Key.Space: Down(GamepadButton.South); break;
                    case Key.E: if (!menu) Down(GamepadButton.West); break;
                    case Key.R: Down(menu || board ? GamepadButton.West : GamepadButton.RightShoulder); break;
                    case Key.F: Down(GamepadButton.LeftShoulder); break;
                    case Key.Tab: Down(GamepadButton.Select); break;
                    case Key.Escape: Down(menu ? GamepadButton.East : board ? GamepadButton.East : GamepadButton.Start); break;
                    case Key.Digit4: if (!menu) Down(GamepadButton.DpadUp); break;
                    case Key.T: if (!menu) Down(GamepadButton.DpadLeft); break;
                    case Key.V: Down(menu ? GamepadButton.North : GamepadButton.DpadRight); break;
#if QA_WORDS
                    case Key.Q: if (!menu) Down(GamepadButton.DpadDown); break;
#endif
                    case Key.UpArrow: Down(GamepadButton.DpadUp); break;
                    case Key.DownArrow: Down(GamepadButton.DpadDown); break;
                    case Key.LeftArrow: Down(GamepadButton.DpadLeft); break;
                    case Key.RightArrow: Down(GamepadButton.DpadRight); break;
                }
            // One press crouches and one more gets up; a scenario that holds Ctrl does both.
            if (Began(Key.LeftCtrl) && !menu && !Me.Crouching || Ended(Key.LeftCtrl) && !menu && Me.Crouching) Click(GamepadButton.East);
            bool runs = _keys.Contains(Key.LeftShift) && walk.y > 0f && !menu;
            if (runs && !_ranBefore) Click(GamepadButton.LeftStick);
            _ranBefore = runs;
            for (int place = 0; place < 3; place++)
            {
                if (!Began(Key.Digit1 + place)) continue;
                if (board)
                {
                    // There are no numbers: to the left end, along to the card, and A.
                    Click(GamepadButton.DpadLeft);
                    Click(GamepadButton.DpadLeft);
                    for (int step = 0; step < place; step++) Click(GamepadButton.DpadRight);
                    Click(GamepadButton.South);
                }
                else if (menu)
                {
                    if (!Application.isFocused) StartCoroutine(NumberInMenu(place));
                    else
                    {
                        Click(GamepadButton.DpadLeft);
                        Click(GamepadButton.DpadLeft);
                        for (int step = 0; step < place; step++) Click(GamepadButton.DpadRight);
                        Click(GamepadButton.South);
                    }
                }
                else if (place < 2 && Me.Active != (place == 0 ? WeaponSlot.Primary : WeaponSlot.Pistol)) Click(GamepadButton.North);
            }
            if (Mathf.Abs(_scroll) > 0.01f) Click(board ? _scroll < 0f ? GamepadButton.DpadDown : GamepadButton.DpadUp : GamepadButton.North);
            _padBefore.Clear();
            _padBefore.UnionWith(_keys);

            if (_clicking != null && Now >= _clickEnds) (_clicking, _clickRests) = (null, Now + 0.05f);
            if (_clicking == null && _clicks.Count > 0 && Now >= _clickRests) (_clicking, _clickEnds) = (_clicks.Dequeue(), Now + 0.06f);
            if (_clicking is GamepadButton now) Down(now);

            if (_left) state.rightTrigger = 1f;
            if (_right) state.leftTrigger = 1f;
            state.leftStick = _leftStick ?? walk.normalized;
            state.rightStick = _rightStick ?? Thumb();
            InputSystem.QueueStateEvent(_pad, state);
        }

        /// <summary>UI Toolkit reads no device while another window is in front, so the way to a card in a menu goes over the events themselves.</summary>
        private System.Collections.IEnumerator NumberInMenu(int place)
        {
            yield return Press(Key.LeftArrow);
            yield return Press(Key.LeftArrow);
            for (int step = 0; step < place; step++) yield return Press(Key.RightArrow);
            yield return Press(Key.Enter);
        }

        /// <summary>How a thumb pushes the right stick to turn as far as the scenario wants: the curve of StickLook read backwards.</summary>
        private Vector2 Thumb()
        {
            if (Session == null || View == null || InMenu) return Vector2.zero;
            Vector2 rate = _want is Vector2 left ? left * 8f : _turn * Session.DegreesPerPixel / Mathf.Max(0.001f, Time.unscaledDeltaTime);
            if (rate == Vector2.zero) return Vector2.zero;
            GameSettings settings = Shell.Settings.Current;
            float scale = settings.padSensitivity * Mathf.Lerp(1f, StickLook.AimScale, Me.AdsProgress);
            var shape = new Vector2(rate.x / (StickLook.YawSpeed * scale), rate.y / (StickLook.PitchSpeed * scale) * (settings.padInvertY ? -1f : 1f));
            float way = Mathf.Sqrt(Mathf.Min(1f, shape.magnitude)), stick = StickLook.DeadZone + way * (1f - StickLook.DeadZone);
            // Only a long way round is worth the extra speed of a stick that is all the way out.
            if (_want is Vector2 far && far.magnitude > 60f) return shape.normalized;
            return Raw(shape.normalized * Mathf.Min(stick, 0.95f));
        }

        /// <summary>The Input System takes 0.125 off every stick and calls 0.925 all the way.</summary>
        private static Vector2 Raw(Vector2 processed) => processed == Vector2.zero ? Vector2.zero : processed.normalized * Mathf.Lerp(0.125f, 0.925f, processed.magnitude);
    }
}
#endif
