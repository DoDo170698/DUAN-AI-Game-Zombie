using System.Collections.Generic;
using GameZombie.Sim;
using UnityEngine;
using static GameZombie.Editor.EnvLevelArt;
using static GameZombie.Editor.LevelFurniture;

namespace GameZombie.Editor
{
    /// <summary>
    /// "Phố Quán": a street 14 m wide with pavements, food stalls and plastic tables. Long lines of fire and little to hide
    /// behind; it shifts sideways once, so that nobody sees from one end to the other.
    /// Metres of a stage: middle door at x 0, south edge at z 0.
    /// </summary>
    internal sealed class P05PhoQuan : IStagePiece
    {
        private static readonly Vector3 FoldingTable = new Vector3(0.75f, 0.7f, 0.6f);

        // What cooks at the kerb, which way it faces.
        private static readonly (string Kind, string Zone, float X, float Z, float Yaw)[] Kitchens =
        {
            ("HuTieu", "V1", -4.2f, 12.5f, 180f), ("Grill", "V1", -11.6f, 24.5f, 0f), ("BanhMi", "V1", -4.6f, 31.6f, 180f), ("HuTieu", "V2", 9.4f, 24.5f, 180f), ("Grill", "V2", 2.6f, 38f, 0f),
            ("HuTieu", "V2", 9.6f, 47.6f, 180f)
        };

        public string Sign => "Sign_Wide_HuTieu";

        public Vector3 ShiftTo(float south) => new Vector3(0f, 0f, south);

