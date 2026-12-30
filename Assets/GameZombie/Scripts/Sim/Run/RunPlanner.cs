using System;

namespace GameZombie.Sim
{
    /// <summary>
    /// The stages of a run. Everything follows from the seed of the run and the roads the team took, so the host and every
    /// client work it out for themselves. Cards have their own stream: a road never changes a card, nor the other way round.
    /// </summary>
    public static class RunPlanner
    {
        /// <summary>The marks of every offer. The rain, the jam and the blackout come on top of them.</summary>
        private const int Marks = 3;
        private const int DoorSpots = 3, DoorSets = DoorSpots * DoorSpots * DoorSpots;
        // The stream has one part for each use, and each part one place for every stage.
        private const uint DoorPart = 0x100, SeedPart = 0x200, TiePart = 0x300, ShortcutPart = 0x400, RainPart = 0x500, KindPart = 0x600, PairPart = 0x700, JamPart = 0x800, DarkPart = 0x900;
        private const int LastRainyStage = 2, LastJammedStage = 2, LastDarkStage = 2;

        /// <param name="index">0 for the first stage.</param>
        /// <param name="choices">Bit i is set when the team took road B after stage i. Bits of later choices do not matter.</param>
        public static StagePlan Stage(ulong runSeed, int index, byte choices, RunConfig config)
        {
            // Nobody has chosen the first road, so nothing is special about it.
            if (index == 0) return Plan(runSeed, 0, choices, false, RouteMark.Familiar, config);
            (StagePlan a, StagePlan b) = Offer(runSeed, index, choices, config);
            return TookB(choices, index) ? b : a;
        }

        /// <summary>The two roads into a stage, from 1 on. They always differ in their mark, and before the last stage in the parts of the town.</summary>
        public static (StagePlan A, StagePlan B) Offer(ulong runSeed, int index, byte choices, RunConfig config)
        {
            if (index == 0) throw new ArgumentOutOfRangeException(nameof(index), "There is only one way into the first stage.");
            StagePlan plain = Plan(runSeed, index, choices, false, RouteMark.Familiar, config), other = Plan(runSeed, index, choices, true, RouteMark.Familiar, config);
            var dice = new SimRandom(runSeed, RandomStream.Route, (uint)index);
            // The same two pieces again must at least be another kind of night.
            int before = SamePieces(runSeed, index, new RoutePair(plain.First, plain.Second), choices, config);
            int avoid = before >= 0 ? (int)Stage(runSeed, before, choices, config).Mark : -1;
            if (avoid >= Marks) avoid = -1;
            int a = dice.Range(0, avoid >= 0 ? Marks - 1 : Marks);
            if (avoid >= 0 && a >= avoid) a++;
            int b = 0, left = dice.Range(0, avoid >= 0 ? Marks - 2 : Marks - 1);
            while (b == a || b == avoid || left-- > 0) b++;
            plain.Mark = (RouteMark)a;
            other.Mark = (RouteMark)b;
            bool rains = Rains(runSeed, index, config, out bool onB);
            if (rains) (onB ? ref other : ref plain).Mark = RouteMark.Rain;
            if (IsJammed(runSeed, index, config, out bool jamOnB)) ((rains ? !onB : jamOnB) ? ref other : ref plain).Mark = RouteMark.Jam;
            if (IsDark(runSeed, index, plain, other, config, out bool darkOnB)) (darkOnB ? ref other : ref plain).Mark = RouteMark.Blackout;
            return (plain, other);
        }

        /// <summary>Whether it rains on one of the two roads into a stage. Dice of its own: without rain every run is as it was.</summary>
        private static bool Rains(ulong runSeed, int index, RunConfig config, out bool onB)
        {
            var dice = new SimRandom(runSeed, RandomStream.Route, RainPart | (uint)index);
            onB = dice.Range(0, 2) == 1;
            return index <= LastRainyStage && dice.Value01() < config.rainChance;
        }

        /// <summary>Whether vehicles jam one of the two roads into a stage. Dice of its own, as for the rain.</summary>
        private static bool IsJammed(ulong runSeed, int index, RunConfig config, out bool onB)
        {
            var dice = new SimRandom(runSeed, RandomStream.Route, JamPart | (uint)index);
            onB = dice.Range(0, 2) == 1;
            return index <= LastJammedStage && dice.Value01() < config.jamChance;
        }

