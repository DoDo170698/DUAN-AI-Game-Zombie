using System.Collections.Generic;
using GameZombie.Sim;
using UnityEngine;
using static GameZombie.Editor.EnvLevelArt;
using static GameZombie.Editor.LevelFurniture;

namespace GameZombie.Editor
{
    /// <summary>
    /// "Xóm Trọ": two rows of rented rooms along a yard 8 m wide, and an alley behind each row. Rooms with two doors join the
    /// yard to the alleys, so the team may split into three lanes and meet again in the street at the end.
    /// Metres of a stage: middle door at x 0, south edge at z 0.
    /// </summary>
    internal sealed class P04XomTro : IStagePiece
    {
        private const float RowBack = 12f, RowFront = 4f, AlleyBack = 16f;

        public string Sign => "Sign_Wide_ComTam";

        // The rooms one can walk through: number on the door, side, from z to z. Between them stand rooms that stay locked.
        private static readonly (string Name, int Side, float Z0, float Z1)[] Rooms =
            { ("Q2", -1, 16, 23), ("Q4", -1, 34, 41), ("Q5", -1, 44, 50), ("Q6", 1, 10, 17), ("Q8", 1, 24, 31), ("Q9", 1, 39, 46) };

        public Vector3 ShiftTo(float south) => new Vector3(0f, 0f, south);

