using System.Collections.Generic;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// What players say on the wheel, out of the mouths of their characters, and a subtitle for whoever stands near. The lines
    /// are those of Bark.QuickGo and the next ones in the bank: a clip that is added there is heard without a change here, and
    /// as long as there is none the word is only read. All machines take the same line, for the step of the event decides.
    /// </summary>
    internal sealed class QuickVoices
    {
        /// <summary>Apart from the numbers of BarkDirector.</summary>
        private const uint Serials = 0x80000000u;
        /// <summary>Like the subtitles of BarkVoices: a little longer than the voice, and never less than the second number.</summary>
        private const float LingerSeconds = 0.6f, ReadSeconds = 1.8f;
        private const float Reach = 24f;

        private sealed class Mouth
        {
            /// <summary>Made when he says his first word.</summary>
            public AudioSource Source;
            public string Text = "";
            public float Age, Length, Level;
            public uint Serial;
            public bool Speaks;
        }

        private readonly AudioContext _audio;
        private readonly VoiceBank _bank;
        private readonly BarkScript _script;
        private readonly BarkConfig _config;
        private readonly Transform _parent;
        private readonly Mouth[] _mouths = new Mouth[Barks.TeamSize];
        private readonly AnimationCurve _nearby;
        private uint _serial;

        public QuickVoices(AudioContext audio, VoiceBank bank, BarkScript script, BarkConfig config, Transform parent)
        {
            (_audio, _bank, _script, _config, _parent) = (audio, bank, script, config, parent);
            for (int id = 0; id < _mouths.Length; id++) _mouths[id] = new Mouth();
            // It is said, not shouted: beyond the range of the wheel there is next to nothing of it.
            _nearby = BarkVoices.Falloff(Reach, (0f, 1f), (3f, 1f), (8f, 0.7f), (16f, 0.35f), (20f, 0.12f), (Reach, 0f));
        }

        /// <summary>One bit for every survivor who is saying a word at this moment.</summary>
        public int Speaking { get; private set; }
        /// <summary>The newest word that can still be read.</summary>
        public Subtitle Line { get; private set; }

        /// <param name="written">The player wants subtitles. What nobody has recorded can be read in any case.</param>
        /// <param name="ownTalk">His own character speaks aloud.</param>
        public void OnEvent(in GameplayEvent e, bool written, bool ownTalk)
        {
            if (e.Type != GameplayEventType.QuickWordSaid || e.ActorId < 0 || e.ActorId >= _mouths.Length) return;
            bool own = _audio.IsOwn(e.ActorId);
            if (!own && !IsNear(e.ActorId)) return;
            var word = (QuickWord)e.Param;
            int line = LineOf(_script, e.ActorId, word, e.Tick);
            AudioClip clip = line < 0 ? null : _bank[line].Clip;
            string words = line < 0 ? "" : _bank[line].Words;
            Mouth mouth = _mouths[e.ActorId];
            bool heard = clip != null && !(own && !ownTalk);
            mouth.Text = written || !heard ? words.Length > 0 ? words : UiText.WordSaid(word) : "";
            mouth.Age = 0f;
            mouth.Length = clip != null ? clip.length : ReadSeconds - LingerSeconds;
            mouth.Serial = Serials | ++_serial;
            mouth.Speaks = true;
            if (heard) Play(mouth, clip, own);
            else if (mouth.Source != null) mouth.Source.Stop();
        }

        /// <summary>By the step, so nobody hears another line than the others. The one he did not say the last time is as good as the next.</summary>
        /// <returns>-1 when the bank has none.</returns>
        internal static int LineOf(BarkScript script, int speaker, QuickWord word, uint tick)
        {
            List<int> lines = script.Lines((Speaker)speaker, Barks.Of(word));
            if (lines.Count == 0) return -1;
            uint mixed = (tick + (uint)speaker) * 2654435761u;
            return lines[(int)((mixed >> 16) % (uint)lines.Count)];
        }

        public void Update(float dt, float volume)
        {
            Speaking = 0;
            Line = default;
            uint newest = 0u;
            for (int id = 0; id < _mouths.Length; id++)
            {
                Mouth mouth = _mouths[id];
                if (!mouth.Speaks) continue;
                mouth.Age += dt;
                if (_audio.View.Survivor(id).Life == LifeState.Dead) mouth.Age = float.MaxValue;
                if (mouth.Source != null && mouth.Source.isPlaying)
                {
                    if (mouth.Age == float.MaxValue) mouth.Source.Stop();
                    mouth.Source.transform.position = _audio.View.Survivor(id).Position + Vector3.up * BarkVoices.HeadHeight;
                    mouth.Source.volume = mouth.Level * volume;
                }
                if (mouth.Age < mouth.Length) Speaking |= 1 << id;
                bool up = mouth.Age < Mathf.Max(ReadSeconds, mouth.Length + LingerSeconds);
                mouth.Speaks = up;
                if (!up || mouth.Text.Length == 0 || mouth.Serial <= newest) continue;
                newest = mouth.Serial;
                Line = new Subtitle { Serial = mouth.Serial, Speaker = (Speaker)id, Text = mouth.Text, Share = Mathf.Clamp01(mouth.Age / mouth.Length), IsUp = true };
            }
        }

        private bool IsNear(int id)
        {
            Vector3 away = _audio.View.Survivor(id).Position - _audio.Listener.position;
            float range = _audio.View.Config.Survivor.quickWordRange * RunRules.HearingScale(_audio.View);
            return away.x * away.x + away.z * away.z <= range * range;
        }

        private void Play(Mouth mouth, AudioClip clip, bool own)
        {
            if (mouth.Source == null)
            {
                mouth.Source = AudioPool.CreateSource(_parent, "Word");
                mouth.Source.priority = 8;
                mouth.Source.spread = 40f;
                mouth.Source.maxDistance = Reach;
                mouth.Source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, _nearby);
            }
            mouth.Level = own ? _config.ownVolume : _config.mateVolume;
            mouth.Source.spatialBlend = own ? 0f : 1f;
            mouth.Source.volume = 0f;
            mouth.Source.clip = clip;
            mouth.Source.Play();
        }
    }
}
