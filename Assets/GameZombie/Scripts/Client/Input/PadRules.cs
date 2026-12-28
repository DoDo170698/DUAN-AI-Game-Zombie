using System;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>The buttons of a gamepad by the names of an Xbox one. Menu is not among them: it belongs to the menus.</summary>
    [Flags]
    public enum PadButtons
    {
        None = 0, A = 1, B = 2, X = 4, Y = 8, LeftShoulder = 16, RightShoulder = 32, LeftTrigger = 64, RightTrigger = 128,
        LeftStick = 256, RightStick = 512, Up = 1024, Down = 2048, Left = 4096, Right = 8192, View = 16384
    }

    /// <summary>What a gamepad says in one frame.</summary>
    public struct PadFrame
    {
        public Vector2 Move, Look;
        public PadButtons Held, Pressed;
    }

    /// <summary>
    /// What the buttons of a gamepad mean in a match and on the board with the cards. There are fewer of them than keys, so some
    /// have two meanings: which one counts is decided when the button goes down, and it keeps that one until it is let go.
    /// </summary>
    public sealed class PadRules
    {
        /// <summary>In a room a bot plays for whoever does nothing for a while. Crouching without a finger on the button is nothing.</summary>
        public const float LatchSeconds = 12f;
        /// <summary>Sprinting begins and ends with the stick this far forward.</summary>
        public const float SprintFrom = 0.25f;
        /// <summary>These also mean something in the menus or on the board.</summary>
        private const PadButtons Shared = PadButtons.A | PadButtons.B | PadButtons.X | PadButtons.Y | PadButtons.Up | PadButtons.Down | PadButtons.Left | PadButtons.Right;

        private static readonly (PadButtons Button, CommandButtons Does)[] Meanings =
        {
            (PadButtons.RightTrigger, CommandButtons.Fire), (PadButtons.LeftTrigger, CommandButtons.Aim), (PadButtons.RightShoulder, CommandButtons.Reload),
            (PadButtons.LeftShoulder, CommandButtons.Shove), (PadButtons.A, CommandButtons.Jump), (PadButtons.X, CommandButtons.Interact),
            (PadButtons.Up, CommandButtons.UseMedkit), (PadButtons.Left, CommandButtons.Whistle), (PadButtons.RightStick, CommandButtons.Mark)
        };

        private PadButtons _owned;
        private bool _wasCovered = true, _crouches, _sprints, _throws;
        private float _untouched;

        /// <summary>The player gets up and walks: he is down or dead, or is somebody else now.</summary>
        public void LetGo() => _crouches = _sprints = false;

        /// <summary>Adds the gamepad to what the keyboard and the mouse say.</summary>
        /// <param name="board">The board is on the screen, or opens in this frame.</param>
        /// <param name="covered">A menu is on the screen.</param>
        /// <param name="fades">Crouching ends by itself when nothing is touched any more.</param>
        public void Read(ref PlayerInput input, in PadFrame pad, bool board, bool covered, bool fades, float dt)
        {
            // The button that closed a menu is still down in the first frame of the match.
            bool free = !covered && !_wasCovered && !board;
            _wasCovered = covered;
            _owned = pad.Held & (_owned | (free ? pad.Pressed : PadButtons.None));
            PadButtons held = pad.Held & (_owned | ~Shared), pressed = pad.Pressed & (_owned | ~Shared);
            CommandButtons keys = input.Pressed;
            bool touched = pad.Pressed != PadButtons.None || pad.Held != PadButtons.None || pad.Move != Vector2.zero || pad.Look != Vector2.zero;
            input.AnyKey |= pad.Pressed != PadButtons.None;
            input.BoardHeld |= (pad.Held & PadButtons.View) != 0;
            input.BoardPressed |= (pad.Pressed & PadButtons.View) != 0;
            if (pad.Move != Vector2.zero) input.Move = pad.Move;

            // There is no button left for throwing: with the gun at the eye the one that reloads does it.
            if ((pressed & PadButtons.RightShoulder) != 0) _throws = (held & PadButtons.LeftTrigger) != 0;
            foreach ((PadButtons button, CommandButtons usual) in Meanings)
            {
                CommandButtons does = _throws && button == PadButtons.RightShoulder ? CommandButtons.Throw : usual;
                if ((held & button) != 0) input.Held |= does;
                if ((pressed & button) != 0) input.Pressed |= does;
            }
            input.Talk |= (held & PadButtons.Right) != 0;
            input.WordsHeld |= (held & PadButtons.Down) != 0;
            input.SwitchWeapon |= (pressed & PadButtons.Y) != 0;
            // Whoever has gone over to the keyboard has no B to get up with.
            if ((keys & (CommandButtons.Crouch | CommandButtons.Jump | CommandButtons.Sprint)) != 0) _crouches = false;
            Latch(ref input, held, pressed, pad.Move, touched, fades, dt);
            if (!board) return;
            input.CardStep = (pad.Pressed & PadButtons.Left) != 0 ? -1 : (pad.Pressed & PadButtons.Right) != 0 ? 1 : 0;
            if (input.TurnPage == 0) input.TurnPage = (pad.Pressed & PadButtons.Up) != 0 ? -1 : (pad.Pressed & PadButtons.Down) != 0 ? 1 : 0;
            input.TakeCard = (pad.Pressed & PadButtons.A) != 0;
            input.ChangeCards |= (pad.Pressed & PadButtons.X) != 0;
            input.CloseBoard = (pad.Pressed & PadButtons.B) != 0;
        }

        /// <summary>
        /// Nobody holds a stick down while he pushes it, and the thumb on B is the one that aims: one press crouches or sprints until
        /// something ends it.
        /// </summary>
        private void Latch(ref PlayerInput input, PadButtons held, PadButtons pressed, Vector2 move, bool touched, bool fades, float dt)
        {
            _untouched = touched ? 0f : _untouched + dt;
            if (fades && _untouched >= LatchSeconds) LetGo();
            if ((pressed & PadButtons.LeftStick) != 0) (_sprints, _crouches) = (move.y > SprintFrom, false);
            if ((pressed & PadButtons.B) != 0) (_sprints, _crouches) = (false, !_crouches);
            if (_crouches && (pressed & PadButtons.A) != 0)
            {
                // Getting up is all that this press does.
                _crouches = false;
                _owned &= ~PadButtons.A;
                input.Held &= ~CommandButtons.Jump;
                input.Pressed &= ~CommandButtons.Jump;
            }
            if (move.y <= SprintFrom || (input.Held & (CommandButtons.Fire | CommandButtons.Aim)) != 0) _sprints = false;
            CommandButtons latched = (_crouches ? CommandButtons.Crouch : CommandButtons.None) | (_sprints ? CommandButtons.Sprint : CommandButtons.None);
            input.Latched = latched & ~input.Held;
            input.Held |= latched;
            if ((held & PadButtons.B) != 0 && _crouches) input.Latched &= ~CommandButtons.Crouch;
        }
    }
}
