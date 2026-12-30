using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Threading.Tasks;

namespace GameZombie.Net
{
    /// <summary>What two machines need to find each other, so that tests can put a small Internet of their own in its place.</summary>
    internal sealed class OnlineWorld
    {
        public Func<string, IMailbox> OpenMail = topic => new Mailboxes(OnlineServices.Mail, topic);
        public Func<Task<IPEndPoint[]>> FindStun = () => Task.Run(() => OnlineServices.FindStun(OnlineServices.Stun));
        public Func<string, Task<RoomKeys>> Derive = RoomKeys.Derive;
        /// <summary>The network cards of this machine.</summary>
        public Func<List<IPAddress>> Cards = () =>
        {
            var cards = new List<IPAddress>();
            RoomFinder.AddCards(cards);
            return cards;
        };
    }

    /// <summary>
    /// Under which addresses others reach this machine: its own network cards for somebody in the same house, and what servers on
    /// the Internet see of it. A router forgets a way nobody uses, so the question is asked again before every answer.
    /// </summary>
    internal sealed class OwnAddresses
    {
        private sealed class Question { public IPEndPoint Server, Answer; public byte[] Id; }

        private const float FindSeconds = 3f, EnoughSeconds = 0.5f, LongestSeconds = 1.6f;
        private const int MostCards = 6;
        private static readonly float[] AskAt = { 0f, 0.15f, 0.4f, 0.8f, 1.2f };

        private readonly IDatagrams _socket;
        private readonly OnlineWorld _world;
        private readonly Task<IPEndPoint[]> _servers;
        private readonly List<Question> _questions = new List<Question>();
        private readonly byte[] _packet = new byte[Stun.RequestBytes];
        private bool _asks;
        private float _seconds, _waited;
        private int _asked;

        public OwnAddresses(IDatagrams socket, OnlineWorld world)
        {
            _socket = socket;
            _world = world;
            _servers = world.FindStun();
        }

        /// <summary>The newest answer, best chances first.</summary>
        public List<IPEndPoint> List { get; private set; } = new List<IPEndPoint>();
        public bool IsKnown { get; private set; }
        /// <summary>Seconds since the servers answered.</summary>
        public float Age { get; private set; } = float.MaxValue;
        /// <summary>The router takes another port for every address it sends to, so nobody can be told in advance which one it will be.</summary>
        public bool IsHard { get; private set; }
        /// <summary>A server on the Internet has seen this machine.</summary>
        public bool IsOnline { get; private set; }

        /// <summary>For the log: how far this machine gets. It names neither an address nor the code.</summary>
        public string Report(IMailbox mail) =>
            "letters " + (mail == null ? "not yet" : mail.State + (mail.Trouble == null ? "" : " (" + mail.Trouble + ")")) + (IsOnline ? ", STUN answers" : ", no word from STUN") +
            (List.Exists(address => address.AddressFamily == AddressFamily.InterNetworkV6) ? ", IPv6" : "") + (IsHard ? ", hard router" : "");

        public void Ask()
        {
            if (_asks) return;
            _asks = true;
            _seconds = 0f;
            _asked = 0;
            _questions.Clear();
        }

        public void Update(float dt)
        {
            Age += dt;
            if (!_asks) return;
            if (!_servers.IsCompleted && (_waited += dt) < FindSeconds) return;
            if (_asked == 0 && _servers.Status == TaskStatus.RanToCompletion)
                foreach (IPEndPoint server in _servers.Result)
                {
                    if (_socket.PortOf(server.AddressFamily) == 0) continue;
                    var id = new byte[Stun.IdBytes];
                    using (var random = RandomNumberGenerator.Create()) random.GetBytes(id);
                    _questions.Add(new Question { Server = server, Id = id });
                }
            for (; _asked < AskAt.Length && AskAt[_asked] <= _seconds; _asked++)
                foreach (Question question in _questions)
                    if (question.Answer == null) _socket.SendTo(question.Server, _packet, Stun.WriteRequest(_packet, question.Id));
            _seconds += dt;
            int left = _questions.FindAll(question => question.Answer == null).Count;
            if (left == 0 || _seconds >= LongestSeconds || left < _questions.Count && _seconds >= EnoughSeconds) Finish();
        }

        /// <returns>True when it was an answer to one of the questions.</returns>
        public bool Hear(byte[] packet, int length, IPEndPoint from)
        {
            foreach (Question question in _questions)
                if (question.Server.Equals(from) && Stun.TryRead(packet, length, question.Id, out IPEndPoint answer))
                {
                    if (Letter.IsPlace(answer.Address)) question.Answer = answer;
                    return true;
                }
            return false;
        }

        private void Finish()
        {
            _asks = false;
            var all = new List<IPEndPoint>();
            void Add(IPEndPoint address)
            {
                if (!all.Contains(address)) all.Add(address);
            }
            int port = _socket.PortOf(AddressFamily.InterNetwork), outside = 0;
            foreach (IPAddress card in _world.Cards())
                if (all.Count < MostCards && Letter.IsPlace(card) && !IsLinkLocal(card)) Add(new IPEndPoint(card, port));
            IsHard = IsOnline = false;
            foreach (Question question in _questions)
            {
                if (question.Answer == null) continue;
                IsOnline = true;
                Add(question.Answer);
                if (question.Answer.AddressFamily != AddressFamily.InterNetwork) continue;
                IsHard |= outside != 0 && outside != question.Answer.Port;
                outside = question.Answer.Port;
            }
            // Without an answer the old ones may still be good.
            foreach (IPEndPoint old in List) if (!IsOnline) Add(old);
            List = all;
            IsKnown = true;
            Age = 0f;
        }

        private static bool IsLinkLocal(IPAddress address)
        {
            byte[] parts = address.GetAddressBytes();
            return parts.Length == 4 && parts[0] == 169 && parts[1] == 254;
        }
    }
}
