using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>Who made the gamepad. The buttons are in the same places, but other names stand on them.</summary>
    public enum PadMake { Xbox, DualShock, DualSense }

    /// <summary>
    /// Whether the player holds the gamepad or the keyboard: whatever he used last. The signs on the screen follow it, so it must
    /// not flicker when a hand nudges the mouse, or when both are touched at once.
    /// </summary>
    public sealed class DeviceChoice
    {
        /// <summary>Between two changes.</summary>
        public const float Pause = 0.4f;
        /// <summary>A mouse has been moved on purpose after this many pixels within about a third of a second.</summary>
        public const float MousePixels = 40f;

        private float _since = Pause, _mouse;

        public bool Pad { get; private set; }
        /// <summary>Of the gamepad he used last.</summary>
        public PadMake Make { get; private set; }

        /// <param name="keys">A key or a mouse button went down, or the wheel turned.</param>
        /// <param name="mouse">Pixels the mouse has moved since the last frame.</param>
        /// <param name="pad">A button of the gamepad went down, or a stick is pushed.</param>
        /// <param name="make">Of the gamepad this happened on.</param>
        /// <returns>True when it has changed.</returns>
        public bool Update(bool keys, float mouse, bool pad, float dt, PadMake make = PadMake.Xbox)
        {
            _since += dt;
            _mouse = Mathf.Max(0f, _mouse - MousePixels * 3f * dt) + mouse;
            bool board = keys || _mouse >= MousePixels;
            // Two gamepads may be plugged in, one of each kind.
            bool another = Pad && pad && make != Make;
            if (_since < Pause || !another && (Pad ? pad || !board : board || !pad)) return false;
            Set(another || !Pad, make);
            return true;
        }

        /// <summary>The gamepad is gone, or was never there.</summary>
        public void Set(bool pad, PadMake make = PadMake.Xbox) => (Pad, Make, _since, _mouse) = (pad, make, 0f, 0f);
    }
}
