using System;
using System.Threading;

namespace GameZombie.Net
{
    /// <summary>
    /// One speaker as a listener hears him. Packets come early, late, twice or never; the loudspeaker gets an even stream
    /// without clicks, as little behind as the line allows. Add belongs to the main thread and Read to the sound thread.
    /// Neither waits for the other: every packet lies in a slot of its own, together with the moment it is due.
    /// </summary>
    public sealed class VoiceStream
    {
        private const int Slots = 16, Packet = VoiceFormat.PacketSamples;
        private const double Seconds = VoiceFormat.PacketSeconds, BlockSeconds = 0.5 * Seconds;
        public const float ShortestDelay = 0.06f, LongestDelay = 0.2f;
        /// <summary>After such a pause any number may come next, and what is known of the way may be out of date: no two clocks run alike.</summary>
        private const double RestSeconds = 1.0, ForgetSeconds = 10.0;
        /// <summary>No line takes so much longer all of a sudden: the game of the speaker has started anew and counts from the beginning.</summary>
        private const double OtherClockSeconds = 1.0;
        /// <summary>What a line is taken for until it is known, and how much of a bad moment is still remembered after another packet.</summary>
        private const float FirstSpread = 0.045f, SpreadMemory = 0.985f, SpareSeconds = 0.01f;
        /// <summary>How fast a longer way is believed, per second. After a longer gap than this the first packet says nothing about it.</summary>
        private const double WayPerSecond = 2.5, WayGapSeconds = 2.5 * Seconds;
        /// <summary>Of 5 ms: long enough not to click, too short to be missed.</summary>
        private const float Ramp = VoiceFormat.SampleRate * 0.005f;
        // Behind or ahead of the plan by more than Loose, the voice runs a little faster or slower until it is within Tight, twice
        // as much when it is worse. Two per cent are a third of a semitone. Far behind it leaves something out.
        private const float Loose = 0.025f, Tight = 0.005f, Hurry = 0.02f, FarBehind = 0.1f;
        /// <summary>Without a call for so long, for example while the source was out of reach, the voice starts anew.</summary>
        private const double GapSeconds = 0.15;

        private readonly IVoiceCodec _codec = VoiceFormat.CreateCodec();
        private readonly float[] _samples = new float[Slots * Packet];
        /// <summary>The number of the packet in each slot. It is written last, and only then the sound thread may read the slot.</summary>
        private readonly int[] _held = new int[Slots];
        private readonly double[] _due = new double[Slots], _playedAt = new double[Slots];
        /// <summary>Numbers of packets have 16 bits on the line and 32 here.</summary>
        private int _newest = 1 << 16;
        private float _blockSeconds = 0.022f, _volume = 1f;

        // Main thread
        private double _arrived = double.NegativeInfinity, _way, _until = double.NegativeInfinity;
        private float _spread = FirstSpread;
        private int _clock = -1, _since, _expected;
        /// <summary>The time of the newest packet, in blocks. On the line it has 16 bits.</summary>
        private long _time;
        private RadioBand _radio;

        // Sound thread
        private int _next, _packet, _playing;
        private double _offset, _readAt, _energy, _heard;
        private float _gain, _loudspeaker, _behind, _speed = 1f, _last;
        private bool _runs;

        // Main thread -------------------------------------------------------------------------------

        /// <summary>Packets that arrived, that never did, and that came when their moment was over.</summary>
        public int Received { get; private set; }
        public int Lost => Math.Max(0, _expected - Received - Late);
        public int Late { get; private set; }
        /// <summary>Seconds a packet waits that came the fastest way.</summary>
        public float Delay { get; private set; }
        /// <summary>The power of the newest packet as it was spoken. Full scale is 1.</summary>
        public float Power { get; private set; }
        /// <summary>Whether there is something to hear at this moment.</summary>
        public bool IsTalking(double now) => now < _until;
        /// <summary>Louder or softer than it was spoken. Changes are smooth.</summary>
        public float Volume { get => Volatile.Read(ref _volume); set => Volatile.Write(ref _volume, value); }

        /// <summary>For measurements: the packet that is played now and when it began, on the clock of Read.</summary>
        public (ushort Number, double At) Playing
        {
            get
            {
                int number = Volatile.Read(ref _playing);
                return ((ushort)number, _playedAt[Slot(number)]);
            }
        }

        /// <summary>For measurements: the sum of squares of everything played so far, and the number of samples.</summary>
        public (double Energy, double Samples) Played => (Volatile.Read(ref _energy), Volatile.Read(ref _heard));

