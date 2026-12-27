using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;
using UnityEngine.InputSystem.LowLevel;

namespace GameZombie.Client
{
    /// <summary>
    /// A gamepad that nobody holds, for the tour and the tests: what it says goes the same way as from a real one. The mouse and
    /// the keyboard of whoever works on this machine are silent as long as it is there. Nothing of the Input System shows outside,
    /// because the tests do not know it.
    /// </summary>
    internal sealed class VirtualPad : IDisposable
    {
        private static readonly (PadButtons Button, GamepadButton Name)[] Names =
        {
            (PadButtons.A, GamepadButton.South), (PadButtons.B, GamepadButton.East), (PadButtons.X, GamepadButton.West), (PadButtons.Y, GamepadButton.North),
            (PadButtons.LeftShoulder, GamepadButton.LeftShoulder), (PadButtons.RightShoulder, GamepadButton.RightShoulder),
            (PadButtons.LeftStick, GamepadButton.LeftStick), (PadButtons.RightStick, GamepadButton.RightStick),
            (PadButtons.Up, GamepadButton.DpadUp), (PadButtons.Down, GamepadButton.DpadDown), (PadButtons.Left, GamepadButton.DpadLeft),
            (PadButtons.Right, GamepadButton.DpadRight), (PadButtons.View, GamepadButton.Select)
        };

        private readonly List<InputDevice> _silent = new List<InputDevice>();
        private readonly InputSettings.BackgroundBehavior _background;
#if UNITY_EDITOR
        private readonly InputSettings.EditorInputBehaviorInPlayMode _behavior;
#endif
        private readonly Gamepad _pad;

        /// <param name="playStation">One of those has shapes on its buttons.</param>
        public VirtualPad(bool playStation = false)
        {
            InputSettings settings = InputSystem.settings;
            // The window need not have focus.
            _background = settings.backgroundBehavior;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            _behavior = settings.editorInputBehaviorInPlayMode;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            foreach (InputDevice device in InputSystem.devices)
                if (device.native && device.enabled) _silent.Add(device);
            foreach (InputDevice device in _silent) InputSystem.DisableDevice(device);
            _pad = playStation ? InputSystem.AddDevice<DualShockGamepad>("VirtualPad") : InputSystem.AddDevice<Gamepad>("VirtualPad");
        }

        /// <summary>These buttons and no others are down until the next call, and the sticks stay where they are.</summary>
        /// <param name="menu">The one button that is not among the others: it belongs to the menus.</param>
        public void Hold(PadButtons buttons, Vector2 left = default, Vector2 right = default, bool menu = false)
        {
            if (!_pad.added) return;
            var state = new GamepadState
            {
                leftStick = left, rightStick = right,
                leftTrigger = (buttons & PadButtons.LeftTrigger) != 0 ? 1f : 0f, rightTrigger = (buttons & PadButtons.RightTrigger) != 0 ? 1f : 0f
            };
            foreach ((PadButtons button, GamepadButton name) in Names)
                if ((buttons & button) != 0) state = state.WithButton(name);
            if (menu) state = state.WithButton(GamepadButton.Start);
            InputSystem.QueueStateEvent(_pad, state);
        }

        /// <summary>Somebody pulls the cable.</summary>
        public void Unplug()
        {
            if (_pad.added) InputSystem.RemoveDevice(_pad);
        }

        public void Dispose()
        {
            Unplug();
            foreach (InputDevice device in _silent)
                if (device.added) InputSystem.EnableDevice(device);
            _silent.Clear();
            InputSystem.settings.backgroundBehavior = _background;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = _behavior;
#endif
        }
    }
}
