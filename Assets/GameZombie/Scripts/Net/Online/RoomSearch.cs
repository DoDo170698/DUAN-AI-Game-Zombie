using System;
using System.Net;
using System.Net.Sockets;

namespace GameZombie.Net
{
    /// <summary>
    /// Looks for the next host of a room that has lost its own, everywhere at once: in the local network by the number of the room,
    /// and anywhere by its code.
    /// </summary>
    public sealed class RoomSearch : IRoomSearch
    {
        /// <summary>A new host takes the next port when the usual one is taken.</summary>
        public const int Ports = 4;
        private const float Patience = 60f;
        private const int MostTries = 2;

        private readonly RoomWill _will;
        private readonly string _code;
        private readonly byte _reign;
        private readonly bool _wasNear;
        private readonly RoomFinder _near;
        private UdpTransport _socket;
        private OnlineGuest _far;
        private int _noWay;

        /// <param name="address">Of the old host, or null when this player never knew it. He may still be there.</param>
        /// <param name="wasNear">The old host was in the local network.</param>
        /// <param name="localNetwork">False looks on this machine only.</param>
        /// <param name="online">Also by the code of the room, if it has one. False asks nobody on the Internet.</param>
        public RoomSearch(Succession after, ulong rulesHash, int port, string address, bool wasNear, bool localNetwork, bool online)
        {
            _will = after.Will;
            _code = online ? _will.Code : null;
            _reign = after.LeastReign;
            _wasNear = wasNear;
            _near = new RoomFinder(rulesHash, UdpTransport.PortOf(address, port), localNetwork, Ports);
            if (UdpTransport.TryParse(address, out IPEndPoint old)) _near.Also.Add(old.Address);
            foreach (RoomWill.Person person in _will.People) if (person.Near != null && !_near.Also.Contains(person.Near)) _near.Also.Add(person.Near);
            AskAgain();
        }

        /// <summary>The line to the new host, for whoever takes it. Null until he is found.</summary>
        public UdpTransport Line { get; private set; }
        /// <summary>For the sealed line, when it is known. In the local network it goes without.</summary>
        public byte[] LineKey { get; private set; }
        /// <summary>Of a host in the local network, else null.</summary>
        public string Address { get; private set; }
        public bool IsHard { get; private set; }
        bool IRoomSearch.IsFound => Line != null;
        bool IRoomSearch.IsConnected => _wasNear && !_near.NoNetwork || _far != null && _far.IsAsking;
        bool IRoomSearch.IsAnswered => _far != null && _far.State == SearchState.Connecting;
        bool IRoomSearch.HasNoWay => _noWay >= MostTries;

        private void AskAgain()
        {
            _far?.Dispose();
            _socket?.Dispose();
            _far = null;
            _socket = null;
            if (_code == null) return;
            try
            {
                _socket = UdpTransport.Search();
            }
            catch (SocketException)
            {
                // No network at all; the next try is due when somebody plugs it in, and the local network has none either.
                return;
            }
            _far = new OnlineGuest(_socket, _code, Patience, _reign);
        }

        public void Update(float dt)
        {
            if (Line != null) return;
            _near.Update(dt);
            foreach (FoundRoom room in _near.Rooms)
            {
                if (room.Id != _will.RoomId || room.Reign < _reign || room.OtherVersion) continue;
                LineKey = _far?.LineKey;
                Address = room.Address;
                Line = UdpTransport.Join(room.Address);
                Close();
                return;
            }
            if (_far == null) return;
            _socket.Poll(dt);
            _far.Update(dt);
            if (_far.State == SearchState.Found)
            {
                (LineKey, IsHard, Line) = (_far.LineKey, _far.IsHard, _socket);
                _socket = null;
                Close();
            }
            else if (_far.State == SearchState.Failed)
            {
                if (_far.Trouble == SearchTrouble.NoWay) _noWay++;
                if (_noWay < MostTries) AskAgain();
            }
        }

        private void Close()
        {
            _near.Dispose();
            _far?.Dispose();
            _far = null;
            _socket?.Dispose();
            _socket = null;
        }

        /// <summary>Stops looking. A line that was found belongs to whoever took it.</summary>
        public void Dispose() => Close();
    }
}