        /// <param name="now">Seconds, on the clock that Read gets as well.</param>
        public void Add(in VoicePacket packet, double now)
        {
            bool rested = now - _arrived > RestSeconds;
            int ahead = rested ? (ushort)(packet.Number - (ushort)_newest) : (short)(packet.Number - (ushort)_newest), number = _newest + ahead;
            if (packet.Codec != _codec.Id || ahead <= 0 && (ahead <= -Slots || number - _since < 0 || Holds(number))) return;
            long time = _time + (short)(packet.Time - (ushort)_time);
            bool other = packet.Clock != _clock || now - _arrived > ForgetSeconds;
            if (other || ahead > 0 && Math.Abs(now - time * BlockSeconds - _way) > OtherClockSeconds)
            {
                // A straggler from before the microphone was closed.
                if (ahead <= 0) return;
                _clock = packet.Clock;
                _since = number;
                _way = double.PositiveInfinity;
            }
            double passed = now - _arrived;
            _arrived = now;
            if (ahead > 0)
            {
                _expected += rested ? 1 : ahead;
                if (time - _time != 2) _radio = default;
                _time = time;
            }
            Plan(now - time * BlockSeconds, passed);
            if (!rested && number - Volatile.Read(ref _next) < 0)
            {
                Late++;
                return;
            }
            int slot = Slot(number), at = slot * Packet;
            Volatile.Write(ref _held[slot], 0);
            if (!_codec.Decode(packet.Data, packet.At, packet.Length, _samples, at)) return;
            Received++;
            float sum = 0f;
            for (int i = at; i < at + Packet; i++) sum += _samples[i] * _samples[i];
            Power = (float)Math.Sqrt(sum / Packet);
            if (packet.Manner == VoiceManner.Radio) _radio.Apply(_samples, at, Packet);
            _due[slot] = _way + time * BlockSeconds + Delay;
            Volatile.Write(ref _held[slot], number);
            if (ahead > 0) Volatile.Write(ref _newest, number);
            _until = Math.Max(_until, _due[slot] + Seconds);
        }

        /// <summary>How long packets have to wait, so that slower ones still come in time.</summary>
        /// <param name="way">From the clock of the speaker to the moment of the arrival. Only its changes mean something.</param>
        private void Plan(double way, double passed)
        {
            // The fastest packets show the plain way. It may become longer, but not because this machine stood still and then got many at once.
            _way = Math.Min(way, double.IsInfinity(_way) ? way : _way + (way - _way) * (passed > WayGapSeconds ? 0.0 : passed * WayPerSecond));
            _spread = Math.Min(LongestDelay, Math.Max(_spread * SpreadMemory, (float)(way - _way)));
            Delay = Math.Max(ShortestDelay, Math.Min(LongestDelay, _spread + Volatile.Read(ref _blockSeconds) + SpareSeconds));
        }

        private static int Slot(int number) => number & (Slots - 1);
        private bool Holds(int number) => Volatile.Read(ref _held[Slot(number)]) == number;

        // Sound thread ------------------------------------------------------------------------------

        /// <param name="data">
        /// How loud each loudspeaker plays this source, sample by sample. The voice takes its place, so whoever calls decides on direction and distance.
        /// </param>
        public void Read(float[] data, int channels, int rate, double now)
        {
            int frames = data.Length / channels;
            Volatile.Write(ref _blockSeconds, (float)frames / rate);
            _runs &= now - _readAt < GapSeconds;
            _readAt = now;
            for (int frame = 0; frame < frames;)
            {
                double time = now + (double)frame / rate;
                if (_runs)
                {
                    Steer(time);
                    frame = Play(data, channels, frame, frames, rate, now);
                    continue;
                }
                double wait = Math.Ceiling(Find(time) * rate);
                if (wait < 1.0)
                {
                    _runs = true;
                    _offset = 0.0;
                    _behind = _gain = _last = 0f;
                    _speed = 1f;
                    _loudspeaker = Volume;
                    Enter(time);
                    continue;
                }
                int silent = (int)Math.Min(frames - frame, wait);
                Array.Clear(data, frame * channels, silent * channels);
                frame += silent;
            }
            Volatile.Write(ref _heard, _heard + frames);
        }

        /// <summary>Looks for the next packet that is there and not over yet.</summary>
        /// <returns>Seconds until its moment.</returns>
        private double Find(double now)
        {
            int newest = Volatile.Read(ref _newest);
            if (newest - _next >= Slots) Volatile.Write(ref _next, newest - Slots + 1);
            for (int number = _next; newest - number >= 0; number++)
            {
                if (!Holds(number)) continue;
                double wait = _due[Slot(number)] - now;
                _packet = number;
                if (wait > -Seconds) return Math.Max(0.0, wait);
                Volatile.Write(ref _next, number + 1);
            }
            return double.PositiveInfinity;
        }