        public void Plan(LevelPlan p)
        {
            p.Area("V0", ZoneKind.Cross, -22, 22, 0, 8);
            p.Area("V1", ZoneKind.Cross, -15, -1, 8, 34);
            p.Area("V2", ZoneKind.Cross, -1, 13, 20, 52);
            p.Area("V3", ZoneKind.Cross, -22, 22, 52, 60);
            p.Area("V4", ZoneKind.Room, -24, -15, 13, 22);
            p.Area("V5", ZoneKind.Room, 13, 22, 36, 45);
            p.DoorAlongX(8, -15, -1);
            p.DoorAlongZ(-1, 20, 34);
            p.DoorAlongX(52, -1, 13);
            p.DoorAlongZ(-15, 16.5f, 18.5f, LevelBuilder.DoorHeight);
            p.DoorAlongZ(13, 39.5f, 41.5f, LevelBuilder.DoorHeight);

            p.BlindAlley(-22, 4, Vector3.left);
            p.BlindAlley(22, 4, Vector3.right);
            p.BlindAlley(-15, 28, Vector3.left);
            p.BlindAlley(13, 28, Vector3.right);
            p.BlindAlley(-8, 34, Vector3.forward);
            p.BlindAlley(-22, 56, Vector3.left);
            p.BlindAlley(22, 56, Vector3.right);
            p.HouseSpawn(-15.8f, 13.8f, -15.8f, 21.2f);
            p.HouseSpawn(13.8f, 36.8f, 13.8f, 44.2f);

            // The kitchens on wheels stand at the kerb, the tables behind them.
            foreach ((string _, string zone, float x, float z, float _) in Kitchens) p.Obstacle(zone, "Kitchen " + x + " " + z, x, z, 2.4f, 1.2f, 1.2f);
            p.Obstacle("V1", "Tricycle", -9.6f, 17.4f, 2.5f, 1.2f, 1.2f);
            p.Obstacle("V2", "Barrier 1", 4.6f, 31.6f, 3f, 0.6f, 1.2f);
            p.Obstacle("V3", "Barrier 2", -9f, 56f, 3f, 0.6f, 1.2f);
            p.Obstacle("V4", "Table", -21f, 19.6f, 2f, 1f, LevelBuilder.TableHeight);
            p.Obstacle("V5", "Table", 19.6f, 43f, 2f, 1f, LevelBuilder.TableHeight);

            int table = 0;
            foreach ((string zone, float x, float z) in new[]
                     { ("V1", -2.6f, 15.6f), ("V1", -2.8f, 17.8f), ("V1", -13.2f, 21.8f), ("V1", -13f, 11.4f), ("V2", 11.4f, 32f), ("V2", 11.2f, 34.2f), ("V2", 0.8f, 41.4f), ("V2", 0.9f, 44f), ("V2", 11.2f, 21.6f) })
            {
                p.Furnish(new[] { new Item(zone, ++table % 3 == 0 ? "St_Table_HuTieu" : "St_Table_Beer", x, z, x * 7f % 20f, FoldingTable) });
                p.Put(zone, "Stool_Red", x - 0.7f, z + 0.1f, 0f);
                p.Put(zone, "Stool_Blue", x + 0.72f, z - 0.15f, 30f);
                p.Put(zone, "Stool_Red", x + 0.1f, z + 0.65f, 50f);
                p.Put(zone, "Debris_Paper", x, z - 0.9f, x * 40f);
            }
            p.Furnish(new[]
            {
                new Item("V1", "St_Motorbike_Black", -14f, 14.4f, 92f, Parked), new Item("V1", "Motorbike_Street", -14f, 15.5f, 88f, Parked), new Item("V1", "Motorbike_Covered", -14f, 19.6f, 90f, Parked),
                new Item("V2", "St_Motorbike_Blue", 12f, 37f, -90f, Parked), new Item("V2", "St_Motorbike_White", 12f, 38.2f, -86f, Parked), new Item("V2", "Motorbike_Fallen", 5.6f, 43.8f, 0f, Fallen),
                new Item("V0", "Trash_Pile", 7f, 7.2f, 180f, Heap), new Item("V3", "Ticket_Booth", -17f, 53.05f, 0f, Booth),
                new Item("V4", "Kitchen_Counter", -23.5f, 17f, 90f, Kitchen), new Item("V4", "Fridge_Small", -23.5f, 15f, 90f, Fridge), new Item("V4", "TV_CRT", -20f, 13.5f, 0f, Tv), new Item("V4", "Calendar_Wall", -18f, 21.85f, 180f, y: 2f),
                new Item("V5", "Kitchen_Counter", 21.5f, 40f, -90f, Kitchen), new Item("V5", "Fridge_Small", 21.5f, 38f, -90f, Fridge), new Item("V5", "Fan_Standing", 14f, 38f, 60f)
            });
            p.Pickup(PickupKind.Medkit, -21f, 19.6f, LevelBuilder.TableHeight);
            p.Pickup(PickupKind.Medkit, 19.6f, 43f, LevelBuilder.TableHeight);
            p.Pickup(PickupKind.AmmoBox, -16.4f, 14f);
            p.Pickup(PickupKind.AmmoBox, 20.6f, 36.8f);
            p.Pickup(PickupKind.AmmoBox, -13.9f, 32.8f);
            p.Pickup(PickupKind.AmmoBox, 12f, 50.8f);
            p.Pickup(PickupKind.AmmoBox, 20.8f, 7.1f);
            p.Pickup(PickupKind.AmmoBox, -20.8f, 59f);

            p.Lamp("V0", LampKind.Pole, 10f, 8f, 180f, live: true);
            p.Lamp("V0", LampKind.Wall, -18f, 8f, 180f);
            p.Lamp("V1", LampKind.Pole, -15f, 24f, 90f, live: true, shadows: true);
            p.Lamp("V1", LampKind.Pole, -1f, 13f, -90f);
            p.Lamp("V2", LampKind.Pole, 13f, 33f, -90f, live: true);
            p.Lamp("V2", LampKind.Pole, -1f, 46f, 90f);
            p.Lamp("V3", LampKind.Wall, -12f, 52f, 0f);
            p.Lamp("V3", LampKind.Wall, 17f, 52f, 0f);
            p.TubeLamp("V4", -19.5f, 2.9f, 21.85f, 180f, 7f);
            p.TubeLamp("V5", 17.5f, 2.9f, 44.85f, 180f, 7f);
            p.TubeLamp("V1", -14.85f, 2.78f, 17.5f, 90f, 3.4f);
            p.TubeLamp("V2", 12.85f, 2.78f, 40.5f, -90f, 3.4f);
            p.Stain(-7.6f, 27.2f, 2.1f);
            p.Stain(6.8f, 35.4f, 1.8f);
            p.Stain(3.4f, 49.8f, 1.6f);
        }

