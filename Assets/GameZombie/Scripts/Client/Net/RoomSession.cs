using System;
using System.Collections.Generic;
using System.Net.Sockets;
using GameZombie.Net;
using GameZombie.Sim;

namespace GameZombie.Client
{
    /// <summary>The room this machine is in, as its host or as a guest. It outlives the scenes and with them the matches.</summary>
    internal sealed class RoomSession : IDisposable
    {
        private readonly RoomState _known = new RoomState();
        private readonly List<RoomNews> _news = new List<RoomNews>();
        private bool _knows;

        private RoomSession(MeteredLine line, RoomHost host, RoomClient client, string address)
        {
            Line = line;
            Host = host;
            Client = client;
            Address = address;
            if (host != null) host.Changed += OnChanged;
            else client.Changed += OnChanged;
            if (host != null) OnChanged();
        }

        /// <exception cref="SocketException">The port is taken.</exception>
        public static RoomSession Open(MatchConfig config, AutomationOptions options, bool localNetwork, string name, WeaponId weapon, int seat = 0, bool secondCard = false)
        {
            UdpTransport socket = UdpTransport.Host(options.Port, localNetwork);
            MeteredLine line = Measured(socket, options);
            var host = new RoomHost(line, ConfigHash.Of(config, null), config.Bot, name, weapon, seat: seat, secondCard: secondCard);
            socket.AnswerStranger = host.AnswerQuery;
            string address = localNetwork ? UdpTransport.LocalAddress() : "127.0.0.1";
            if (address != null && socket.LocalPort != UdpTransport.DefaultPort) address += ":" + socket.LocalPort;
            return new RoomSession(line, host, null, address);
        }

        /// <exception cref="SocketException">No network.</exception>
        /// <exception cref="ArgumentException">Not an address.</exception>
        public static RoomSession Join(MatchConfig config, AutomationOptions options, string address, string name, WeaponId weapon, ulong ticket)
        {
            MeteredLine line = Measured(UdpTransport.Join(address), options);
            return new RoomSession(line, null, new RoomClient(line, ConfigHash.Of(config, null), name, weapon, ticket), address);
        }

        private static MeteredLine Measured(ITransport line, AutomationOptions options)
        {
            if (options.NetDelay > 0f || options.NetLoss > 0f) line = new PoorLine(line, options.NetDelay, options.NetLoss, options.NetDelay * 0.2f);
            return new MeteredLine(line);
        }

        public MeteredLine Line { get; }
        /// <summary>Null for a guest.</summary>
        public RoomHost Host { get; }
        /// <summary>Null for the host.</summary>
        public RoomClient Client { get; }
        public bool IsHost => Host != null;
        public RoomState Room => Host != null ? Host.State : Client.Room;
        /// <summary>Also the survivor of this machine.</summary>
        public int Seat => Host != null ? Host.State.HostSeat : Client.Seat;
        /// <summary>What a friend types to join, or null without a network.</summary>
        public string Address { get; }

        public event Action Changed;
        public event Action<RoomNews> News;
        /// <summary>Somebody speaks whom this player can hear. What the packet points to is used again after the call.</summary>
        public event HandleVoice Heard
        {
            add { if (Host != null) Host.Heard += value; else Client.Heard += value; }
            remove { if (Host != null) Host.Heard -= value; else Client.Heard -= value; }
        }

        public WeaponId Weapon
        {
            get => Room.Seats[Seat].Weapon;
            set
            {
                if (Host != null) Host.SetWeapon(value);
                else Client.Weapon = value;
            }
        }

        /// <summary>The player wants to be this survivor and start with this card of his job. A guest hears later whether he is.</summary>
        public void Choose(int seat, bool secondCard)
        {
            if (Host != null) Host.Choose(seat, secondCard);
            else Client.Choose(seat, secondCard);
        }

        public void Update(float dt)
        {
            if (Host != null) Host.Update(dt);
            else Client.Update(dt);
        }

        /// <summary>This player speaks. The host decides who hears it.</summary>
        public void Say(in VoicePacket packet)
        {
            if (Host != null) Host.Say(packet);
            else Client.Say(packet);
        }

        private void OnChanged()
        {
            if (Seat < 0) return;
            if (_knows) RoomNews.Compare(_known, Room, Seat, _news);
            _known.CopyFrom(Room);
            _knows = true;
            Changed?.Invoke();
            foreach (RoomNews news in _news) News?.Invoke(news);
            _news.Clear();
        }

        /// <summary>The host closes the room for all, a guest leaves it.</summary>
        public void Dispose()
        {
            Host?.Dispose();
            Client?.Dispose();
        }
    }
}
