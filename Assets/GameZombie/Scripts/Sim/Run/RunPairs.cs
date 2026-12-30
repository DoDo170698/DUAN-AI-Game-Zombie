using System;
using System.Collections.Generic;

namespace GameZombie.Sim
{
    /// <summary>The two pieces of a stage, in the order the team walks them.</summary>
    public readonly struct RoutePair : IEquatable<RoutePair>
    {
        public static readonly RoutePair Boss = new RoutePair(RoutePiece.P03, RoutePiece.None);

        public readonly RoutePiece First, Second;
        /// <summary>Whether a run may begin with it.</summary>
        public readonly bool Opens;

        public RoutePair(RoutePiece first, RoutePiece second, bool opens = false) => (First, Second, Opens) = (first, second, opens);

        public bool Has(RoutePiece piece) => First == piece || Second == piece;
        /// <summary>The same two, in either order.</summary>
        public bool IsLike(RoutePair other) => Has(other.First) && Has(other.Second);

        public bool Equals(RoutePair other) => First == other.First && Second == other.Second;
        public override bool Equals(object other) => other is RoutePair pair && Equals(pair);
        public override int GetHashCode() => (int)First << 8 | (int)Second;
        public override string ToString() => First + "_" + Second;
    }

    /// <summary>
    /// Every pair of pieces there is, and which two of them a team is offered (04-game-design.md of the roguelite run, section
    /// 2.3). One more pair is one more line here: its scene is built and baked with the others, and a run needs all of them.
    /// Raise <see cref="RunContent.Version"/> with it.
    /// </summary>
    public static class RunPairs
    {
        /// <summary>The third stage leads through the market, the widest place before the boss.</summary>
        private const int MarketStage = 2;
        // What must not be, against what should not be. A run of four stages never has to break any but the last.
        private const int NoMarket = 1000, SamePairAgain = 100, ThroughTheSameDoor = 50, Seen = 1;

        /// <summary>
        /// Never P01 beside P07 (both narrow) nor P02 beside P05 (both wide). No first stage has the market: the third one
        /// always does. P04 and P06 do not open a run either: both are slow to cross, and a team without cards meets the later waves.
        /// P07 is a house and only comes after a wide piece. With P05 it opens a run: every first stage has P05, so later on there
        /// would always be a pair with less that the team knows, and nobody would ever see this one.
        /// </summary>
        public static readonly IReadOnlyList<RoutePair> All = new[]
        {
            new RoutePair(RoutePiece.P01, RoutePiece.P02),
            new RoutePair(RoutePiece.P02, RoutePiece.P01),
            new RoutePair(RoutePiece.P04, RoutePiece.P02),
            new RoutePair(RoutePiece.P01, RoutePiece.P05, opens: true),
            new RoutePair(RoutePiece.P06, RoutePiece.P02),
            new RoutePair(RoutePiece.P04, RoutePiece.P06),
            new RoutePair(RoutePiece.P05, RoutePiece.P04, opens: true),
            new RoutePair(RoutePiece.P05, RoutePiece.P01, opens: true),
            new RoutePair(RoutePiece.P02, RoutePiece.P07),
            new RoutePair(RoutePiece.P05, RoutePiece.P07, opens: true)
        };

        /// <summary>
        /// The two pairs for the stage after these, twice the same for the first. The one with the fewest pieces the team has
        /// already seen, and the best that is not the same two pieces again; the dice choose between equals and who is road A.
        /// </summary>
        internal static (RoutePair A, RoutePair B) Choose(RoutePair[] before, ref SimRandom dice)
        {
            RoutePair one = Best(before, null, ref dice);
            if (before.Length == 0) return (one, one);
            RoutePair other = Best(before, one, ref dice);
            return dice.Range(0, 2) == 0 ? (one, other) : (other, one);
        }

        private static RoutePair Best(RoutePair[] before, RoutePair? notLike, ref SimRandom dice)
        {
            int least = int.MaxValue, equals = 0;
            RoutePair best = default;
            foreach (RoutePair pair in All)
            {
                if (before.Length == 0 && !pair.Opens || notLike.HasValue && pair.IsLike(notLike.Value)) continue;
                int cost = Cost(pair, before);
                if (cost > least) continue;
                equals = cost < least ? 1 : equals + 1;
                least = cost;
                if (dice.Range(0, equals) == 0) best = pair;
            }
            return best;
        }

        private static int Cost(RoutePair pair, RoutePair[] before)
        {
            int cost = before.Length == MarketStage && !pair.Has(RoutePiece.P02) ? NoMarket : 0;
            bool first = false, second = false;
            foreach (RoutePair old in before)
            {
                if (pair.IsLike(old)) cost += SamePairAgain;
                first |= old.Has(pair.First);
                second |= old.Has(pair.Second);
            }
            if (before.Length > 0 && before[before.Length - 1].Second == pair.First) cost += ThroughTheSameDoor;
            return cost + (first ? Seen : 0) + (second ? Seen : 0);
        }

        /// <summary>The pieces of a run without <see cref="RunConfig.morePairs"/>.</summary>
        internal static (RoutePair A, RoutePair B) BeforeThereWasAList(int index)
        {
            if (index == 2) return (new RoutePair(RoutePiece.P04, RoutePiece.P02), new RoutePair(RoutePiece.P01, RoutePiece.P05));
            RoutePair pair = index % 2 == 0 ? new RoutePair(RoutePiece.P01, RoutePiece.P02) : new RoutePair(RoutePiece.P02, RoutePiece.P01);
            return (pair, pair);
        }
    }
}
