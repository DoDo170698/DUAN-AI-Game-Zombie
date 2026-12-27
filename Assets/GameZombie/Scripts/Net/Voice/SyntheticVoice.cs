using System;

namespace GameZombie.Net
{
    /// <summary>
    /// Something like speech without a person, for tests and -gz-voice-wav: words of vowels and hisses with pauses between
    /// them, the same ones for the same seed.
    /// </summary>
    public sealed class SyntheticVoice
    {
        private const int Rate = VoiceFormat.SampleRate, Formants = 3;
        /// <summary>Parts of a period: the vocal folds open slowly and close quickly.</summary>
        private const float Opening = 0.4f, Closing = 0.16f;
        /// <summary>Makes a word as loud as it was asked for.</summary>
        private const float VowelScale = 1.8f, HissScale = 0.24f;
        private static readonly float[,] Vowels = { { 730f, 1090f, 2440f }, { 270f, 2290f, 3010f }, { 300f, 870f, 2240f }, { 530f, 1840f, 2480f }, { 570f, 840f, 2410f } };
        private static readonly float[] Loudness = { 0.5f, 0.45f, 0.35f };

        private readonly Random _random;
        private readonly float _level;
        private readonly float[] _state = new float[2 * Formants], _turn = new float[Formants], _keep = new float[Formants], _gain = new float[Formants];
        private int _left, _length, _syllables;
        private bool _pause = true, _hiss;
        private float _phase, _pitch = 120f, _folds, _noise;

        /// <param name="decibels">How loud the words are; a sine of full scale has 0.</param>
        public SyntheticVoice(int seed = 1, float decibels = -20f)
        {
            _random = new Random(seed);
            _level = (float)Math.Pow(10.0, decibels / 20.0);
        }

        public void Fill(float[] block)
        {
            for (int i = 0; i < block.Length; i++) block[i] = Next();
        }

        private float Next()
        {
            if (_left <= 0) Choose();
            float part = 1f - (float)_left-- / _length;
            if (_pause) return 0f;
            float envelope = Math.Min(1f, Math.Min(part * 6f, (1f - part) * 3f)) * _level;
            if (_hiss)
            {
                float noise = (float)_random.NextDouble() * 2f - 1f, hiss = noise - _noise;
                _noise = noise;
                return hiss * envelope * HissScale;
            }
            // The voice goes up and down within a word, as people do.
            _phase += _pitch * (1f + 0.15f * (float)Math.Sin(part * Math.PI)) / Rate;
            _phase -= (int)_phase;
            float folds = _phase < Opening ? (float)Math.Sin(Math.PI * _phase / Opening) / Opening
                : _phase < Opening + Closing ? -(float)Math.Sin(0.5 * Math.PI * (_phase - Opening) / Closing) / Closing : 0f;
            _folds = folds;
            float sum = 0f;
            for (int f = 0; f < Formants; f++)
            {
                float value = _folds * _gain[f] + _turn[f] * _state[2 * f] - _keep[f] * _state[2 * f + 1];
                _state[2 * f + 1] = _state[2 * f];
                _state[2 * f] = value;
                sum += value;
            }
            return Math.Max(-1f, Math.Min(1f, sum * envelope * VowelScale));
        }

        private void Choose()
        {
            if (_syllables-- <= 0)
            {
                _syllables = _random.Next(3, 9);
                _pause = true;
                Begin(0.35f, 0.9f);
                return;
            }
            _hiss = !_pause && !_hiss && _random.Next(3) == 0;
            _pause = false;
            if (_hiss)
            {
                Begin(0.05f, 0.1f);
                return;
            }
            Begin(0.12f, 0.28f);
            _pitch = 95f + 60f * (float)_random.NextDouble();
            int vowel = _random.Next(Vowels.GetLength(0));
            for (int f = 0; f < Formants; f++)
            {
                float radius = (float)Math.Exp(-Math.PI * (70f + 30f * f) / Rate), angle = (float)(2.0 * Math.PI * Vowels[vowel, f] / Rate);
                _turn[f] = 2f * radius * (float)Math.Cos(angle);
                _keep[f] = radius * radius;
                _gain[f] = Loudness[f] * (1f - radius) * 2f * (float)Math.Sin(angle);
            }
        }

        private void Begin(float shortest, float longest) => _left = _length = (int)((shortest + (longest - shortest) * (float)_random.NextDouble()) * Rate);
    }
}
