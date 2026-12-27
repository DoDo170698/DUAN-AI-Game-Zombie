using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using GameZombie.Sim;

namespace GameZombie.Net
{
    /// <summary>Hands a packet to the transport, unreliable and in no order. The array is reused after the call.</summary>
    public delegate void SendPacket(int peer, byte[] packet, int length);

    /// <summary>Leaving: has not touched anything for a while and was told. Gone: a bot has the survivor until the next key.</summary>
    public enum Attention : byte { Here, Leaving, Gone }

    /// <summary>
    /// The host's end: gives survivors to clients, feeds their commands to the match and sends them its state. It reads the
    /// match through the same view as presentation and changes it only by swapping brains.
    /// </summary>
    public sealed class NetHost
    {
        private class Player
        {
            public int SurvivorId;
            /// <summary>False while a bot has the survivor, because the line is silent or the player is gone.</summary>
            public bool Playing;
            public Attention Attention;
            public PlayerBrain Brain;
            /// <summary>Another than SurvivorId while a dead player goes on as a bot.</summary>
            public int Body => Playing && Brain.Body >= 0 ? Brain.Body : SurvivorId;
        }

        private sealed class Peer : Player
        {
            public int Id;
            public bool Ready; public ulong Ticket; public uint LastHeard, Session, Line;
            public readonly RemoteBrain Commands; public SnapshotSender Sender; public float Allowance;
            public Peer(RemoteBrain commands) => Brain = Commands = commands;
        }

        private const float HellosPerSecond = 40f;
        /// <summary>Everybody who starts anew costs the host half a megabyte. An honest game does so when it has loaded the match.</summary>
        private const float StartsPerSecond = 1f, MostStarts = 4f;

        private readonly IMatchView _view;
        private readonly Action<int, ISurvivorBrain> _setBrain;
        private readonly SendPacket _send;
        private readonly NetSettings _settings;
        private readonly WorldLayout _layout;
        private readonly ulong _configHash;
        private readonly int _localSurvivor;
        private readonly byte _round;
        private readonly Func<int, int> _seatOf;
        private readonly Func<int, bool> _isGone;
        /// <summary>The player of this machine; null when nobody is to be minded here.</summary>
        private readonly Player _own;
        private readonly List<Peer> _peers = new List<Peer>(6);
        /// <summary>Who had which survivor, for players who come back.</summary>
        private readonly Dictionary<ulong, int> _tickets = new Dictionary<ulong, int>();
        private readonly InputPacket _input = new InputPacket();
        private readonly byte[] _packet = new byte[NetProtocol.MaxPacketBytes];
        private readonly int[] _world;
        private uint _clock, _lines;
        private float _helloAllowance = HellosPerSecond;
        /// <summary>By survivor.</summary>
        private readonly float[] _starts;

        /// <param name="setBrain">MatchRunner.SetBrain; null gives a survivor back to its bot.</param>
        /// <param name="localSurvivor">The host's own survivor, never given away. -1 when there is none.</param>
        /// <param name="seatOf">In a room: the survivor of a peer, or -1 for a stranger, who gets no answer.</param>
        /// <param name="round">The match of the room; clients that still think of another one get no answer.</param>
        /// <param name="own">The brain of the host's own player, to be minded like the others.</param>
        /// <param name="isGone">In a room: whether the player of a survivor was gone before this match already.</param>
        public NetHost(IMatchView view, Action<int, ISurvivorBrain> setBrain, SendPacket send, int localSurvivor, NetSettings settings = null, Func<int, int> seatOf = null, byte round = 0,
            ISurvivorBrain own = null, Func<int, bool> isGone = null)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _setBrain = setBrain ?? throw new ArgumentNullException(nameof(setBrain));
            _send = send ?? throw new ArgumentNullException(nameof(send));
            _settings = settings ?? new NetSettings();
            _localSurvivor = localSurvivor;
            _seatOf = seatOf;
            _isGone = isGone;
            _round = round;
            _layout = WorldLayout.Of(view.Level, view.SurvivorCount, view.Zombies.Capacity);
            if (view.Specials.Capacity > WorldLayout.MostSpecials)
                throw new ArgumentException("The packet format has room for " + WorldLayout.MostSpecials + " special zombies.", nameof(view));
            foreach (int health in view.Config.Boss.speakerHealth)
                if (_layout.HasBoss && health > BossQuantizer.MostSpeakerHealth)
                    throw new ArgumentException("The packet format has room for " + BossQuantizer.MostSpeakerHealth + " health of a speaker.", nameof(view));
            _world = new int[_layout.Length];
            _starts = new float[_layout.Survivors];
            Array.Fill(_starts, MostStarts);
            _configHash = ConfigHash.Of(view.Config, view.Level);
            if (own != null)
            {
                _own = new Player { SurvivorId = localSurvivor, Brain = new LocalBrain(own), Attention = AttentionAtFirst(localSurvivor) };
                if (_own.Attention == Attention.Gone) _setBrain(localSurvivor, null);
                else TakeBack(_own);
            }
        }

