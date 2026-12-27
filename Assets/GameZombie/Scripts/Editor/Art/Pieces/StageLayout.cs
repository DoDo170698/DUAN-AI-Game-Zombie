using System;
using System.Collections.Generic;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>
    /// What the stages of a run are put together from. Metres from the south: safe room -12 to 0, first piece 0 to 60, joint to
    /// 68, second piece to 128, joint to 136, safe room to 148. The next stage begins where this one ends, 148 m to the south.
    /// </summary>
    internal sealed class StageLayout
    {
        internal const float FirstSouth = 0f, FirstJoint = 60f, SecondSouth = 68f, LastJoint = 128f, NorthRoom = 136f, Length = 148f;
        internal const string P01P02 = BuildPaths.Scenes + "/Stage_P01_P02.unity", P02P01 = BuildPaths.Scenes + "/Stage_P02_P01.unity", P03 = BuildPaths.Scenes + "/Stage_P03.unity",
            P04P02 = BuildPaths.Scenes + "/Stage_P04_P02.unity", P01P05 = BuildPaths.Scenes + "/Stage_P01_P05.unity";
        private static readonly Vector3 SouthRoomShift = new Vector3(0f, 0f, -K01TiemTapHoa.Depth);

        public readonly LevelPlan Level;
        public readonly IStagePiece First, Second;
        public Vector3 FirstShift, SecondShift;

        /// <summary>Two pieces between two safe rooms.</summary>
        public StageLayout(string scene, IStagePiece first, IStagePiece second)
        {
            (First, Second) = (first, second);
            Level = new LevelPlan(scene) { Probes = new Bounds(new Vector3(0f, 3.4f, 68f), new Vector3(77f, 8.8f, 164f)) };
            (FirstShift, SecondShift) = (first.ShiftTo(FirstSouth), second.ShiftTo(SecondSouth));
            Level.Add(new K01TiemTapHoa("K1"), SouthRoomShift);
            Level.Add(first, FirstShift);
            Level.Add(new StageJoint("J1", false, second.Sign), new Vector3(0f, 0f, FirstJoint));
            Level.Add(second, SecondShift);
            Level.Add(new StageJoint("J2", true, null), new Vector3(0f, 0f, LastJoint));
            Level.Add(new K01TiemTapHoa("K2"), new Vector3(0f, 0f, NorthRoom));
            // The back room of the market house has one tube, 9 m from the door that the way of a stage goes through. Here and
            // not in P02SanCho: that file is an input of the light of Level_M1.
            foreach ((IStagePiece piece, Vector3 shift) in new[] { (first, FirstShift), (second, SecondShift) })
                if (piece is P02SanCho) Ask(shift, p => { p.TubeLamp("D", 24.15f, 2.6f, 109.6f, 90f, 3f); return 0; });
        }

        /// <summary>The last stage: one safe room, the streets before the station, the yard.</summary>
        public StageLayout()
        {
            Level = new LevelPlan(P03) { Probes = new Bounds(new Vector3(0f, 3.4f, 40f), new Vector3(77f, 8.8f, 108f)) };
            Level.Add(new K01TiemTapHoa("K1"), SouthRoomShift);
            Level.Add(new P03DuongVao(), FirstShift = Vector3.zero);
            Level.Add(new P03BenXe(), SecondShift = new Vector3(-36f, 0f, P03DuongVao.Depth - 118f));
        }

        public static StageLayout For(string scene)
        {
            switch (scene)
            {
                case P01P02: return new StageLayout(scene, new P01HemGap(true), new P02SanCho(true));
                case P02P01: return new StageLayout(scene, new P02SanCho(true), new P01HemGap(true));
                case P04P02: return new StageLayout(scene, new P04XomTro(), new P02SanCho(true));
                case P01P05: return new StageLayout(scene, new P01HemGap(true), new P05PhoQuan());
                case P03: return new StageLayout();
                default: throw new ArgumentException("No stage is called " + scene);
            }
        }

        /// <summary>Runs with the shift of a piece, for questions to it.</summary>
        public T Ask<T>(Vector3 shift, Func<LevelPlan, T> question)
        {
            Level.Shift = shift;
            try { return question(Level); }
            finally { Level.Shift = Vector3.zero; }
        }

        public RouteNode[] Way(Vector3 shift, Func<LevelPlan, IEnumerable<RouteNode>> question) => Ask(shift, plan => new List<RouteNode>(question(plan)).ToArray());
    }
}
