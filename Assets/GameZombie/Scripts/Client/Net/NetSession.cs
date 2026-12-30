using System;
using System.Diagnostics;
using System.IO;
using GameZombie.Host;
using GameZombie.Net;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    internal enum LineQuality { Good, Weak, Bad }

    /// <summary>Connects the match of a scene to the room: the host sends it out, a guest follows it. Also measures the line.</summary>
    [DefaultExecutionOrder(-55)]
    internal sealed class NetSession : MonoBehaviour
    {
        [Serializable]
        private sealed class Report
        {
            public string role;
            public int survivorId, peers, largestPacketBytes, corrections, droppedPackets, frames, matches;
            public float seconds, sentKBps, receivedKBps, worstReceivedKBps, sentPerPeerKBps, processCpuPercentOfOneCore, simMsAverage, viewDelayMs, responseMs, roundTripMs, lossPercent, largestCorrectionCm;
            public string note = "Bytes without UDP and IP headers (28 per packet).";
        }

        private const float QuietSeconds = 1.5f, WeakTrip = 0.15f, BadTrip = 0.3f, WeakLoss = 0.05f, BadLoss = 0.15f, QualityHoldSeconds = 2f;

        private MatchRunner _runner;
        private AutomationOptions _options;
        private RoomSession _room;
        private RemoteMatch _remote;
        private NetHost _opened;
        private PositionTrace _trace;
        private float _heldFor;
        private TimeSpan _cpuAtStart;
        private float _seconds, _sinceQuality;
        private double _simMs;
        private int _frames, _mostPeers;
        private bool _reported;
        private LineQuality _candidate;

        /// <summary>What the player should know about the line. The host has none.</summary>
        public LineQuality Quality { get; private set; }
        /// <summary>Seconds until the line counts as lost, or -1 while packets arrive.</summary>
        public int ReconnectSeconds { get; private set; } = -1;

        /// <summary>The match has not begun: the host waits for players who are still loading.</summary>
        public bool Waits => _remote != null ? !_remote.Client.Begun : _runner != null && _runner.Held;
        /// <summary>The survivor the player of this machine moves now, -1 before the match has begun: a dead one may have gone on as a bot.</summary>
        public int BodyId => _remote == null ? _opened?.OwnBody ?? -1 : _remote.Client.Begun ? _remote.Client.BodyId : -1;

        /// <summary>Opens the running match to the players of the room.</summary>
        /// <param name="own">The player of this machine, null when a machine plays here.</param>
        public void Open(MatchRunner runner, RoomSession room, AutomationOptions options, ISurvivorBrain own)
        {
            Prepare(runner, room, options);
            room.Host.OpenMatch(runner.View, runner.SetBrain, own);
            _opened = room.Host.Match;
            runner.Held = room.Host.Holds;
            runner.Shared = true;
            runner.GameplayEventRaised += SendEvent;
            runner.TickCompleted += SendState;
        }

        /// <summary>Follows the match of the host; the view comes later.</summary>
        /// <param name="round">The match of the room whose level is loaded, and what it is a stage of.</param>
        public void Join(MatchRunner runner, RoomSession room, AutomationOptions options, byte round, RunStage stage)
        {
            Prepare(runner, room, options);
            _remote = new RemoteMatch(runner.PlaceOf(stage), room.Client, room.Sealed, round, stage);
            runner.Follow(_remote);
        }

        private void Prepare(MatchRunner runner, RoomSession room, AutomationOptions options)
        {
            _runner = runner;
            _room = room;
            _options = options;
            if (options.NetBench && options.ReportPath != null) _trace = new PositionTrace(Path.ChangeExtension(options.ReportPath, ".positions.csv"));
            _cpuAtStart = Process.GetCurrentProcess().TotalProcessorTime;
        }

        private void SendEvent(GameplayEvent e) => _room.Host.OnGameplayEvent(e);

        private void SendState()
        {
            _room.Host.AfterTick();
            _trace?.Write(_runner.View);
        }

        private void Update()
        {
            if (_room == null) return;
            _frames++;
            _seconds += Time.unscaledDeltaTime;
            _simMs += _runner.LastFrameSimMs;
            if (_remote == null)
            {
                _mostPeers = Mathf.Max(_mostPeers, _room.Host.GuestsInMatch);
                Hold(Time.unscaledDeltaTime);
                return;
            }
            float silence = _room.Client.Silence;
            ReconnectSeconds = silence > QuietSeconds ? Mathf.Max(0, Mathf.CeilToInt(RoomClient.LostSeconds - silence)) : -1;
            WatchQuality(Time.unscaledDeltaTime);
        }

        /// <summary>The guests need the picture of the match that stands still, or nobody would know that they are ready.</summary>
        private void Hold(float dt)
        {
            if (!_runner.Held) return;
            _runner.Held = _room.Host.Holds && _room.Host.Match == _opened;
            _heldFor = Mathf.Min(_heldFor + dt, 0.1f);
            for (; _runner.Held && _heldFor >= SimTime.TickSeconds; _heldFor -= SimTime.TickSeconds) _room.Host.AfterTick();
        }

        /// <summary>A new level has to last before it shows, or the sign would flicker.</summary>
        private void WatchQuality(float dt)
        {
            float trip = _room.Client.RoundTrip, loss = _remote.Client.Loss;
            LineQuality now = trip >= BadTrip || loss >= BadLoss ? LineQuality.Bad : trip >= WeakTrip || loss >= WeakLoss ? LineQuality.Weak : LineQuality.Good;
            _sinceQuality = now == _candidate ? _sinceQuality + dt : 0f;
            _candidate = now;
            if (_sinceQuality >= QualityHoldSeconds) Quality = now;
        }

        private void LateUpdate()
        {
            if (_remote?.View != null) _trace?.Write(_remote.View, _remote.Client.SurvivorId);
            if (_options == null || !_options.NetBench || _options.Duration <= 0f || _seconds < _options.Duration || _reported) return;
            WriteReport();
            Application.Quit(0);
        }

        private void WriteReport()
        {
            _reported = true;
            if (_options.ReportPath == null) return;
            MeteredLine line = _room.Line;
            var report = new Report
            {
                role = _room.IsHost ? "host" : "client", survivorId = _room.Seat, matches = _room.Room.Round, peers = _mostPeers, frames = _frames, seconds = _seconds,
                sentKBps = line.SentBytes / 1024f / _seconds, receivedKBps = line.ReceivedBytes / 1024f / _seconds, worstReceivedKBps = line.WorstReceivedSecond / 1024f,
                sentPerPeerKBps = line.SentBytes / 1024f / _seconds / Mathf.Max(1, _mostPeers), largestPacketBytes = line.LargestSent,
                processCpuPercentOfOneCore = (float)((Process.GetCurrentProcess().TotalProcessorTime - _cpuAtStart).TotalSeconds / _seconds * 100.0),
                simMsAverage = (float)(_simMs / _frames), droppedPackets = _room.Host?.Match?.DroppedPackets ?? 0
            };
            if (_remote != null)
            {
                report.viewDelayMs = _remote.Client.ViewDelay * 1000f;
                report.responseMs = _remote.Client.ResponseTime * 1000f;
                report.roundTripMs = _room.Client.RoundTrip * 1000f;
                report.lossPercent = _remote.Client.Loss * 100f;
                report.corrections = _remote.Client.Prediction?.Corrections ?? 0;
                report.largestCorrectionCm = (_remote.Client.Prediction?.LargestCorrection ?? 0f) * 100f;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_options.ReportPath)));
            File.WriteAllText(_options.ReportPath, JsonUtility.ToJson(report, true));
        }

        /// <summary>The match ends here before its simulation goes away; the room may play another one.</summary>
        public void Close()
        {
            _trace?.Dispose();
            _trace = null;
            if (_room == null || _remote != null) return;
            _runner.GameplayEventRaised -= SendEvent;
            _runner.TickCompleted -= SendState;
            // The room may be at the next match already.
            if (_room.Host.Match == _opened) _room.Host.CloseMatch();
            _room = null;
        }

        private void OnDestroy() => Close();
    }
}
