using System;
using GameZombie.Sim;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GameZombie.Client
{
    /// <summary>
    /// A horde of 150 must not become 150 voices: a few single voices near the listener, two crowd loops for the mass in
    /// front and behind, one for the distance (08-audio-plan.md section 4).
    /// </summary>
    internal sealed class ZombieAudio
    {
        private const float ScanPeriod = 0.2f, NearRange = 45f, FarRange = 90f, VoiceRange = 25f, IdlePause = 0.35f;
        private const float StepStride = 0.7f, StepRange = 14f, PainChance = 0.25f, DeathChance = 0.6f, FallDelay = 0.45f, Smoothing = 0.5f;
        private const int Steppers = 6, Candidates = 12, NewPerFrame = 3;

        private sealed class Crowd
        {
            public AudioCue Cue;
            public VoiceHandle Voice;
            public Vector3 Position, Sum;
            public int Count;
            public float Level;
        }

        private readonly AudioContext _audio;
        private readonly Crowd[] _crowds =
        {
            new Crowd { Cue = AudioCue.CrowdNear }, new Crowd { Cue = AudioCue.CrowdNear }, new Crowd { Cue = AudioCue.CrowdFar }
        };
        private readonly float[] _nextIdle, _walked;
        private readonly int[] _nearest = new int[Candidates];
        private readonly float[] _nearestDistance = new float[Candidates];
        private float _time, _nextScan, _nextVoice;
        private int _newVoices;

        public ZombieAudio(AudioContext audio)
        {
            _audio = audio;
            int capacity = audio.View.Zombies.Capacity;
            _nextIdle = new float[capacity];
            _walked = new float[capacity];
            for (int i = 0; i < capacity; i++) _nextIdle[i] = Random.Range(0f, 9f);
            Array.Fill(_nearest, -1);
        }

        public void OnEvent(in GameplayEvent e)
        {
            switch (e.Type)
            {
                // They have their own warning, see SpecialAudio.
                case GameplayEventType.ZombieAttack when _audio.Special.StateOf(e.ActorId).Kind == SpecialKind.Mannequin || _audio.Special.StateOf(e.ActorId).Kind == SpecialKind.Cable: break;
                case GameplayEventType.ZombieAttack:
                    // The one that is after the player always gets a voice: it may stand behind them.
                    if (_audio.IsOwn(e.TargetId)) _audio.Pool.PlayAt(AudioCue.ZombieAttack, Head(e.Position), 1f, e.ActorId, VoiceGroup.Free);
                    else Voice(AudioCue.ZombieAttack, e.Position);
                    break;
                case GameplayEventType.ZombieAlerted when Ordinary(e.TargetId): Voice(AudioCue.ZombieAlert, e.Position); break;
                case GameplayEventType.ZombieHit when Ordinary(e.TargetId) && Random.value < PainChance: Voice(AudioCue.ZombiePain, e.Position); break;
                // The boss falls with his speakers, see BossAudio.
                case GameplayEventType.ZombieKilled when _audio.Special.StateOf(e.TargetId).Kind == SpecialKind.Showman: break;
                case GameplayEventType.ZombieKilled:
                    if (_audio.Special.StateOf(e.TargetId).Kind != SpecialKind.Mannequin && Random.value < DeathChance) Voice(AudioCue.ZombieDeath, e.Position);
                    _audio.PlayLater(FallDelay, AudioCue.ZombieFall, e.Position, -1);
                    break;
                case GameplayEventType.HordeWarning: _audio.Pool.PlayAt(AudioCue.HordeHowl, e.Position + Vector3.up * 2f); break;
            }
        }

        /// <summary>Special zombies are told apart by ear, so they never use the voices of the others.</summary>
        private bool Ordinary(int slot) => _audio.Special.StateOf(slot).Kind == SpecialKind.None;

        private void Voice(AudioCue cue, Vector3 position)
        {
            if (_newVoices >= NewPerFrame) return;
            _newVoices++;
            _audio.Pool.PlayAt(cue, Head(position));
        }

        public void Update(float dt)
        {
            _time += dt;
            _newVoices = 0;
            if (_time >= _nextScan)
            {
                _nextScan = _time + ScanPeriod;
                Scan();
            }
            foreach (Crowd crowd in _crowds) Follow(crowd, dt);
            Step(dt);
            Groan();
        }

        private void Scan()
        {
            Array.Fill(_nearest, -1);
            Array.Fill(_nearestDistance, float.MaxValue);
            foreach (Crowd crowd in _crowds)
            {
                crowd.Count = 0;
                crowd.Sum = Vector3.zero;
            }
            IZombieHordeView zombies = _audio.View.Zombies;
            ISpecialView specials = _audio.View.Specials;
            Vector3 ear = _audio.Listener.position, forward = _audio.Listener.forward;
            for (int slot = 0; slot < zombies.Capacity; slot++)
            {
                ref readonly ZombieState zombie = ref zombies.Get(slot);
                if (zombie.Mode == ZombieMode.Inactive) continue;
                Vector3 offset = zombie.Position - ear;
                float distance = offset.magnitude;
                if (distance > FarRange) continue;
                int special = specials.IndexOf(slot);
                if (special >= 0)
                {
                    // Of the special ones only the helmet walks like the others, and the porter without his load.
                    ref readonly SpecialState state = ref specials.Get(special);
                    if (distance < VoiceRange && (state.Kind == SpecialKind.Helmet || state.Kind == SpecialKind.Porter && state.Phase == SpecialPhase.Broken)) Insert(slot, distance);
                    continue;
                }
                Crowd crowd = _crowds[distance > NearRange ? 2 : Vector3.Dot(offset, forward) >= 0f ? 0 : 1];
                crowd.Count++;
                crowd.Sum += zombie.Position;
                if (distance < VoiceRange) Insert(slot, distance);
            }
        }

        private void Insert(int slot, float distance)
        {
            if (distance >= _nearestDistance[Candidates - 1]) return;
            int at = Candidates - 1;
            for (; at > 0 && _nearestDistance[at - 1] > distance; at--)
            {
                _nearestDistance[at] = _nearestDistance[at - 1];
                _nearest[at] = _nearest[at - 1];
            }
            _nearestDistance[at] = distance;
            _nearest[at] = slot;
        }

        private void Follow(Crowd crowd, float dt)
        {
            float wanted = Mathf.Clamp01((crowd.Count - 4) / 20f);
            float blend = 1f - Mathf.Exp(-dt * 3f / Smoothing);
            Vector3 center = crowd.Count > 0 ? crowd.Sum / crowd.Count + Vector3.up * 1.5f : crowd.Position;
            crowd.Position = crowd.Level < 0.01f ? center : Vector3.Lerp(crowd.Position, center, blend);
            crowd.Level = Mathf.Lerp(crowd.Level, wanted, blend);
            if (crowd.Level < 0.01f) _audio.Pool.Stop(ref crowd.Voice, 0.2f);
            else if (!_audio.Pool.IsPlaying(crowd.Voice)) crowd.Voice = _audio.Pool.PlayAt(crowd.Cue, crowd.Position, crowd.Level);
            else _audio.Pool.Move(crowd.Voice, crowd.Position, crowd.Level);
        }

        private void Step(float dt)
        {
            for (int i = 0; i < Steppers; i++)
            {
                int slot = _nearest[i];
                if (slot < 0 || _nearestDistance[i] > StepRange) return;
                ref readonly ZombieState zombie = ref _audio.View.Zombies.Get(slot);
                if (zombie.Mode == ZombieMode.Inactive) continue;
                _walked[slot] += zombie.Speed * dt;
                if (_walked[slot] < StepStride) continue;
                _walked[slot] = 0f;
                _audio.Pool.PlayAt(_audio.Step(AudioCue.ZombieStep, AudioCue.ZombieStepTile, AudioCue.ZombieStepWet, zombie.Position), zombie.Position);
            }
        }

        private void Groan()
        {
            if (_time < _nextVoice) return;
            for (int i = 0; i < Candidates; i++)
            {
                int slot = _nearest[i];
                if (slot < 0) return;
                if (_time < _nextIdle[slot] || !Ordinary(slot)) continue;
                ref readonly ZombieState zombie = ref _audio.View.Zombies.Get(slot);
                if (zombie.Mode == ZombieMode.Inactive) continue;
                _nextIdle[slot] = _time + Random.Range(4f, 9f);
                _nextVoice = _time + IdlePause;
                Voice(AudioCue.ZombieIdle, zombie.Position);
                return;
            }
        }

        /// <summary>How many zombies the three crowd loops stand for.</summary>
        internal int CrowdCount => _crowds[0].Count + _crowds[1].Count + _crowds[2].Count;

        public void StopLoops()
        {
            foreach (Crowd crowd in _crowds) _audio.Pool.Stop(ref crowd.Voice, 0.6f);
        }

        private static Vector3 Head(Vector3 feet) => feet + Vector3.up * 1.6f;
    }
}