        public int PeerCount => _peers.Count;
        /// <summary>Whether bots take over from players who do nothing. Alone nobody keeps anybody waiting.</summary>
        public bool MindsIdle { get; set; }
        /// <summary>Packets over the limit, left unread.</summary>
        public int DroppedPackets { get; private set; }

        /// <summary>The survivor of a client, or -1.</summary>
        public int SurvivorOf(int peer) => Find(peer)?.SurvivorId ?? -1;
        public bool IsIn(int peer) => Find(peer) != null;
        /// <summary>The client has loaded the level and has a picture of the match.</summary>
        public bool IsReady(int peer) => Find(peer)?.Ready ?? false;
        public Attention AttentionOf(int peer) => Find(peer)?.Attention ?? Attention.Here;
        public Attention OwnAttention => _own?.Attention ?? Attention.Here;
        /// <summary>The survivor the host's own player moves now, like NetClient.BodyId.</summary>
        public int OwnBody => _own?.Body ?? _localSurvivor;
        internal int BodyOf(int peer) => Find(peer)?.Body ?? -1;
        internal SnapshotSender SenderOf(int peer) => Find(peer)?.Sender;
        internal RemoteBrain BrainOf(int peer) => Find(peer)?.Commands;

        public void OnGameplayEvent(in GameplayEvent e)
        {
            foreach (Peer peer in _peers) peer.Sender.Events.Add(e);
        }

        /// <summary>After every step of the match and its events; also while an ended match stands still.</summary>
        public void AfterTick()
        {
            _clock++;
            _helloAllowance = Math.Min(HellosPerSecond, _helloAllowance + HellosPerSecond / SimTime.TicksPerSecond);
            for (int id = 0; id < _starts.Length; id++) _starts[id] = Math.Min(MostStarts, _starts[id] + StartsPerSecond / SimTime.TicksPerSecond);
            float allowance = _settings.MaxClientPacketsPerSecond / (float)SimTime.TicksPerSecond;
            foreach (Peer peer in _peers) peer.Allowance = Math.Min(_settings.MaxClientPacketsPerSecond, peer.Allowance + allowance);
            for (int i = _peers.Count - 1; i >= 0; i--)
            {
                Peer peer = _peers[i];
                if (_clock - peer.LastHeard > _settings.TimeoutTicks)
                {
                    Disconnect(peer.Id);
                    continue;
                }
                if (peer.Playing && peer.Commands.SilentTicks >= _settings.BotTakeoverTicks) GiveToBot(peer);
                Mind(peer);
            }
            if (_own != null)
            {
                if (_own.Attention == Attention.Gone && Stirs(_own)) TakeBack(_own);
                Mind(_own);
            }
            if (_peers.Count == 0 || _clock % (uint)_settings.SnapshotEveryTicks != 0) return;
            WorldQuantizer.Fill(_view, _layout, _world);
            foreach (Peer peer in _peers)
                Send(peer.Id, peer.Sender.Write(_packet, _view.Match.Tick, _world, peer.Body, peer.Playing ? peer.Commands.LastUsed : 0u));
        }

        // Who has the survivors ---------------------------------------------------------------------------------------------

        /// <summary>Whoever does nothing for long leaves the survivor to a bot, so that the others need not wait.</summary>
        private void Mind(Player player)
        {
            if (!MindsIdle) player.Brain.Stir();
            if (player.Attention != Attention.Gone)
            {
                int idle = player.Playing ? player.Brain.IdleTicks : 0;
                player.Attention = idle >= _settings.IdleTicks ? Attention.Gone : idle >= _settings.LeavingTicks ? Attention.Leaving : Attention.Here;
                if (player.Attention == Attention.Gone) GiveToBot(player);
            }
            // The dead keep nobody waiting, and no bot could do anything for them.
            if (player.Attention == Attention.Gone && _view.Survivor(player.SurvivorId).Life == LifeState.Dead) TakeBack(player);
        }

        private bool Stirs(Player player) => player.Brain.Stirs(new BrainContext(_view, player.SurvivorId, SimTime.TickSeconds));

        private Attention AttentionAtFirst(int survivorId) => _isGone != null && _isGone(survivorId) ? Attention.Gone : Attention.Here;

        /// <summary>The line is silent, or the player is gone or leaves. Somebody else may borrow that bot from now on.</summary>
        private void GiveToBot(Player player)
        {
            int body = player.Body;
            player.Playing = false;
            _setBrain(body, null);
        }

        private void TakeBack(Player player)
        {
            player.Playing = true;
            player.Attention = Attention.Here;
            _setBrain(player.SurvivorId, player.Brain);
        }

        // Packets -----------------------------------------------------------------------------------------------------------

