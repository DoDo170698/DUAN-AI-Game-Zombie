using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Net
{
    /// <summary>Counts what goes through a transport. The headers of UDP and IP, 28 bytes per packet, are not in it.</summary>
    public sealed class MeteredLine : ITransport
    {
        private readonly ITransport _inner;
        private readonly Dictionary<int, long> _sentTo = new Dictionary<int, long>();
        private readonly ReceivePacket _count;
        private long _second;
        private float _secondLeft = 1f;

        public MeteredLine(ITransport inner)
        {
            _inner = inner;
            _count = (peer, packet, length) =>
            {
                ReceivedBytes += length;
                ReceivedPackets++;
                _second += length;
            };
            _inner.Received += _count;
        }

        public long SentBytes { get; private set; }
        public long SentPackets { get; private set; }
        public long ReceivedBytes { get; private set; }
        public long ReceivedPackets { get; private set; }
        public int LargestSent { get; private set; }
        public long WorstReceivedSecond { get; private set; }
        public long SentTo(int peer) => _sentTo.TryGetValue(peer, out long bytes) ? bytes : 0;

        public event ReceivePacket Received { add => _inner.Received += value; remove => _inner.Received -= value; }
        public event Action<int> Disconnected { add => _inner.Disconnected += value; remove => _inner.Disconnected -= value; }

        public void Send(int peer, byte[] packet, int length)
        {
            SentBytes += length;
            SentPackets++;
            LargestSent = Math.Max(LargestSent, length);
            _sentTo[peer] = SentTo(peer) + length;
            _inner.Send(peer, packet, length);
        }

        public void Poll(float dt)
        {
            _inner.Poll(dt);
            _secondLeft -= dt;
            if (_secondLeft > 0f) return;
            _secondLeft += 1f;
            WorstReceivedSecond = Math.Max(WorstReceivedSecond, _second);
            _second = 0;
        }

        public void Drop(int peer) => _inner.Drop(peer);

        public void Dispose()
        {
            _inner.Received -= _count;
            _inner.Dispose();
        }
    }

    /// <summary>
    /// Writes where everybody stands, about twice a second, as "tick,s|z,id,generation,x,z" in centimetres. The files of the host and
    /// of its clients show how far the pictures are apart: tools/net-compare.py.
    /// </summary>
    public sealed class PositionTrace : IDisposable
    {
        /// <summary>Not a multiple of the snapshot step, so the picture between two snapshots is measured too.</summary>
        public const int EveryTicks = 31;
        private readonly StreamWriter _writer;
        private readonly StringBuilder _line = new StringBuilder(1024);
        private uint _last;

        public PositionTrace(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            _writer = new StreamWriter(path, false, new UTF8Encoding(false));
        }

        /// <param name="ownSurvivor">Left out: a client shows its own body ahead of the match. -1 writes all.</param>
        public void Write(IMatchView view, int ownSurvivor = -1)
        {
            uint tick = view.Match.Tick;
            if (tick == _last || tick % EveryTicks != 0) return;
            _last = tick;
            _line.Clear();
            for (int id = 0; id < view.SurvivorCount; id++) if (id != ownSurvivor) Add(tick, 's', id, 0, view.Survivor(id).Position);
            for (int slot = 0; slot < view.Zombies.Capacity; slot++)
            {
                ref readonly ZombieState zombie = ref view.Zombies.Get(slot);
                if (zombie.Mode != ZombieMode.Inactive) Add(tick, 'z', slot, zombie.Generation, zombie.Position);
            }
            _writer.Write(_line.ToString());
        }

        private void Add(uint tick, char kind, int id, int generation, Vector3 position) =>
            _line.Append(tick.ToString(CultureInfo.InvariantCulture)).Append(',').Append(kind).Append(',').Append(id).Append(',').Append(generation).Append(',')
                .Append(Mathf.RoundToInt(position.x * 100f)).Append(',').Append(Mathf.RoundToInt(position.z * 100f)).Append('\n');

        public void Dispose() => _writer.Dispose();
    }
}
