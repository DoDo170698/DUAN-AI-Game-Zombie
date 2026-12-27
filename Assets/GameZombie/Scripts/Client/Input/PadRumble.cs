using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GameZombie.Client
{
    /// <summary>
    /// Brings the shaking to the motors of the gamepad. They keep turning until somebody stops them, so whoever does not want them
    /// any more, for whatever reason, says so once and they stand still.
    /// </summary>
    public sealed class PadRumble : IDisposable
    {
        /// <summary>Finer steps are not felt, and every change is a call to the driver.</summary>
        private const float Step = 1f / 16f;

        private Gamepad _pad;

        public RumbleLevels Levels { get; } = new RumbleLevels();
        /// <summary>What the motors were told last.</summary>
        public Vector2 Sent { get; private set; }

        /// <param name="pad">The one in the hands of the player. Null when nothing may shake: switched off, a menu is open, another device is in use.</param>
        public void Update(Gamepad pad, float dt)
        {
            if (pad != _pad || pad == null) Stop();
            _pad = pad;
            if (pad == null) return;
            var now = new Vector2(Mathf.Ceil(Levels.Low / Step) * Step, Mathf.Ceil(Levels.High / Step) * Step);
            Levels.Update(dt);
            if (now == Sent) return;
            Sent = now;
            pad.SetMotorSpeeds(now.x, now.y);
        }

        public void Stop()
        {
            Levels.Stop();
            if (_pad != null && _pad.added && Sent != Vector2.zero) _pad.SetMotorSpeeds(0f, 0f);
            Sent = Vector2.zero;
        }

        public void Dispose()
        {
            Stop();
            _pad = null;
        }
    }
}
