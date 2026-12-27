using System;
using System.IO;
using System.Text;
using System.Threading;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// Saves the finished mix as a 16-bit WAV file (-gz-record-mix), so its loudness can be measured and a film of a match
    /// has sound. The audio thread only copies into a ring; the main thread writes the file. Nothing is allocated meanwhile.
    /// </summary>
    internal sealed class MixRecorder : IDisposable
    {
        private const int HeaderBytes = 44, SecondsOfSpace = 8;

        private readonly float[] _ring;
        private readonly byte[] _bytes = new byte[1 << 15];
        private readonly FileStream _file;
        private readonly int _sampleRate;
        private int _channels;
        private long _pushed, _saved, _dropped;

        public MixRecorder(string path, int sampleRate)
        {
            path = Path.GetFullPath(path);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            _sampleRate = sampleRate;
            _ring = new float[sampleRate * 2 * SecondsOfSpace];
            _file = new FileStream(path, FileMode.Create, FileAccess.Write);
            _file.Write(new byte[HeaderBytes], 0, HeaderBytes);
        }

        /// <summary>Samples thrown away because the main thread stood still for longer than the ring lasts.</summary>
        public long Dropped => Volatile.Read(ref _dropped);

        /// <summary>Audio thread.</summary>
        public void Push(float[] data, int channels)
        {
            _channels = channels;
            long at = _pushed;
            if (at + data.Length - Volatile.Read(ref _saved) > _ring.Length)
            {
                Volatile.Write(ref _dropped, _dropped + data.Length);
                return;
            }
            for (int i = 0; i < data.Length; i++) _ring[(int)((at + i) % _ring.Length)] = data[i];
            Volatile.Write(ref _pushed, at + data.Length);
        }

        /// <summary>Main thread, every frame.</summary>
        public void Save()
        {
            long end = Volatile.Read(ref _pushed);
            while (_saved < end)
            {
                int count = (int)Math.Min(end - _saved, _bytes.Length / 2);
                for (int i = 0; i < count; i++)
                {
                    float value = Mathf.Clamp(_ring[(int)((_saved + i) % _ring.Length)], -1f, 1f);
                    short sample = (short)Mathf.RoundToInt(value * short.MaxValue);
                    _bytes[2 * i] = (byte)sample;
                    _bytes[2 * i + 1] = (byte)(sample >> 8);
                }
                _file.Write(_bytes, 0, count * 2);
                Volatile.Write(ref _saved, _saved + count);
            }
        }

        public void Dispose()
        {
            Save();
            int channels = Math.Max(1, _channels), dataBytes = (int)(_file.Length - HeaderBytes);
            _file.Position = 0;
            using (var header = new BinaryWriter(_file, Encoding.ASCII))
            {
                header.Write(Encoding.ASCII.GetBytes("RIFF"));
                header.Write(HeaderBytes - 8 + dataBytes);
                header.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                header.Write(16);
                header.Write((short)1);
                header.Write((short)channels);
                header.Write(_sampleRate);
                header.Write(_sampleRate * channels * 2);
                header.Write((short)(channels * 2));
                header.Write((short)16);
                header.Write(Encoding.ASCII.GetBytes("data"));
                header.Write(dataBytes);
            }
        }
    }
}
