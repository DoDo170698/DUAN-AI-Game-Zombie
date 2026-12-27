using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.DualShock;

namespace GameZombie.Client
{
    /// <summary>
    /// What the player holds in his hands: his keys, the device he used last and what is written on it, and whether his gamepad is
    /// still there. Lives as long as the shell, and has the few keys that work in menus and matches alike.
    /// </summary>
    internal sealed class PlayerDevices : IDisposable
    {
        /// <summary>A stick is used when it is pushed this far. A worn one does not come back to its middle.</summary>
        private const float StickUsed = 0.35f;
        private const string Pad = "<Gamepad>/";

        private readonly SettingsStore _settings;
        private readonly bool _automated;
        private readonly DeviceChoice _choice = new DeviceChoice();
        private readonly InputAction _talk = Button("<Keyboard>/v"), _menuTalk = Button("<Keyboard>/v"), _change = Button("<Keyboard>/r"), _padBack = Button(Pad + "buttonEast"),
            _padChange = Button(Pad + "buttonWest"), _padTalk = Button(Pad + "dpad/right"), _padMenuTalk = Button(Pad + "buttonNorth");
        private readonly Func<string, string> _printed;
        private string _text;

        /// <param name="automated">Only the devices such a run brings along count: whatever is plugged in here may lie on the desk and drift.</param>
        public PlayerDevices(SettingsStore settings, bool automated)
        {
            _settings = settings;
            _automated = automated;
            // A run that takes pictures looks the same on every keyboard.
            if (!automated) _printed = Printed;
            foreach (InputAction action in Actions) action.Enable();
            settings.Changed += ReadKeys;
            InputSystem.onDeviceChange += OnDeviceChange;
            ReadKeys();
        }

        public KeyMap Keys { get; private set; }
        /// <summary>The player used a gamepad last.</summary>
        public bool UsesPad => _choice.Pad;
        /// <summary>The gamepad he used last. Null when it is gone.</summary>
        public Gamepad Gamepad { get; private set; }
        /// <summary>The gamepad in his hands was unplugged, or its battery is empty.</summary>
        public event Action Unplugged;

        /// <summary>B goes back one level, but only in the menus: in a match it means something else.</summary>
        public bool BackPressed => _padBack.WasPressedThisFrame();
        /// <summary>Three other cards, before a match.</summary>
        public bool ChangesCards => _change.WasPressedThisFrame() || _padChange.WasPressedThisFrame();
        /// <summary>The cross of a gamepad moves the focus in a menu, so there another button is held to talk.</summary>
        public bool Talks(bool inMenu) => (inMenu ? _menuTalk : _talk).IsPressed() || (inMenu ? _padMenuTalk : _padTalk).IsPressed();

        private InputAction[] Actions => new[] { _talk, _menuTalk, _change, _padBack, _padChange, _padTalk, _padMenuTalk };
        private static InputAction Button(string path) => new InputAction(null, InputActionType.Button, path);

        public void Dispose()
        {
            _settings.Changed -= ReadKeys;
            InputSystem.onDeviceChange -= OnDeviceChange;
            foreach (InputAction action in Actions) action.Dispose();
            UiText.UseKeys(new KeyMap(), false);
        }

        /// <summary>Once a frame, before anybody reads what the player does.</summary>
        public void Update(float dt)
        {
            bool keys = false, pad = false;
            float moved = 0f;
            if (Counts(Keyboard.current)) keys = Keyboard.current.anyKey.wasPressedThisFrame;
            if (Counts(Mouse.current))
            {
                Mouse mouse = Mouse.current;
                keys |= mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame || mouse.scroll.ReadValue() != Vector2.zero;
                moved = mouse.delta.ReadValue().magnitude;
            }
            for (int i = 0; i < Gamepad.all.Count && !pad; i++)
            {
                Gamepad each = Gamepad.all[i];
                if (!Counts(each) || !IsUsed(each)) continue;
                pad = true;
                Gamepad = each;
            }
            if (_choice.Update(keys, moved, pad, dt, pad ? MakeOf(Gamepad) : PadMake.Xbox)) Name();
            UiText.TellKeys();
        }

        private bool Counts(InputDevice device) => device != null && !(_automated && device.native);

        /// <summary>Behind Steam Input, or a driver that plays an Xbox gamepad, Windows shows no other kind.</summary>
        private static PadMake MakeOf(Gamepad pad) => pad is DualSenseGamepadHID ? PadMake.DualSense : pad is DualShockGamepad ? PadMake.DualShock : PadMake.Xbox;

        private static bool IsUsed(Gamepad pad) =>
            pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame || pad.buttonWest.wasPressedThisFrame || pad.buttonNorth.wasPressedThisFrame ||
            pad.leftShoulder.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame || pad.leftTrigger.wasPressedThisFrame || pad.rightTrigger.wasPressedThisFrame ||
            pad.dpad.up.wasPressedThisFrame || pad.dpad.down.wasPressedThisFrame || pad.dpad.left.wasPressedThisFrame || pad.dpad.right.wasPressedThisFrame ||
            pad.startButton.wasPressedThisFrame || pad.selectButton.wasPressedThisFrame || pad.leftStickButton.wasPressedThisFrame || pad.rightStickButton.wasPressedThisFrame ||
            pad.leftStick.ReadValue().sqrMagnitude > StickUsed * StickUsed || pad.rightStick.ReadValue().sqrMagnitude > StickUsed * StickUsed;

        // Changing keys ----------------------------------------------------------------------------

        /// <summary>The key or mouse button that went down in this frame, as a KeyMap writes it. Null when there was none.</summary>
        public static string PressedKey()
        {
            if (Keyboard.current is Keyboard board)
                foreach (KeyControl key in board.allKeys)
                    if (key != null && key.wasPressedThisFrame) return "<Keyboard>/" + key.name;
            if (Mouse.current is Mouse mouse)
                foreach (ButtonControl button in new[] { mouse.leftButton, mouse.rightButton, mouse.middleButton, mouse.backButton, mouse.forwardButton })
                    if (button != null && button.wasPressedThisFrame) return "<Mouse>/" + button.name;
            return null;
        }

        public static bool IsDown(string path) => InputSystem.FindControl(path) is ButtonControl button && button.isPressed;

        private void ReadKeys()
        {
            string now = _settings.Current.keys;
            if (now == _text) return;
            _text = now;
            Keys = KeyMap.Parse(now);
            _talk.ApplyBindingOverride(0, Keys[KeyAction.Talk]);
            _menuTalk.ApplyBindingOverride(0, Keys.InMenus(KeyAction.Talk));
            _change.ApplyBindingOverride(0, Keys.InMenus(KeyAction.Reload));
            Name();
        }

        private void Name() => UiText.UseKeys(Keys, UsesPad, _printed, _choice.Make);

        private static string Printed(string path) => InputSystem.FindControl(path) is KeyControl key ? key.displayName : null;

        private void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            // Another layout of the keyboard has other letters in the same places.
            if (change == InputDeviceChange.ConfigurationChanged && device is Keyboard) Name();
            if (device != Gamepad || change != InputDeviceChange.Removed && change != InputDeviceChange.Disconnected) return;
            Gamepad = null;
            if (!UsesPad) return;
            _choice.Set(false);
            Name();
            Unplugged?.Invoke();
        }
    }
}
