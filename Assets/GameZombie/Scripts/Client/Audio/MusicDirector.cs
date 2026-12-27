using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// Five stems of the same length that start together and run through the whole match; only their volumes change, so
    /// they never drift apart (08-audio-plan.md section 5). The boss brings three of his own, which take their place.
    /// </summary>
    internal sealed class MusicDirector
    {
        private const int Stems = 5;
        private const double BarSeconds = 2.5;
        private const float RiseSeconds = 1f, FallSeconds = 4f, EndSeconds = 0.6f, StartDelay = 0.2f, LastWaveSeconds = 45f, BossSeconds = 1f, LayerSeconds = 0.35f;

        private readonly AudioContext _audio;
        private readonly AudioLibrary _library;
        private readonly AudioSource[] _stems = new AudioSource[Stems];
        private readonly AudioSource[] _bossStems = new AudioSource[BossFight.Layers];
        private readonly float[] _bossLevels = new float[BossFight.Layers];
        private readonly float _bossVolume;
        private readonly AudioSource _stinger;
        private readonly float[] _levels = new float[Stems], _targets = new float[Stems], _wanted = new float[Stems];
        private double _started, _barAt;
        private bool _hordeStarted, _ended, _bossPlaying;
        private float _stingerVolume;

        public MusicDirector(AudioContext audio, Transform parent, AudioLibrary library)
        {
            _audio = audio;
            _library = library;
            for (int i = 0; i < Stems; i++) _stems[i] = Stem(parent, (AudioCue)((int)AudioCue.MusicExplore + i));
            for (int i = 0; i < BossFight.Layers; i++) _bossStems[i] = Stem(parent, (AudioCue)((int)AudioCue.MusicBossFloor + i));
            _bossVolume = library.Get(AudioCue.MusicBossFloor).Volume;
            _stinger = AudioPool.CreateSource(parent, "Stinger");
            _stinger.spatialBlend = 0f;
            _stinger.priority = 0;
            _started = AudioSettings.dspTime + StartDelay;
            foreach (AudioSource stem in _stems) stem.PlayScheduled(_started);
        }

        private AudioSource Stem(Transform parent, AudioCue cue)
        {
            AudioCueDef def = _library.Get(cue);
            AudioSource stem = AudioPool.CreateSource(parent, cue.ToString());
            stem.clip = def.Clips[0];
            stem.loop = true;
            stem.spatialBlend = 0f;
            stem.priority = def.Priority;
            stem.volume = 0f;
            return stem;
        }

        internal bool BossPlaying => _bossPlaying;
        internal float BossLevel(int layer) => _bossLevels[layer];

        public void OnEvent(in GameplayEvent e)
        {
            switch (e.Type)
            {
                case GameplayEventType.HordeStarted: _hordeStarted = true; break;
                case GameplayEventType.PacingChanged when e.Param != (byte)PacingPhase.Peak: _hordeStarted = false; break;
                case GameplayEventType.HordeWarning: Sting(AudioCue.StingerHorde); break;
                case GameplayEventType.RescueArrived: Sting(AudioCue.StingerRescue); break;
                case GameplayEventType.MatchEnded:
                    _ended = true;
                    Sting(e.Param == (byte)MatchResult.Won ? AudioCue.MusicVictory : AudioCue.MusicDefeat);
                    break;
            }
        }

        private void Sting(AudioCue cue)
        {
            AudioCueDef def = _library.Get(cue);
            _stinger.clip = def.Clips[0];
            _stingerVolume = def.Volume;
            _stinger.Play();
        }

        /// <summary>In the order Explore, Tension, HordeDrums, HordeStrings, Holdout.</summary>
        internal static void Levels(MatchPhase phase, PacingPhase pacing, float intensity, bool hordeStarted, bool lastWave, float[] levels)
        {
            void Set(float explore, float tension, float drums, float strings, float holdout) =>
                (levels[0], levels[1], levels[2], levels[3], levels[4]) = (explore, tension, drums, strings, holdout);
            if (phase == MatchPhase.Ended) Set(0f, 0f, 0f, 0f, 0f);
            else if (phase == MatchPhase.SafeRoom) Set(0.5f, 0f, 0f, 0f, 0f);
            else if (phase == MatchPhase.Boarding) Set(0f, 0.6f, 1f, 1f, 1f);
            else if (phase == MatchPhase.Holdout) Set(0f, 0.6f, lastWave ? 1f : 0.8f, lastWave ? 0.9f : 0.6f, 0.8f);
            else if (pacing == PacingPhase.Peak && hordeStarted) Set(0.2f, 0.5f, 1f, 0.8f, 0f);
            else if (pacing == PacingPhase.BuildUp || pacing == PacingPhase.Peak) Set(0.57f, Mathf.Clamp(intensity / 55f, 0f, 0.8f), 0f, 0f, 0f);
            else Set(0.65f, 0f, 0f, 0f, 0f);
        }

        public void Update(float dt)
        {
            IMatchView view = _audio.View;
            bool lastWave = view.Match.PhaseTimeLeft < LastWaveSeconds;
            Levels(_ended ? MatchPhase.Ended : view.Match.Phase, view.Pacing, view.TeamIntensity, _hordeStarted, lastWave, _wanted);
            // Two tunes at once are none: the match falls silent for the boss, and until the bus is there.
            bool boss = view.Match.Phase == MatchPhase.Holdout && _audio.HasBoss;
            if (boss) System.Array.Clear(_wanted, 0, Stems);
            // Louder music waits for the next bar; softer music may begin at once.
            double now = AudioSettings.dspTime;
            bool bar = now >= _barAt;
            if (bar) _barAt = _started + (System.Math.Floor((now - _started) / BarSeconds) + 1) * BarSeconds;
            float gain = _audio.Mix.Gain(AudioBus.Music);
            for (int i = 0; i < Stems; i++)
            {
                if (bar || _wanted[i] < _targets[i]) _targets[i] = _wanted[i];
                float seconds = _ended ? EndSeconds : _targets[i] > _levels[i] ? RiseSeconds : boss ? BossSeconds : FallSeconds;
                _levels[i] = Mathf.MoveTowards(_levels[i], _targets[i], dt / seconds);
                _stems[i].volume = _levels[i] * gain;
            }
            _stinger.volume = _stingerVolume * gain;
            Boss(now, dt, gain);
        }

        /// <summary>His layers start as one on a bar of the match music and stop as one; in between only their volumes change.</summary>
        private void Boss(double now, float dt, float gain)
        {
            bool on = _audio.Fight.On && !_ended;
            if (on && !_bossPlaying)
            {
                double start = _barAt - now < StartDelay ? _barAt + BarSeconds : _barAt;
                for (int i = 0; i < BossFight.Layers; i++)
                {
                    _bossLevels[i] = _audio.Fight.Level(i);
                    _bossStems[i].PlayScheduled(start);
                }
                _bossPlaying = true;
            }
            if (!_bossPlaying) return;
            float loudest = 0f;
            for (int i = 0; i < BossFight.Layers; i++)
            {
                _bossLevels[i] = Mathf.MoveTowards(_bossLevels[i], on ? _audio.Fight.Level(i) : 0f, dt / (_ended ? EndSeconds : LayerSeconds));
                _bossStems[i].volume = _bossLevels[i] * _bossVolume * gain;
                loudest = Mathf.Max(loudest, _bossLevels[i]);
            }
            if (on || loudest > 0f) return;
            foreach (AudioSource stem in _bossStems) stem.Stop();
            _bossPlaying = false;
        }
    }
}
