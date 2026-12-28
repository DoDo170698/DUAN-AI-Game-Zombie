using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// With the mouse or a key one click brings the gun to the eye, and the next one takes it down again. In between it stays there as if the
    /// button were held, and comes back by itself after a reload. The trigger of a gamepad is held and has no part in this.
    /// </summary>
    public sealed class SightLatch
    {
        private int _body = -1;
        private WeaponId _weapon;
        private LifeState _life;
        private bool _sprintWasDown;
        private float _untouched;

        /// <summary>The player wants to look over the sights, whether his hands are free for it right now or not.</summary>
        public bool Up { get; private set; }

        /// <summary>Once in every frame, before the match gets the input.</summary>
        /// <param name="weapon">What the survivor has in his hands.</param>
        /// <param name="raised">His hand is up with something to throw.</param>
        /// <param name="blocked">No input reaches the match: a menu is open, or the player is dead.</param>
        /// <param name="fades">It ends by itself when nothing is touched any more, as crouching with a gamepad does.</param>
        public void Update(ref PlayerInput input, in SurvivorState self, WeaponConfig weapon, bool raised, bool blocked, bool fades, float dt)
        {
            _untouched = input.Any ? 0f : _untouched + dt;
            bool other = self.Id != _body || self.Held.Id != _weapon || self.Life != _life;
            (_body, _weapon, _life) = (self.Id, self.Held.Id, self.Life);
            // The later wish counts: a key to run that was down when the gun came up has to be pressed again.
            bool sprint = (input.Held & CommandButtons.Sprint) != 0;
            _sprintWasDown &= sprint;
            bool runs = sprint && !_sprintWasDown && input.Move.y > 0f && self.Life == LifeState.Healthy && !self.Crouching;
            raised = self.Throwables > 0 && (raised || (input.Pressed & CommandButtons.Throw) != 0);
            bool trigger = (input.Held & CommandButtons.Aim) != 0;
            if (blocked || other || weapon.IsMelee || raised || trigger || runs || fades && _untouched >= PadRules.LatchSeconds) Up = false;
            // The dead look through other eyes with this click, and with a raised hand it does nothing but take the hand down.
            if (blocked || raised) return;
            if (input.SightsClicked)
            {
                // During a reload the gun is not at the eye, so whoever clicks then wants it there.
                bool busy = self.Reloading || self.Action != HoldAction.None || self.EquipLeft > 0f;
                Up = !weapon.IsMelee && (!Up || busy);
                _sprintWasDown = sprint;
                if (!Up && !trigger) input.Pressed &= ~CommandButtons.Aim;
            }
            if (!Up) return;
            input.Latched |= CommandButtons.Aim & ~input.Held;
            input.Held |= CommandButtons.Aim;
        }
    }
}