        private void Enter(double now)
        {
            _playedAt[Slot(_packet)] = now;
            Volatile.Write(ref _playing, _packet);
            Volatile.Write(ref _next, _packet + 1);
        }

        private void Steer(double now)
        {
            _behind += ((float)(now - _due[Slot(_packet)] - _offset / VoiceFormat.SampleRate) - _behind) * 0.2f;
            float away = Math.Abs(_behind);
            if (away > Loose) _speed = 1f + Math.Sign(_behind) * (away > 2f * Loose ? 2f * Hurry : Hurry);
            else if (_speed > 1f ? _behind < Tight : _behind > -Tight) _speed = 1f;
        }

        /// <summary>To the end of the packet or of the block.</summary>
        /// <returns>The next frame.</returns>
        private int Play(float[] data, int channels, int frame, int frames, int rate, double start)
        {
            float[] samples = _samples;
            int at = Slot(_packet) * Packet, next = Slot(_packet + 1) * Packet;
            bool goesOn = _behind < FarBehind && Holds(_packet + 1);
            float volume = Volume, glide = 50f / rate, sum = 0f;
            double step = (double)VoiceFormat.SampleRate / rate * _speed;
            float rise = (float)step / Ramp;
            for (; frame < frames && _offset < Packet; frame++, _offset += step)
            {
                // It fades in, and it fades out before whatever is missing.
                _gain = Math.Min(_gain + rise, goesOn ? 1f : Math.Min(1f, (float)(Packet - _offset) / Ramp));
                _loudspeaker += (volume - _loudspeaker) * glide;
                int i = (int)_offset;
                float t = (float)(_offset - i), value = samples[at + i];
                if (t > 0f)
                {
                    float before = i > 0 ? samples[at + i - 1] : _last, after = i + 1 < Packet ? samples[at + i + 1] : goesOn ? samples[next] : 0f;
                    float later = i + 2 < Packet ? samples[at + i + 2] : goesOn ? samples[next + i + 2 - Packet] : 0f;
                    float bend = before - 2.5f * value + 2f * after - 0.5f * later, twist = (later - before) * 0.5f + (value - after) * 1.5f;
                    value += ((twist * t + bend) * t + (after - before) * 0.5f) * t;
                }
                value *= _gain * _loudspeaker;
                for (int to = frame * channels, end = to + channels; to < end; to++)
                {
                    float sound = data[to] * value;
                    data[to] = sound = sound > 1f ? 1f : sound < -1f ? -1f : sound;
                    sum += sound * sound;
                }
            }
            Volatile.Write(ref _energy, _energy + sum / channels);
            if (_offset < Packet) return frame;
            _offset -= Packet;
            _last = samples[at + Packet - 1];
            _packet++;
            _runs = goesOn;
            if (goesOn) Enter(start + (double)frame / rate);
            return frame;
        }
    }

    /// <summary>What a walkie-talkie leaves of a voice: the middle, and a little too much of it.</summary>
    internal struct RadioBand
    {
        private const double LowestHertz = 400.0, HighestHertz = 2800.0;
        private const float Drive = 2.5f;
        private static readonly float[] High = Filter(LowestHertz, true), Low = Filter(HighestHertz, false);

        private float _high1, _high2, _low1, _low2;

        public void Apply(float[] samples, int from, int count)
        {
            for (int i = from; i < from + count; i++)
            {
                float value = Drive * Step(Low, Step(High, samples[i], ref _high1, ref _high2), ref _low1, ref _low2);
                samples[i] = value / (1f + Math.Abs(value));
            }
        }

        private static float Step(float[] filter, float value, ref float first, ref float second)
        {
            float result = filter[0] * value + first;
            first = filter[1] * value - filter[3] * result + second;
            second = filter[2] * value - filter[4] * result;
            return result;
        }

        /// <summary>A Butterworth filter of second order.</summary>
        private static float[] Filter(double hertz, bool keepsHigh)
        {
            double angle = 2.0 * Math.PI * hertz / VoiceFormat.SampleRate, cos = Math.Cos(angle), alpha = Math.Sin(angle) * Math.Sqrt(0.5), scale = 1.0 / (1.0 + alpha);
            double middle = keepsHigh ? -(1.0 + cos) : 1.0 - cos, side = Math.Abs(middle) * 0.5;
            return new[] { (float)(side * scale), (float)(middle * scale), (float)(side * scale), (float)(-2.0 * cos * scale), (float)((1.0 - alpha) * scale) };
        }
    }
}
