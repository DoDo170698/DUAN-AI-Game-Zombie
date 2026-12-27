using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Net
{
    /// <summary>
    /// The host's brain for a player on another machine. A short queue evens out the line: it grows when a command comes too
    /// late and shrinks when commands wait longer than needed. A press is never dropped on the way.
    /// </summary>
    internal sealed class RemoteBrain : PlayerBrain
    {
        private const int Slots = 64, StartDepth = 3, SpareDepth = 2, WatchTicks = 60;
        private const CommandButtons KeptWhileSilent = CommandButtons.Crouch;

        private readonly NetSettings _settings;
        private readonly SurvivorCommand[] _commands = new SurvivorCommand[Slots];
        private readonly uint[] _numbers = new uint[Slots];
        private SurvivorCommand _last;
        private uint _used, _newest;
        private bool _started;
        private int _watched, _leastDepth;

        public RemoteBrain(NetSettings settings) => _settings = settings;

        /// <summary>Steps without a new command.</summary>
        public int SilentTicks { get; private set; }
        /// <summary>Number of the newest command the body used; zero before the first one.</summary>
        public uint LastUsed => _started ? _used : 0u;
        internal SurvivorCommand LastCommand => _last;
        public int Depth => (int)(_newest - _used);

        public override void OnAttached(int survivorId)
        {
            base.OnAttached(survivorId);
            _started = false;
            SilentTicks = 0;
            _used = _newest;
        }

        /// <summary>Looks at the commands that nobody has used. Ask after every packet, or a key may be overwritten.</summary>
        public override bool Stirs(in BrainContext ctx)
        {
            // The newest one may be the last number there is, so nothing may ask whether the next one is larger.
            for (uint number = _used; number != _newest;)
            {
                number++;
                if (_numbers[number % Slots] == number && Acts(_commands[number % Slots])) return true;
            }
            return false;
        }

        /// <returns>True when it holds something new.</returns>
        public bool Receive(InputPacket packet)
        {
            if (packet.Count == 0 || packet.NewestCommand <= _newest) return false;
            // After a long silence only the newest commands matter.
            if (packet.NewestCommand - _used >= Slots) _used = packet.NewestCommand - (uint)packet.Count;
            for (int i = 0; i < packet.Count; i++)
            {
                uint number = packet.NewestCommand - (uint)(packet.Count - 1 - i);
                if (number <= _used) continue;
                _commands[number % Slots] = packet.Commands[i];
                _numbers[number % Slots] = number;
            }
            _newest = packet.NewestCommand;
            return true;
        }

        public override SurvivorCommand Think(in BrainContext ctx)
        {
            if (!_started)
            {
                if (Depth < StartDepth)
                {
                    SilentTicks++;
                    ref readonly SurvivorState self = ref ctx.View.Survivor(ctx.SelfId);
                    return _last = new SurvivorCommand { Yaw = self.Yaw, Pitch = self.Pitch };
                }
                _started = true;
                _leastDepth = int.MaxValue;
                _watched = 0;
            }

            if (!TryTake(out SurvivorCommand command))
            {
                SilentTicks++;
                // The held command goes on, and so does the picture the player is looking at.
                if (_last.Tick != 0) _last.Tick++;
                if (SilentTicks <= _settings.HoldInputTicks) return _last;
                return _last = new SurvivorCommand { Yaw = _last.Yaw, Pitch = _last.Pitch, Buttons = _last.Buttons & KeptWhileSilent };
            }
            SilentTicks = 0;
            _leastDepth = Mathf.Min(_leastDepth, Depth);
            if (++_watched >= WatchTicks)
            {
                if (_leastDepth > SpareDepth && TryTake(out SurvivorCommand next)) command = Merge(command, next);
                _leastDepth = int.MaxValue;
                _watched = 0;
            }
            // A step without anything from the line says nothing about the person.
            Watch(ctx, command);
            return _last = command;
        }

        private bool TryTake(out SurvivorCommand command)
        {
            while (_used < _newest)
            {
                _used++;
                if (_numbers[_used % Slots] != _used) continue;
                command = _commands[_used % Slots];
                return true;
            }
            command = default;
            return false;
        }

        private static SurvivorCommand Merge(in SurvivorCommand skipped, SurvivorCommand next)
        {
            next.Buttons |= skipped.Buttons;
            next.Voice = System.Math.Max(next.Voice, skipped.Voice);
            if (next.SelectWeapon == WeaponSlot.None) next.SelectWeapon = skipped.SelectWeapon;
            if (next.Card == CardAction.None) (next.Card, next.CardOffer) = (skipped.Card, skipped.CardOffer);
            if (next.Word == QuickWord.None) next.Word = skipped.Word;
            return next;
        }
    }
}
