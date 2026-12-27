using System;

namespace GameZombie.Net
{
    /// <summary>The sound of voices on the line: one channel, in packets of 40 ms.</summary>
    public static class VoiceFormat
    {
        public const int SampleRate = 16000, BlockSamples = SampleRate / 50, PacketSamples = 2 * BlockSamples;
        public const float PacketSeconds = PacketSamples / (float)SampleRate;
        /// <summary>Of the content of a packet, whatever the codec.</summary>
        public const int MostDataBytes = AdpcmCodec.PacketBytes;

        /// <summary>One object serves one speaker in one direction.</summary>
        public static IVoiceCodec CreateCodec() => new AdpcmCodec();
    }

    /// <summary>Turns 40 ms of speech into bytes and back.</summary>
    public interface IVoiceCodec
    {
        /// <summary>0 to 7. Travels with every packet, so that nobody takes one format for another.</summary>
        byte Id { get; }
        /// <summary>The next packet begins a sentence, which owes nothing to the last one.</summary>
        void Restart();
        /// <returns>The bytes written from <paramref name="at"/>.</returns>
        int Encode(float[] samples, byte[] data, int at);
        /// <summary>A packet stands on its own, so one that is lost harms no other.</summary>
        /// <returns>False when the bytes cannot come from Encode; the samples are untouched then.</returns>
        bool Decode(byte[] data, int at, int length, float[] samples, int to);
    }

    /// <summary>
    /// IMA ADPCM: 4 bits per sample, hardly any work and no library. Every packet begins with the state of the predictor.
    /// </summary>
    public sealed class AdpcmCodec : IVoiceCodec
    {
        private const int StateBytes = 3;
        public const int PacketBytes = StateBytes + VoiceFormat.PacketSamples / 2;

        private static readonly int[] Steps =
        {
            7, 8, 9, 10, 11, 12, 13, 14, 16, 17, 19, 21, 23, 25, 28, 31, 34, 37, 41, 45, 50, 55, 60, 66, 73, 80, 88, 97, 107, 118, 130, 143, 157, 173, 190, 209, 230, 253, 279, 307,
            337, 371, 408, 449, 494, 544, 598, 658, 724, 796, 876, 963, 1060, 1166, 1282, 1411, 1552, 1707, 1878, 2066, 2272, 2499, 2749, 3024, 3327, 3660, 4026, 4428, 4871, 5358,
            5894, 6484, 7132, 7845, 8630, 9493, 10442, 11487, 12635, 13899, 15289, 16818, 18500, 20350, 22385, 24623, 27086, 29794, 32767
        };
        private static readonly int[] Moves = { -1, -1, -1, -1, 2, 4, 6, 8 };

        private int _value, _step;

        public byte Id => 0;

        public void Restart() => _value = _step = 0;

        public int Encode(float[] samples, byte[] data, int at)
        {
            data[at] = (byte)_value;
            data[at + 1] = (byte)(_value >> 8);
            data[at + 2] = (byte)_step;
            for (int i = 0, to = at + StateBytes; i < VoiceFormat.PacketSamples; i += 2, to++) data[to] = (byte)(Code(samples[i]) | Code(samples[i + 1]) << 4);
            return PacketBytes;
        }

        public bool Decode(byte[] data, int at, int length, float[] samples, int to)
        {
            if (length != PacketBytes || data[at + 2] >= Steps.Length) return false;
            int value = (short)(data[at] | data[at + 1] << 8), step = data[at + 2];
            for (int i = 0, from = at + StateBytes; i < VoiceFormat.PacketSamples; i += 2, from++)
            {
                Follow(ref value, ref step, data[from] & 15);
                samples[to + i] = value / 32768f;
                Follow(ref value, ref step, data[from] >> 4);
                samples[to + i + 1] = value / 32768f;
            }
            return true;
        }

        private int Code(float sample)
        {
            // Not a number becomes silence: every comparison with it is false.
            int wanted = sample >= -1f && sample <= 1f ? (int)Math.Round(sample * 32767f) : sample > 1f ? 32767 : sample < -1f ? -32767 : 0;
            int size = Steps[_step], away = wanted - _value, code = 0;
            if (away < 0)
            {
                code = 8;
                away = -away;
            }
            for (int bit = 4; bit > 0; bit >>= 1, size >>= 1)
            {
                if (away < size) continue;
                code |= bit;
                away -= size;
            }
            Follow(ref _value, ref _step, code);
            return code;
        }

        /// <summary>What both ends make of the same four bits.</summary>
        private static void Follow(ref int value, ref int step, int code)
        {
            int size = Steps[step], change = size >> 3;
            if ((code & 4) != 0) change += size;
            if ((code & 2) != 0) change += size >> 1;
            if ((code & 1) != 0) change += size >> 2;
            value = Math.Max(-32768, Math.Min(32767, (code & 8) != 0 ? value - change : value + change));
            step = Math.Max(0, Math.Min(Steps.Length - 1, step + Moves[code & 7]));
        }
    }
}
