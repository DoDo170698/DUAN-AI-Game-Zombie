using System;
using System.Collections.Generic;

namespace GameZombie.Net
{
    /// <summary>Found: somebody has the room now, and there is a line to him. Mine: this player has to open it. Lost: neither came about.</summary>
    public enum SuccessionStep : byte { Waits, Found, Mine, Lost }

    /// <summary>What Succession has to know of the search for the next host. See RoomSearch.</summary>
    internal interface IRoomSearch : IDisposable
    {
        void Update(float dt);
        bool IsFound { get; }
        /// <summary>This machine reaches others.</summary>
        bool IsConnected { get; }
        /// <summary>There is a new host, and only the way to him is missing.</summary>
        bool IsAnswered { get; }
        /// <summary>There is a new host, and no way leads to him.</summary>
        bool HasNoWay { get; }
    }

    /// <summary>
    /// The host is gone, and the guests who are left find the next one without a word to each other. All look for a new host, and
    /// each has a turn, in the order of the will: whoever has found nobody by then opens the room himself.
    /// </summary>
    public sealed class Succession : IDisposable
    {
        /// <summary>So long everybody after him waits for the one whose turn it is: to notice, to open the room and to be found.</summary>
        internal const float TurnSeconds = 12f;
        /// <summary>A line that broke may heal, and then the old host is still there.</summary>
        internal const float BrokenSeconds = 5f;
        private const float AloneSeconds = 40f;

        private readonly List<ushort> _heirs = new List<ushort>();
        private readonly int _turn;
        private IRoomSearch _search;
        private float _clock, _alone;

        /// <param name="last">The room as this player saw it last, with his seat in it.</param>
        /// <param name="hostLeft">The host has said good-bye. Else nobody knows whose line broke.</param>
        public Succession(RoomWill will, RoomState last, int seat, bool hostLeft)
        {
            Will = will ?? throw new ArgumentNullException(nameof(will));
            Last.CopyFrom(last);
            Seat = seat;
            HostLeft = hostLeft;
            foreach (RoomWill.Person person in will.People)
                if (person.IsHeir && Array.Exists(last.Seats, held => held.Person == person.Number && held.IsPresent)) _heirs.Add(person.Number);
            _turn = _heirs.IndexOf(last.Seats[seat].Person);
            // So new that the host did not get to write of him.
            if (_turn >= 0) return;
            _turn = _heirs.Count;
            _heirs.Add(last.Seats[seat].Person);
        }

        public RoomWill Will { get; }
        public RoomState Last { get; } = new RoomState();
        public int Seat { get; }
        public bool HostLeft { get; }
        /// <summary>Of a host who is worth coming to.</summary>
        internal byte LeastReign => After(HostLeft ? 1 : 0);
        /// <summary>Of this player, should he become the host.</summary>
        public byte OwnReign => After(1 + _turn);
        /// <summary>This player is the first in line, and nobody else can have the room.</summary>
        public bool IsMineAtOnce => HostLeft && _turn == 0;
        /// <summary>There is a new host, but the two routers let nothing through.</summary>
        public bool HasNoWay => _search != null && _search.HasNoWay;
        private float Start => HostLeft ? 0f : BrokenSeconds;

        /// <summary>The seat of the player whose turn it is.</summary>
        public int HeirSeat
        {
            get
            {
                ushort number = _heirs[Math.Min(_heirs.Count - 1, (int)(Math.Max(0f, _clock - Start) / TurnSeconds))];
                return Array.FindIndex(Last.Seats, held => held.Person == number);
            }
        }

        /// <summary>With the search that this one ends. Without a search nobody is ever found.</summary>
        public void LookWith(RoomSearch search) => Search = search;
        internal IRoomSearch Search { set => _search = value; }

        public SuccessionStep Update(float dt)
        {
            if (_search != null)
            {
                _search.Update(dt);
                if (_search.IsFound) return SuccessionStep.Found;
                if (_search.HasNoWay) return SuccessionStep.Lost;
            }
            // Whoever answers has the room already.
            if (_search != null && _search.IsAnswered) return SuccessionStep.Waits;
            // As long as this machine reaches nobody, the broken line is its own, and nobody needs it as a host.
            if (_search != null && !HostLeft && !_search.IsConnected) return (_alone += dt) >= AloneSeconds ? SuccessionStep.Lost : SuccessionStep.Waits;
            return (_clock += dt) >= Start + _turn * TurnSeconds ? SuccessionStep.Mine : SuccessionStep.Waits;
        }

        private byte After(int hosts) => (byte)Math.Min(byte.MaxValue, Will.Reign + hosts);

        public void Dispose()
        {
            _search?.Dispose();
            _search = null;
        }
    }
}
