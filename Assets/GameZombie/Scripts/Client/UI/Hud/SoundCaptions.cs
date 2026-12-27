using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// "Chú thích tiếng động" (04-game-design.md section 8.2): what is heard of special zombies and the boss, for whoever does not hear
    /// it. Keeps a sound for as long as it lasts and a little longer, and says which three matter most. SoundCaptionPanel draws them.
    /// Allocates nothing after construction.
    /// </summary>
    internal sealed class SoundCaptions
    {
        public const int Rows = 3;
        /// <summary>Seconds after the end of a sound, and the least for one that is over at once.</summary>
        private const float Lingers = 0.8f, AtLeast = 2f;

        public struct Line
        {
            public HeardSound Sound;
            /// <summary>The slot of the zombie, or -1.</summary>
            public int Owner;
            public Vector3 Place;
            public float Age, Left;
        }

        private readonly Line[] _heard = new Line[12];
        private readonly int[] _rows = new int[Rows];

        /// <summary>How many rows there are, the most important one first.</summary>
        public int Count { get; private set; }
        public ref readonly Line this[int row] => ref _heard[_rows[row]];

        /// <summary>In every frame in which it sounds: whoever makes it may walk.</summary>
        public void Hear(HeardSound sound, int owner, Vector3 place)
        {
            if (sound == HeardSound.None) return;
            int at = -1, free = -1;
            for (int i = 0; i < _heard.Length; i++)
            {
                if (_heard[i].Sound == HeardSound.None) free = i;
                else if (_heard[i].Sound == sound && _heard[i].Owner == owner) at = i;
            }
            if (at < 0)
            {
                at = free;
                if (at < 0)
                {
                    at = 0;
                    for (int i = 1; i < _heard.Length; i++) if (Before(_heard[at], _heard[i])) at = i;
                }
                _heard[at] = new Line { Sound = sound, Owner = owner, Left = AtLeast };
            }
            _heard[at].Place = place;
            _heard[at].Left = Mathf.Max(_heard[at].Left, Lingers);
        }

        public void Update(float dt)
        {
            Count = 0;
            for (int i = 0; i < _heard.Length; i++)
            {
                if (_heard[i].Sound == HeardSound.None) continue;
                _heard[i].Age += dt;
                _heard[i].Left -= dt;
                if (_heard[i].Left <= 0f)
                {
                    _heard[i] = default;
                    continue;
                }
                int row = Count;
                while (row > 0 && Before(_heard[i], _heard[_rows[row - 1]])) row--;
                if (row == Rows) continue;
                if (Count < Rows) Count++;
                for (int move = Count - 1; move > row; move--) _rows[move] = _rows[move - 1];
                _rows[row] = i;
            }
        }

        public static bool Warns(HeardSound sound) => sound >= HeardSound.MannequinWindup && sound < HeardSound.KeoKeoScreech;
        /// <summary>A blow that is coming, then what has happened, then who is about.</summary>
        private static int Rank(HeardSound sound) => Warns(sound) ? 0 : sound < HeardSound.HelmetBreath ? 1 : 2;

        /// <summary>Among equals the one that is there already keeps its row.</summary>
        private static bool Before(in Line a, in Line b)
        {
            int first = Rank(a.Sound), second = Rank(b.Sound);
            return first != second ? first < second : a.Age > b.Age;
        }
    }
}
