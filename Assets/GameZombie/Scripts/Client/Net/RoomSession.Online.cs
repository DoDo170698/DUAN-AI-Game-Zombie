using System;
using System.Net.Sockets;
using GameZombie.Net;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>A line to a host that somebody has found.</summary>
    internal struct WayIn
    {
        public UdpTransport Line;
        /// <summary>For the seal of the line. Null for a way without a code.</summary>
        public byte[] Key;
        /// <summary>What the player came with. Null when he took the room from the list or by its address.</summary>
        public string Code;
        /// <summary>Of a host in the local network. Null for one on the Internet.</summary>
        public string Address;
        /// <summary>See RoomClient.IsHard.</summary>
        public bool IsHard;
    }

    /// <summary>What goes beyond one network and beyond one host: the seal of the line, the code and its door, and the same room with another host.</summary>
    internal sealed partial class RoomSession
    {
        private readonly SealedLine _sealed;
        private DoorState _doorBefore;

        /// <summary>Everything a match has to say goes this way.</summary>
        public ITransport Sealed => _sealed;
        /// <summary>For those who come by code. Null without one, and for a guest.</summary>
        public OnlineHost Door { get; private set; }
        /// <summary>What a guest came with, or null.</summary>
        public string CameBy { get; private set; }
        /// <summary>What opens this room from anywhere, for everybody in it to pass on. Null when nothing does.</summary>
        public string Code => Host != null ? Host.Code : CameBy ?? Client.Will?.Code;
        /// <summary>Guest: the host lets nobody in from there without the code.</summary>
        public bool NeedsCode => _sealed.NeedsCode;
        /// <summary>Guest: the host is in the local network, in a VPN or on this machine.</summary>
        public bool IsNear { get; private set; }
        /// <summary>Guest: the host runs on this machine.</summary>
        public bool IsOnThisMachine { get; private set; }
        /// <summary>What the button says with which this player goes. The room closes only when nobody is left to take it over.</summary>
        public string GoodBye => IsHost && Host.Heir == null ? UiText.CloseRoom : UiText.LeaveRoom;

        private static UdpTransport SocketAt(int port, bool localNetwork, string code) => code == null ? UdpTransport.Host(port, localNetwork) : UdpTransport.HostOnline(port);

        private static RoomSession Lead(UdpTransport socket, AutomationOptions options, bool localNetwork, string code, Func<ITransport, RoomHost> open)
        {
            MeteredLine line = Measured(socket, options);
            var cover = new SealedLine(line, true);
            RoomHost host = open(cover);
            socket.AnswerStranger = host.AnswerQuery;
            cover.AnswerPlain = host.AnswerOldVersion;
            host.NearAddressOf = socket.NearAddressOf;
            host.Code = code;
            string address = localNetwork ? UdpTransport.LocalAddress() : "127.0.0.1";
            if (address != null && socket.LocalPort != UdpTransport.DefaultPort) address += ":" + socket.LocalPort;
            var session = new RoomSession(line, cover, host, null, address);
            if (code == null) return session;
            // Whoever is not in the local network has to know the code.
            cover.IsWelcome = socket.IsNear;
            session.Door = new OnlineHost(socket, code, host.Reign);
            return session;
        }

        /// <summary>The room of a host who is gone, for those who were in it. They look for it at the same ports.</summary>
        /// <param name="before">The room as this player had it.</param>
        /// <exception cref="SocketException">None of the ports is free.</exception>
        public static RoomSession TakeOver(MatchConfig config, AutomationOptions options, Succession after, RoomSession before, bool localNetwork, string code)
        {
            int port = UdpTransport.PortOf(before.Address, options.Port);
            UdpTransport socket = null;
            for (int next = 0; socket == null; next++)
                try
                {
                    socket = SocketAt(port + next, localNetwork, code);
                }
                catch (SocketException) when (next + 1 < RoomSearch.Ports) { }
            return Lead(socket, options, localNetwork, code, line => new RoomHost(line, ConfigHash.Of(config, null), after.Will, after.Last, after.Seat, after.HostLeft, after.OwnReign));
        }

        public static RoomSession Enter(MatchConfig config, AutomationOptions options, in WayIn way, string name, ulong ticket)
        {
            MeteredLine line = Measured(way.Line, options);
            var cover = new SealedLine(line, false, way.Key);
            var client = new RoomClient(cover, ConfigHash.Of(config, null), name, ticket) { IsHard = way.IsHard };
            return new RoomSession(line, cover, null, client, way.Address ?? way.Line.AddressOf(0))
            {
                CameBy = way.Code, IsNear = way.Line.IsNear(0), IsOnThisMachine = way.Line.IsOnThisMachine(0)
            };
        }

        /// <summary>The key of the code takes a moment, and what the machine learns about its router even longer.</summary>
        private void MindDoor(float dt)
        {
            Door.Update(dt);
            _sealed.Code = Door.LineKey;
            Host.IsHard = Door.IsHard;
            if (Door.State == _doorBefore) return;
            _doorBefore = Door.State;
            Debug.Log("The door for friends elsewhere is " + _doorBefore + ": " + Door.Report + ".");
        }
    }
}
