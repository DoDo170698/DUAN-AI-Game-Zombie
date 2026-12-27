using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// Keeps the sum of all voices below full scale. Looks two milliseconds ahead, so the gain is already down when a peak
    /// arrives and nothing is cut off; below the ceiling the sound passes unchanged. Allocates nothing after construction.
    /// </summary>
    internal sealed class Limiter
    {
        /// <summary>-0.4 dB.</summary>
        public const float Ceiling = 0.955f;
        private const float LookAheadSeconds = 0.002f, ReleaseSeconds = 0.12f;

        private readonly int _ahead;
        private readonly float _release;
        private float[] _delay;
        private int _channels, _at, _hold;
        private float _gain = 1f, _target = 1f, _fall;

        public Limiter(int sampleRate)
        {
            _ahead = Mathf.Max(1, Mathf.CeilToInt(sampleRate * LookAheadSeconds));
            _release = 1f - Mathf.Exp(-1f / (sampleRate * ReleaseSeconds));
            Prepare(2);
        }

        public int LookAhead => _ahead;
        public float Gain => _gain;

        private void Prepare(int channels)
        {
            _channels = channels;
            _delay = new float[_ahead * channels];
            _at = 0;
        }

        public void Process(float[] data, int channels)
        {
            // Only when the speaker setup changes.
            if (channels != _channels) Prepare(channels);
            for (int i = 0; i < data.Length; i += channels)
            {
                float peak = 0f;
                for (int c = 0; c < channels; c++) peak = Mathf.Max(peak, Mathf.Abs(data[i + c]));
                if (peak > Ceiling)
                {
                    float needed = Ceiling / peak;
                    if (needed < _target)
                    {
                        _target = needed;
                        // The steepest fall still pending wins, so every earlier peak is met as well.
                        _fall = Mathf.Max(_fall, (_gain - _target) / _ahead);
                    }
                    _hold = _ahead + 1;
                }
                if (_gain > _target) _gain = Mathf.Max(_target, _gain - _fall);
                else _fall = 0f;
                if (_hold > 0) _hold--;
                else
                {
                    _target = 1f;
                    _gain += (1f - _gain) * _release;
                }
                for (int c = 0; c < channels; c++)
                {
                    float late = _delay[_at + c];
                    _delay[_at + c] = data[i + c];
                    // The clamp only catches rounding.
                    data[i + c] = Mathf.Clamp(late * _gain, -Ceiling, Ceiling);
                }
                _at = (_at + channels) % _delay.Length;
            }
        }
    }

    /// <summary>On the AudioListener, where Unity hands over the finished mix. There is no AudioMixer in this project.</summary>
    [RequireComponent(typeof(AudioListener))]
    internal sealed class MasterLimiter : MonoBehaviour
    {
        private Limiter _limiter;
        private MixRecorder _recorder;

        private void Awake()
        {
            string path = AutomationOptions.FromCommandLine().MixPath;
            if (path != null)
            {
                _recorder = new MixRecorder(path, AudioSettings.outputSampleRate);
                Debug.Log("Recording the mix since " + System.DateTime.Now.ToString("HH:mm:ss.fff") + " to " + path);
            }
            _limiter = new Limiter(AudioSettings.outputSampleRate);
        }

        private void Update() => _recorder?.Save();

        // Audio thread.
        private void OnAudioFilterRead(float[] data, int channels)
        {
            if (_limiter == null) return;
            _limiter.Process(data, channels);
            _recorder?.Push(data, channels);
        }

        private void OnDestroy()
        {
            if (_recorder == null) return;
            if (_recorder.Dropped > 0) Debug.LogWarning("The recorded mix misses " + _recorder.Dropped + " samples.");
            _recorder.Dispose();
            _recorder = null;
        }
    }
}
