using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>What the boss and the circles of stage lights sound like. His steps are in <see cref="SpecialAudio"/>, his tune in <see cref="MusicDirector"/>.</summary>
    internal sealed class BossAudio
    {
        private const float CutFade = 0.05f, SpeakerHeight = 2f, LightHeight = 2f;

        private readonly AudioContext _audio;
        /// <summary>In the last stage a second wave winds up while the first one is still on its way.</summary>
        private readonly VoiceHandle[] _windups = new VoiceHandle[2];
        private readonly CircleMode[] _circles;
        private VoiceHandle _shorted;
        private int _nextWindup;
        private bool _seenShorted;

        public BossAudio(AudioContext audio)
        {
            _audio = audio;
            _circles = new CircleMode[Mathf.Max(audio.View.Level.Circles.Count, audio.View.Boss.CircleCount)];
        }

        public void OnEvent(in GameplayEvent e)
        {
            switch (e.Type)
            {
                case GameplayEventType.BossWaveWindup:
                    _nextWindup = 1 - _nextWindup;
                    _audio.Pool.Stop(ref _windups[_nextWindup], CutFade);
                    _windups[_nextWindup] = _audio.Pool.PlayAt(AudioCue.ShowmanWaveWindup, Speakers(e.Position));
                    break;
                case GameplayEventType.BossWave: _audio.Pool.PlayAt(AudioCue.ShowmanWave, Speakers(e.Position)); break;
                case GameplayEventType.BossShorted:
                    Cut();
                    _shorted = _audio.Pool.PlayAt(AudioCue.ShowmanShort, Speakers(e.Position));
                    break;
                case GameplayEventType.BossSpeakerBroken:
                    Cut();
                    _audio.Pool.PlayAt(AudioCue.ShowmanSpeakerBreak, Speakers(e.Position));
                    break;
                case GameplayEventType.BossKilled:
                    Cut();
                    _audio.Pool.PlayAt(AudioCue.ShowmanDeath, Speakers(e.Position));
                    break;
                case GameplayEventType.BossChorus: _audio.Pool.PlayAt(AudioCue.HordeHowl, Speakers(e.Position)); break;
                case GameplayEventType.SwitchThrown: _audio.Pool.PlayAt(AudioCue.CircleOn, Lights(e.TargetId, e.Position)); break;
                case GameplayEventType.SwitchBurnt: _audio.Pool.PlayAt(AudioCue.CircleBurn, e.Position); break;
            }
        }

        public void Update()
        {
            IBossView boss = _audio.View.Boss;
            ref readonly BossState state = ref boss.State;
            if (state.Act != BossAct.None)
            {
                Vector3 body = Speakers(_audio.View.Zombies.Get(state.Slot).Position);
                foreach (VoiceHandle windup in _windups) _audio.Pool.Move(windup, body, 1f);
                _audio.Pool.Move(_shorted, body, 1f);
            }
            // He may come to himself early without anything having broken. The event can be ahead of the state.
            bool shorted = state.Act == BossAct.Shorted;
            if (_seenShorted && !shorted) _audio.Pool.Stop(ref _shorted, CutFade);
            _seenShorted = shorted;
            for (int i = 0; i < _circles.Length && i < boss.CircleCount; i++)
            {
                CircleMode mode = boss.Circle(i).Mode;
                if (_circles[i] == CircleMode.Powered && (mode == CircleMode.Cooling || mode == CircleMode.Ready))
                    _audio.Pool.PlayAt(AudioCue.CircleOff, Lights(i, _audio.Listener.position));
                _circles[i] = mode;
            }
        }

        public void StopLoops() => Cut(0.6f);

        private void Cut(float fade = CutFade)
        {
            for (int i = 0; i < _windups.Length; i++) _audio.Pool.Stop(ref _windups[i], fade);
            _audio.Pool.Stop(ref _shorted, fade);
            _seenShorted = false;
        }

        private static Vector3 Speakers(Vector3 feet) => feet + Vector3.up * SpeakerHeight;

        private Vector3 Lights(int circle, Vector3 otherwise) =>
            circle >= 0 && circle < _audio.View.Level.Circles.Count ? _audio.View.Level.Circles[circle].Center + Vector3.up * LightHeight : otherwise;
    }
}