        public void Dress(LevelPlan p)
        {
            foreach ((string zone, float x, float yaw, float from, float to) in new[] { ("V1", -14.85f, 90f, 8.2f, 26f), ("V1", -1.15f, -90f, 8.2f, 20f), ("V2", 12.85f, -90f, 30f, 52f), ("V2", -0.85f, 90f, 34.2f, 52f) })
            {
                Transform ground = Group(zone, "Street");
                int count = Mathf.Max(1, Mathf.FloorToInt((to - from) / 4f));
                float length = (to - from) / count;
                // Pressed flat: it has no collider, and nobody shall seem to wade in it.
                for (int i = 0; i < count; i++) Place(ground, "Sidewalk_4m", p.At(x, 0f, from + (i + 0.5f) * length), yaw, new Vector3(length / 4f, 0.6f, 1f));
            }
            foreach ((string kind, string zone, float x, float z, float yaw) in Kitchens)
            {
                Transform props = Group(zone, "Props");
                Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
                Vector3 at = p.At(x, 0f, z);
                if (kind == "HuTieu")
                {
                    PlaceAll(props, "St_HuTieu_Cart", at, yaw);
                    Light(props, "Cart", LightType.Point, at + Vector3.up * 1.8f, Vector3.down, Warm, 2.6f, 5f);
                }
                // The cart is smaller than the box it stands for.
                else if (kind == "BanhMi") Place(props, "BanhMi_Cart", at + turn * new Vector3(0.19f, 0f, 0f), yaw, new Vector3(1.17f, 1f, 1.3f));
                else
                {
                    PlaceAll(props, "St_Grill", at + turn * new Vector3(-0.62f, 0f, 0.32f), yaw);
                    PlaceAll(props, "St_Beer_Crates_Wide", at + turn * new Vector3(0.5f, 0f, 0.35f), yaw);
                    PlaceAll(props, "St_Beer_Crates_Wide", at + turn * new Vector3(0.45f, 0f, -0.35f), yaw + 180f);
                    PlaceAll(props, "St_Parasol", at + turn * new Vector3(-0.55f, 0f, -0.25f), yaw);
                    Light(props, "Embers", LightType.Point, at + turn * new Vector3(-0.62f, 1.1f, 0.5f), Vector3.down, Shrine, 1.8f, 2.8f);
                }
            }
            foreach ((string piece, string zone, float x, float y, float z, float yaw) in new[]
                     {
                         ("St_Sign_Quan", "V1", -14.84f, 3.2f, 17.5f, 90f), ("St_Sign_Quan", "V2", 12.84f, 3.2f, 40.5f, -90f), ("St_Sign_Bia", "V1", -14.84f, 3f, 20.6f, 90f), ("St_Sign_Bia", "V1", -1.16f, 3.4f, 10.4f, -90f),
                         ("St_Sign_Bia", "V2", 12.84f, 3f, 43.4f, -90f), ("St_Sign_Bia", "V2", -0.84f, 3.4f, 39.6f, 90f), ("St_Menu_Board", "V1", -13.9f, 0f, 21f, 100f), ("St_Menu_Board", "V2", 11.9f, 0f, 42.6f, -80f),
                         ("St_Beer_Crates", "V1", -14.5f, 0f, 18.95f, 90f), ("St_Beer_Crates", "V2", 12.5f, 0f, 35.6f, -90f), ("St_Parasol", "V1", -1.9f, 0f, 16.7f, 0f), ("St_Parasol", "V2", 12.2f, 0f, 33.1f, 0f),
                         ("St_Parasol", "V2", -0.3f, 0f, 42.7f, 0f), ("St_Bicycle", "V1", -1.45f, 0f, 19.2f, 90f)
                     })
                PlaceAll(Group(zone, "Props"), piece, p.At(x, y, z), yaw);
            // The moon throws the shadow of the balconies on this wall, and no lamp of the street reaches into it.
            p.Porch(Group("V0", "Lamps"), 0f, 7.85f, 180f);
            foreach ((string zone, float x, float z) in new[] { ("V1", -14f, 20.6f), ("V1", -2f, 10.4f), ("V2", 12f, 43.4f), ("V2", 0f, 39.6f) })
                Light(Group(zone, "Props"), "Beer Sign", LightType.Point, p.At(x, 2.8f, z), Vector3.down, Sodium, 1.8f, 5f);
            // Bulbs from house to house over the tables.
            Transform street = Group("V1", "Props");
            Bulbs(street, p.At(-14.8f, 4.1f, 11f), p.At(-1.2f, 4.1f, 17f), 0.9f, 13);
            Bulbs(Group("V2", "Props"), p.At(-0.8f, 4.1f, 42f), p.At(12.8f, 4.1f, 35f), 0.9f, 13);
            Light(street, "Bulbs", LightType.Point, p.At(-7f, 3f, 14f), Vector3.down, Warm, 5f, 10f);
            Light(Group("V2", "Props"), "Bulbs", LightType.Point, p.At(6f, 3f, 38.6f), Vector3.down, Warm, 5f, 10f);
        }

        public IEnumerable<RouteNode> Enter(LevelPlan p, int door)
        {
            yield return p.Node(StageJoint.Doors[door], 4f);
            yield return p.Node(-7.5f, 7f);
            yield return p.Node(-7.6f, 20.5f);
        }

        public IEnumerable<RouteNode> Leave(LevelPlan p, int door)
        {
            yield return p.Node(-1f, 27f);
            yield return p.Node(6.4f, 34.5f);
            yield return p.Node(6f, 51f);
        }

        public (Vector3 Back, float Yaw) Switch(LevelPlan p, int door) => (p.At(StageJoint.Doors[door] + (door == 2 ? -3f : 3f), 1.2f, 59.85f), 180f);

        public Vector3 Anchor(LevelPlan p) => p.At(-7.5f, 10f);
    }
}
