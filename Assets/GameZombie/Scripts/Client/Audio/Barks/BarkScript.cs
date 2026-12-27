using System.Collections.Generic;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>Which lines there are for whom and how long they take. Their words and sounds are in <see cref="VoiceBank"/>.</summary>
    internal sealed class BarkScript
    {
        public struct Entry
        {
            public Speaker Speaker;
            public Bark Bark;
            public float Seconds;
            /// <summary>The survivor it is said to, counted from 1 as in the id of the line; 0 for everybody.</summary>
            public int To;
        }

        private static readonly List<int> None = new List<int>();

        private readonly Entry[] _entries;
        private readonly List<int>[] _lines = new List<int>[Barks.Speakers * Barks.Count];

        public BarkScript(IReadOnlyList<Entry> entries)
        {
            _entries = new Entry[entries.Count];
            for (int i = 0; i < _entries.Length; i++)
            {
                _entries[i] = entries[i];
                (_lines[Place(entries[i].Speaker, entries[i].Bark)] ??= new List<int>()).Add(i);
            }
        }

        /// <summary>A line is known by its place in the bank.</summary>
        public int Length => _entries.Length;
        public Bark BarkOf(int line) => _entries[line].Bark;
        /// <returns>-1 when it is said to everybody.</returns>
        public int AddresseeOf(int line) => _entries[line].To - 1;
        public uint TicksOf(int line) => (uint)Mathf.Max(1, Mathf.CeilToInt(_entries[line].Seconds * SimTime.TicksPerSecond));

        /// <summary>In the order of the bank.</summary>
        public List<int> Lines(Speaker speaker, Bark bark) => _lines[Place(speaker, bark)] ?? None;

        private static int Place(Speaker speaker, Bark bark) => (int)speaker * Barks.Count + (int)bark;
    }
}
