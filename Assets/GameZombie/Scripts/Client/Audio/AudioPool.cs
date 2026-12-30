using System.Collections.Generic;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>Points at one playing sound. Harmless after that sound has ended and its voice plays something else.</summary>
    internal struct VoiceHandle { public int Index; public uint Serial; }

    /// <summary>
    /// A fixed set of AudioSources. Each group has a limit; a full group gives up its least important sound, or refuses the
    /// new one when that would be the least important. Clip choice uses its own random numbers, never the match's.
    /// </summary>
    internal sealed class AudioPool
    {
        public const int VoiceCount = 44;
        private const float StealFade = 0.01f;
        private const int BotGunVoices = 2;
        /// <summary>In the order of VoiceGroup.</summary>
        private static readonly int[] Limits = { 4, 8, 6, 8, 4, 3, 5, 4, 6, VoiceCount };

        private sealed class Voice
        {
            public AudioSource Source;
            public AudioCueDef Def;
            public uint Serial;
            public int Owner;
            public float Scale, Fade, FadeSpeed, Started;
            public bool Busy;
            public VoiceGroup Group;
        }

        private readonly Voice[] _voices = new Voice[VoiceCount];
        private readonly AudioLibrary _library;
        private readonly AudioMix _mix;
        private readonly System.Random _random = new System.Random();
        private readonly int[] _lastClip;
        private int _askedClip = -1;
        private readonly Dictionary<AudioCueDef, AnimationCurve> _curves = new Dictionary<AudioCueDef, AnimationCurve>();
        private uint _serial;
        private float _now;

        /// <summary>Share of their reach the ordinary zombies keep. In the rain they are heard later, as they hear others later.</summary>
        public float OrdinaryReach = 1f;

        /// <summary>D4: how many times as far the special zombies are heard. See <see cref="SpecialAudio"/>.</summary>
        public float SpecialReach = 1f;

        public AudioPool(Transform parent, AudioLibrary library, AudioMix mix)
        {
            _library = library;
            _mix = mix;
            _lastClip = new int[System.Enum.GetValues(typeof(AudioCue)).Length];
            for (int i = 0; i < _voices.Length; i++)
            {
                AudioSource source = CreateSource(parent, "Voice " + i);
                _voices[i] = new Voice { Source = source };
            }
        }

        public float Reach(AudioCue cue) => _library.Get(cue).MaxDistance * (Betrays(cue) ? SpecialReach : 1f);

        public static AudioSource CreateSource(Transform parent, string name)
        {
            var source = new GameObject(name).AddComponent<AudioSource>();
            source.transform.SetParent(parent, false);
            source.playOnAwake = false;
            source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Custom;
            return source;
        }

        /// <summary>The player's own sound: no direction.</summary>
        public VoiceHandle Play2D(AudioCue cue, float scale = 1f, int owner = -1, VoiceGroup? group = null) =>
            Play(cue, Vector3.zero, scale, owner, false, group);

        public VoiceHandle PlayAt(AudioCue cue, Vector3 position, float scale = 1f, int owner = -1, VoiceGroup? group = null) =>
            Play(cue, position, scale, owner, true, group);

        /// <summary>That clip and not any of them, for what all machines are to hear alike.</summary>
        public VoiceHandle PlayAt(AudioCue cue, int clip, Vector3 position)
        {
            _askedClip = clip;
            VoiceHandle voice = PlayAt(cue, position);
            _askedClip = -1;
            return voice;
        }

        private VoiceHandle Play(AudioCue cue, Vector3 position, float scale, int owner, bool spatial, VoiceGroup? asGroup)
        {
            AudioCueDef def = _library.Get(cue);
            VoiceGroup group = asGroup ?? def.Group;
            int index = Claim(group, def.Priority, owner);
            if (index < 0) return default;
            Voice voice = _voices[index];
            voice.Def = def;
            voice.Serial = ++_serial;
            voice.Owner = owner;
            voice.Scale = scale;
            voice.Fade = 1f;
            voice.FadeSpeed = 0f;
            voice.Started = _now;
            voice.Busy = true;
            voice.Group = group;
            AudioSource source = voice.Source;
            source.clip = Choose(def);
            source.loop = def.Loop;
            source.priority = def.Priority;
            source.spatialBlend = spatial ? 1f : 0f;
            source.pitch = 1f + ((float)_random.NextDouble() * 2f - 1f) * def.PitchSpread;
            source.volume = def.Volume * scale * _mix.Gain(def.Bus);
            if (spatial)
            {
                source.transform.position = position;
                float reach = Drowns(cue) ? OrdinaryReach : Betrays(cue) ? SpecialReach : 1f;
                source.minDistance = def.MinDistance * Mathf.Max(1f, reach);
                source.maxDistance = def.MaxDistance * reach;
                source.spread = def.Spread;
                source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, Rolloff(def));
            }
            source.Play();
            return new VoiceHandle { Index = index, Serial = voice.Serial };
        }

        /// <summary>Never what warns: special zombies, the howl of a horde and the attack itself.</summary>
        internal static bool Drowns(AudioCue cue) => cue switch
        {
            AudioCue.ZombieIdle or AudioCue.ZombieAlert or AudioCue.ZombiePain or AudioCue.ZombieDeath or AudioCue.ZombieFall or AudioCue.ZombieStep or
                AudioCue.ZombieStepTile or AudioCue.ZombieStepMetal or AudioCue.ZombieStepWater or AudioCue.ZombieStepWet or AudioCue.CrowdNear or AudioCue.CrowdFar => true,
            _ => false
        };

        /// <summary>What a special zombie sounds like on its way, before it does anything.</summary>
        internal static bool Betrays(AudioCue cue) =>
            cue is AudioCue.HelmetBreath or AudioCue.KeoKeoMusic or AudioCue.MannequinStep or AudioCue.GuardStep or
            AudioCue.CableHum or AudioCue.PorterStep;

        /// <summary>Logarithmic, but really silent at MaxDistance, so a voice is never spent on something nobody hears.</summary>
        private AnimationCurve Rolloff(AudioCueDef def)
        {
            if (_curves.TryGetValue(def, out AnimationCurve curve)) return curve;
            var keys = new Keyframe[12];
            float min = def.MinDistance / def.MaxDistance;
            for (int i = 0; i < keys.Length; i++)
            {
                float x = Mathf.Pow(min, 1f - i / (keys.Length - 1f));
                float end = Mathf.Clamp01((1f - x) / 0.25f);
                keys[i] = new Keyframe(x, Mathf.Clamp01(min / x) * end);
            }
            curve = new AnimationCurve(keys);
            for (int i = 0; i < keys.Length; i++) curve.SmoothTangents(i, 0f);
            _curves[def] = curve;
            return curve;
        }

        private AudioClip Choose(AudioCueDef def)
        {
            int count = def.Clips.Length, last = _lastClip[(int)def.Cue];
            int index = _askedClip >= 0 ? _askedClip % count : count == 1 ? 0 : (last + 1 + _random.Next(count - 1)) % count;
            _lastClip[(int)def.Cue] = index;
            return def.Clips[index];
        }

        /// <returns>A free voice, or -1 when everything playing matters more.</returns>
        private int Claim(VoiceGroup group, int priority, int owner)
        {
            int inGroup = 0, own = 0, free = -1, worst = -1, ownOldest = -1, worstAnywhere = -1;
            for (int i = 0; i < _voices.Length; i++)
            {
                Voice voice = _voices[i];
                if (!voice.Busy)
                {
                    free = i;
                    continue;
                }
                if (voice.FadeSpeed <= 0f && Expendable(i, worstAnywhere)) worstAnywhere = i;
                if (_voices[i].Group != group || voice.FadeSpeed > 0f) continue;
                inGroup++;
                if (voice.Owner == owner)
                {
                    own++;
                    if (ownOldest < 0 || voice.Started < _voices[ownOldest].Started) ownOldest = i;
                }
                if (Expendable(i, worst)) worst = i;
            }
            bool gun = group == VoiceGroup.OwnGuns || group == VoiceGroup.OtherGuns;
            int victim = -1;
            if (group == VoiceGroup.OtherGuns && own >= BotGunVoices) victim = ownOldest;
            else if (inGroup >= Limits[(int)group]) victim = gun && ownOldest >= 0 ? ownOldest : worst;
            if (victim < 0 && free >= 0) return free;
            if (victim < 0) victim = worstAnywhere;
            if (victim < 0 || _voices[victim].Def.Priority < priority) return -1;
            if (free < 0)
            {
                Release(victim);
                return victim;
            }
            _voices[victim].FadeSpeed = 1f / StealFade;
            return free;
        }

        private bool Expendable(int candidate, int than) => than < 0 ||
            _voices[candidate].Def.Priority > _voices[than].Def.Priority ||
            _voices[candidate].Def.Priority == _voices[than].Def.Priority && _voices[candidate].Started < _voices[than].Started;

        public bool IsPlaying(VoiceHandle handle) =>
            handle.Serial != 0 && _voices[handle.Index].Busy && _voices[handle.Index].Serial == handle.Serial && _voices[handle.Index].FadeSpeed <= 0f;

        public void Stop(ref VoiceHandle handle, float fade = 0.05f)
        {
            if (IsPlaying(handle)) _voices[handle.Index].FadeSpeed = 1f / Mathf.Max(0.001f, fade);
            handle = default;
        }

        public void Move(VoiceHandle handle, Vector3 position, float scale)
        {
            if (!IsPlaying(handle)) return;
            _voices[handle.Index].Source.transform.position = position;
            _voices[handle.Index].Scale = scale;
        }

        /// <summary>Starts a loop somewhere else than at its beginning.</summary>
        /// <param name="share">0 to 1 of its length.</param>
        public void Skip(VoiceHandle handle, float share)
        {
            if (!IsPlaying(handle)) return;
            AudioSource source = _voices[handle.Index].Source;
            source.timeSamples = (int)(source.clip.samples * Mathf.Clamp(share, 0f, 0.999f));
        }

        public void StopAll(float fade)
        {
            foreach (Voice voice in _voices)
                if (voice.Busy) voice.FadeSpeed = 1f / Mathf.Max(0.001f, fade);
        }

        /// <param name="dt">Zero while the listener is paused: AudioSource.isPlaying is false then, but nothing has ended.</param>
        public void Update(float dt)
        {
            if (dt <= 0f) return;
            _now += dt;
            foreach (Voice voice in _voices)
            {
                if (!voice.Busy) continue;
                voice.Fade -= voice.FadeSpeed * dt;
                if (voice.Fade <= 0f || !voice.Source.isPlaying)
                {
                    voice.Source.Stop();
                    voice.Busy = false;
                    continue;
                }
                voice.Source.volume = voice.Def.Volume * voice.Scale * voice.Fade * _mix.Gain(voice.Def.Bus);
            }
        }

        private void Release(int index)
        {
            _voices[index].Source.Stop();
            _voices[index].Busy = false;
        }

        public int BusyIn(VoiceGroup group)
        {
            int count = 0;
            for (int i = 0; i < _voices.Length; i++)
                if (_voices[i].Busy && _voices[i].FadeSpeed <= 0f && _voices[i].Group == group) count++;
            return count;
        }

        public int Playing(AudioCue cue)
        {
            int count = 0;
            for (int i = 0; i < _voices.Length; i++)
                if (_voices[i].Busy && _voices[i].FadeSpeed <= 0f && _voices[i].Def.Cue == cue) count++;
            return count;
        }

        public static int Limit(VoiceGroup group) => Limits[(int)group];

        /// <summary>By AudioCue. A caption belongs to the sound of the same name.</summary>
        private static readonly HeardSound[] Captions = System.Array.ConvertAll((AudioCue[])System.Enum.GetValues(typeof(AudioCue)), CaptionOf);

        internal static HeardSound CaptionOf(AudioCue cue) => System.Enum.TryParse(cue.ToString(), out HeardSound sound) ? sound : HeardSound.None;

        /// <summary>Tells what sounds at this moment and can be heard from there. What fades away or has no place is left out.</summary>
        internal void Tell(SoundCaptions captions, Vector3 listener)
        {
            foreach (Voice voice in _voices)
            {
                if (!voice.Busy || voice.FadeSpeed > 0f || Captions[(int)voice.Def.Cue] == HeardSound.None || voice.Source.spatialBlend <= 0f) continue;
                Vector3 place = voice.Source.transform.position;
                if ((place - listener).sqrMagnitude < voice.Def.MaxDistance * voice.Def.MaxDistance) captions.Hear(Captions[(int)voice.Def.Cue], voice.Owner, place);
            }
        }
    }
}
