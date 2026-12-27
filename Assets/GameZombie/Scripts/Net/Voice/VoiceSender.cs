using System;

namespace GameZombie.Net
{
    /// <summary>
    /// Cuts the sound of a microphone into packets while somebody speaks. In the pauses there are none, and nothing is kept
    /// but the last 20 ms, for the first letter of the next word.
    /// </summary>
    public sealed class VoiceSender
    {
        /// <summary>Still sent after the last loud block, so that no word loses its end.</summary>
        private const int HoldBlocks = 6;
        /// <summary>Of learning the constant that a cheap microphone adds; far slower than any voice.</summary>
        private const float ConstantSpeed = 0.001f;

        private readonly IVoiceCodec _codec = VoiceFormat.CreateCodec();
        private readonly HandleVoice _send;
        private readonly float[] _samples = new float[VoiceFormat.PacketSamples], _before = new float[VoiceFormat.BlockSamples];
        private readonly byte[] _data = new byte[VoiceFormat.MostDataBytes];
        private bool _half;
        private int _hold;
        private byte _loudness, _clock;
        private ushort _number, _time;
        private float _constant;

        /// <param name="send">Gets every packet at once. The seat is still missing.</param>
        public VoiceSender(HandleVoice send) => _send = send ?? throw new ArgumentNullException(nameof(send));

        public bool IsSpeaking { get; private set; }

        /// <summary>Every 20 ms of an open microphone, also the silent ones.</summary>
        /// <param name="loudness">0 for silence.</param>
        public void Add(float[] block, byte loudness)
        {
            _time++;
            if (loudness > 0) _hold = HoldBlocks;
            else if (_hold > 0) _hold--;
            if (IsSpeaking && _hold == 0) IsSpeaking = false;
            else if (!IsSpeaking && loudness > 0)
            {
                IsSpeaking = _half = true;
                _loudness = 0;
                _codec.Restart();
                Array.Copy(_before, _samples, _before.Length);
            }
            float[] to = IsSpeaking ? _samples : _before;
            int at = IsSpeaking && _half ? VoiceFormat.BlockSamples : 0;
            for (int i = 0; i < VoiceFormat.BlockSamples; i++)
            {
                // Not a number becomes silence: every comparison with it is false.
                float sample = block[i] >= -1f && block[i] <= 1f ? block[i] : block[i] > 1f ? 1f : block[i] < -1f ? -1f : 0f;
                _constant += (sample - _constant) * ConstantSpeed;
                to[at + i] = sample - _constant;
            }
            if (!IsSpeaking) return;
            _loudness = Math.Max(_loudness, loudness);
            _half = !_half;
            if (_half) return;
            _send(new VoicePacket
            {
                Clock = _clock, Codec = _codec.Id, Number = ++_number, Time = (ushort)(_time - 1), Loudness = Math.Max(_loudness, (byte)1), Data = _data, Length = _codec.Encode(_samples, _data, 0)
            });
            _loudness = 0;
        }

        /// <summary>The player no longer wants to be heard, or the microphone is closed. Nothing more leaves, and nothing is kept.</summary>
        public void Stop()
        {
            if (IsSpeaking || _time != 0) _clock = (byte)(_clock + 1 & 7);
            IsSpeaking = false;
            _hold = _time = 0;
            _constant = 0f;
            Array.Clear(_samples, 0, _samples.Length);
            Array.Clear(_before, 0, _before.Length);
            Array.Clear(_data, 0, _data.Length);
        }
    }
}