        public void Plan(LevelPlan p)
        {
            p.Area("T1", ZoneKind.Cross, -22, 22, 0, 8);
            p.Area("T2", ZoneKind.Plaza, -RowFront, RowFront, 8, 52);
            p.PlainWalls.Add("T2");
            p.Area("T3", ZoneKind.Alley, -AlleyBack, -RowBack, 8, 52);
            p.Area("T4", ZoneKind.Alley, RowBack, AlleyBack, 8, 52);
            p.Area("T5", ZoneKind.Cross, -22, 22, 52, 60);
            // Where the washing is done: open ways between the yard and the alleys.
            p.Area("T6", ZoneKind.Passage, -RowBack, -RowFront, 27, 31);
            p.Area("T7", ZoneKind.Passage, RowFront, RowBack, 33, 37);
            foreach ((string name, int side, float z0, float z1) in Rooms)
            {
                p.Area(name, ZoneKind.Room, side < 0 ? -RowBack : RowFront, side < 0 ? -RowFront : RowBack, z0, z1);
                float middle = (z0 + z1) * 0.5f;
                // The two doors do not face each other: nobody shoots straight through a room.
                p.DoorAlongZ(side * RowFront, middle - 2.2f, middle - 0.6f, LevelBuilder.DoorHeight);
                p.DoorAlongZ(side * RowBack, middle + 0.6f, middle + 2.2f, LevelBuilder.DoorHeight);
                p.HouseSpawn(side * (RowFront + 0.8f), z1 - 0.8f, side * (RowBack - 1f), z1 - 1f);
                Vector2 bed = new Vector2(side * (RowBack - 1.05f), z0 + 1.35f);
                p.Furnish(new[]
                {
                    new Item(name, "Bed_Wood", bed.x, bed.y, side < 0 ? 90f : -90f, Bed), new Item(name, "Wardrobe_Wood", side * 7.6f, z1 - 0.47f, 180f, Wardrobe),
                    new Item(name, "Fan_Standing", side * 9f, z0 + 0.6f, 20f), new Item(name, "Calendar_Wall", side * 6f, z0 + 0.15f, 0f, y: 2f), new Item(name, "Mirror_Small", side * 9.4f, z1 - 0.15f, 180f, y: 1.6f)
                });
                p.Put(name, "Stool_Red", side * 6.2f, z0 + 0.9f, 15f);
                p.Put(name, "Bucket_Set", side * (RowFront + 1f), z0 + 0.6f, 0f);
                p.Put(name, "Debris_Paper", side * 8f, middle, z0 * 11f);
                p.TubeLamp(name, side * 8f, 2.9f, z0 + 0.15f, 0f, 5f);
                p.TubeLamp("T2", side * (RowFront - 0.15f), 2.78f, middle - 1.4f, side < 0 ? 90f : -90f, 3.2f);
                p.Pickup(name == "Q5" || name == "Q6" ? PickupKind.Medkit : PickupKind.AmmoBox, side * 6.4f, z1 - 1.1f);
            }

            p.BlindAlley(-22, 4, Vector3.left);
            p.BlindAlley(22, 4, Vector3.right);
            p.BlindAlley(-AlleyBack, 14, Vector3.left);
            p.BlindAlley(-AlleyBack, 38, Vector3.left);
            p.BlindAlley(AlleyBack, 22, Vector3.right);
            p.BlindAlley(AlleyBack, 46, Vector3.right);
            p.BlindAlley(-22, 56, Vector3.left);
            p.BlindAlley(22, 56, Vector3.right);

            foreach (float z in new[] { 8f, 52f })
            {
                p.DoorAlongX(z, -RowFront, RowFront);
                p.DoorAlongX(z, -AlleyBack, -RowBack);
                p.DoorAlongX(z, RowBack, AlleyBack);
            }
            p.DoorAlongZ(-RowBack, 27, 31);
            p.DoorAlongZ(-RowFront, 27, 31);
            p.DoorAlongZ(RowFront, 33, 37);
            p.DoorAlongZ(RowBack, 33, 37);

            // The wash place in the middle of the yard, and what tenants have no room for.
            p.Obstacle("T2", "Basin", 0f, 30f, 0.6f, 3f, 1.2f);
            p.Obstacle("T2", "Tricycle", 2.4f, 21f, 2.5f, 1.2f, 1.2f);
            p.Obstacle("T2", "Crates 1", -3.3f, 25.6f, 1f, 1f, 1.2f);
            p.Obstacle("T2", "Table", -2.6f, 42.5f, 1f, 2f, LevelBuilder.TableHeight);
            p.Obstacle("T3", "Crates 2", -15.3f, 32.6f, 1f, 1f, 1.2f);
            p.Obstacle("T4", "Crates 3", 12.7f, 28.4f, 1f, 1f, 1.2f);
            p.Obstacle("T5", "Barrier 2", -10f, 55.6f, 3f, 0.6f, 1.2f);
            p.Obstacle("T5", "Barrier 3", 9f, 56.6f, 3f, 0.6f, 1.2f);
            p.Furnish(new[]
            {
                new Item("T2", "St_Motorbike_Blue", 3f, 9f, 178f, Parked), new Item("T2", "Motorbike_Covered", 3f, 10.2f, 181f, Parked), new Item("T2", "St_Motorbike_Black", -3f, 13.4f, 3f, Parked),
                new Item("T2", "Clothesline", -1.8f, 36.4f, 0f), new Item("T2", "Clothesline", 1.8f, 39.2f, 180f), new Item("T2", "Sofa_Wood", 3.5f, 48.8f, -90f, Sofa),
                new Item("T3", "Trash_Pile", -12.7f, 45.6f, -90f, Heap), new Item("T4", "Motorbike_Fallen", 15.2f, 15f, 0f, Fallen), new Item("T4", "Trash_Pile", 15.3f, 40.6f, -90f, Heap),
                new Item("T1", "St_Motorbike_White", -8.5f, 7.35f, 180f, Parked), new Item("T1", "Motorbike_Street", -6.4f, 7.35f, 177f, Parked), new Item("T1", "Trash_Pile", 9f, 7.2f, 180f, Heap)
            });
            p.Pickup(PickupKind.AmmoBox, -20.8f, 7.1f);
            p.Pickup(PickupKind.AmmoBox, 20.8f, 53.2f);

            p.Lamp("T1", LampKind.Pole, -12f, 0f, 0f, live: true);
            p.Lamp("T1", LampKind.Wall, 10f, 8f, 180f);
            p.Lamp("T2", LampKind.Pole, -4f, 24.6f, 90f, live: true, shadows: true);
            p.Lamp("T2", LampKind.Wall, 4f, 48.2f, -90f);
            p.Lamp("T3", LampKind.Wall, -16f, 25f, 90f);
            p.Lamp("T4", LampKind.Wall, 16f, 32f, -90f);
            p.Lamp("T5", LampKind.Wall, -8f, 52f, 0f);
            p.Lamp("T5", LampKind.Pole, 9f, 52f, 0f, live: true);
            p.Stain(1.2f, 17.6f, 1.8f);
            p.Stain(-14f, 28.6f, 1.7f);
            p.Stain(13.8f, 36f, 1.9f);
        }

