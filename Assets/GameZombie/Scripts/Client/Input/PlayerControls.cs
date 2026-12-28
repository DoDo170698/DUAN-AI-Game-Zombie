using System;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GameZombie.Client
{
    /// <summary>What the player did since the last frame.</summary>
    public struct PlayerInput
    {
        public Vector2 Move;
        /// <summary>Degrees to turn: x right, y up.</summary>
        public Vector2 Look;
        public CommandButtons Held, Pressed;
        /// <summary>Those in Held that stay down without a finger on them.</summary>
        public CommandButtons Latched;
        /// <summary>The mouse or a key asked for the sights, or for none any more. They do not hold them: that is up to <see cref="SightLatch"/>.</summary>
        public bool SightsClicked;
        /// <summary>None unless a weapon key was pressed.</summary>
        public WeaponSlot SelectWeapon;
        public bool SwitchWeapon;
        /// <summary>The key that lets zombies hear the microphone is down.</summary>
        public bool Talk;
        /// <summary>The key of the board with the cards.</summary>
        public bool BoardHeld, BoardPressed;
        /// <summary>The key of the wheel of words, and what moves on it: the mouse alone in degrees, and the right stick as it stands.</summary>
        public bool WordsHeld;
        public Vector2 Point, Stick;
        /// <summary>
        /// While the board is open 1, 2, 3, R and the wheel belong to it and not to the guns: the number of a card or 0, three other
        /// cards, and one page on (1) or back (-1).
        /// </summary>
        public int CardNumber, TurnPage;
        public bool ChangeCards;
        /// <summary>A gamepad has no numbers. It goes to the card beside (-1 or 1), takes the one it stands on, and leaves.</summary>
        public int CardStep;
        public bool TakeCard, CloseBoard;
        /// <summary>Some key or button went down, whether it has a meaning or not.</summary>
        public bool AnyKey;

        /// <summary>The player has done something, if only looked around.</summary>
        public bool Any => AnyKey || (Held & ~Latched) != CommandButtons.None || Move != Vector2.zero || Look != Vector2.zero;
    }

    /// <summary>What turning with a stick depends on besides the stick.</summary>
    public struct StickTurn
    {
        /// <summary>The setting of the player, and 1 or less while the crosshair passes over a zombie.</summary>
        public float Speed, Help;
        /// <summary>0 from the hip, 1 with the gun at the eye.</summary>
        public float Aim;
        public bool Invert;
        /// <summary>A menu is on the screen.</summary>
        public bool Covered;
        /// <summary>Whoever does nothing for a while is replaced, so nothing may look like a key that is held.</summary>
        public bool Fades;
        public float Dt;
    }

    /// <summary>Reads the Player action map, except Pause, which belongs to the menus. Works on its own copy of the asset, so nothing leaks into other users of it.</summary>
    public sealed class PlayerControls : IDisposable
    {
        private const string Keyboard = "<Keyboard>/", Mouse = "<Mouse>/", Pad = "<Gamepad>/";

        private readonly InputActionAsset _asset;
        private readonly InputAction _move, _look, _primary, _pistol, _third, _switch, _talk, _board, _words, _anyKey, _anyButton, _padMove, _padLook;
        private readonly InputAction[] _buttons;
        private readonly InputAction[] _padButtons;
        private static readonly CommandButtons[] ButtonFlags =
        {
            CommandButtons.Fire, CommandButtons.Aim, CommandButtons.Reload, CommandButtons.Jump, CommandButtons.Crouch,
            CommandButtons.Sprint, CommandButtons.Shove, CommandButtons.Interact, CommandButtons.UseMedkit, CommandButtons.Whistle, CommandButtons.Mark, CommandButtons.Throw
        };
        private static readonly string[] ButtonNames =
            { "Attack", "Aim", "Reload", "Jump", "Crouch", "Sprint", "Shove", "Interact", "UseMedkit", "Whistle", "Mark", "Throw" };
        /// <summary>In the order of PadButtons.</summary>
        private static readonly string[] PadNames =
        {
            "buttonSouth", "buttonEast", "buttonWest", "buttonNorth", "leftShoulder", "rightShoulder", "leftTrigger", "rightTrigger",
            "leftStickPress", "rightStickPress", "dpad/up", "dpad/down", "dpad/left", "dpad/right", "select"
        };
        private static readonly string[] Arrows = { "upArrow", "downArrow", "leftArrow", "rightArrow" };

        private readonly PadRules _pad = new PadRules();
        private readonly StickLook _stick = new StickLook();
        private string _bound;
        private bool _reloadTaken;

        public PlayerControls(InputActionAsset source, KeyMap keys = null)
        {
            _asset = UnityEngine.Object.Instantiate(source);
            InputActionMap map = _asset.FindActionMap("Player", true);
            _move = map.FindAction("Move", true);
            _look = map.FindAction("Look", true);
            _primary = map.FindAction("SelectPrimary", true);
            _pistol = map.FindAction("SelectPistol", true);
            _switch = map.FindAction("SwitchWeapon", true);
            InputAction Bound(string name, string path) => map.FindAction(name) ?? map.AddAction(name, InputActionType.Button, path);
            InputAction Key(string name, string key) => Bound(name, Keyboard + key);
            Key("Whistle", "t");
            Key("Throw", "g");
            Bound("Mark", Mouse + "middleButton");
            _buttons = new InputAction[ButtonNames.Length];
            for (int i = 0; i < _buttons.Length; i++) _buttons[i] = map.FindAction(ButtonNames[i], true);
            _talk = Key("Talk", "v");
            _board = Key("Cards", "tab");
            _words = Key("Words", "q");
            _third = Key("ThirdCard", "3");
            _anyKey = Key("AnyKey", "anyKey");
            // Any of them may be without a meaning when the player has changed his keys.
            _anyButton = Bound("AnyButton", Mouse + "forwardButton");
            foreach (string button in new[] { "backButton", "leftButton", "rightButton", "middleButton" }) _anyButton.AddBinding(Mouse + button);

            // A stick is no mouse and a button may have two meanings, so the gamepad is read on its own.
            foreach (InputAction action in map.actions)
                for (int i = 0; i < action.bindings.Count; i++)
                    if (action.bindings[i].path.StartsWith(Pad, StringComparison.Ordinal)) action.ApplyBindingOverride(i, "");
            InputActionMap pad = _asset.AddActionMap("Pad");
            _padMove = pad.AddAction("Move", InputActionType.Value, Pad + "leftStick");
            _padLook = pad.AddAction("Look", InputActionType.Value, Pad + "rightStick");
            _padButtons = new InputAction[PadNames.Length];
            for (int i = 0; i < PadNames.Length; i++) _padButtons[i] = pad.AddAction("Button" + i, InputActionType.Button, Pad + PadNames[i]);
            Bind(keys ?? new KeyMap());
            map.Enable();
            pad.Enable();
        }

        /// <summary>Puts the keys where the player wants them.</summary>
        public void Bind(KeyMap keys)
        {
            string now = keys.ToText();
            if (now == _bound) return;
            _bound = now;
            Put(_primary, keys[KeyAction.SelectPrimary]);
            Put(_pistol, keys[KeyAction.SelectPistol]);
            Put(_third, keys[KeyAction.ThirdCard]);
            Put(_talk, keys[KeyAction.Talk]);
            Put(_board, keys[KeyAction.Cards]);
            Put(_words, keys[KeyAction.Words]);
            for (int i = 0; i < _buttons.Length; i++) Put(_buttons[i], keys[(KeyAction)Enum.Parse(typeof(KeyAction), ButtonNames[i])]);
            for (int i = 0; i < _move.bindings.Count; i++)
            {
                InputBinding binding = _move.bindings[i];
                if (!binding.isPartOfComposite || !binding.path.StartsWith(Keyboard, StringComparison.Ordinal)) continue;
                string key = binding.path.Substring(Keyboard.Length);
                // The arrows walk too, unless one of them has got another meaning.
                if (Array.IndexOf(Arrows, key) >= 0) _move.ApplyBindingOverride(i, keys.Uses(binding.path) ? "" : binding.path);
                else _move.ApplyBindingOverride(i, keys[binding.name == "up" ? KeyAction.Forward : binding.name == "down" ? KeyAction.Back : binding.name == "left" ? KeyAction.Left : KeyAction.Right]);
            }
        }

        private static void Put(InputAction action, string path)
        {
            for (int i = 0; i < action.bindings.Count; i++)
                if (action.bindings[i].path.StartsWith(Keyboard, StringComparison.Ordinal) || action.bindings[i].path.StartsWith(Mouse, StringComparison.Ordinal))
                {
                    action.ApplyBindingOverride(i, path);
                    return;
                }
        }

        /// <summary>Listens to these devices only. Automated runs use it to keep the real mouse out.</summary>
        public void RestrictTo(params InputDevice[] devices) => _asset.devices = devices;

        /// <summary>The player turns the view with a stick right now.</summary>
        public bool StickTurns => StickLook.Round(_padLook.ReadValue<Vector2>()) != Vector2.zero;

        /// <summary>Whoever plays another body, or lies on the ground, does not crouch or sprint any more.</summary>
        public void LetGo() => _pad.LetGo();

        /// <param name="boardOpen">The board with the cards is on the screen.</param>
        /// <param name="boardMayOpen">Its key would open it.</param>
        public PlayerInput Read(float degreesPerPixel, in StickTurn stick, bool boardOpen = false, bool boardMayOpen = false)
        {
            var input = new PlayerInput
            {
                Move = _move.ReadValue<Vector2>(), Look = _look.ReadValue<Vector2>() * degreesPerPixel, Talk = _talk.IsPressed(),
                BoardHeld = _board.IsPressed(), BoardPressed = _board.WasPressedThisFrame(), WordsHeld = _words.IsPressed()
            };
            input.Point = input.Look;
            for (int i = 0; i < _buttons.Length; i++)
            {
                if (_buttons[i].IsPressed()) input.Held |= ButtonFlags[i];
                if (_buttons[i].WasPressedThisFrame()) input.Pressed |= ButtonFlags[i];
            }
            input.Held &= ~CommandButtons.Aim;
            input.SightsClicked = (input.Pressed & CommandButtons.Aim) != 0;
            PadFrame pad = ReadPad();
            bool board = boardOpen || boardMayOpen && (input.BoardPressed || (pad.Pressed & PadButtons.View) != 0);
            int number = _primary.WasPressedThisFrame() ? 1 : _pistol.WasPressedThisFrame() ? 2 : _third.WasPressedThisFrame() ? 3 : 0;
            float wheel = _switch.ReadValue<float>();
            bool turned = Mathf.Abs(wheel) > 0.01f;
            if (board)
            {
                input.CardNumber = number;
                input.TurnPage = !turned ? 0 : wheel < 0f ? 1 : -1;
                input.ChangeCards = (input.Pressed & CommandButtons.Reload) != 0;
            }
            else
            {
                input.SelectWeapon = number == 1 ? WeaponSlot.Primary : number == 2 ? WeaponSlot.Pistol : WeaponSlot.None;
                input.SwitchWeapon = turned;
            }
            input.AnyKey = input.Pressed != CommandButtons.None || turned || _anyKey.WasPressedThisFrame() || _anyButton.WasPressedThisFrame();
            // R that was pressed for other cards must not reload when the board closes before the key is up.
            _reloadTaken = (input.Held & CommandButtons.Reload) != 0 && (_reloadTaken || board);
            if (board || _reloadTaken)
            {
                input.Held &= ~CommandButtons.Reload;
                input.Pressed &= ~CommandButtons.Reload;
            }
            _pad.Read(ref input, pad, board, stick.Covered, stick.Fades, stick.Dt);
            input.Stick = StickLook.Round(pad.Look);
            input.Look += _stick.Turn(pad.Look, stick.Dt, stick.Speed, stick.Invert, stick.Aim, stick.Help);
            return input;
        }

        private PadFrame ReadPad()
        {
            var pad = new PadFrame { Move = StickLook.Round(_padMove.ReadValue<Vector2>()), Look = _padLook.ReadValue<Vector2>() };
            for (int i = 0; i < _padButtons.Length; i++)
            {
                if (_padButtons[i].IsPressed()) pad.Held |= (PadButtons)(1 << i);
                if (_padButtons[i].WasPressedThisFrame()) pad.Pressed |= (PadButtons)(1 << i);
            }
            return pad;
        }

        public void Dispose()
        {
            _asset.Disable();
            UnityEngine.Object.Destroy(_asset);
        }
    }
}
