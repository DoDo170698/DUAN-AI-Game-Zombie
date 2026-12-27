using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Net;

namespace GameZombie.Tests
{
    /// <summary>
    /// A speaker, a host in between and a listener, each with frames of its own, a line that loses and delays, and a loudspeaker
    /// that asks for blocks. All in one clock that no real time touches, so every run is the same.
    /// </summary>
    internal sealed class VoiceLab
    {
        private struct Flight { public VoicePacket Packet; public double At; }

        private const double Step = 0.0005;
        private readonly List<Flight> _toHost = new List<Flight>(), _toListener = new List<Flight>();
        private readonly Random _random;
        private readonly VoiceSender _sender;
        private readonly Func<double, double> _hostFrame, _ownFrame;
        private double _now, _nextSpeaker = 0.003, _nextHost = 0.009, _nextListener = 0.014, _nextBlock = 0.006;
        private readonly float[] _mouth = new float[VoiceFormat.BlockSamples];

        /// <summary>Seconds for each of the two ways, and the share of all packets that never arrive.</summary>
        public float Delay = 0.005f, Jitter, Loss;
        public int Rate = 48000, Block = 1024, FramesPerSecond = 60;
        /// <summary>The recording clock runs faster than the one of the loudspeaker.</summary>
        public double Drift;
        /// <summary>The listener's main thread stands still from the first moment to the second.</summary>
        public (double From, double To) ListenerStalls = (double.MaxValue, 0.0);
        public Func<float[], byte> Loudness = block => block.Any(sample => Math.Abs(sample) > 1e-3f) ? (byte)120 : (byte)0;

        public readonly VoiceStream Stream = new VoiceStream();
        /// <summary>Every sample that was spoken and that the loudspeaker played, from the same moment on.</summary>
        public readonly List<float> Spoken = new List<float>(), Heard = new List<float>();
        public int Sent;
        /// <summary>What the stream wants, after every frame, and what it is: seconds from the mouth to the loudspeaker for every packet that was played.</summary>
        public readonly List<float> Planned = new List<float>(), Delays = new List<float>();
        private readonly Dictionary<ushort, double> _spokenAt = new Dictionary<ushort, double>();

        public VoiceLab(int seed = 1)
        {
            _random = new Random(seed);
            _sender = new VoiceSender(Send);
        }

        private void Send(in VoicePacket packet)
        {
            Sent++;
            _spokenAt[packet.Number] = (Spoken.Count - VoiceFormat.PacketSamples) / (double)VoiceFormat.SampleRate / (1.0 + Drift);
            Fly(_toHost, packet);
        }

        private void Fly(List<Flight> line, VoicePacket packet)
        {
            // Half of all losses on each way.
            if (_random.NextDouble() < Loss * 0.5f) return;
            packet.Data = packet.Data?.ToArray();
            line.Add(new Flight { Packet = packet, At = _now + Delay + Jitter * 0.5 * _random.NextDouble() });
        }

        private void Land(List<Flight> line, HandleVoice handle)
        {
            foreach (Flight flight in line.Where(f => f.At <= _now).OrderBy(f => f.At).ToArray())
            {
                line.Remove(flight);
                handle(flight.Packet);
            }
        }

        /// <param name="speak">Fills 20 ms.</param>
        public VoiceLab Run(double seconds, Action<float[]> speak)
        {
            double frame = 1.0 / FramesPerSecond, recorded = 0.0;
            for (double end = _now + seconds; _now < end; _now += Step)
            {
                if (_now >= _nextSpeaker)
                {
                    _nextSpeaker += frame;
                    for (; (Spoken.Count + _mouth.Length) / (double)VoiceFormat.SampleRate / (1.0 + Drift) <= _now; recorded += _mouth.Length)
                    {
                        speak(_mouth);
                        Spoken.AddRange(_mouth);
                        _sender.Add(_mouth, Loudness(_mouth));
                    }
                }
                if (_now >= _nextHost)
                {
                    _nextHost += frame;
                    Land(_toHost, (in VoicePacket packet) => Fly(_toListener, packet));
                }
                if (_now >= _nextListener)
                {
                    _nextListener += frame;
                    if (_now < ListenerStalls.From || _now >= ListenerStalls.To)
                    {
                        Land(_toListener, (in VoicePacket packet) => Stream.Add(packet, _now));
                        Planned.Add(Stream.Delay);
                    }
                }
                if (_now < _nextBlock) continue;
                // The first block comes a little after the start; before it there was silence.
                while (Heard.Count < (int)(_nextBlock * Rate)) Heard.Add(0f);
                float[] data = Enumerable.Repeat(1f, Block).ToArray();
                Stream.Read(data, 1, Rate, _nextBlock);
                Heard.AddRange(data);
                (ushort number, double at) = Stream.Playing;
                if (_spokenAt.TryGetValue(number, out double spoken)) Delays.Add((float)(at - spoken));
                _spokenAt.Remove(number);
                _nextBlock += Block / (double)Rate;
            }
            return this;
        }

        /// <summary>A long vowel without pauses. Nothing in it changes quickly, so every click stands out.</summary>
        public static Action<float[]> Vowel(float amplitude = 0.4f, double seconds = double.MaxValue)
        {
            long at = 0;
            return block =>
            {
                for (int i = 0; i < block.Length; i++, at++)
                {
                    double t = at / (double)VoiceFormat.SampleRate, angle = 2.0 * Math.PI * 180.0 * t;
                    block[i] = t > seconds ? 0f : amplitude * (float)Math.Min(1.0, Math.Min(t, seconds - t) * 20.0) * (float)(0.6 * Math.Sin(angle) + 0.3 * Math.Sin(2.0 * angle + 1.0) + 0.1 * Math.Sin(3.0 * angle + 2.0));
                }
            };
        }

        /// <summary>The largest step between two neighbouring samples.</summary>
        public static float LargestStep(IReadOnlyList<float> sound)
        {
            float largest = 0f;
            for (int i = 1; i < sound.Count; i++) largest = Math.Max(largest, Math.Abs(sound[i] - sound[i - 1]));
            return largest;
        }

        /// <summary>
        /// Finds every stretch of speech again in what was heard, and how much later it came. The noise is what is left when
        /// the one is taken from the other. Both must have the same rate.
        /// </summary>
        /// <param name="latest">No stretch is looked for later than this, in samples.</param>
        public static (double Decibels, double Worst, List<int> Lags) Quality(List<float> spoken, List<float> heard, int stretch = 1600, int latest = 4800)
        {
            double signal = 0.0, noise = 0.0, worst = double.MaxValue;
            var lags = new List<int>();
            for (int from = 0; from + stretch + latest < Math.Min(spoken.Count, heard.Count); from += stretch)
            {
                double power = 0.0, least = double.MaxValue;
                for (int i = from; i < from + stretch; i++) power += spoken[i] * spoken[i];
                if (power / stretch < 1e-4) continue;
                int best = 0;
                for (int lag = 0; lag < latest; lag++)
                {
                    double wrong = 0.0;
                    for (int i = from; i < from + stretch && wrong < least; i++) wrong += (heard[i + lag] - spoken[i]) * (double)(heard[i + lag] - spoken[i]);
                    if (wrong >= least) continue;
                    least = wrong;
                    best = lag;
                }
                signal += power;
                noise += least;
                worst = Math.Min(worst, 10.0 * Math.Log10(power / Math.Max(1e-12, least)));
                lags.Add(best);
            }
            return (10.0 * Math.Log10(signal / Math.Max(1e-12, noise)), worst, lags);
        }
    }
}