        /// <summary>
        /// Whether the power is out on one of the two roads into a stage. It comes last and takes nothing from the rain or the jam.
        /// Dice of its own, as for them.
        /// </summary>
        private static bool IsDark(ulong runSeed, int index, in StagePlan a, in StagePlan b, RunConfig config, out bool onB)
        {
            var dice = new SimRandom(runSeed, RandomStream.Route, DarkPart | (uint)index);
            bool mayA = RunBlackout.MayGoDark(a, config), mayB = RunBlackout.MayGoDark(b, config);
            onB = dice.Range(0, 2) == 1 ? mayB : !mayA;
            return index <= LastDarkStage && (mayA || mayB) && dice.Value01() < config.darkChance;
        }

        /// <summary>For a vote without a clear winner, or without voters.</summary>
        internal static SimRandom Dice(ulong runSeed, int index) => new SimRandom(runSeed, RandomStream.Route, TiePart | (uint)index);

        /// <summary>For <see cref="RunShortcut"/>, one for everybody and one for the team.</summary>
        internal static SimRandom ShortcutDice(ulong runSeed, uint who) => new SimRandom(runSeed, RandomStream.Route, ShortcutPart | who);

        /// <summary>For <see cref="SpecialPlan"/>: which kinds the run shows first.</summary>
        internal static SimRandom KindDice(ulong runSeed) => new SimRandom(runSeed, RandomStream.Route, KindPart);

        private static StagePlan Plan(ulong runSeed, int index, byte choices, bool roadB, RouteMark mark, RunConfig config)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (index < 0 || index >= config.stages.Count) throw new ArgumentOutOfRangeException(nameof(index));
            var seed = new SimRandom(runSeed, RandomStream.Route, SeedPart | (uint)index);
            var plan = new StagePlan { Index = (byte)index, Mark = mark, Seed = (ulong)seed.NextUInt() << 32 | seed.NextUInt(), RunSeed = runSeed };
            RoutePair pair = PairOf(runSeed, index, choices, roadB, config);
            (plan.First, plan.Second) = (pair.First, pair.Second);
            if (plan.Second != RoutePiece.None) plan.Doors = Pack(DoorsOf(runSeed, index, choices, roadB, config));
            return plan;
        }

        /// <summary>The two pairs of pieces a stage may have. The first stage has one road, and the last one belongs to the boss.</summary>
        private static (RoutePair A, RoutePair B) PairsOf(ulong runSeed, int index, byte choices, RunConfig config)
        {
            if (index == config.stages.Count - 1) return (RoutePair.Boss, RoutePair.Boss);
            if (!config.morePairs) return RunPairs.BeforeThereWasAList(index);
            var before = new RoutePair[index];
            for (int i = 0; i < index; i++) before[i] = PairOf(runSeed, i, choices, TookB(choices, i), config);
            var dice = new SimRandom(runSeed, RandomStream.Route, PairPart | (uint)index);
            return RunPairs.Choose(before, ref dice);
        }

        private static RoutePair PairOf(ulong runSeed, int index, byte choices, bool roadB, RunConfig config)
        {
            (RoutePair a, RoutePair b) = PairsOf(runSeed, index, choices, config);
            return roadB ? b : a;
        }

        private static bool TookB(byte choices, int index) => index > 0 && (choices & (1 << (index - 1))) != 0;

        /// <summary>The last stage before this one with the same pieces in the same order, -1 for none.</summary>
        private static int SamePieces(ulong runSeed, int index, RoutePair pieces, byte choices, RunConfig config)
        {
            for (int i = index - 1; i >= 0; i--) if (PairOf(runSeed, i, choices, TookB(choices, i), config).Equals(pieces)) return i;
            return -1;
        }

        /// <summary>One of the 27 ways to open the three doors, and not the one of the last time with these pieces.</summary>
        private static int DoorsOf(ulong runSeed, int index, byte choices, bool roadB, RunConfig config)
        {
            var dice = new SimRandom(runSeed, RandomStream.Route, DoorPart | (uint)index);
            int before = SamePieces(runSeed, index, PairOf(runSeed, index, choices, roadB, config), choices, config);
            if (before < 0) return dice.Range(0, DoorSets);
            int used = DoorsOf(runSeed, before, choices, TookB(choices, before), config), doors = dice.Range(0, DoorSets - 1);
            return doors >= used ? doors + 1 : doors;
        }

        private static byte Pack(int doors) =>
            (byte)(doors % DoorSpots | doors / DoorSpots % DoorSpots << 2 | doors / (DoorSpots * DoorSpots) << 4);
    }
}