        public void Dress(LevelPlan p)
        {
            Transform yard = Group("T2", "Props");
            PlaceAll(yard, "St_Wash_Basin", p.At(0f, 0f, 30f), 90f);
            for (int i = 0; i < Rooms.Length; i++)
            {
                (string name, int side, float z0, float z1) = Rooms[i];
                float middle = (z0 + z1) * 0.5f, wall = side * (RowFront - 0.15f), yaw = side < 0 ? 90f : -90f;
                // The leaf opens to the left as one looks at the wall: away from the other wall's window on either side.
                Place(yard, "St_Room_Door", p.At(wall, 0f, side < 0 ? middle - 0.6f : middle - 2.2f), yaw);
                Place(yard, "St_Room_" + (i + 1), p.At(wall, 2.4f, middle + 0.5f), yaw);
                Place(yard, "St_Window_Grille", p.At(wall, 1.55f, middle + 1.4f), yaw);
                Place(yard, "St_Slippers", p.At(side * 3.4f, 0f, middle - 0.1f), yaw);
            }
            foreach ((string piece, float x, float y, float z, float yaw) in new[]
                     {
                         ("St_Coal_Stove", 3.4f, 0f, 31.6f, -90f), ("St_Coal_Stove", -3.4f, 0f, 24.9f, 60f), ("St_Bicycle", -3.5f, 0f, 32.6f, 90f), ("St_Bicycle", 3.45f, 0f, 47f, -92f),
                         ("St_Drying_Rack", -3.2f, 0f, 50.8f, 80f), ("St_Meter_Row", -3.85f, 1.75f, 25.2f, 90f), ("St_Rules_Tro", 3.85f, 1.6f, 21.6f, -90f), ("St_Sign_Tro", 5.8f, 3.45f, 7.85f, 180f)
                     })
                PlaceAll(yard, piece, p.At(x, y, z), yaw);
            Light(yard, "Stove", LightType.Point, p.At(3.2f, 0.4f, 31.6f), Vector3.left, Shrine, 1.6f, 2.5f);
            foreach ((float x, float z, float yaw) in new[] { (3.85f, 21.9f, -90f), (-3.85f, 42.4f, 90f), (-1.6f, 0.15f, 0f) }) p.Porch(yard, x, z, yaw);
            foreach ((string zone, float x, float z, float yaw) in new[] { ("T3", -12.15f, 40f, -90f), ("T4", 12.15f, 18.6f, 90f) }) p.Porch(Group(zone, "Props"), x, z, yaw);
            // The tenants strung their own light across the yard.
            Bulbs(yard, p.At(-3.8f, 4.1f, 14f), p.At(3.8f, 4.1f, 24f), 0.6f, 9);
            Bulbs(yard, p.At(3.8f, 4.1f, 32f), p.At(-3.8f, 4.1f, 44f), 0.6f, 9);
            Light(yard, "Bulbs", LightType.Point, p.At(0f, 3.1f, 19f), Vector3.down, Warm, 4f, 9f);
            Light(yard, "Bulbs", LightType.Point, p.At(0f, 3.1f, 38f), Vector3.down, Warm, 4f, 9f);
            Place(Group("Openings", "Signs"), "Sign_Tall_NhaTro", p.At(-3.8f, 3.4f, 8.6f), 90f);
        }

        public IEnumerable<RouteNode> Enter(LevelPlan p, int door)
        {
            yield return p.Node(StageJoint.Doors[door], 4f);
            yield return p.Node(0f, 9f);
        }

        public IEnumerable<RouteNode> Leave(LevelPlan p, int door)
        {
            // Each way out has its own lane.
            if (door == 1) { yield return p.Node(-1.6f, 30f); yield return p.Node(0f, 51f); yield break; }
            float side = door == 0 ? -1f : 1f;
            yield return p.Node(0f, door == 0 ? 26f : 33f);
            yield return p.Node(side * 8f, door == 0 ? 29f : 35f);
            yield return p.Node(side * 14f, door == 0 ? 30f : 36f);
            yield return p.Node(side * 14f, 51f);
        }

        public (Vector3 Back, float Yaw) Switch(LevelPlan p, int door) => (p.At(StageJoint.Doors[door] + (door == 2 ? -3f : 3f), 1.2f, 59.85f), 180f);

        public Vector3 Anchor(LevelPlan p) => p.At(0f, 12f);
    }
}
