using System;
using System.Collections.Generic;
using GameZombie.Sim;

namespace GameZombie.Net
{
    public enum ClientState : byte { Connecting, Playing, Rejected, Lost }

    /// <summary>
    /// The client's end. It offers what MatchRunner offers on the host: a view, the share of the current step and the
    /// gameplay events, raised after the view reached their tick.
    /// </summary>
    public sealed class NetClient
    {
        private const float HelloSeconds = 0.25f, LostSeconds = 10f, AskAgainSeconds = 1f;

        private readonly MatchConfig _config;
        private readonly LevelData _level;
        private readonly Action<byte[], int> _send;
        private readonly NetSettings _settings;
        private readonly WorldLayout _layout;
        private readonly ulong _configHash;
        private readonly byte[] _packet = new byte[NetProtocol.MaxPacketBytes];
        private readonly InputPacket _input = new InputPacket();
        private readonly List<GameplayEvent> _released = new List<GameplayEvent>(64);
        private readonly SurvivorCommand[] _commands = new SurvivorCommand[InputPacket.MaxCommands + 1];
        private SnapshotReceiver _receiver;
        private RemoteMatchView _remote;
        private RenderClock _clock;
        private ISurvivorBrain _brain;
        private SelfPrediction _prediction;
        private readonly WatchedMannequins _mannequins = new WatchedMannequins();
        private IWorldQuery _world;
        private Func<int, ISurvivorMotor> _motorOf;
        private uint _command;
        /// <summary>Commands in a row that came from the brain.</summary>
        private int _thought;
        private Predicate<GameplayEvent> _isPredicted;
        private readonly uint _session = (uint)NetHost.NewTicket() ^ (uint)(NetHost.NewTicket() >> 32);
        private readonly byte _round;
        private readonly RunStage _stage;
        /// <summary>How long the player's survivor has been dead on the screen.</summary>
        private float _deadFor;
        private uint _line;
        /// <summary>Since the host last began its snapshots anew.</summary>
        private float _lineAge;
        private float _untilHello, _silence, _pictureSilence, _commandTime, _loss;

        /// <param name="config">As it was loaded; what kind of night the run is comes with the stage.</param>
        /// <param name="level">As it was loaded, with the doors of the stage.</param>
        /// <param name="zombies">Horde capacity of the host.</param>
        /// <param name="stage">What the match is a stage of.</param>
        public NetClient(MatchConfig config, LevelData level, Action<byte[], int> send, ulong ticket = 0, int survivors = 6, int zombies = 150, NetSettings settings = null, byte round = 0, RunStage stage = default)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (!stage.IsValid(config)) throw new ArgumentException("The run has no such stage.", nameof(stage));
            _config = config = stage.RulesOf(config);
            _stage = stage;
            _level = stage.LevelOf(level ?? throw new ArgumentNullException(nameof(level)), config);
            _send = send ?? throw new ArgumentNullException(nameof(send));
            _settings = settings ?? new NetSettings();
            _layout = WorldLayout.Of(_level, survivors, zombies);
            _configHash = ConfigHash.Of(config, _level);
            Ticket = ticket;
            _round = round;
        }

        public ClientState State { get; private set; }
        public RejectCode RejectCode { get; private set; }
        /// <summary>Keep it to return to the same survivor after a lost line.</summary>
        public ulong Ticket { get; private set; }
        public int SurvivorId { get; private set; } = -1;
        /// <summary>The survivor the player moves now: SurvivorId, or after a death the one of a bot.</summary>
        public int BodyId { get; private set; } = -1;
        /// <summary>False while the host waits for the others before the first step.</summary>
        public bool Begun => _remote != null && _remote.NewestTick > 0u;
        /// <summary>Seconds until the dead player may go on as a bot, below zero when that never happens in this match.</summary>
        public float TakeBodyIn => _stage.Exists ? Math.Max(0f, _config.Run.takeBodySeconds - _deadFor) : -1f;
        /// <summary>Null until the first state of the match arrived.</summary>
        public IMatchView View { get; private set; }
        public float InterpolationAlpha => _clock == null ? 0f : (float)(_clock.Time - Math.Floor(_clock.Time));
        /// <summary>How far the picture is behind the newest received state, in seconds.</summary>
        public float ViewDelay => _remote == null || !_remote.HasSnapshots ? 0f : (float)(_remote.NewestTick - _clock.Time) * SimTime.TickSeconds;
        /// <summary>Seconds from a command until its result came back: the line both ways, the host's queue and the snapshot step.</summary>
        public float ResponseTime { get; private set; }
        public event Action<GameplayEvent> GameplayEventRaised;
        /// <summary>Share of the snapshots that never came, over the last seconds.</summary>
        public float Loss => _loss;
        /// <summary>Null without <see cref="PredictSelf"/>.</summary>
        public SelfPrediction Prediction => _prediction;

