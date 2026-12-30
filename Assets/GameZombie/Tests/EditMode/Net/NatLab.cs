using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using GameZombie.Net;
using GameZombie.Sim;

namespace GameZombie.Tests
{
    /// <summary>What a router lets in: anything to an open port, only from an address it has sent to, or only from exactly that address and port.</summary>
    public enum NatFilter { Open, Address, Port }

    /// <summary>A small Internet in memory: networks, the routers between them, servers that tell addresses, and a board for letters. One clock, one order of events.</summary>
    internal sealed class NatLab
    {
        private const float WayDelay = 0.02f, LetterDelay = 0.15f;

        private interface INode { void Receive(IPEndPoint from, IPEndPoint to, byte[] data); }

        /// <summary>Everybody in here reaches everybody else directly. What is not in here goes to the router.</summary>
        internal sealed class Network
        {
            private readonly NatLab _lab;
            private readonly Dictionary<IPAddress, object> _nodes = new Dictionary<IPAddress, object>();
            internal Router Gateway;
            internal Network(NatLab lab) => _lab = lab;
            internal void Add(IPAddress address, object node) => _nodes.Add(address, node);

            internal void Send(IPEndPoint from, IPEndPoint to, byte[] data)
            {
                if (_nodes.TryGetValue(to.Address, out object node)) _lab.Later(WayDelay, () => ((INode)node).Receive(from, to, data));
                else Gateway?.Out(from, to, data);
            }
        }

        /// <summary>Gives everybody behind it one address outside, or for IPv6 only watches what comes in.</summary>
        internal sealed class Router : INode
        {
            private readonly Network _outside, _inside;
            private readonly IPAddress _address;
            private readonly Dictionary<(IPEndPoint Inner, IPEndPoint To), int> _ports = new Dictionary<(IPEndPoint, IPEndPoint), int>();
            private readonly Dictionary<int, IPEndPoint> _inner = new Dictionary<int, IPEndPoint>();
            private readonly HashSet<(int Port, IPEndPoint To)> _sent = new HashSet<(int, IPEndPoint)>();
            private int _next;
            /// <summary>Another port outside for every address, so the one the servers see is no use to anybody else.</summary>
            public bool Symmetric;
            public NatFilter Filter = NatFilter.Port;
            /// <summary>Two machines behind it reach each other with the address outside.</summary>
            public bool Hairpin;

            internal Router(Network outside, Network inside, IPAddress address, int firstPort)
            {
                (_outside, _inside, _address, _next) = (outside, inside, address, firstPort);
                outside.Add(address, this);
                inside.Gateway = this;
            }

            private int PortFor(IPEndPoint inner, IPEndPoint to)
            {
                (IPEndPoint, IPEndPoint) key = (inner, Symmetric ? to : null);
                if (_ports.TryGetValue(key, out int port)) return port;
                _ports[key] = port = _next += 7;
                _inner[port] = inner;
                return port;
            }

            internal void Out(IPEndPoint from, IPEndPoint to, byte[] data)
            {
                int port = PortFor(from, to);
                _sent.Add((port, to));
                var outer = new IPEndPoint(_address, port);
                if (!to.Address.Equals(_address)) _outside.Send(outer, to, data);
                else if (Hairpin) ((INode)this).Receive(outer, to, data);
            }

            void INode.Receive(IPEndPoint from, IPEndPoint to, byte[] data)
            {
                if (!_inner.TryGetValue(to.Port, out IPEndPoint inner)) return;
                if (Filter == NatFilter.Address && !_sent.Any(sent => sent.Port == to.Port && sent.To.Address.Equals(from.Address))) return;
                if (Filter == NatFilter.Port && !_sent.Contains((to.Port, from))) return;
                _inside.Send(from, inner, data);
            }
        }

        private sealed class StunServer : INode
        {
            public Network Internet;
            void INode.Receive(IPEndPoint from, IPEndPoint to, byte[] data)
            {
                byte[] address = from.Address.GetAddressBytes(), answer = new byte[24 + 4 + address.Length];
                Array.Copy(data, answer, 20);
                (answer[0], answer[1], answer[2], answer[3]) = (1, 1, 0, (byte)(8 + address.Length));
                (answer[20], answer[21], answer[22], answer[23], answer[25]) = (0, 0x20, 0, (byte)(4 + address.Length), (byte)(address.Length == 4 ? 1 : 2));
                answer[26] = (byte)(from.Port >> 8 ^ 0x21);
                answer[27] = (byte)(from.Port ^ 0x12);
                for (int i = 0; i < address.Length; i++) answer[28 + i] = (byte)(address[i] ^ answer[4 + i]);
                Internet.Send(to, from, answer);
            }
        }

        /// <summary>One player's machine with one socket for each kind of address.</summary>
        internal sealed class Machine : INode, IDatagrams
        {
            private readonly NatLab _lab;
            internal readonly Network Network;
            internal readonly IPAddress Address, Six;
            public HearStranger Strangers { private get; set; }
            public readonly List<(IPEndPoint From, byte[] Data)> Unheard = new List<(IPEndPoint, byte[])>();
            /// <summary>Port sent to, for IPv6: the firewall in front of it opens for exactly those.</summary>
            private readonly HashSet<IPEndPoint> _sentSix = new HashSet<IPEndPoint>();
            public int Port = 27015, Packets;

