using System;
using GameZombie.Net;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>What the HUD and the settings show of the microphone.</summary>
    internal struct VoiceView
    {
        public MicMode Mode;
        public MicState State;
        /// <summary>The chosen device is gone and the default one took its place.</summary>
        public bool FellBack;
        /// <summary>The microphone is on and the player is alive in a match.</summary>
        public bool InMatch;
        public bool KeyHeld;
        /// <summary>The player still has to be told what the microphone does.</summary>
        public bool Unexplained;
        /// <summary>What the microphone hears, 0 to 255, and as a place on the scale of the threshold, 0 to 1.</summary>
        public byte Heard;
        public float Meter;
        /// <summary>What the match gets: silence unless the player wants to be heard.</summary>
        public byte Level;
        /// <summary>There are others in the room and the player lets them hear him, and right now his voice is on its way to them.</summary>
        public bool ToTeam, Sending;

        public bool Broken => State == MicState.NoSignal || State == MicState.NoDevice || State == MicState.Failed;
    }

    /// <summary>
    /// The player's voice on its way into the match and to the team. The microphone is open only while it is switched on, the
    /// window is in front, and the player lives in a match, has the settings on the screen, or lets a room hear him. Only
    /// loudness leaves this class, with one exception: <see cref="SpeakTo"/> gets the sound, and only while the player allows it.
    /// </summary>
    internal sealed class PlayerVoice
    {
        /// <summary>The player's own shots come back through the loudspeakers.</summary>
        private const float OwnShotSeconds = 0.35f;
        /// <summary>The ring of a device holds one second. After a frame of half of it nobody knows how much is missing.</summary>
        private const float LostFrame = 0.5f;
        /// <summary>A gap between two words is no silence on the screen.</summary>
        private const float SignSeconds = 0.3f;
        /// <summary>As loud as somebody talks.</summary>
        private const byte UsualLevel = 100;

        private readonly SettingsStore _settings;
        private readonly byte? _fixed;
        private readonly bool _recording;
        private readonly VoiceSender _sender;
        private MicrophoneInput _input;
        private HandleVoice _team;
        private string _device;
        private float _shotLeft, _signLeft;
        private bool _playing, _held, _blocked, _key, _open;
        private byte _spoken;

        /// <param name="microphone">Null when a machine plays: it must never listen to the room.</param>
        /// <param name="fixedLevel">Takes the place of a microphone (-gz-voice).</param>
        /// <param name="recording">
        /// The microphone is a file (-gz-voice-wav): always on and heard by the team, whatever the settings say. Of several games on
        /// one machine only one is in front, and the others open their menu; a recording goes on behind it.
        /// </param>
        public PlayerVoice(SettingsStore settings, IMicrophone microphone, byte? fixedLevel = null, bool recording = false)
        {
            _settings = settings;
            _fixed = fixedLevel;
            _recording = recording && !fixedLevel.HasValue;
            _sender = new VoiceSender((in VoicePacket packet) => _team?.Invoke(packet));
            Use(fixedLevel.HasValue ? null : microphone);
        }

        /// <summary>Shown instead of the truth, for pictures of states that are hard to reach. The match never gets it.</summary>
        public VoiceView? Staged { get; set; }
        public VoiceView View => Staged ?? Now;
        public string[] Devices => _input?.Names ?? Array.Empty<string>();

        private MicMode Mode => _fixed.HasValue || _recording ? MicMode.Open : _settings.Current.micMode;
        private bool ToTeam => _team != null && _input != null && Mode != MicMode.Off && (_recording || _settings.Current.voiceToTeam);
        private bool IsPerson => !_fixed.HasValue && !_recording;

        private VoiceView Now
        {
            get
            {
                MicState state = _fixed.HasValue ? MicState.Listening : _input?.State ?? MicState.Closed;
                byte heard = _fixed ?? (state == MicState.Listening ? _input.Meter.Level(_settings.Current.micThreshold) : (byte)0);
                return new VoiceView
                {
                    Mode = Mode, State = state, FellBack = _input != null && _input.FellBack, InMatch = _playing && Mode != MicMode.Off, KeyHeld = _playing ? _held : _key,
                    Unexplained = IsPerson && !_settings.Current.micHintShown && state == MicState.Listening,
                    Heard = heard, Meter = state == MicState.Listening && _input != null ? _input.Meter.Position : 0f,
                    Level = _blocked || Mode == MicMode.Off || Mode == MicMode.Hold && !_held ? (byte)0 : heard,
                    ToTeam = ToTeam, Sending = _signLeft > 0f
                };
            }
        }

        /// <param name="playing">The player lives in a match, also while it is paused.</param>
        /// <param name="tuning">The settings are open.</param>
        /// <param name="keyHeld">For the team while the player does not live in a match. In one, Speak has the key.</param>
        public void Update(float dt, bool playing, bool tuning, bool focused, bool keyHeld = false)
        {
            _playing = playing;
            _key = keyHeld;
            _shotLeft = Mathf.Max(0f, _shotLeft - dt);
            _signLeft = Mathf.Max(0f, _signLeft - dt);
            if (_input == null) return;
            bool toTeam = ToTeam;
            if (!toTeam || dt > LostFrame) Hush();
            if (Mode == MicMode.Off || !focused && !_recording || !playing && !tuning && !toTeam)
            {
                Close();
                return;
            }
            if (_input.State == MicState.Closed || _device != _settings.Current.micDevice) Retry();
            _input.Update(dt, _shotLeft > 0f);
            // It is being opened anew, and what it misses meanwhile is missing for the team as well.
            if (_input.State != MicState.Listening) Hush();
        }

        /// <summary>Once per frame of a match.</summary>
        /// <param name="blocked">A menu is open or the player is dead: nothing they do reaches the match.</param>
        /// <returns>How loud the player is for the match, 0 to 255.</returns>
        public byte Speak(bool keyHeld, bool blocked)
        {
            _held = keyHeld && !blocked;
            _blocked = blocked;
            return Now.Level;
        }

        /// <param name="team">The room the player is in now, or null when nobody is there. Then not even a packet is made.</param>
        public void SpeakTo(HandleVoice team)
        {
            Hush();
            _team = team;
        }

        public void OwnShot() => _shotLeft = OwnShotSeconds;

        public void Retry()
        {
            Hush();
            _device = _settings.Current.micDevice;
            _input?.Open(_device);
        }

        public void Close()
        {
            Hush();
            if (_input != null && _input.State != MicState.Closed) _input.Close();
        }

        public void Explained()
        {
            if (IsPerson && !_settings.Current.micHintShown) _settings.Edit(s => s.micHintShown = true);
        }

        /// <summary>Listens to another device from now on. Tests must never open the real one.</summary>
        internal void Use(IMicrophone microphone)
        {
            Close();
            _input = microphone == null ? null : new MicrophoneInput(microphone) { Heard = Pass };
        }

        // To the team -------------------------------------------------------------------------------

        private void Pass(float[] block, bool old)
        {
            if (!ToTeam) return;
            _open = true;
            _sender.Add(block, old ? (byte)0 : LevelForTeam());
            if (_sender.IsSpeaking) _signLeft = SignSeconds;
        }

        /// <summary>
        /// Whoever lives is heard by his mates exactly when the match hears him, so there is no whispering behind an open menu.
        /// In the lobby, while a match loads, in the results and among the dead only the key counts.
        /// </summary>
        private byte LevelForTeam()
        {
            if (_playing && _blocked && !_recording || Mode == MicMode.Hold && !(_playing ? _held : _key)) return _spoken = 0;
            byte level = _input.Meter.Level(_settings.Current.micThreshold);
            if (_shotLeft <= 0f) return _spoken = level;
            // The meter is deaf while the player shoots. Who holds the key is still heard, and without a key whoever was speaking.
            return Math.Max(level, Mode == MicMode.Hold && _spoken == 0 ? UsualLevel : _sender.IsSpeaking ? _spoken : (byte)0);
        }

        /// <summary>Nothing more leaves from here on.</summary>
        private void Hush()
        {
            if (!_open) return;
            _open = false;
            _spoken = 0;
            _signLeft = 0f;
            _sender.Stop();
        }
    }
}
