using UnityEngine;
using static GameZombie.Editor.EnvLevelArt;

namespace GameZombie.Editor
{
    /// <summary>What joins P01, P02 and P03 to Level_M1: two gates with their switches, lamps and names.</summary>
    internal sealed class M1Links : ILevelPiece
    {
        public void Plan(LevelPlan p)
        {
            p.DoorAlongX(60, 25, 29, LevelBuilder.GateHeight, leaf: true);
            p.DoorAlongX(118, 33.5f, 38.5f, LevelBuilder.GateHeight, leaf: true);
            p.Switches.Add(("Switch 1", p.At(25.15f, 1.2f, 58f), 90f));
            p.Switches.Add(("Switch 2", p.At(33f, 1.2f, 117.85f), 180f));
            p.TubeLamp("B3", 27f, 3.35f, 59.8f, 180f, 7f);
            p.TubeLamp("C", 27f, 3.35f, 60.2f, 0f, 7f);
            p.TubeLamp("F", 36f, 3.35f, 118.2f, 0f, 7f);
            p.TubeLamp("E", 36f, 3.35f, 117.8f, 180f, 7f);
        }

        public void Dress(LevelPlan p)
        {
            Transform signs = Group("Openings", "Signs");
            // The windows on both sides of the alley leave 2.9 m of the wall free.
            Place(signs, "Sign_Wide_ChoBenSuong", p.At(27f, 4.55f, 59.5f), 180f, new Vector3(0.6f, 0.75f, 1f));
            Place(signs, "Sign_Wide_ChoBenSuong", p.At(27f, 4.55f, 60.5f), 0f, new Vector3(0.8f, 0.9f, 1f));
            Place(signs, "Sign_Wide_BenXe", p.At(36f, 4.6f, 117.82f), 180f);
            Place(signs, "Sign_Wide_BenXe", p.At(36f, 4.6f, 118.18f), 0f);
            foreach ((string _, Vector3 back, float yaw) in p.Switches) Place(Group("Openings", "Switches"), "Gate_Switch", back, yaw);
        }
    }
}
