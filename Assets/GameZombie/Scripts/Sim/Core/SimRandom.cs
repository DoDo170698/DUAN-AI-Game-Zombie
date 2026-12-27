namespace GameZombie.Sim
{
    public enum RandomStream : uint { Director = 1, Spawn, ZombieVariant, ZombieAi, Weapon, Bot, Cards, Specials, Layout, Boss, Route }

    /// <summary>Seeded SplitMix64 generator. Each system owns one stream, so extra calls never shift another system.</summary>
    public struct SimRandom
    {
        private const ulong Gamma = 0x9E3779B97F4A7C15UL;
        private ulong _state;

        public SimRandom(ulong matchSeed, RandomStream stream, uint index = 0)
        {
            _state = Mix(matchSeed + Gamma) ^ Mix(((ulong)(uint)stream << 32) | index);
        }

        public uint NextUInt()
        {
            _state += Gamma;
            return (uint)(Mix(_state) >> 32);
        }

        /// <summary>Uniform in [0, 1).</summary>
        public float Value01() => (NextUInt() >> 8) * (1f / 16777216f);

        public int Range(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive) return minInclusive;
            ulong span = (ulong)((long)maxExclusive - minInclusive);
            return (int)(minInclusive + (long)((NextUInt() * span) >> 32));
        }

        public float Range(float min, float max) => min + (max - min) * Value01();

        private static ulong Mix(ulong z)
        {
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }
}
