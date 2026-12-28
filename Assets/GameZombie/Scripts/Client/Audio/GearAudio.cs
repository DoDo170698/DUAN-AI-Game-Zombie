using System;
using GameZombie.Sim;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GameZombie.Client
{
    /// <summary>
    /// Things that are thrown, and what comes of them: burning petrol, a string of firecrackers, explosions, zombies that catch
    /// fire. A place that burns or cracks is kept here with its time, so its loop starts when the listener comes near and
    /// always ends with it.
    /// </summary>
    internal sealed class GearAudio
    {
        private const int MostPlaces = 12, MostFires = 3, MostStrings = 2, MostIgnitions = 2;
        /// <summary>From here on an explosion is a rumble between the houses.</summary>
        private const float FarBang = 22f, DeafRange = 14f;
        private const float FireRise = 0.5f, FireFall = 1.2f, Above = 0.3f, LoopFade = 0.06f;
        /// <summary>The last and largest cracker goes off so long after the start of its clip (tools/audio/arsenal.py).</summary>
        private const float LastBang = 0.95f;
        /// <summary>A bottle sets a whole group alight at once: that is one or two sounds, not twenty.</summary>
        private const float IgnitionsApart = 0.16f;

        private struct Place
        {
            public GearKind Kind;
            public Vector3 Position;
            public float Left, Age;
            public VoiceHandle Voice;
            public bool Ending;
        }

        private readonly AudioContext _audio;
        private readonly Place[] _places = new Place[MostPlaces];
        /// <summary>By zombie slot, the time until which it burns: the event comes again and again while it stands in the fire.</summary>
        private readonly float[] _burnsUntil;
        private float _time, _nextIgnition;

        public GearAudio(AudioContext audio)
        {
            _audio = audio;
            _burnsUntil = new float[audio.View.Zombies.Capacity];
        }

        public void OnEvent(in GameplayEvent e)
        {
            switch (e.Type)
            {
                case GameplayEventType.GearThrown: _audio.PlayFor(e.ActorId, Throw((GearKind)e.Param), e.Position); break;
                case GameplayEventType.GearLanded: Land((GearKind)e.Param, e.Position + Vector3.up * Above, e.Value); break;
                case GameplayEventType.Exploded: Explode(e.Position + Vector3.up * Above); break;
                case GameplayEventType.ZombieBurning when e.TargetId >= 0 && e.TargetId < _burnsUntil.Length: Burn(e); break;
                // The next one in this slot is another zombie.
                case GameplayEventType.ZombieKilled when e.TargetId >= 0 && e.TargetId < _burnsUntil.Length: _burnsUntil[e.TargetId] = 0f; break;
            }
        }

        internal static AudioCue Throw(GearKind gear) => gear switch
        {
            GearKind.Molotov => AudioCue.MolotovThrow,
            GearKind.Firecracker => AudioCue.FirecrackerThrow,
            _ => AudioCue.GrenadeThrow
        };

        private void Land(GearKind gear, Vector3 position, float seconds)
        {
            if (gear == GearKind.Grenade)
            {
                _audio.Pool.PlayAt(AudioCue.GrenadeLand, position);
                return;
            }
            if (gear == GearKind.Molotov) _audio.Pool.PlayAt(AudioCue.MolotovBreak, position);
            int at = 0;
            for (int i = 0; i < _places.Length; i++)
            {
                if (_places[i].Kind == GearKind.None)
                {
                    at = i;
                    break;
                }
                if (_places[i].Left < _places[at].Left) at = i;
            }
            _audio.Pool.Stop(ref _places[at].Voice, LoopFade);
            _places[at] = new Place { Kind = gear, Position = position, Left = seconds };
        }

        private void Explode(Vector3 position)
        {
            float distance = Vector3.Distance(position, _audio.Listener.position);
            _audio.Pool.PlayAt(distance > FarBang ? AudioCue.ExplosionFar : AudioCue.Explosion, position);
            if (distance > FarBang) return;
            // It needs no more volume than it has when everything else makes room for a moment.
            float near = Mathf.InverseLerp(FarBang, DeafRange, distance);
            _audio.Mix.Lower((int)DuckCause.Blast, AudioBus.Ambience, -9f * near, 0.01f, 0.5f, 1.4f);
            _audio.Mix.Lower((int)DuckCause.Blast, AudioBus.Music, -6f * near, 0.02f, 0.4f, 1.2f);
            _audio.Mix.Lower((int)DuckCause.Blast, AudioBus.Zombies, -5f * near, 0.01f, 0.25f, 0.7f);
        }

        private void Burn(in GameplayEvent e)
        {
            bool already = _time < _burnsUntil[e.TargetId];
            _burnsUntil[e.TargetId] = _time + e.Value;
            if (already || _time < _nextIgnition || _audio.Pool.Playing(AudioCue.ZombieIgnite) >= MostIgnitions) return;
            _nextIgnition = _time + IgnitionsApart;
            _audio.Pool.PlayAt(AudioCue.ZombieIgnite, e.Position + Vector3.up);
        }

        public void Update(float dt)
        {
            _time += dt;
            for (int i = 0; i < _places.Length; i++)
            {
                ref Place place = ref _places[i];
                if (place.Kind == GearKind.None) continue;
                place.Left -= dt;
                place.Age += dt;
                if (place.Kind == GearKind.Molotov) Follow(ref place, AudioCue.MolotovFire, MostFires, Mathf.Clamp01(place.Age / FireRise) * Mathf.Clamp01(place.Left / FireFall));
                else if (!place.Ending && place.Left > LastBang) Follow(ref place, AudioCue.FirecrackerLoop, MostStrings, 1f);
                else if (!place.Ending)
                {
                    place.Ending = true;
                    _audio.Pool.Stop(ref place.Voice, LoopFade);
                    _audio.Pool.PlayAt(AudioCue.FirecrackerEnd, place.Position);
                }
                if (place.Left > 0f) continue;
                _audio.Pool.Stop(ref place.Voice, LoopFade);
                place = default;
            }
        }

        /// <summary>One that nobody can hear takes no voice, and three fires side by side sound like four.</summary>
        private void Follow(ref Place place, AudioCue loop, int most, float level)
        {
            if (_audio.Pool.IsPlaying(place.Voice))
            {
                _audio.Pool.Move(place.Voice, place.Position, level);
                return;
            }
            float reach = _audio.Pool.Reach(loop);
            if ((place.Position - _audio.Listener.position).sqrMagnitude > reach * reach || _audio.Pool.Playing(loop) >= most) return;
            place.Voice = _audio.Pool.PlayAt(loop, place.Position, level);
            _audio.Pool.Skip(place.Voice, Random.value);
        }

        public void StopLoops()
        {
            for (int i = 0; i < _places.Length; i++) _audio.Pool.Stop(ref _places[i].Voice, 0.5f);
            Array.Clear(_places, 0, _places.Length);
        }
    }
}
