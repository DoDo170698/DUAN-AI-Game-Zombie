using System;
using GameZombie.Net;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// How loud the player speaks, from 20 ms of microphone at a time. Goes up at once and down slowly, so the gaps between
    /// syllables are not silence. It keeps levels only, never the sound. 0 dB is a sine of full scale.
    /// </summary>
    internal sealed class LoudnessMeter
    {
        /// <summary>The team gets the same samples, so nothing has to be converted on the way.</summary>
        public const int SampleRate = VoiceFormat.SampleRate, BlockSize = VoiceFormat.BlockSamples;

        // Both ends of the threshold setting. From the threshold up to a scream the level for the match grows evenly with the decibels.
        private const float QuietestDb = -70f, LoudestDb = 0f, ScreamDb = -6f, ShortestSpanDb = 12f;
        private const float SilenceDb = -100f, FallDbPerBlock = 3f;
        // Steady noise, a fan or the music of the game, stays silence: a voice must stand out from the quietest moment of the last
        // two seconds. The limit lets a scream without a pause through.
        private const int BackgroundBlocks = 100;
        private const float AboveBackgroundDb = 12f, MostExtraDb = 15f;

        private readonly float[] _recent = new float[BackgroundBlocks];
        private int _next;
        private float _previousDb, _db;

        public LoudnessMeter() => Reset();

        public void Reset()
        {
            Array.Fill(_recent, float.PositiveInfinity);
            _previousDb = _db = SilenceDb;
        }

        /// <param name="ignore">Something else is loud right now. The level only falls and the background is not learned.</param>
        public void Add(float[] block, bool ignore = false)
        {
            float sum = 0f, squares = 0f;
            for (int i = 0; i < BlockSize; i++)
            {
                sum += block[i];
                squares += block[i] * block[i];
            }
            float mean = sum / BlockSize;
            // Without the mean, because cheap microphones add a constant. The limits also catch samples that are not numbers.
            float power = Mathf.Min(Mathf.Max(2f * (squares / BlockSize - mean * mean), 1e-10f), 4f);
            float db = 10f * Mathf.Log10(power);
            // One loud block alone is a click of the mouse or a key.
            float heard = ignore ? SilenceDb : Mathf.Min(db, _previousDb);
            _previousDb = db;
            _db = Mathf.Max(heard, _db - FallDbPerBlock);
            if (ignore) return;
            _recent[_next] = db;
            _next = (_next + 1) % BackgroundBlocks;
        }

        /// <summary>Place on the scale of the threshold setting, 0 to 1.</summary>
        public float Position => Mathf.InverseLerp(QuietestDb, LoudestDb, _db);

        /// <summary>For <see cref="SurvivorCommand.Voice"/>: 0 below the threshold, 255 for a scream.</summary>
        public byte Level(int threshold)
        {
            float from = Mathf.Lerp(QuietestDb, LoudestDb, threshold / 100f);
            float background = float.PositiveInfinity;
            foreach (float db in _recent) background = Mathf.Min(background, db);
            if (_db < Mathf.Clamp(background + AboveBackgroundDb, from, from + MostExtraDb)) return 0;
            float scream = Mathf.Max(ScreamDb, from + ShortestSpanDb);
            return (byte)Mathf.RoundToInt(Mathf.Lerp(1f, 255f, Mathf.InverseLerp(from, scream, _db)));
        }
    }

    /// <summary>Goes up at once and down only after a moment, so the words on the screen do not flicker.</summary>
    internal struct SteadyLoudness
    {
        private const float HoldSeconds = 0.3f;

        private VoiceLoudness _shown;
        private float _left;

        public VoiceLoudness Next(VoiceLoudness now, float dt)
        {
            _left -= dt;
            if (now < _shown && _left > 0f) return _shown;
            _shown = now;
            _left = HoldSeconds;
            return _shown;
        }
    }
}
