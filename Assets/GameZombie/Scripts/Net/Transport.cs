using System;
using System.Collections.Generic;

namespace GameZombie.Net
{
    public delegate void ReceivePacket(int peer, byte[] packet, int length);

    /// <summary>
    /// Carries bytes and nothing else: packets may be lost, late or in another order. For a client the host is peer 0. The
    /// host names a sender once and keeps the number as long as the line lives.
    /// </summary>
    public interface ITransport : IDisposable
    {
        event ReceivePacket Received;
        /// <summary>The transport itself noticed that a line is gone. It may never come; both ends have timeouts.</summary>
        event Action<int> Disconnected;
        /// <summary>The array may be reused after the call.</summary>
        void Send(int peer, byte[] packet, int length);
        /// <summary>Forgets a sender; its number is never used again.</summary>
        void Drop(int peer);
        /// <summary>Raises the events above. Call once per frame.</summary>
        void Poll(float dt);
    }

    /// <summary>A worse line around a real one, for tests: -gz-net-sim. It works on what this end sends.</summary>
    public sealed class PoorLine : ITransport
    {
        private struct Waiting { public int Peer, Length; public byte[] Data; public float Left; }

        private readonly ITransport _inner;
        private readonly float _delay, _jitter, _loss;
        private readonly Random _random;
        private readonly List<Waiting> _waiting = new List<Waiting>();

        /// <param name="delay">Seconds, one way.</param>
        /// <param name="loss">0 to 1.</param>
        public PoorLine(ITransport inner, float delay, float loss, float jitter = 0f, int seed = 1)
        {
            _inner = inner;
            _delay = delay;
            _loss = loss;
            _jitter = jitter;
            _random = new Random(seed);
        }

        public event ReceivePacket Received { add => _inner.Received += value; remove => _inner.Received -= value; }
        public event Action<int> Disconnected { add => _inner.Disconnected += value; remove => _inner.Disconnected -= value; }

        public void Send(int peer, byte[] packet, int length)
        {
            if (_random.NextDouble() < _loss) return;
            var data = new byte[length];
            Buffer.BlockCopy(packet, 0, data, 0, length);
            _waiting.Add(new Waiting { Peer = peer, Data = data, Length = length, Left = _delay + _jitter * (float)_random.NextDouble() });
        }

        public void Poll(float dt)
        {
            int kept = 0;
            for (int i = 0; i < _waiting.Count; i++)
            {
                Waiting packet = _waiting[i];
                packet.Left -= dt;
                if (packet.Left <= 0f) _inner.Send(packet.Peer, packet.Data, packet.Length);
                else _waiting[kept++] = packet;
            }
            _waiting.RemoveRange(kept, _waiting.Count - kept);
            _inner.Poll(dt);
        }

        public void Drop(int peer) => _inner.Drop(peer);
        public void Dispose() => _inner.Dispose();
    }
}
