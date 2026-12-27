using System;
using GameZombie.Net;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// One voice in the world. Unity knows how loud a sound has to be in every loudspeaker to come from its place, but not
    /// this voice. So the source plays a row of ones: what arrives in the filter are those gains, and the voice is multiplied with them.
    /// </summary>
    internal sealed class SpeechSource : MonoBehaviour
    {
        private AudioSource _source;
        private volatile VoiceStream _stream;
        private volatile int _rate = 48000;

        /// <param name="falloff">By the share of the reach.</param>
        public static SpeechSource Create(Transform parent, string name, AnimationCurve falloff)
        {
            AudioSource source = AudioPool.CreateSource(parent, name);
            source.loop = true;
            source.priority = 4;
            source.spread = 40f;
            source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, falloff);
            var speech = source.gameObject.AddComponent<SpeechSource>();
            speech._source = source;
            return speech;
        }

        /// <param name="ones">At the rate of the sound system, so that nothing has to be converted.</param>
        public void Use(AudioClip ones)
        {
            _rate = ones.frequency;
            _source.clip = ones;
        }

        public void Play(TeamVoice voice)
        {
            _stream = voice.Stream;
            if (!voice.Talks)
            {
                if (_source.isPlaying) _source.Stop();
                return;
            }
            bool near = voice.Manner == VoiceManner.Near;
            _source.spatialBlend = near ? 1f : 0f;
            if (near)
            {
                transform.position = voice.Place;
                _source.maxDistance = Mathf.Max(1f, voice.Reach);
            }
            // Also after the sound system has started anew.
            if (!_source.isPlaying) _source.Play();
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            VoiceStream stream = _stream;
            if (stream == null) Array.Clear(data, 0, data.Length);
            else stream.Read(data, channels, _rate, VoiceClock.Now);
        }
    }
}
