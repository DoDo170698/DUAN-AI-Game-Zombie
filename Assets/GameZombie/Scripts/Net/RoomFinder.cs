using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace GameZombie.Net
{
    public sealed class FoundRoom
    {
        public string Address { get; internal set; }
        public string HostName { get; internal set; }
        public int People { get; internal set; }
        public bool Fighting { get; internal set; }
        public bool Full { get; internal set; }
        /// <summary>Another build; its rules or packets differ.</summary>
        public bool OtherVersion { get; internal set; }
        internal uint Id;
        internal byte Reign;
        internal float Silence;
    }

    /// <summary>Asks the local network for rooms every two seconds. Only sends while the list is on the screen.</summary>
    public sealed class RoomFinder : IDisposable
    {
        private const float AskSeconds = 2f, ForgetSeconds = 6f, LookAgainSeconds = 6f;
        private const int MostRooms = 32, MostCards = 8, MostPacketsPerUpdate = 128;

        private readonly ulong _rulesHash;
        private readonly int _port, _ports;
        private readonly bool _broadcasts;
        private readonly List<Socket> _sockets = new List<Socket>();
        private readonly List<FoundRoom> _rooms = new List<FoundRoom>();
        private readonly byte[] _packet = new byte[2048];
        private readonly uint _nonce = (uint)NetHost.NewTicket();
        private EndPoint _from = new IPEndPoint(IPAddress.Any, 0);
        private float _untilAsk, _untilLook;

        /// <param name="broadcasts">False looks for rooms on this machine only.</param>
        /// <param name="ports">So many in a row are asked.</param>
        public RoomFinder(ulong rulesHash, int port = UdpTransport.DefaultPort, bool broadcasts = true, int ports = 1)
        {
            _rulesHash = rulesHash;
            _port = port;
            _ports = ports;
            _broadcasts = broadcasts;
        }

        /// <summary>These are asked by themselves as well: not every VPN carries a question to everybody.</summary>
        internal List<IPAddress> Also { get; } = new List<IPAddress>();

        /// <summary>In the order they were found.</summary>
        public IReadOnlyList<FoundRoom> Rooms => _rooms;
        /// <summary>This machine has no network card in use.</summary>
        public bool NoNetwork { get; private set; }

        /// <returns>True when the list changed.</returns>
        public bool Update(float dt)
        {
            dt = Math.Min(dt, 0.25f);
            if ((_untilLook -= dt) <= 0f)
            {
                _untilLook = LookAgainSeconds;
                OpenSockets();
                _untilAsk = 0f;
            }
            if ((_untilAsk -= dt) <= 0f)
            {
                _untilAsk = AskSeconds;
                Ask();
            }
            bool changed = false;
            foreach (Socket socket in _sockets) changed |= Read(socket);
            foreach (FoundRoom room in _rooms) room.Silence += dt;
            return _rooms.RemoveAll(room => room.Silence > ForgetSeconds) > 0 || changed;
        }

        private void OpenSockets()
        {
            // One per network card: Windows sends a broadcast only through the card the socket belongs to, and a VPN is one more.
            var cards = new List<IPAddress> { IPAddress.Loopback };
            if (_broadcasts) AddCards(cards);
            NoNetwork = _broadcasts && cards.Count == 1;
            if (cards.Count == _sockets.Count && cards.TrueForAll(card => _sockets.Exists(socket => ((IPEndPoint)socket.LocalEndPoint).Address.Equals(card)))) return;
            Close();
            foreach (IPAddress card in cards)
            {
                var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { Blocking = false };
                try
                {
                    UdpTransport.IgnoreClosedPorts(socket);
                    socket.EnableBroadcast = !IPAddress.IsLoopback(card);
                    socket.Bind(new IPEndPoint(card, 0));
                    _sockets.Add(socket);
                }
                catch (SocketException)
                {
                    // The card went away in between.
                    socket.Dispose();
                }
            }
        }

        internal static void AddCards(List<IPAddress> cards)
        {
            try
            {
                foreach (NetworkInterface card in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (card.OperationalStatus != OperationalStatus.Up || card.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (UnicastIPAddressInformation own in card.GetIPProperties().UnicastAddresses)
                        if (own.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(own.Address) && cards.Count <= MostCards) cards.Add(own.Address);
                }
            }
            catch (Exception error) when (error is NetworkInformationException || error is NotImplementedException || error is PlatformNotSupportedException)
            {
                string own = UdpTransport.LocalAddress();
                if (own != null) cards.Add(IPAddress.Parse(own));
            }
        }

        private void Ask()
        {
            int length = Discovery.WriteQuery(_packet, _nonce);
            foreach (Socket socket in _sockets)
            {
                bool own = IPAddress.IsLoopback(((IPEndPoint)socket.LocalEndPoint).Address);
                Ask(socket, own ? IPAddress.Loopback : IPAddress.Broadcast, length);
                if (!own) foreach (IPAddress address in Also) Ask(socket, address, length);
            }
        }

        private void Ask(Socket socket, IPAddress address, int length)
        {
            try
            {
                for (int port = _port; port < _port + _ports; port++) socket.SendTo(_packet, 0, length, SocketFlags.None, new IPEndPoint(address, port));
            }
            catch (SocketException)
            {
                // No way out through this card right now.
            }
        }

        private bool Read(Socket socket)
        {
            bool changed = false;
            for (int i = 0; i < MostPacketsPerUpdate; i++)
            {
                int length;
                try
                {
                    if (socket.Available == 0) return changed;
                    length = socket.ReceiveFrom(_packet, ref _from);
                }
                catch (SocketException)
                {
                    return changed;
                }
                var info = new RoomInfo();
                int port = ((IPEndPoint)_from).Port;
                if (port < _port || port >= _port + _ports || !NetProtocol.TryOpen(_packet, length, out PacketKind kind, out BitReader reader) || kind != PacketKind.RoomInfo ||
                    !info.Read(ref reader) || info.Nonce != _nonce) continue;
                changed |= Add(info, (IPEndPoint)_from);
            }
            return changed;
        }

        private bool Add(in RoomInfo info, IPEndPoint from)
        {
            uint id = info.RoomId;
            byte reign = info.Reign;
            // A room that has changed its host is there twice until the old one is forgotten.
            FoundRoom room = _rooms.Find(known => known.Id == id && known.Reign == reign);
            bool fresh = room == null;
            if (fresh)
            {
                if (_rooms.Count >= MostRooms) return false;
                _rooms.Add(room = new FoundRoom { Id = id, Reign = reign, Address = UdpTransport.Write(from) });
            }
            bool other = info.Version != NetProtocol.Version || info.RulesHash != _rulesHash, fighting = info.Phase == RoomPhase.Match;
            bool changed = fresh || room.People != info.People || room.Fighting != fighting || room.Full != info.Full || room.OtherVersion != other || room.HostName != info.HostName;
            room.HostName = info.HostName;
            room.People = info.People;
            room.Fighting = fighting;
            room.Full = info.Full;
            room.OtherVersion = other;
            room.Silence = 0f;
            return changed;
        }

        private void Close()
        {
            foreach (Socket socket in _sockets) socket.Dispose();
            _sockets.Clear();
        }

        public void Dispose() => Close();
    }
}