            internal Machine(NatLab lab, Network network, IPAddress address, IPAddress six)
            {
                (_lab, Network, Address, Six) = (lab, network, address, six);
                network.Add(address, this);
                if (six != null) lab.Internet.Add(six, this);
            }

            public int PortOf(AddressFamily family) => family == AddressFamily.InterNetwork || Six != null ? Port : 0;

            public void SendTo(IPEndPoint address, byte[] packet, int length)
            {
                Packets++;
                if (_lab._random.Value01() < _lab.Loss) return;
                byte[] data = packet.Take(length).ToArray();
                if (address.AddressFamily == AddressFamily.InterNetwork) Network.Send(new IPEndPoint(Address, Port), address, data);
                else if (Six != null && _sentSix.Add(address) | true) _lab.Internet.Send(new IPEndPoint(Six, Port), address, data);
            }

            void INode.Receive(IPEndPoint from, IPEndPoint to, byte[] data)
            {
                if (to.Port != Port || to.AddressFamily == AddressFamily.InterNetworkV6 && !_sentSix.Contains(from)) return;
                // Nobody hears more than the length says, however large the buffer is.
                var buffer = new byte[2048];
                data.CopyTo(buffer, 0);
                if (Strangers == null || !Strangers(buffer, data.Length, from)) Unheard.Add((from, data));
            }
        }

        private sealed class Slot : IMailbox
        {
            public NatLab Lab;
            public string Topic;
            public bool Closed;
            public readonly Queue<string> In = new Queue<string>();
            public MailboxState State => Lab.BoardWorks ? MailboxState.Open : MailboxState.Failed;
            public string Trouble => Lab.BoardWorks ? null : "no board";
            public void Post(string text) => Lab.Post(this, text);
            public bool TryTake(out string text)
            {
                text = In.Count > 0 ? In.Dequeue() : null;
                return text != null;
            }
            public void Dispose() => Closed = true;
        }

        private readonly List<(float At, int Order, Action Do)> _events = new List<(float, int, Action)>();
        private readonly List<Slot> _slots = new List<Slot>();
        private readonly IPEndPoint[] _stun;
        private SimRandom _random = new SimRandom(5ul, RandomStream.Bot);
        private int _order, _homes;
        public readonly Network Internet;
        public readonly List<string> Letters = new List<string>();
        public float Now, Loss, LetterLoss;
        public bool BoardWorks = true, StunWorks = true;

        public NatLab()
        {
            Internet = new Network(this);
            _stun = new[] { "203.0.113.1", "203.0.113.2", "2001:db8:53::1", "2001:db8:53::2" }.Select(text => new IPEndPoint(IPAddress.Parse(text), 3478)).ToArray();
            foreach (IPEndPoint server in _stun) Internet.Add(server.Address, new StunServer { Internet = Internet });
        }

        private void Later(float delay, Action act) => _events.Add((Now + delay, _order++, act));

        /// <summary>A network behind a router of its own.</summary>
        /// <param name="outside">Where the router is connected: the Internet, or the network of a provider who has a router himself.</param>
        public Network Home(out Router router, Network outside = null, string address = null)
        {
            var home = new Network(this);
            router = new Router(outside ?? Internet, home, IPAddress.Parse(address ?? "198.51.100." + ++_homes), 40000 + 1000 * _homes);
            return home;
        }

        public Machine Computer(Network network, string address, string six = null) => new Machine(this, network, IPAddress.Parse(address), six == null ? null : IPAddress.Parse(six));

        /// <summary>The world as this machine sees it. Its keys are quick to work out.</summary>
        public OnlineWorld World(Machine machine) => new OnlineWorld
        {
            Cards = () => new List<IPAddress> { machine.Address },
            FindStun = () => Task.FromResult(StunWorks ? _stun : new IPEndPoint[0]),
            Derive = code => Task.FromResult(new RoomKeys(Sha256.Hash(Encoding.ASCII.GetBytes(code)))),
            OpenMail = topic =>
            {
                var slot = new Slot { Lab = this, Topic = topic };
                _slots.Add(slot);
                return slot;
            }
        };

        private void Post(Slot from, string text)
        {
            if (!BoardWorks) return;
            Letters.Add(text);
            if (_random.Value01() < LetterLoss) return;
            // The server sends it to everybody who listens, the sender too.
            Later(LetterDelay, () =>
            {
                foreach (Slot slot in _slots) if (!slot.Closed && slot.Topic == from.Topic) slot.In.Enqueue(text);
            });
        }

        /// <summary>Somebody who has found out the topic writes to it.</summary>
        public void PostToAll(string text)
        {
            foreach (Slot slot in _slots) slot.In.Enqueue(text);
        }

        public void Step(float dt)
        {
            Now += dt;
            while (true)
            {
                int next = -1;
                for (int i = 0; i < _events.Count; i++) if (_events[i].At <= Now && (next < 0 || _events[i].At < _events[next].At || _events[i].At == _events[next].At && _events[i].Order < _events[next].Order)) next = i;
                if (next < 0) return;
                Action act = _events[next].Do;
                _events.RemoveAt(next);
                act();
            }
        }
    }
}
