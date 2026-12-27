using System.Linq;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// Where things are on the drawn map of a run, in pixels of T_Run_Map from its upper left corner (layout.json of
    /// tools/art/run_ui.py). The road and its shops are part of the drawing, so it fits only a run of four stages. The places
    /// are not: a seed chooses them.
    /// </summary>
    internal static class RunMapLayout
    {
        public const float Width = 2048f, Height = 1024f;
        public const int StageCount = 4;
        public const float PlaceSize = 360f, DoneSize = 210f, HereSize = 170f, BossSize = 180f;

        /// <summary>The road of every stage.</summary>
        public static readonly Rect[] Roads =
        {
            new Rect(96f, 540f, 468f, 112f), new Rect(580f, 536f, 480f, 80f), new Rect(1080f, 536f, 472f, 76f), new Rect(1568f, 536f, 376f, 256f)
        };
        /// <summary>Where the two places of every stage but the last are drawn: the first above the road, the second below it.</summary>
        public static readonly Vector2[] Spots =
        {
            new Vector2(330f, 300f), new Vector2(385f, 800f), new Vector2(835f, 300f), new Vector2(858f, 800f), new Vector2(1330f, 300f), new Vector2(1375f, 800f)
        };
        /// <summary>Where each stage begins: the start of the road, then the shops.</summary>
        public static readonly Vector2[] Starts = { new Vector2(112f, 550f), new Vector2(590f, 315f), new Vector2(1085f, 315f), new Vector2(1580f, 315f) };
        public static readonly Vector2 Boss = new Vector2(1770f, 388f);

        public static bool Fits(RunStage stage, RunConfig config) => stage.Exists && config.stages.Count == StageCount;

        /// <summary>
        /// The place a stage is about: the first on its way that the team has not been to. When there is no such place it is the
        /// first one, and when the run does not fit the map the last.
        /// </summary>
        public static RoutePiece PlaceOf(RunStage stage, RunConfig config)
        {
            StagePlan plan = stage.Plan(config);
            if (!Fits(stage, config)) return plan.Second == RoutePiece.None ? plan.First : plan.Second;
            StagePlan[] before = Enumerable.Range(0, stage.Stage).Select(i => RunPlanner.Stage(stage.Seed, i, stage.Choices, config)).ToArray();
            bool Known(RoutePiece piece) => piece == RoutePiece.None || before.Any(old => old.First == piece || old.Second == piece);
            return Known(plan.First) && !Known(plan.Second) ? plan.Second : plan.First;
        }
    }
}