        /// <summary>
        /// Lets the player's own survivor move and shoot at once. The function gives a survivor's body in the same level as
        /// on the host; nothing else may move it.
        /// </summary>
        public void PredictSelf(IWorldQuery world, Func<int, ISurvivorMotor> motorOf)
        {
            _world = world;
            _motorOf = motorOf;
        }

        internal SnapshotReceiver Receiver => _receiver;
        internal uint CommandNumber => _command;
        /// <summary>The same brain the player has when hosting. Null sends no commands.</summary>
        public void SetLocalBrain(ISurvivorBrain brain)
        {
            _brain?.OnDetached();
            _brain = brain;
            if (BodyId >= 0) _brain?.OnAttached(BodyId);
        }

        /// <summary>Something else from the host arrived, so it is still there.</summary>
        public void HostIsThere() => _silence = 0f;

        public void Update(float dt)
        {
            if (State == ClientState.Rejected || State == ClientState.Lost) return;
            _silence += dt;
            if (_silence > LostSeconds)
            {
                State = ClientState.Lost;
                return;
            }
            if (State == ClientState.Connecting)
            {
                _untilHello -= dt;
                if (_untilHello > 0f) return;
                _untilHello = HelloSeconds;
                SayHello();
                return;
            }
            // The host may have given up on this line, or see it under a new address.
            _pictureSilence += dt;
            _lineAge += dt;
            if (_pictureSilence > AskAgainSeconds && (_untilHello -= dt) <= 0f)
            {
                _untilHello = AskAgainSeconds;
                SayHello();
            }
            _released.Clear();
            if (_remote.HasSnapshots) ShowNow(dt);
            SendCommands(dt);
            if (_prediction != null && _prediction.Active)
            {
                _prediction.FadeError(dt);
                _remote.ShowSelf(_prediction.State, _prediction.ShownPosition(_commandTime));
                // Without snapshots the last picture stays as it was, corrections included.
                if (_remote.HasSnapshots) _mannequins.Update(_remote, _prediction, _command, InterpolationAlpha, dt);
            }
            else _mannequins.Forget();
            foreach (GameplayEvent e in _released) GameplayEventRaised?.Invoke(e);
        }

        private void SayHello() =>
            Send(new Hello { Version = NetProtocol.Version, ConfigHash = _configHash, Ticket = Ticket, Session = _session, Round = _round }.Write(_packet));

        private void ShowNow(float dt)
        {
            _clock.Advance(dt * SimTime.TicksPerSecond, _remote.OldestTick, _remote.NewestTick);
            uint tick = (uint)Math.Floor(_clock.Time);
            _remote.Show(tick);
            View = _remote;
            _deadFor = _remote.Survivor(BodyId).Life == LifeState.Dead ? _deadFor + dt : 0f;
            _receiver.Events.Release(tick, _released);
            if (_prediction == null || !_prediction.Active) return;
            foreach (GameplayEvent e in _released) if (_isPredicted(e)) _remote.Know(e);
            _released.RemoveAll(_isPredicted);
        }

        private void SendCommands(float dt)
        {
            _commandTime = Math.Min(_commandTime + dt * SimTime.TicksPerSecond, 2f * _settings.CommandsPerPacket);
            while (_commandTime >= 1f)
            {
                _commandTime -= 1f;
                _command++;
                bool plays = _brain != null && View != null && Begun;
                if (plays)
                {
                    // The host sees the rounded command, so the prediction must use it too.
                    SurvivorCommand command = InputPacket.Rounded(_brain.Think(new BrainContext(View, BodyId, SimTime.TickSeconds)));
                    _commands[_command % (uint)_commands.Length] = command;
                    _prediction?.Step(_command, command, _released);
                }
                _thought = plays ? Math.Min(_thought + 1, InputPacket.MaxCommands) : 0;
                if (_command % (uint)_settings.InputEveryTicks != 0) continue;
                _input.NewestSnapshot = _receiver.Newest;
                _input.EarlierSnapshots = _receiver.Earlier;
                _input.NewestCommand = _command;
                // Presentation draws between the step before and this one.
                _input.SeenTick = (uint)Math.Max(0, Math.Floor(_clock.Time - 0.5));
                // Without a brain or a picture the packet only confirms snapshots, and the bot keeps the survivor.
                _input.Count = Math.Min(_settings.CommandsPerPacket, _thought);
                for (int i = 0; i < _input.Count; i++)
                    _input.Commands[i] = _commands[(_command - (uint)(_input.Count - 1 - i)) % (uint)_commands.Length];
                Send(_input.Write(_packet));
            }
        }

