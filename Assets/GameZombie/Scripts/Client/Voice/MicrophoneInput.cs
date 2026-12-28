using System;
using UnityEngine;

namespace GameZombie.Client
{
    internal enum MicState { Closed, Opening, Listening, NoSignal, NoDevice, Failed }

    /// <summary>A recording device that writes into a ring in memory. Tests bring their own.</summary>
    internal interface IMicrophone
    {
        string[] Names { get; }
        /// <param name="name">Null for the default device.</param>
        bool Open(string name);
        void Close();
        /// <summary>Samples in the ring, and the one the device writes next.</summary>
        int Length { get; }
        int Position { get; }
        void Read(float[] block, int from);
    }

    /// <summary>
    /// Feeds the meter from a microphone and finds out why nothing comes. A broken microphone means silence, never an error.
    /// </summary>
    internal sealed class MicrophoneInput
    {
        private const float PatienceSeconds = 3f, StalledSeconds = 0.5f, SettledSeconds = 10f, LongestFrame = 0.1f;
        private const int MostRestarts = 3;
        /// <summary>200 ms: whoever hears that later than the rest hears it too late.</summary>
        private const int OldSamples = LoudnessMeter.SampleRate / 5;

        private readonly IMicrophone _device;
        private readonly float[] _block = new float[LoudnessMeter.BlockSize];
        private string _wanted = "";
        private int _read, _restarts;
        private float _open, _sinceBlock;
        private bool _hasSignal;

        public MicrophoneInput(IMicrophone device) => _device = device;

        public LoudnessMeter Meter { get; } = new LoudnessMeter();
        /// <summary>Gets every 20 ms right after the meter, and whether they are old because the game has stood still. The array is used again.</summary>
        public Action<float[], bool> Heard { get; set; }
        public MicState State { get; private set; }
        /// <summary>The wanted device is not there, so the default one is in use.</summary>
        public bool FellBack { get; private set; }
        public string[] Names => _device.Names;

        /// <param name="name">Empty for the default device.</param>
        public void Open(string name)
        {
            _wanted = name;
            _restarts = 0;
            Start();
        }

        public void Close()
        {
            _device.Close();
            Array.Clear(_block, 0, _block.Length);
            Meter.Reset();
            State = MicState.Closed;
            FellBack = false;
        }

        private void Start()
        {
            Close();
            string[] names = _device.Names;
            bool there = Array.IndexOf(names, _wanted) >= 0;
            FellBack = names.Length > 0 && _wanted.Length > 0 && !there;
            _read = 0;
            _open = _sinceBlock = 0f;
            _hasSignal = false;
            State = names.Length == 0 ? MicState.NoDevice : _device.Open(there ? _wanted : null) ? MicState.Opening : MicState.Failed;
        }

        /// <param name="ignore">The game itself is loud right now.</param>
        public void Update(float dt, bool ignore)
        {
            if (State != MicState.Opening && State != MicState.Listening && State != MicState.NoSignal) return;
            // A frame that took long says nothing about the device.
            dt = Mathf.Min(dt, LongestFrame);
            _open += dt;
            _sinceBlock += dt;
            // Without a ring nothing fresh comes, and after a while the device is opened again.
            int length = _device.Length;
            for (int fresh = length <= 0 ? 0 : (_device.Position - _read + length) % length; fresh >= _block.Length; fresh -= _block.Length)
            {
                _device.Read(_block, _read);
                _read = (_read + _block.Length) % length;
                _sinceBlock = 0f;
                _hasSignal = _hasSignal || HasSignal();
                Meter.Add(_block, ignore);
                Heard?.Invoke(_block, fresh > OldSamples);
            }
            if (_open > SettledSeconds) _restarts = 0;
            if (State == MicState.Opening && _sinceBlock > PatienceSeconds) Fail();
            else if (State != MicState.Opening && _sinceBlock > StalledSeconds) Restart();
            else if (State != MicState.Opening || _sinceBlock == 0f)
                // Windows sends exact zeros when the player has forbidden it to listen. Some devices also do so between words.
                State = _hasSignal || _open < PatienceSeconds ? MicState.Listening : MicState.NoSignal;
        }

        /// <summary>Pulled out, or the sound system started anew: the same device again, or the default one.</summary>
        private void Restart()
        {
            if (++_restarts > MostRestarts) Fail();
            else Start();
        }

        private void Fail()
        {
            Close();
            State = MicState.Failed;
        }

        private bool HasSignal()
        {
            foreach (float sample in _block)
                if (sample != 0f) return true;
            return false;
        }
    }

    /// <summary>The microphone of the machine. Sound stays in one second of memory and is gone when it closes.</summary>
    internal sealed class SystemMicrophone : IMicrophone
    {
        private AudioClip _ring;
        private string _name;
        private float[] _channels;
        private int _position;
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
        private static bool s_asked;
#endif

        public string[] Names
        {
            get
            {
                try
                {
                    return Microphone.devices;
                }
                catch (Exception error)
                {
                    Debug.LogWarning("Cannot list microphones: " + error.Message);
                    return Array.Empty<string>();
                }
            }
        }

        public bool Open(string name)
        {
            Close();
            _name = name;
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
            // macOS asks the player once and sends silence until the answer. After a yes the same device is opened again.
            if (!s_asked && !Application.HasUserAuthorization(UserAuthorization.Microphone))
            {
                s_asked = true;
                Application.RequestUserAuthorization(UserAuthorization.Microphone).completed += _ =>
                {
                    if (!ReferenceEquals(_ring, null) && Application.HasUserAuthorization(UserAuthorization.Microphone)) Open(_name);
                };
            }
#endif
            try
            {
                _ring = Microphone.Start(name, true, 1, LoudnessMeter.SampleRate);
            }
            catch (Exception error)
            {
                Debug.LogWarning("Cannot open the microphone: " + error.Message);
            }
            if (_ring == null) return false;
            _channels = _ring.channels > 1 ? new float[_ring.channels * LoudnessMeter.BlockSize] : null;
            _position = 0;
            return true;
        }

        public void Close()
        {
            // Unity may have taken the clip away when the sound system started anew. The device records all the same.
            if (ReferenceEquals(_ring, null)) return;
            Microphone.End(_name);
            if (_ring != null) UnityEngine.Object.Destroy(_ring);
            _ring = null;
            _channels = null;
        }

        public int Length => _ring == null ? 0 : _ring.samples;
        public int Position => _position = Microphone.IsRecording(_name) ? Microphone.GetPosition(_name) : _position;

        public void Read(float[] block, int from)
        {
            _ring.GetData(_channels ?? block, from);
            if (_channels == null) return;
            int count = _channels.Length / block.Length;
            for (int i = 0; i < block.Length; i++) block[i] = _channels[i * count];
        }
    }
}