        /// <summary>Bytes from the network. Anything unreadable is dropped.</summary>
        public void Receive(int peerId, byte[] packet, int length)
        {
            if (length > NetProtocol.MaxClientPacketBytes) return;
            Peer peer = Find(peerId);
            if (peer != null && (peer.Allowance -= 1f) < 0f)
            {
                peer.Allowance = 0f;
                DroppedPackets++;
                return;
            }
            if (!NetProtocol.TryOpen(packet, length, out PacketKind kind, out BitReader reader)) return;
            if (kind == PacketKind.Hello)
            {
                if ((_helloAllowance -= 1f) < 0f)
                {
                    _helloAllowance = 0f;
                    return;
                }
                var hello = new Hello();
                if (hello.Read(ref reader)) Welcome(peerId, hello);
                return;
            }
            if (peer == null) return;
            if (kind == PacketKind.Bye) Disconnect(peerId);
            if (kind != PacketKind.Input || !_input.Read(ref reader)) return;
            peer.LastHeard = _clock;
            peer.Ready |= _input.NewestSnapshot != 0u;
            peer.Sender.OnAck(_input.NewestSnapshot, _input.EarlierSnapshots);
            if (!peer.Commands.Receive(_input) || peer.Playing || peer.Attention == Attention.Gone && !Stirs(peer)) return;
            TakeBack(peer);
        }

        /// <summary>The player left or the transport lost the line. The bot takes over at once.</summary>
        public void Disconnect(int peerId)
        {
            Peer peer = Find(peerId);
            if (peer == null) return;
            _peers.Remove(peer);
            if (peer.Playing) GiveToBot(peer);
        }

        private void Welcome(int peerId, in Hello hello)
        {
            Peer peer = Find(peerId);
            if (hello.Round != _round) return;
            int seat = _seatOf?.Invoke(peerId) ?? -1;
            if (_seatOf != null && seat < 0) return;
            // Whoever asks again and again gets an answer when it is time.
            if (seat >= 0 && (peer == null || peer.Session != hello.Session) && _starts[seat] < 1f) return;
            // The same address with nothing in hand, or with another survivor: what it once confirmed no longer counts.
            if (peer != null && (peer.Session != hello.Session || _seatOf != null && peer.SurvivorId != seat))
            {
                Disconnect(peerId);
                peer = null;
            }
            if (peer == null)
            {
                if (hello.Version != NetProtocol.Version) { Refuse(peerId, RejectCode.Version); return; }
                if (hello.ConfigHash != _configHash) { Refuse(peerId, RejectCode.Config); return; }
                if (_seatOf == null && _view.Match.Phase == MatchPhase.Ended && _view.Match.Result != MatchResult.StageCleared) { Refuse(peerId, RejectCode.MatchOver); return; }
                int survivorId = _seatOf != null ? seat : ChooseSurvivor(hello.Ticket);
                if (survivorId < 0) { Refuse(peerId, RejectCode.Full); return; }
                ulong ticket = _seatOf != null || _tickets.ContainsKey(hello.Ticket) ? hello.Ticket : NewTicket();
                if (_seatOf == null) _tickets[ticket] = survivorId;
                else _starts[survivorId] -= 1f;
                peer = new Peer(new RemoteBrain(_settings))
                {
                    Id = peerId, SurvivorId = survivorId, Ticket = ticket, LastHeard = _clock, Session = hello.Session, Line = ++_lines, Allowance = _settings.MaxClientPacketsPerSecond,
                    Attention = AttentionAtFirst(survivorId), Sender = new SnapshotSender(_layout, _settings)
                };
                _peers.Add(peer);
            }
            // The answer may get lost, so every hello gets one. The bot plays on until the first command arrives.
            Send(peerId, new Accept { Ticket = peer.Ticket, Seed = _view.Match.Seed, SurvivorId = peer.SurvivorId, Tick = _view.Match.Tick, Session = peer.Session, Line = peer.Line }.Write(_packet));
        }

        /// <summary>The player's earlier survivor when it is free, else the fittest one a bot controls.</summary>
        private int ChooseSurvivor(ulong ticket)
        {
            if (ticket != 0 && _tickets.TryGetValue(ticket, out int before) && IsFree(before)) return before;
            int best = -1;
            for (int id = 0; id < _view.SurvivorCount; id++)
                if (IsFree(id) && (best < 0 || _view.Survivor(id).Life < _view.Survivor(best).Life)) best = id;
            return best;
        }

        private bool IsFree(int survivorId)
        {
            if (survivorId == _localSurvivor) return false;
            foreach (Peer peer in _peers) if (peer.SurvivorId == survivorId) return false;
            return true;
        }

        internal static ulong NewTicket()
        {
            var bytes = new byte[8];
            using (var random = RandomNumberGenerator.Create()) random.GetBytes(bytes);
            return BitConverter.ToUInt64(bytes, 0) | 1ul;
        }

        private void Refuse(int peerId, RejectCode code)
        {
            var writer = new BitWriter(_packet);
            writer.Write((uint)PacketKind.Reject, 8);
            writer.Write((uint)code, 8);
            Send(peerId, writer.Bytes);
        }

        private void Send(int peerId, int length) => _send(peerId, _packet, NetProtocol.Seal(_packet, length));

        private Peer Find(int peerId)
        {
            foreach (Peer peer in _peers) if (peer.Id == peerId) return peer;
            return null;
        }
    }
}
