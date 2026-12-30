using System;
using System.Net;
using System.Net.Sockets;

namespace GameZombie.Net
{
    /// <returns>True when the packet was meant for the listener.</returns>
    internal delegate bool HearStranger(byte[] packet, int length, IPEndPoint from);

    /// <summary>Single packets to and from addresses that have no line: how two machines find a way to each other before they have one.</summary>
    internal interface IDatagrams
    {
        /// <summary>The port of this end for addresses of this kind, or 0 when there is none.</summary>
        int PortOf(AddressFamily family);
        void SendTo(IPEndPoint address, byte[] packet, int length);
        /// <summary>Gets every packet of a sender without a line first.</summary>
        HearStranger Strangers { set; }
    }

    /// <summary>What a room with a code needs beyond the local network: addresses of IPv6, and packets to somebody who has no line yet.</summary>
    public sealed partial class UdpTransport : IDatagrams
    {
        private Socket _six;
        private EndPoint _fromSix = new IPEndPoint(IPAddress.IPv6Any, 0);
        private HearStranger _hearStranger;

        /// <summary>A host for the local network and for everybody who has the code.</summary>
        public static UdpTransport HostOnline(int port)
        {
            var transport = new UdpTransport(new IPEndPoint(IPAddress.Any, port), true);
            transport.OpenSix(port);
            return transport;
        }

        /// <summary>A guest who does not know yet where the host is.</summary>
        public static UdpTransport Search()
        {
            var transport = new UdpTransport(new IPEndPoint(IPAddress.Any, 0), false);
            transport.OpenSix(0);
            return transport;
        }

        /// <summary>Not every machine has IPv6. Then there is one way less.</summary>
        private void OpenSix(int port)
        {
            if (!Socket.OSSupportsIPv6) return;
            Socket socket = null;
            try
            {
                socket = new Socket(AddressFamily.InterNetworkV6, SocketType.Dgram, ProtocolType.Udp) { Blocking = false, ReceiveBufferSize = 1 << 20, SendBufferSize = 1 << 20 };
                IgnoreClosedPorts(socket);
                socket.SetSocketOption(SocketOptionLevel.IPv6, SocketOptionName.IPv6Only, true);
                try
                {
                    socket.Bind(new IPEndPoint(IPAddress.IPv6Any, port));
                }
                catch (SocketException) when (port != 0)
                {
                    // The others learn the port from the invitation, so any will do.
                    socket.Bind(new IPEndPoint(IPAddress.IPv6Any, 0));
                }
                _six = socket;
            }
            catch (SocketException)
            {
                socket?.Dispose();
            }
        }

        /// <summary>The guest has found the way: from now on there is a line to the host.</summary>
        internal void SetHost(IPEndPoint host)
        {
            if (!_isHost && _byNumber.Count == 0) Add(host, 0);
        }

        int IDatagrams.PortOf(AddressFamily family)
        {
            Socket socket = family == AddressFamily.InterNetworkV6 ? _six : _socket;
            return socket == null || _closed ? 0 : ((IPEndPoint)socket.LocalEndPoint).Port;
        }

        void IDatagrams.SendTo(IPEndPoint address, byte[] packet, int length) => SendTo(address, packet, length);
        HearStranger IDatagrams.Strangers { set => _hearStranger = value; }

        /// <summary>It is about the way in, not from somebody at the door.</summary>
        private bool IsForNobody(int length, IPEndPoint from) => _hearStranger != null && _hearStranger(_buffer, length, from);

        /// <summary>The line of this peer comes from the local network, a VPN or this machine.</summary>
        public bool IsNear(int peer) => _byNumber.TryGetValue(peer, out Line line) && IsNear(line.Address.Address);

        /// <summary>Where this peer is in the local network or a VPN. Null for somebody on the Internet and for this machine.</summary>
        public IPAddress NearAddressOf(int peer) =>
            _byNumber.TryGetValue(peer, out Line line) && line.Address.AddressFamily == AddressFamily.InterNetwork && IsNear(line.Address.Address) && Letter.IsPlace(line.Address.Address) ? line.Address.Address : null;

        /// <summary>This peer runs on this very machine.</summary>
        public bool IsOnThisMachine(int peer) => _byNumber.TryGetValue(peer, out Line line) && IPAddress.IsLoopback(line.Address.Address);

        /// <summary>What somebody in the same network types to get to this peer. Null when he cannot.</summary>
        public string AddressOf(int peer) =>
            _byNumber.TryGetValue(peer, out Line line) && line.Address.AddressFamily == AddressFamily.InterNetwork && IsNear(line.Address.Address) ? Write(line.Address) : null;

        internal static string Write(IPEndPoint address) => address.Address + (address.Port == DefaultPort ? "" : ":" + address.Port);

        /// <summary>The port in an address that somebody has typed or found.</summary>
        /// <param name="otherwise">For no address at all.</param>
        public static int PortOf(string address, int otherwise) => TryParse(address, out IPEndPoint place) ? place.Port : otherwise;

        internal static bool IsNear(IPAddress address)
        {
            if (IPAddress.IsLoopback(address)) return true;
            byte[] parts = address.GetAddressBytes();
            if (parts.Length == 16) return address.IsIPv6LinkLocal || (parts[0] & 0xFE) == 0xFC;
            switch (parts[0])
            {
                case 10: return true;
                case 172: return (parts[1] & 0xF0) == 16;
                case 192: return parts[1] == 168;
                case 169: return parts[1] == 254;
                // Tailscale and others who use the range between providers and their customers.
                case 100: return (parts[1] & 0xC0) == 64;
                // Hamachi and Radmin VPN live in ranges that are not in use on the Internet.
                case 25:
                case 26: return true;
                default: return false;
            }
        }

        /// <summary>Whoever has one address of IPv6 has a whole network of them, so they count as one.</summary>
        private static IPAddress PlaceOf(IPAddress address)
        {
            if (address.AddressFamily != AddressFamily.InterNetworkV6) return address;
            byte[] parts = address.GetAddressBytes();
            Array.Clear(parts, 8, 8);
            return new IPAddress(parts);
        }
    }
}