        /// <summary>Bytes from the network. Anything unreadable is dropped.</summary>
        public void Receive(byte[] packet, int length)
        {
            if (!NetProtocol.TryOpen(packet, length, out PacketKind kind, out BitReader reader)) return;
            if (State == ClientState.Connecting && kind == PacketKind.Reject)
            {
                RejectCode = (RejectCode)reader.Read(8);
                State = ClientState.Rejected;
            }
            else if (State <= ClientState.Playing && kind == PacketKind.Accept)
            {
                var accept = new Accept();
                if (!accept.Read(ref reader, _layout.Survivors) || accept.Session != _session) return;
                if (State == ClientState.Playing)
                {
                    // Room for new snapshots is half a megabyte. If this one was in earnest, the client soon asks again.
                    if (accept.Line <= _line || _lineAge < AskAgainSeconds) return;
                    if (accept.SurvivorId != SurvivorId)
                    {
                        State = ClientState.Lost;
                        return;
                    }
                    // Back after a break: the picture goes on, the snapshots start anew.
                    _line = accept.Line;
                    _lineAge = 0f;
                    _receiver = new SnapshotReceiver(_layout);
                    _remote.ForgetSnapshots();
                    return;
                }
                _line = accept.Line;
                Ticket = accept.Ticket;
                SurvivorId = BodyId = accept.SurvivorId;
                _receiver = new SnapshotReceiver(_layout);
                _remote = new RemoteMatchView(_config, _level, accept.Seed, _layout, _stage);
                if (_motorOf != null) _prediction = new SelfPrediction(_remote, _world, _motorOf(BodyId), BodyId);
                _isPredicted = e => e.ActorId == BodyId && SelfPrediction.Predicts(e.Type);
                _clock = new RenderClock(_settings.InterpolationTicks);
                _silence = 0f;
                State = ClientState.Playing;
                _brain?.OnAttached(BodyId);
            }
            else if (State == ClientState.Playing && kind == PacketKind.Snapshot && _receiver.Read(ref reader, out Snapshot snapshot))
            {
                _silence = _pictureSilence = 0f;
                bool still = _remote.HasSnapshots && snapshot.Tick == _remote.NewestTick;
                _remote.Add(snapshot);
                if (still && !_remote.Ended) _clock.Rest();
                else if (!_remote.Ended) _clock.OnSnapshot(snapshot.Tick);
                // Only the newest answer counts; a late one is older than what is already confirmed.
                if (snapshot.Sequence != _receiver.Newest) return;
                if (snapshot.Sequence > 32) _loss += ((32 - CountBits(_receiver.Earlier)) / 32f - _loss) * 0.1f;
                if (snapshot.Command != 0u && snapshot.Command <= _command)
                {
                    float response = (_command - snapshot.Command) * SimTime.TickSeconds;
                    ResponseTime = ResponseTime == 0f ? response : ResponseTime + (response - ResponseTime) * 0.1f;
                }
                if (snapshot.Body != BodyId) Enter(snapshot.Body);
                _prediction?.Confirm(snapshot.Command, RemoteMatchView.ReadSurvivor(snapshot, _layout, BodyId, snapshot.Tick));
            }
        }

        private void Enter(int body)
        {
            BodyId = body;
            _deadFor = 0f;
            _thought = 0;
            if (_motorOf != null) _prediction = new SelfPrediction(_remote, _world, _motorOf(body), body);
            _brain?.OnAttached(body);
        }

        private static int CountBits(uint bits)
        {
            int count = 0;
            for (; bits != 0u; bits &= bits - 1u) count++;
            return count;
        }

        /// <summary>Tells the host at once; without it the host notices after a while.</summary>
        public void Leave()
        {
            if (State != ClientState.Playing) return;
            var writer = new BitWriter(_packet);
            writer.Write((uint)PacketKind.Bye, 8);
            Send(writer.Bytes);
            State = ClientState.Lost;
            _brain?.OnDetached();
        }

        private void Send(int length) => _send(_packet, NetProtocol.Seal(_packet, length));
    }
}
