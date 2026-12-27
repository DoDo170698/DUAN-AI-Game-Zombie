using System;
using System.IO;
using GameZombie.Net;

namespace GameZombie.Client
{
    /// <summary>
    /// Plays a recording over and over instead of listening (-gz-voice-wav), so that several games on one machine can talk to
    /// each other with nobody there.
    /// </summary>
    internal sealed class TestMicrophone : IMicrophone
    {
        /// <summary>Instead of a file: words made by the machine, and how loud they are, as in "synth:-40".</summary>
        public const string Synthetic = "synth";
        private const int SyntheticSeconds = 60;

        private readonly float[] _sound;
        private readonly Func<double> _clock;
        private double _opened;

        /// <param name="sound">At LoudnessMeter.SampleRate.</param>
        /// <param name="clock">Seconds.</param>
        public TestMicrophone(float[] sound, Func<double> clock)
        {
            // A device has at least one second in its ring.
            _sound = sound.Length >= LoudnessMeter.SampleRate ? sound : Padded(sound, LoudnessMeter.SampleRate);
            _clock = clock;
        }

        public string[] Names { get; } = { "Recording" };
        public int Length => _sound.Length;
        public int Position => (int)((long)((_clock() - _opened) * LoudnessMeter.SampleRate) % _sound.Length);

        public bool Open(string name)
        {
            _opened = _clock();
            return true;
        }

        public void Close() { }

        public void Read(float[] block, int from)
        {
            for (int i = 0; i < block.Length; i++) block[i] = _sound[(from + i) % _sound.Length];
        }

        /// <param name="source">A WAV file, or Synthetic.</param>
        /// <param name="seed">Another one speaks other words.</param>
        /// <exception cref="ArgumentException">Not a sound this can read.</exception>
        public static float[] Load(string source, int seed)
        {
            if (source != Synthetic && !source.StartsWith(Synthetic + ":", StringComparison.Ordinal)) return ReadWave(File.ReadAllBytes(source));
            float decibels = -20f;
            if (source != Synthetic && !float.TryParse(source.Substring(Synthetic.Length + 1), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out decibels))
                throw new ArgumentException(source + " needs a loudness in decibels, for example " + Synthetic + ":-40.");
            var sound = new float[SyntheticSeconds * LoudnessMeter.SampleRate];
            new SyntheticVoice(seed, decibels).Fill(sound);
            return sound;
        }

        /// <summary>PCM of 16 bits with any rate and number of channels.</summary>
        internal static float[] ReadWave(byte[] file)
        {
            bool Has(int at, string tag) => at + 4 <= file.Length && file[at] == tag[0] && file[at + 1] == tag[1] && file[at + 2] == tag[2] && file[at + 3] == tag[3];
            int channels = 0, rate = 0;
            if (Has(0, "RIFF") && Has(8, "WAVE"))
                for (long next = 12; next + 8 <= file.Length;)
                {
                    int at = (int)next;
                    // Whoever writes a file without knowing its end puts the largest number here.
                    uint size = BitConverter.ToUInt32(file, at + 4);
                    // The kind of an extensible header stands behind it; its samples may still be plain 16 bits.
                    if (Has(at, "fmt ") && size >= 16 && at + 24 <= file.Length && BitConverter.ToInt16(file, at + 22) == 16 && BitConverter.ToInt16(file, at + 8) != 3)
                        (channels, rate) = (BitConverter.ToInt16(file, at + 10), BitConverter.ToInt32(file, at + 12));
                    if (Has(at, "data") && channels > 0 && rate > 0) return Resampled(file, at + 8, (int)Math.Min(size, file.Length - at - 8) / (2 * channels), channels, rate);
                    next = at + 8L + size + (size & 1);
                }
            throw new ArgumentException("Not a WAV file with 16 bits per sample.");
        }

        /// <summary>Every sample is the mean of the time it stands for, which is enough to test with.</summary>
        private static float[] Resampled(byte[] file, int from, int frames, int channels, int rate)
        {
            float Frame(int frame)
            {
                int sum = 0;
                for (int c = 0; c < channels; c++) sum += BitConverter.ToInt16(file, from + 2 * (Math.Min(frame, frames - 1) * channels + c));
                return sum / (32768f * channels);
            }
            if (frames == 0) throw new ArgumentException("There is nothing in the WAV file.");
            var sound = new float[(int)((long)frames * LoudnessMeter.SampleRate / rate)];
            double step = (double)rate / LoudnessMeter.SampleRate;
            for (int i = 0; i < sound.Length; i++)
            {
                double at = i * step;
                int first = (int)at, last = (int)(at + step);
                if (last - first <= 1)
                {
                    sound[i] = Frame(first) + (Frame(first + 1) - Frame(first)) * (float)(at - first);
                    continue;
                }
                float sum = 0f;
                for (int frame = first; frame < last; frame++) sum += Frame(frame);
                sound[i] = sum / (last - first);
            }
            return sound;
        }

        private static float[] Padded(float[] sound, int length)
        {
            Array.Resize(ref sound, length);
            return sound;
        }
    }
}
