using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// "Mưa Lớn" as one hears it: a bed for where the listener stands, water off the eaves and spouts close by, and thunder
    /// some seconds after the lightning. Silent and idle in a dry stage. Allocates nothing after construction.
    /// </summary>
    internal sealed class RainAudio
    {
        // A step under a tin roof has to be heard at once.
        private const float Crossfade = 0.45f, LookPeriod = 0.25f, EaveRange = 9f, SpoutRange = 14f, EaveHeight = 0.3f;
        private const int MostEaves = 3, MostSpouts = 2;
        private const float SoonestThunder = 2f, LatestThunder = 6f;
        /// <summary>Longer than the longest pause between two flashes. Without any, as with "reduce flashes", it still rumbles softly.</summary>
        private const float LongestPause = 80f;

        /// <summary>In the order of <see cref="Shelter"/>.</summary>
        private static readonly AudioCue[] BedCues = { AudioCue.RainOpen, AudioCue.RainTin, AudioCue.RainTarp, AudioCue.RainInside };

        private readonly AudioContext _audio;
        private readonly AudioSource[] _beds = new AudioSource[BedCues.Length];
        private readonly float[] _volumes = new float[BedCues.Length];
        private readonly BedFade _fade = new BedFade(BedCues.Length, Crossfade);
        private readonly SoundMap _map;
        private readonly Vector3[] _spoutsAt;
        private readonly VoiceHandle[] _eaves, _spouts;
        private RainView _seen;
        private float _nextLook, _time, _sinceFlash, _thunderIn = -1f, _thunderLevel;
        private Shelter _shelter;

        public RainAudio(AudioContext audio, Transform parent, AudioLibrary library)
        {
            _audio = audio;
            _map = audio.Level == null ? new SoundMap() : audio.Level.Map;
            _spoutsAt = audio.Level == null ? new Vector3[0] : audio.Level.Spouts;
            _eaves = new VoiceHandle[_map.Covers.Length];
            _spouts = new VoiceHandle[_spoutsAt.Length];
            for (int i = 0; i < _beds.Length; i++)
            {
                AudioCueDef def = library.Get(BedCues[i]);
                AudioSource bed = _beds[i] = AudioPool.CreateSource(parent, "Rain " + (Shelter)i);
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
            float rain = _audio.View.Rain;
            _audio.Pool.OrdinaryReach = RunRules.HearingScale(_audio.View);
            _time += dt;
            Vector3 ear = _audio.Listener.position;
            bool ended = _audio.View.Match.Phase == MatchPhase.Ended;
            if (rain > 0f && !ended && _time >= _nextLook)
            {
                _nextLook = _time + LookPeriod;
                _shelter = _map.ShelterAt(new Vector2(ear.x, ear.z));
                Refresh(_eaves, AudioCue.RainEave, EaveRange, MostEaves, ear);
                Refresh(_spouts, AudioCue.RainGutter, SpoutRange, MostSpouts, ear);
                Watch();
            }
            _fade.Update((int)_shelter, rain <= 0f ? 0f : ended ? AmbienceZones.EndedLevel : 1f, dt);
            float loud = Loudness(rain) * _audio.Mix.Gain(AudioBus.Ambience);
            for (int i = 0; i < _beds.Length; i++)
            {
                float level = _fade.Volume(i);
                if (level > 0f && !_beds[i].isPlaying) _beds[i].Play();
                else if (level <= 0f && _beds[i].isPlaying) _beds[i].Stop();
                _beds[i].volume = level * _volumes[i] * loud;
            }
            if (rain > 0f && !ended) Thunder(dt);
        }

        /// <summary>A drizzle is already heard well, so the way up is not a straight line.</summary>
        internal static float Loudness(float rain) => Mathf.Pow(Mathf.Clamp01(rain), 0.7f);

        public void StopLoops()
        {
            for (int i = 0; i < _eaves.Length; i++) _audio.Pool.Stop(ref _eaves[i], 0.5f);
            for (int i = 0; i < _spouts.Length; i++) _audio.Pool.Stop(ref _spouts[i], 0.5f);
        }

        private void Refresh(VoiceHandle[] voices, AudioCue cue, float range, int most, Vector3 ear)
        {
            int playing = 0;
            for (int i = 0; i < voices.Length; i++)
            {
                Vector3 at = cue == AudioCue.RainGutter ? _spoutsAt[i] : EaveNear(_map.Covers[i].Place, ear);
                bool near = (at - ear).sqrMagnitude < range * range;
                if (!near) _audio.Pool.Stop(ref voices[i], 0.4f);
                else if (_audio.Pool.IsPlaying(voices[i])) _audio.Pool.Move(voices[i], at, Loudness(_audio.View.Rain));
                else if (playing < most)
                {
                    voices[i] = _audio.Pool.PlayAt(cue, at, Loudness(_audio.View.Rain));
                    // Two eaves side by side must not drip in step.
                    _audio.Pool.Skip(voices[i], Random.value);
                }
                if (_audio.Pool.IsPlaying(voices[i])) playing++;
            }
        }

        /// <summary>The place on the edge of a roof next to the listener, from inside as from outside.</summary>
        internal static Vector3 EaveNear(Rect roof, Vector3 ear)
        {
            float x = Mathf.Clamp(ear.x, roof.xMin, roof.xMax), z = Mathf.Clamp(ear.z, roof.yMin, roof.yMax);
            float west = x - roof.xMin, east = roof.xMax - x, south = z - roof.yMin, north = roof.yMax - z;
            float least = Mathf.Min(Mathf.Min(west, east), Mathf.Min(south, north));
            if (least == west) x = roof.xMin;
            else if (least == east) x = roof.xMax;
            else if (least == south) z = roof.yMin;
            else z = roof.yMax;
            return new Vector3(x, EaveHeight, z);
        }

        /// <summary>The picture of the rain comes a moment after the rain, and a new one with every stage.</summary>
        private void Watch()
        {
            if (_seen != null) return;
            _seen = Object.FindAnyObjectByType<CombatVfx>()?.Rain;
            if (_seen != null) _seen.Struck += () => Announce(Random.Range(SoonestThunder, LatestThunder));
        }

        /// <summary>The later it comes the further away it was.</summary>
        private void Announce(float delay)
        {
            _sinceFlash = 0f;
            _thunderIn = delay;
            _thunderLevel = ThunderLevel(delay);
        }

        internal static float ThunderLevel(float delay) => Mathf.Lerp(2f, 0.9f, Mathf.InverseLerp(SoonestThunder, LatestThunder, delay));

        private void Thunder(float dt)
        {
            _sinceFlash += dt;
            if (_sinceFlash > LongestPause)
            {
                Announce(0f);
                _thunderLevel = 0.6f;
                _sinceFlash = Random.Range(0f, LongestPause * 0.5f);
            }
            if (_thunderIn < 0f) return;
            _thunderIn -= dt;
            if (_thunderIn < 0f) _audio.Pool.Play2D(AudioCue.Thunder, _thunderLevel * (_shelter == Shelter.Inside ? 0.6f : 1f));
        }
    }
}
