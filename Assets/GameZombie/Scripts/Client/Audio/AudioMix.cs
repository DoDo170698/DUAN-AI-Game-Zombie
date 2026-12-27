using System;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// Gain of every bus, with ducking. Several causes at once take the lowest gain instead of adding up, and every change
    /// is a ramp. Volumes are linear, causes are given in decibels.
    /// </summary>
    internal sealed class AudioMix
    {
        private static readonly float[] BaseGain = { 0.8f, 0.75f, 0.9f, 1f, 0.7f, 0.85f, 0.56f, 0.55f, 0.8f, 1f };

        private sealed class Duck
        {
            public float Gain = 1f, Target, Attack, HoldLeft, Release;
        }

        private readonly Duck[,] _ducks;
        private readonly float[] _gains = new float[BaseGain.Length];

        /// <param name="causes">How many independent reasons to duck there are.</param>
        public AudioMix(int causes)
        {
            _ducks = new Duck[causes, BaseGain.Length];
            Array.Copy(BaseGain, _gains, _gains.Length);
        }

        public float Gain(AudioBus bus) => _gains[(int)bus];

        /// <summary>Lowers a bus for a while. The same cause again starts its hold time anew.</summary>
        public void Lower(int cause, AudioBus bus, float decibels, float attack, float hold, float release)
        {
            Duck duck = _ducks[cause, (int)bus] ??= new Duck();
            duck.Target = Mathf.Pow(10f, decibels / 20f);
            duck.Attack = attack;
            duck.HoldLeft = hold;
            duck.Release = release;
        }

        public void Update(float dt)
        {
            for (int bus = 0; bus < _gains.Length; bus++)
            {
                float lowest = 1f;
                for (int cause = 0; cause < _ducks.GetLength(0); cause++)
                {
                    Duck duck = _ducks[cause, bus];
                    if (duck == null) continue;
                    bool holding = duck.HoldLeft > 0f;
                    float step = (1f - duck.Target) * dt / Mathf.Max(0.001f, holding ? duck.Attack : duck.Release);
                    duck.Gain = Mathf.MoveTowards(duck.Gain, holding ? duck.Target : 1f, step);
                    if (duck.Gain <= duck.Target + 0.001f || !holding) duck.HoldLeft -= dt;
                    lowest = Mathf.Min(lowest, duck.Gain);
                }
                _gains[bus] = BaseGain[bus] * lowest;
            }
        }
    }
}
