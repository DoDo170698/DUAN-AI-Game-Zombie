using GameZombie.Net;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// Whether the player of this machine is there, as the host has it: first a warning, then a bot has the survivor until the
    /// next key. Only the host decides. This says what to show, and answers a key at once instead of after the way to the host
    /// and back.
    /// </summary>
    internal sealed class Attendance
    {
        /// <summary>The way to the host and back. A warning that is still there after it means that the host has not heard of the key.</summary>
        private const float AnswerSeconds = 1f;
        /// <summary>Reading cards needs no key. After that long nobody reads any more.</summary>
        public const float ReadingSeconds = 40f;

        private readonly float _warning;
        private float _left, _untouched = AnswerSeconds;
        private bool _gone, _returns, _inMenu;

        /// <param name="settings">Those of the host, which are the same on every machine.</param>
        public Attendance(NetSettings settings = null)
        {
            settings ??= new NetSettings();
            _left = _warning = (settings.IdleTicks - settings.LeavingTicks) * SimTime.TickSeconds;
        }

        /// <summary>A bot plays, and the player only watches.</summary>
        public bool Away => _gone && !_returns;
        /// <summary>Seconds until a bot takes over, 0 without a warning.</summary>
        public int WarnSeconds { get; private set; }
        /// <summary>The match has to hear that the player is there, though nothing they do is a command.</summary>
        public bool Shows { get; private set; }

        /// <param name="seat">The player's own seat.</param>
        /// <param name="key">Any key went down that was not meant for a menu.</param>
        /// <param name="touched">The player did anything at all in the match: a key, a turn of the view, a word.</param>
        /// <param name="reads">The cards are on the screen.</param>
        /// <param name="inMenu">The menu of the match is open. Whoever closes it wants to play on.</param>
        public void Update(in RoomSeat seat, bool key, bool touched, bool reads, bool inMenu, float dt)
        {
            bool back = key || _inMenu && !inMenu, gone = seat.Holder == SeatHolder.Idle;
            _inMenu = inMenu;
            _untouched = back || touched ? 0f : _untouched + dt;

            // The last touch may have crossed the word of the host on its way. From then on it counts until the host knows of it.
            _returns = gone && (_returns || back || !_gone && _untouched < AnswerSeconds);
            _gone = gone;
            Shows = back || _returns || reads && _untouched < ReadingSeconds;

            _left = seat.Leaving && _untouched > 0f ? _left - dt : _warning;
            WarnSeconds = seat.Leaving && _untouched >= AnswerSeconds ? Mathf.Max(1, Mathf.CeilToInt(_left)) : 0;
        }
    }
}
