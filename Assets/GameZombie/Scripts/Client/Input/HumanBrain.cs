using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// Turns the player's input into commands. Input is gathered every frame, commands are asked for every step: a tap that
    /// begins and ends between two steps is kept until the next one.
    /// </summary>
    public sealed class HumanBrain : ISurvivorBrain
    {
        private const float MaxPitch = 89f;

        private CommandButtons _held, _tapped;
        private Vector2 _move;
        private WeaponSlot _select;
        private bool _switchWeapon, _blocked, _waitForRelease, _cardPause, _throwDropped;
        private CardAction _card;
        private byte _cardOffer;
        private QuickWord _word;

        public HumanBrain(float yaw, float pitch)
        {
            Yaw = yaw;
            Pitch = pitch;
        }

        /// <summary>View direction of this frame, ahead of the simulation by up to one step.</summary>
        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        public bool IsHuman => true;
        /// <summary>How loud the player speaks right now, as <see cref="SurvivorCommand.Voice"/>.</summary>
        public byte Voice { get; set; }

        /// <summary>The hand is up with something to throw. Aiming or shoving takes it down again until the next press, as in the match.</summary>
        public bool RaisesThrow => !_blocked && !_throwDropped && (_held & CommandButtons.Throw) != 0;

        /// <summary>The player is dead and wants to go on as a bot. The match grants it as soon as it may.</summary>
        public bool WantsBody { get; set; }

        /// <summary>While set (pause, menus) no input reaches the match.</summary>
        public bool Blocked
        {
            get => _blocked;
            set
            {
                _blocked = value;
                // The click that closed a menu must not fire the first shot.
                _waitForRelease = !value;
                Clear();
            }
        }

        /// <summary>The player goes on in another body and looks where it looks.</summary>
        public void LookAlong(float yaw, float pitch) => (Yaw, Pitch) = (yaw, Mathf.Clamp(pitch, -MaxPitch, MaxPitch));

        public void OnAttached(int survivorId)
        {
            Clear();
            WantsBody = false;
        }

        public void OnDetached() => Clear();

        public void Sample(in PlayerInput input)
        {
            if (_blocked) return;
            Yaw = Mathf.Repeat(Yaw + input.Look.x, 360f);
            Pitch = Mathf.Clamp(Pitch - input.Look.y, -MaxPitch, MaxPitch);
            _move = Vector2.ClampMagnitude(input.Move, 1f);
            _waitForRelease &= (input.Held & CommandButtons.Fire) != 0;
            CommandButtons allowed = _waitForRelease ? ~CommandButtons.Fire : ~CommandButtons.None;
            _held = input.Held & allowed;
            _tapped |= input.Pressed & allowed;
            if ((_held & CommandButtons.Throw) == 0) _throwDropped = false;
            else if ((input.Pressed & (CommandButtons.Aim | CommandButtons.Shove)) != 0) _throwDropped = true;
            if (input.AnyKey) Touch();
            if (input.SelectWeapon != WeaponSlot.None) _select = input.SelectWeapon;
            _switchWeapon |= input.SwitchWeapon;
        }

        /// <summary>The player is there, though nothing they do is a command. It says so once, with the next step.</summary>
        public void Touch() => _tapped |= CommandButtons.Present;

        /// <summary>
        /// What the player wants from the cards on offer, until the next call. The match acts when it changes, so between two
        /// wishes there is always a step without one.
        /// </summary>
        public void Choose(CardAction action, byte offer)
        {
            if (_blocked) return;
            _cardPause |= action == CardAction.None && _card != CardAction.None;
            (_card, _cardOffer) = (action, offer);
        }

        /// <summary>
        /// Chosen on the wheel. It goes with the next step, once. There may be frames without a word before that step comes, and
        /// they do not take it back.
        /// </summary>
        public void Say(QuickWord word)
        {
            if (!_blocked && word != QuickWord.None) _word = word;
        }

        public SurvivorCommand Think(in BrainContext ctx)
        {
            if (WantsBody) return new SurvivorCommand { Yaw = Yaw, Pitch = Pitch, Buttons = CommandButtons.Interact, InteractKind = InteractKind.TakeBody };
            var command = new SurvivorCommand
            {
                Move = _move, Yaw = Yaw, Pitch = Pitch, Buttons = _held | _tapped, SelectWeapon = _select, Voice = Voice, Word = _word
            };
            _word = QuickWord.None;
            ref readonly SurvivorState self = ref ctx.View.Survivor(ctx.SelfId);
            if (_select == WeaponSlot.None && _switchWeapon)
                command.SelectWeapon = self.Active == WeaponSlot.Primary ? WeaponSlot.Pistol : WeaponSlot.Primary;
            if ((command.Buttons & CommandButtons.Interact) != 0) ChooseTarget(ctx, self, ref command);
            if (!_cardPause) (command.Card, command.CardOffer) = (_card, _cardOffer);
            _cardPause = false;
            _tapped = CommandButtons.None;
            _select = WeaponSlot.None;
            _switchWeapon = false;
            return command;
        }

        // A running action needs no target: looking elsewhere while holding the button must not cancel it.
        private static void ChooseTarget(in BrainContext ctx, in SurvivorState self, ref SurvivorCommand command)
        {
            if (self.Action != HoldAction.None) return;
            if (!InteractionQuery.FindFocus(ctx.View, ctx.SelfId, out InteractKind kind, out int targetId)) return;
            command.InteractKind = kind;
            command.InteractTargetId = targetId;
        }

        private void Clear()
        {
            _held = _tapped = CommandButtons.None;
            _move = Vector2.zero;
            _select = WeaponSlot.None;
            _switchWeapon = false;
            (_card, _cardOffer) = (CardAction.None, 0);
            _word = QuickWord.None;
            Voice = 0;
        }
    }
}
