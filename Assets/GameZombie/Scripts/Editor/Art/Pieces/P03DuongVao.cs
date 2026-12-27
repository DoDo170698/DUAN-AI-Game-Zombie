using System.Collections.Generic;
using GameZombie.Sim;
using UnityEngine;
using static GameZombie.Editor.LevelFurniture;

namespace GameZombie.Editor
{
    /// <summary>
    /// "Đường Vào Bến": the last streets before the bus station. Quiet on purpose: 80 m with a few of them, so that the team can
    /// count its rounds. South door at x 0, z 0; the yard opens at x 0, z 44.
    /// </summary>
    internal sealed class P03DuongVao : ILevelPiece
    {
        internal const float Depth = 44f;

        public void Plan(LevelPlan p)
        {
            p.Area("R1", ZoneKind.Alley, -4, 4, 0, 10);
            p.Area("R2", ZoneKind.Cross, -24, 4, 10, 18);
            p.Area("R3", ZoneKind.Alley, -24, -18, 18, 36);
            p.Area("R4", ZoneKind.Cross, -24, 4, 36, Depth);
            p.BlindAlley(4, 14, Vector3.right);
            p.BlindAlley(-24, 14, Vector3.left);
            p.BlindAlley(-18, 27, Vector3.right);
            p.BlindAlley(-24, 30, Vector3.left);
            p.BlindAlley(4, 40, Vector3.right);
            p.DoorAlongX(10, -4, 4);
            p.DoorAlongX(18, -24, -18);
            p.DoorAlongX(36, -24, -18);
            p.DoorAlongX(Depth, -2.5f, 2.5f, LevelBuilder.GateHeight);

            p.Obstacle("R2", "Barrier 1", -7f, 13.4f, 0.6f, 3f, 1.2f);
            p.Obstacle("R2", "Barrier 2", -15f, 14.8f, 0.6f, 3f, 1.2f);
            p.Obstacle("R3", "Tricycle", -22.4f, 23f, 2.5f, 1.2f, 1.2f);
            p.Obstacle("R3", "Crates 1", -18.8f, 32.5f, 1f, 1f, 1.2f);
            p.Obstacle("R4", "Stall 1", -13f, 37.2f, 2.4f, 1.2f, 1.2f);
            p.Obstacle("R4", "Stall 2", -8f, 37.2f, 2.4f, 1.2f, 1.2f);
            p.Furnish(new[]
            {
                new Item("R1", "Motorbike_Street", -2.6f, 6.4f, 92f, Parked), new Item("R2", "Bench_Waiting", 1.6f, 17.45f, 180f, Bench), new Item("R2", "Motorbike_Fallen", -19.5f, 11f, 0f, Fallen),
                new Item("R2", "Trash_Pile", -11.4f, 17.3f, 180f, Heap), new Item("R4", "Shelter_Waiting", -13.4f, 42.7f, 180f, ShelterBack, 1.08f), new Item("R4", "Bench_Waiting", -13.4f, 43.05f, 180f, Bench),
                new Item("R4", "Fence_Steel", -5.4f, 41.6f, 80f, Fence), new Item("R4", "Fence_Steel", -5.1f, 39.8f, 97f, Fence)
            });

            p.Pickup(PickupKind.AmmoBox, 2.9f, 8.8f);
            p.Pickup(PickupKind.AmmoBox, -22.8f, 16.8f);
            p.Pickup(PickupKind.AmmoBox, -22.7f, 34.6f);
            p.Pickup(PickupKind.Medkit, -16.2f, 42.9f);
            p.Pickup(PickupKind.AmmoBox, 2.8f, 37.4f);

            p.Lamp("R1", LampKind.Wall, 4f, 5f, -90f);
            p.Lamp("R2", LampKind.Pole, -10f, 18f, 180f, live: true);
            p.Lamp("R2", LampKind.Wall, -20f, 10f, 0f);
            p.Lamp("R3", LampKind.Wall, -24f, 25f, 90f);
            p.Lamp("R4", LampKind.Pole, -21f, 44f, 180f, live: true, shadows: true);
            p.Lamp("R4", LampKind.Wall, -2f, 36f, 0f);
            p.TubeLamp("R4", 0f, 3.35f, Depth - 0.2f, 180f, 7f);
            p.TubeLamp("F", 0f, 3.35f, Depth + 0.2f, 0f, 7f);
            p.Stain(-20.4f, 20.6f, 2f);
            p.Stain(-6f, 40.2f, 1.7f);
            p.Stain(0.8f, 12.6f, 1.5f);
            foreach ((string zone, string piece, float x, float z, float yaw) in new[]
                     { ("R4", "Luggage_Set", -10.2f, 42.6f, 160f), ("R4", "Luggage_Set", 2.2f, 42.8f, 200f), ("R4", "Sack_Rice", -9.6f, 41.4f, 40f), ("R2", "Cardboard_Box", -0.4f, 17.3f, 20f) })
                p.Put(zone, piece, x, z, yaw);
        }

        public void Dress(LevelPlan p)
        {
            Transform signs = EnvLevelArt.Group("Openings", "Signs");
            EnvLevelArt.Place(signs, "Sign_Wide_BenXe", p.At(0f, 4.6f, Depth - 0.18f), 180f);
            EnvLevelArt.Place(signs, "Sign_Wide_BenXe", p.At(0f, 4.6f, Depth + 0.18f), 0f);
        }

        /// <summary>
        /// The bulb over the radio hangs 1.5 m above the table and washes out everything on it. Here and not in P03BenXe: that
        /// file is an input of the light of Level_M1.
        /// </summary>
        public static void SoftenRadioLamp()
        {
            const float intensity = 4f;
            int found = 0;
            foreach (Light light in GameObject.Find(EnvBake.ArtRoot).GetComponentsInChildren<Light>(true))
            {
                if (light.name != "Bulb" || light.type != LightType.Spot) continue;
                light.intensity = intensity;
                found++;
            }
            if (found != 1) throw new System.InvalidOperationException("Expected one bulb over the radio, found " + found);
        }

        public static IEnumerable<RouteNode> Way(LevelPlan p) => new[]
        {
            p.Node(0f, 4f), p.Node(-1f, 15.5f), p.Node(-21f, 14f), p.Node(-20f, 27f), p.Node(-21f, 40f), p.Node(-3f, 42f), p.Node(0f, 48f)
        };
    }
}
