using System;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>Every spoken line with its words, its sound and its length. Built by VoiceBankBuilder from tools/audio/voice/lines.json.</summary>
    public sealed class VoiceBank : ScriptableObject
    {
        [Serializable]
        public struct Line
        {
            public string Id;
            public Speaker Speaker;
            public Bark Bark;
            /// <summary>The survivor it is said to, counted from 1; 0 for everybody.</summary>
            public int To;
            /// <summary>Empty as long as nobody has written it down. Then it can only be heard.</summary>
            public string Text;
            /// <summary>The same for whoever plays in English. The voice stays Vietnamese. Empty in a bank from before there was any.</summary>
            public string English;
            /// <summary>Null as long as nobody has recorded it. Then it can only be read.</summary>
            public AudioClip Clip;
            public float Seconds;
            /// <summary>What the subtitle says.</summary>
            public string Words => UiText.English && !string.IsNullOrEmpty(English) ? English : Text;
        }

        [SerializeField] private Line[] _lines = new Line[0];

        public int Count => _lines.Length;
        public ref readonly Line this[int line] => ref _lines[line];

        internal BarkScript CreateScript() => new BarkScript(Array.ConvertAll(_lines, line => new BarkScript.Entry
        {
            Speaker = line.Speaker, Bark = line.Bark, Seconds = line.Seconds, To = line.To
        }));

#if UNITY_EDITOR
        internal void SetLines(Line[] lines) => _lines = lines;
#endif
    }
}
