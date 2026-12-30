using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>The bed of the area the listener is in, humming things close by, and a rare distant sound.</summary>
    internal sealed class AmbienceZones
    {
        private const float Crossfade = 1.5f, EmitterPeriod = 0.5f, FarHeight = 4f, InRain = 0.25f;
        internal const float EndedLevel = 0.5f;
        private const int MaxEmitters = 4;

        private static readonly AudioCue[] BedCues =
            { AudioCue.AlleyNight, AudioCue.MarketNight, AudioCue.InteriorDark, AudioCue.StationNight, AudioCue.BoardingNight, AudioCue.FoodStreetNight, AudioCue.BlackoutNight };

        /// <summary>What is heard now and then, where, and how often compared with the others. None of it means anything to a player.</summary>
        private static readonly (AudioCue Bed, AudioCue Cue, float Share, float From, float To)[] Rare =
        {
            (AudioCue.AlleyNight, AudioCue.DogFar, 3f, 28f, 42f), (AudioCue.AlleyNight, AudioCue.MotorbikeFar, 2f, 30f, 45f), (AudioCue.AlleyNight, AudioCue.Gecko, 1.5f, 10f, 20f),
            (AudioCue.AlleyNight, AudioCue.Drip, 3f, 4f, 9f), (AudioCue.AlleyNight, AudioCue.Shutter, 1.5f, 14f, 24f),
            (AudioCue.MarketNight, AudioCue.BrokenSpeaker, 1.5f, 24f, 36f), (AudioCue.MarketNight, AudioCue.Shutter, 3f, 14f, 26f), (AudioCue.MarketNight, AudioCue.MetalCreak, 2f, 15f, 25f),
            (AudioCue.MarketNight, AudioCue.Drip, 2f, 4f, 10f), (AudioCue.MarketNight, AudioCue.DogFar, 1f, 32f, 48f),
            (AudioCue.BoardingNight, AudioCue.Gecko, 3f, 8f, 18f), (AudioCue.BoardingNight, AudioCue.Drip, 3f, 4f, 9f), (AudioCue.BoardingNight, AudioCue.DogFar, 2f, 24f, 38f),
            (AudioCue.BoardingNight, AudioCue.MotorbikeFar, 1f, 32f, 46f),
            (AudioCue.FoodStreetNight, AudioCue.MotorbikeFar, 3f, 28f, 42f), (AudioCue.FoodStreetNight, AudioCue.BrokenSpeaker, 2f, 24f, 36f), (AudioCue.FoodStreetNight, AudioCue.Shutter, 2f, 14f, 26f),
            (AudioCue.FoodStreetNight, AudioCue.DogFar, 1f, 30f, 45f),
            (AudioCue.StationNight, AudioCue.MotorbikeFar, 2f, 32f, 48f), (AudioCue.StationNight, AudioCue.MetalCreak, 2f, 15f, 25f), (AudioCue.StationNight, AudioCue.BrokenSpeaker, 1f, 26f, 40f),
            (AudioCue.StationNight, AudioCue.DogFar, 2f, 32f, 48f),
            (AudioCue.InteriorDark, AudioCue.Drip, 3f, 3f, 7f), (AudioCue.InteriorDark, AudioCue.Gecko, 1f, 10f, 18f), (AudioCue.InteriorDark, AudioCue.MotorbikeFar, 1f, 34f, 48f)
        };
        private const float ThunderChance = 0.12f, SoonestRare = 12f, LatestRare = 30f;

        private readonly AudioContext _audio;
        private readonly AudioSource[] _beds = new AudioSource[BedCues.Length];
        private readonly BedFade _fade = new BedFade(BedCues.Length, Crossfade);
        private readonly float[] _volumes = new float[BedCues.Length];
        private readonly LevelSound.Hum[] _hums;
        private readonly VoiceHandle[] _voices;
        private readonly (AudioCue Bed, AudioCue Cue, float Share, float From, float To)[] _rare;
        private float _time, _nextEmitters, _nextRare;
        private int _bed;
        private AudioCue _last, _area = AudioCue.AlleyNight;

        public AmbienceZones(AudioContext audio, Transform parent, AudioLibrary library)
        {
            _audio = audio;
            _hums = audio.Level == null ? new LevelSound.Hum[0] : audio.Dark ? BlackoutAudio.WithoutPower(audio.Level.Hums) : audio.Level.Hums;
            _rare = audio.Dark ? System.Array.FindAll(Rare, rare => rare.Cue != AudioCue.BrokenSpeaker) : Rare;
            _voices = new VoiceHandle[_hums.Length];
            _nextRare = Random.Range(SoonestRare, LatestRare);
            for (int i = 0; i < _beds.Length; i++)
            {
                AudioCueDef def = library.Get(BedCues[i]);
                AudioSource bed = _beds[i] = AudioPool.CreateSource(parent, "Bed " + i);
                bed.clip = def.Clips[0];
                bed.loop = true;
                bed.spatialBlend = 0f;
                bed.priority = def.Priority;
                bed.volume = 0f;
                _volumes[i] = def.Volume;
            }
        }

        public void Update(float dt)
        {
            _time += dt;
            Vector3 ear = _audio.Listener.position;
            AudioCue here = _audio.Level == null ? AudioCue.None : _audio.Level.Map.BedAt(new Vector2(ear.x, ear.z));
            if (here != AudioCue.None) _area = here;
            // Every other bed has lamps, fans or fridges in it.
            _bed = System.Array.IndexOf(BedCues, _audio.Dark ? AudioCue.BlackoutNight : _area);
            float ended = _audio.View.Match.Phase == MatchPhase.Ended ? EndedLevel : 1f;
            // Crickets and far traffic drown.
            float dry = Mathf.Lerp(1f, InRain, _audio.View.Rain);
            _fade.Update(_bed, ended, dt);
            for (int i = 0; i < _beds.Length; i++)
            {
                float level = _fade.Volume(i);
                if (level > 0f && !_beds[i].isPlaying) _beds[i].Play();
                else if (level <= 0f && _beds[i].isPlaying) _beds[i].Stop();
                _beds[i].volume = level * dry * _volumes[i] * _audio.Mix.Gain(AudioBus.Ambience);
            }
            if (_audio.View.Match.Phase == MatchPhase.Ended) return;
            if (_time >= _nextEmitters)
            {
                _nextEmitters = _time + EmitterPeriod;
                RefreshEmitters(ear);
            }
            if (_time < _nextRare) return;
            _nextRare = _time + Random.Range(SoonestRare, LatestRare);
            // The rain brings its own thunder and drowns the rest, see RainAudio.
            if (_audio.View.Rain > 0f) return;
            if (_audio.View.Pacing != PacingPhase.Peak && _audio.View.Pacing != PacingPhase.Holdout) PlayRare(ear);
        }

        private void PlayRare(Vector3 ear)
        {
            if (!_audio.Dark && Random.value < ThunderChance)
            {
                _audio.Pool.Play2D(AudioCue.Thunder);
                return;
            }
            // Never the same twice in a row.
            float all = 0f;
            foreach (var rare in _rare)
                if (rare.Bed == _area && rare.Cue != _last) all += rare.Share;
            float draw = Random.value * all;
            foreach (var rare in _rare)
            {
                if (rare.Bed != _area || rare.Cue == _last) continue;
                draw -= rare.Share;
                if (draw > 0f) continue;
                Vector2 way = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)) * Vector2.right * Random.Range(rare.From, rare.To);
                _audio.Pool.PlayAt(rare.Cue, ear + new Vector3(way.x, rare.Cue == AudioCue.Drip ? -1f : FarHeight, way.y));
                _last = rare.Cue;
                return;
            }
        }

        private void RefreshEmitters(Vector3 ear)
        {
            int playing = 0;
            for (int i = 0; i < _hums.Length; i++)
            {
                float reach = _audio.Pool.Reach(_hums[i].Cue);
                bool near = (_hums[i].Position - ear).sqrMagnitude < reach * reach;
                if (!near) _audio.Pool.Stop(ref _voices[i], 0.3f);
                else if (!_audio.Pool.IsPlaying(_voices[i]) && playing < MaxEmitters)
                    _voices[i] = _audio.Pool.PlayAt(_hums[i].Cue, _hums[i].Position);
                if (_audio.Pool.IsPlaying(_voices[i])) playing++;
            }
        }
    }
}
