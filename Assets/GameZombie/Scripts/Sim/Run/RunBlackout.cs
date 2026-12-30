using System.Collections.Generic;
using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// The road "Cúp Điện" (04-game-design.md of the roguelite run, section 1.5): the lamps of the town are out, a zombie sees
    /// less far, and the next card of the team is rare or better. Light is baked, never turned down in a match, so every pair
    /// that can go dark has a second scene, and the road is only offered where that scene is in the game.
    /// </summary>
    public static class RunBlackout
    {
        /// <summary>
        /// The pairs with a scene in the dark, one bit each in <see cref="RunConfig.darkPairs"/>: new ones go to the end. Only what a
        /// team can be offered is worth one. A pair that opens a run is not: P05 is part of all of them, so none of them comes again.
        /// </summary>
        public static readonly IReadOnlyList<RoutePair> Pairs = new[]
        {
            new RoutePair(RoutePiece.P02, RoutePiece.P01),
            new RoutePair(RoutePiece.P04, RoutePiece.P06),
            new RoutePair(RoutePiece.P04, RoutePiece.P02)
        };

        /// <summary><see cref="RunConfig.darkPairs"/> when every scene is there.</summary>
        internal static int All => (1 << Pairs.Count) - 1;

        /// <summary>The bit of a pair, 0 for one that never goes dark.</summary>
        internal static int BitOf(RoutePair pair)
        {
            for (int i = 0; i < Pairs.Count; i++) if (Pairs[i].Equals(pair)) return 1 << i;
            return 0;
        }

        /// <summary>A road has one mark, and the rain and the jam have chosen before.</summary>
        internal static bool MayGoDark(in StagePlan plan, RunConfig config) =>
            plan.Mark < RouteMark.Rain && (config.darkPairs & BitOf(new RoutePair(plan.First, plan.Second))) != 0;

        public static bool IsDark(IMatchView view) => view.Run.State.StageCount > 0 && view.Run.State.Plan.Mark == RouteMark.Blackout;

        /// <summary>How far a zombie sees. What it hears has nothing to do with light.</summary>
        public static float SightRange(IMatchView view)
        {
            float usual = view.Config.Zombie.visionRange;
            return IsDark(view) ? Mathf.Min(usual, view.Config.Run.darkVisionRange) : usual;
        }
    }
}
