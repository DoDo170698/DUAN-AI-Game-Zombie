using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>Interface sounds and menu music. They keep playing while the match is paused.</summary>
    internal sealed class UiAudio
    {
        private const int Voices = 3;
        private const float MusicIn = 2f, MusicOut = 1f;
        // Base gains of the UI and Music buses in AudioMix.
        private const float UiGain = 0.8f, MusicGain = 0.55f;
        /// <summary>What is left of the music while somebody in the lobby speaks, and how fast it goes and comes.</summary>
        private const float SpeechGain = 0.5f, SpeechIn = 0.15f, SpeechOut = 0.8f;

        private readonly AudioLibrary _library;
        private readonly AudioSource[] _sources = new AudioSource[Voices];
        private readonly AudioSource _music;
        private int _next;
        private float _musicLevel, _musicTarget, _behindSpeech = 1f;

        public UiAudio(GameObject owner, AudioLibrary library)
        {
            _library = library;
            for (int i = 0; i < Voices; i++) _sources[i] = Create(owner, "UI Voice " + i, 20);
            _music = Create(owner, "Menu Music", 0);
        }

        private static AudioSource Create(GameObject owner, string name, int priority)
        {
            AudioSource source = AudioPool.CreateSource(owner.transform, name);
            source.spatialBlend = 0f;
            source.ignoreListenerPause = true;
            source.priority = priority;
            return source;
        }

        public void Play(UiSound sound)
        {
            AudioCue cue = Cue(sound);
            if (cue == AudioCue.None) return;
            AudioCueDef def = _library.Get(cue);
            AudioSource source = _sources[_next];
            _next = (_next + 1) % Voices;
            source.clip = def.Clips[0];
            source.volume = def.Volume * UiGain;
            source.Play();
        }

        private static AudioCue Cue(UiSound sound)
        {
            switch (sound)
            {
                case UiSound.Hover: return AudioCue.UiHover;
                case UiSound.Click: return AudioCue.UiClick;
                case UiSound.Back: return AudioCue.UiBack;
                case UiSound.Toggle: return AudioCue.UiToggle;
                case UiSound.Start: return AudioCue.UiStart;
                case UiSound.VolumeTest: return AudioCue.UiVolumeTest;
                case UiSound.Reject: return AudioCue.UiReject;
                case UiSound.Notice: return AudioCue.UiNotice;
                case UiSound.Danger: return AudioCue.UiDanger;
                case UiSound.Objective: return AudioCue.UiObjective;
                case UiSound.Tick: return AudioCue.UiTick;
                default: return AudioCue.None;
            }
        }

        public void PlayMenuMusic()
        {
            _musicTarget = 1f;
            if (_music.isPlaying) return;
            _music.clip = _library.Get(AudioCue.MusicMenu).Clips[0];
            _music.loop = true;
            _music.volume = 0f;
            _music.Play();
        }

        public void StopMusic() => _musicTarget = 0f;

        /// <param name="speech">Somebody in the room speaks.</param>
        public void Update(float dt, bool speech = false)
        {
            if (!_music.isPlaying) return;
            _musicLevel = Mathf.MoveTowards(_musicLevel, _musicTarget, dt / (_musicTarget > 0f ? MusicIn : MusicOut));
            _behindSpeech = Mathf.MoveTowards(_behindSpeech, speech ? SpeechGain : 1f, dt * (1f - SpeechGain) / (speech ? SpeechIn : SpeechOut));
            _music.volume = _library.Get(AudioCue.MusicMenu).Volume * MusicGain * _musicLevel * _behindSpeech;
            if (_musicLevel <= 0f && _musicTarget <= 0f) _music.Stop();
        }
    }
}
