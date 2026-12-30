using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Host;
using GameZombie.Sim;

namespace GameZombie.Editor
{
    /// <summary>
    /// The stages of <see cref="RunPairs"/> that StageLayout does not name. That file is an input of the light of the first five,
    /// which were baked before there were more; what follows from the list can be worked out here.
    /// </summary>
    internal static class MoreStages
    {
        private static readonly Dictionary<RoutePiece, Func<IStagePiece>> Pieces = new Dictionary<RoutePiece, Func<IStagePiece>>
        {
            [RoutePiece.P01] = () => new P01HemGap(true), [RoutePiece.P02] = () => new P02SanCho(true), [RoutePiece.P04] = () => new P04XomTro(), [RoutePiece.P05] = () => new P05PhoQuan(),
            [RoutePiece.P06] = () => new P06BaiGiuXe(), [RoutePiece.P07] = () => new P07KaraokeNgoNho()
        };
        private static readonly string[] First = { StageLayout.P01P02, StageLayout.P02P01, StageLayout.P04P02, StageLayout.P01P05, StageLayout.P03 };

        private static Dictionary<string, RoutePair> New => RunPairs.All.ToDictionary(SceneOf).Where(pair => !First.Contains(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value);

        internal static string SceneOf(RoutePair pair) => BuildPaths.Scenes + "/" + RunDirector.SceneFor(new StagePlan { First = pair.First, Second = pair.Second }) + ".unity";

        /// <summary>Every stage a run can lead to, the first five in their old order.</summary>
        public static string[] Scenes => First.Concat(New.Keys).Concat(StageDark.Pairs.Keys).ToArray();

        public static bool IsNew(StageLayout stage) =>
            New.Values.Any(pair => stage.First.GetType() == Pieces[pair.First]().GetType() && stage.Second?.GetType() == Pieces[pair.Second]().GetType());

        /// <summary>Any stage there is.</summary>
        public static StageLayout For(string scene) =>
            New.TryGetValue(scene, out RoutePair pair) || StageDark.Pairs.TryGetValue(scene, out pair) ? new StageLayout(scene, Pieces[pair.First](), Pieces[pair.Second]()) : StageLayout.For(scene);

        /// <summary>For <see cref="EnvBake"/>: the new scenes, each with the files that decide how its light looks.</summary>
        public static IEnumerable<(string Path, string[] Sources)> Baked => New.Concat(StageDark.Pairs).Select(stage => (stage.Key,
            new[] { nameof(StageLayout), nameof(StageTidy), nameof(SignSight), nameof(K01TiemTapHoa), nameof(StageJoint) }
                .Concat(new[] { stage.Value.First, stage.Value.Second }.SelectMany(FilesOf)).Concat(StageDark.Sources(stage.Key)).ToArray()));

        private static IEnumerable<string> FilesOf(RoutePiece piece)
        {
            yield return Pieces[piece]().GetType().Name;
            if (piece == RoutePiece.P06) yield return nameof(HandPaint);
            if (piece != RoutePiece.P07) yield break;
            yield return nameof(KaraokeArt);
            yield return nameof(KrKit);
        }
    }
}
