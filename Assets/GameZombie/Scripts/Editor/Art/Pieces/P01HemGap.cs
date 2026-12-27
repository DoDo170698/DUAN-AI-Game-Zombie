using System.Collections.Generic;
using GameZombie.Sim;
using UnityEngine;
using static GameZombie.Editor.LevelFurniture;

namespace GameZombie.Editor
{
    /// <summary>
    /// "Hẻm Gấp": a yard, an alley 4 m wide that turns twice, and three houses along it. In a stage the alley branches, so that
    /// there are three doors on either side.
    /// </summary>
    internal sealed class P01HemGap : IStagePiece
    {
        // West, middle, east. The three north doors lie on the same x as the south ones.
        private static readonly float[] Doors = { -13f, 7f, 27f };
        private readonly bool _stage;

        /// <param name="stage">False builds exactly the south of Level_M1.</param>
        public P01HemGap(bool stage) => _stage = stage;

        public string Sign => "Sign_Wide_CaPhe";

        public Vector3 ShiftTo(float south) => new Vector3(-Doors[1], 0f, south);

        public void Plan(LevelPlan p)
        {
            p.Area("A", ZoneKind.Plaza, 0, 14, 0, 12);
            p.Area("B1", ZoneKind.Alley, 5, 9, 12, 42);
            p.Area("B2", ZoneKind.Alley, 9, 29, 38, 42);
            p.Area("B3", ZoneKind.Alley, 25, 29, 42, 60);
            p.Area("A1", ZoneKind.Room, -3, 5, 20, 30);
            p.Area("A2", ZoneKind.Room, 9, 19, 22, 32);
            p.Area("A3", ZoneKind.Room, 29, 39, 44, 54);

            if (_stage) p.BlindAlley(-15, 4, Vector3.left);
            else p.BlindAlley(0, 4, Vector3.left);
            p.BlindAlley(9, 16, Vector3.right);
            p.BlindAlley(5, 40, Vector3.left);
            p.BlindAlley(29, 40, Vector3.right);
            p.BlindAlley(25, 52, Vector3.left);

            p.DoorAlongX(12, 5, 9);
            p.DoorAlongZ(9, 38, 42);
            p.DoorAlongX(42, 25, 29);
            p.DoorAlongZ(5, 24.2f, 25.8f, LevelBuilder.DoorHeight);
            p.DoorAlongZ(9, 26.2f, 27.8f, LevelBuilder.DoorHeight);
            p.DoorAlongZ(29, 48.2f, 49.8f, LevelBuilder.DoorHeight);

            p.Obstacle("B1", "Crates 1", 5.6f, 19f, 1f, 1f, 1.2f);
            p.Obstacle("B1", "Crates 2", 8.4f, 34f, 1f, 1f, 1.2f);
            p.Obstacle("B2", "Tricycle", 18f, 41.2f, 2.5f, 1.2f, 1.2f);
            // One table per house, each under a pickup.
            p.Obstacle("A1", "Table", -1f, 28f, 2f, 1f, LevelBuilder.TableHeight);
            p.Obstacle("A2", "Table", 17f, 24f, 2f, 1f, LevelBuilder.TableHeight);
            p.Obstacle("A3", "Table", 37f, 52f, 2f, 1f, LevelBuilder.TableHeight);

            p.Pickup(PickupKind.Medkit, -1f, 28f, LevelBuilder.TableHeight);
            p.Pickup(PickupKind.Medkit, 37f, 52f, LevelBuilder.TableHeight);
            p.Pickup(PickupKind.AmmoBox, -1f, 22f);
            p.Pickup(PickupKind.AmmoBox, 17f, 24f, LevelBuilder.TableHeight);
            p.Pickup(PickupKind.AmmoBox, 37f, 46f);

            p.HouseSpawn(4.2f, 20.8f, 4.2f, 29.2f);
            p.HouseSpawn(9.8f, 22.8f, 9.8f, 31.2f);
            p.HouseSpawn(29.8f, 44.8f, 29.8f, 53.2f);

            p.Furnish(Furniture);
            Lamps(p);
            if (_stage) PlanBranches(p);
        }

        /// <summary>The alleys that only a stage has: to the side doors in the south, and north to the west and middle doors.</summary>
        private static void PlanBranches(LevelPlan p)
        {
            p.Area("W1", ZoneKind.Alley, -15, -11, 0, 8);
            p.Area("W2", ZoneKind.Alley, -11, 0, 4, 8);
            p.Area("E1", ZoneKind.Alley, 25, 29, 0, 8);
            p.Area("E2", ZoneKind.Alley, 14, 25, 4, 8);
            p.Area("N1", ZoneKind.Alley, 5, 9, 42, 60);
            p.Area("N2", ZoneKind.Alley, -11, 5, 46, 50);
            p.Area("N3", ZoneKind.Alley, -15, -11, 46, 60);
            p.BlindAlley(29, 4, Vector3.right);
            p.BlindAlley(-15, 54, Vector3.left);
            p.DoorAlongZ(-11, 4, 8);
            p.DoorAlongZ(0, 4, 8);
            p.DoorAlongZ(14, 4, 8);
            p.DoorAlongZ(25, 4, 8);
            p.DoorAlongX(42, 5, 9);
            p.DoorAlongZ(5, 46, 50);
            p.DoorAlongZ(-11, 46, 50);

            p.Obstacle("W2", "Crates 3", -6.6f, 7.3f, 1f, 1f, 1.2f);
            p.Obstacle("E2", "Tricycle", 19.5f, 7.2f, 2.5f, 1.2f, 1.2f);
            p.Obstacle("N1", "Crates 4", 8.35f, 53.5f, 1f, 1f, 1.2f);
            p.Obstacle("N2", "Tricycle", -3.4f, 49.2f, 2.5f, 1.2f, 1.2f);

            // Whoever looks into a branch that leads nowhere tonight shall not have come for nothing.
            p.Pickup(PickupKind.AmmoBox, -14.2f, 7.2f);
            p.Pickup(PickupKind.AmmoBox, 28.2f, 7.2f);
            p.Pickup(PickupKind.Medkit, 5.8f, 56.4f);
            p.Pickup(PickupKind.AmmoBox, -11.8f, 56.5f);

            p.Lamp("W2", LampKind.Wall, -4f, 8f, 180f);
            p.Lamp("W1", LampKind.Wall, -11f, 2.5f, -90f);
            p.Lamp("E2", LampKind.Wall, 18f, 8f, 180f);
            p.Lamp("E1", LampKind.Wall, 25f, 2.5f, 90f);
            p.Lamp("N1", LampKind.Wall, 5f, 53f, 90f, live: true);
            p.Lamp("N2", LampKind.Wall, -4.5f, 46f, 0f);
            p.Lamp("N3", LampKind.Wall, -11f, 52f, -90f);
            p.TubeLamp("N1", 5.15f, 2.78f, 44.5f, 90f, 3.4f);
            p.Stain(-7.5f, 47.6f, 1.7f);
            p.Stain(21.6f, 5.6f, 1.6f);
            p.Stain(7.5f, 57f, 1.9f);
        }

        private void Lamps(LevelPlan p)
        {
            p.Lamp("A", LampKind.Pole, 0, _stage ? 10f : 9.5f, 90);
            p.Lamp("A", LampKind.Wall, 14, _stage ? 10f : 5f, -90);
            p.Lamp("B1", LampKind.Wall, 5, 15.5f, 90);
            p.Lamp("B1", LampKind.Wall, 9, 30.5f, -90, live: true);
            p.Lamp("B2", LampKind.Wall, 13.5f, 38, 0);
            p.Lamp("B2", LampKind.Wall, 23, 42, 180);
            p.Lamp("B3", LampKind.Wall, 29, 46, -90);
            p.Lamp("B3", LampKind.Wall, 25, 55.5f, 90, live: true, shadows: true);
            p.TubeLamp("A1", 0.5f, 2.9f, 29.85f, 180f, 6f);
            p.TubeLamp("A2", 14f, 2.9f, 22.15f, 0f, 6f);
            p.TubeLamp("A3", 34f, 2.9f, 53.85f, 180f, 6f);
            // Cold tubes over the doors of the houses: contrast to the street lamps, and a hint that one can go in.
            p.TubeLamp("B1", 5.15f, 2.78f, 25f, 90f, 3.4f);
            p.TubeLamp("B1", 8.85f, 2.78f, 27f, -90f, 3.4f);
            p.TubeLamp("B3", 28.85f, 2.78f, 49f, -90f, 3.4f);
            p.ShrineLamp("A1", -2.6f, 25f, 90f);
            p.ShrineLamp("A2", 18.6f, 29f, -90f);
            p.ShrineLamp("A3", 38.6f, 49f, -90f);
            p.Stain(7.6f, 28.5f, 1.5f);
            p.Stain(15f, 39.4f, 1.7f);

            p.Put("A1", "Chair_Plastic", -1.7f, 27.1f, 10f);
            p.Put("A1", "Stool_Red", 0.4f, 27.2f, 20f);
            p.Put("A1", "Sack_Rice", -2.5f, 20.6f, 90f);
            p.Put("A1", "Potted_Plant", 4.4f, 27.5f, -90f);
            p.Put("A2", "Chair_Plastic", 16.2f, 25f, 170f);
            p.Put("A2", "Stool_Blue", 17.8f, 25f, 40f);
            p.Put("A2", "Crate_Bottle", 18.6f, 27.9f, 90f);
            p.Put("A2", "Foam_Box", 11.6f, 31.6f, 4f);
            p.Put("A2", "Gas_Cylinder", 9.45f, 23f, 0f);
            p.Put("A3", "Chair_Plastic", 36.3f, 51f, 200f);
            p.Put("A3", "Stool_Green", 38f, 51.1f, 12f);
            p.Put("A3", "Tire_Stack", 38.5f, 44.6f, 0f);
            p.Put("A3", "Cardboard_Box", 31.8f, 53.5f, 0f);
            p.Put("A3", "Sack_Rice", 30f, 44.5f, 0f);
            p.Put("A1", "Debris_Paper", 1.5f, 24.5f, 0f);
        }

        private static readonly Item[] Furniture =
        {
            // A1: a living room. The set still runs.
            new Item("A1", "Sofa_Wood", 1.4f, 20.58f, 0f, Sofa), new Item("A1", "Table_Tea", 1.4f, 21.45f, 0f), new Item("A1", "TV_CRT", -2.6f, 23.2f, 90f, Tv),
            new Item("A1", "Wardrobe_Wood", -2.53f, 26.5f, 90f, Wardrobe), new Item("A1", "Fan_Standing", 3.2f, 20.75f, -20f), new Item("A1", "Altar_Wall", 2.4f, 29.85f, 180f, y: 1.75f),
            new Item("A1", "Calendar_Wall", 4.85f, 27.4f, -90f, y: 2f), new Item("A1", "Mirror_Small", -2.85f, 24.5f, 90f, y: 1.6f),
            // A2: bedroom and kitchen in one.
            new Item("A2", "Bed_Wood", 17.95f, 30.75f, 180f, Bed), new Item("A2", "Wardrobe_Wood", 15.7f, 31.53f, 180f, Wardrobe), new Item("A2", "Kitchen_Counter", 13.2f, 22.47f, 0f, Kitchen),
            new Item("A2", "Fridge_Small", 11.5f, 22.48f, 0f, Fridge), new Item("A2", "Altar_Wall", 13f, 31.85f, 180f, y: 1.75f), new Item("A2", "Fan_Standing", 16.5f, 29.4f, 150f),
            new Item("A2", "Calendar_Wall", 18.85f, 26.6f, -90f, y: 2f), new Item("A2", "Mirror_Small", 14.4f, 31.85f, 180f, y: 1.6f),
            // A3
            new Item("A3", "Sofa_Wood", 38.42f, 47.3f, -90f, Sofa), new Item("A3", "Table_Tea", 37.45f, 47.4f, 90f), new Item("A3", "TV_CRT", 33.6f, 44.4f, 0f, Tv),
            new Item("A3", "Wardrobe_Wood", 33.3f, 53.53f, 180f, Wardrobe), new Item("A3", "Fridge_Small", 35.2f, 53.52f, 180f, Fridge), new Item("A3", "Altar_Wall", 38.85f, 50.6f, -90f, y: 1.75f),
            new Item("A3", "Calendar_Wall", 29.15f, 51f, 90f, y: 2f), new Item("A3", "Fan_Standing", 38.2f, 45.6f, -60f),
            // The yard
            new Item("A", "Motorbike_Street", 12.4f, 11.45f, 4f, Parked)
        };

        public void Dress(LevelPlan p)
        {
            // The blind alley at the first corner was the blackest spot on the way.
            string alley = p.ZoneAt(p.At(2.6f, 40f)).Name;
            Transform lamps = EnvLevelArt.Group(alley, "Lamps");
            EnvLevelArt.Place(lamps, "Lamp_Bulb", p.At(2.6f, 3f, 40f), 0f);
            EnvLevelArt.Place(lamps, "Cable_Span_4m", p.At(2.6f, 3.3f, 40f), 90f, new Vector3(1f, 0.3f, 1f));
            EnvLevelArt.Light(lamps, "Bulb", LightType.Point, p.At(2.6f, 2.4f, 40f), Vector3.down, EnvLevelArt.Warm, 2.2f, 8f);
            if (!_stage) return;
            // Where the branches part, whoever chooses a way has to see that there are ways.
            foreach ((string zone, float x, float z, float yaw) in new[] { ("B1", 5.15f, 36.4f, 90f), ("N1", 8.85f, 47.5f, -90f), ("N2", 2.2f, 46.15f, 0f), ("N2", -9f, 49.85f, 180f) })
                p.Porch(EnvLevelArt.Group(zone, "Lamps"), x, z, yaw);
        }

        // --- the way of the team in a stage

        public IEnumerable<RouteNode> Enter(LevelPlan p, int door)
        {
            if (door == 0) { yield return p.Node(-13f, 6f); yield return p.Node(-4f, 5.6f); }
            else if (door == 2) { yield return p.Node(27f, 6f); yield return p.Node(17f, 5.4f); }
            else yield return p.Node(7f, 3f);
            yield return p.Node(7f, 14f);
            yield return p.Node(7f, 40f);
        }

        public IEnumerable<RouteNode> Leave(LevelPlan p, int door)
        {
            if (door == 2) yield return p.Node(27f, 40f);
            else yield return p.Node(7f, 48f);
            if (door == 0) yield return p.Node(-13f, 48f);
        }

        public (Vector3 Back, float Yaw) Switch(LevelPlan p, int door) => (p.At(Doors[door] - 1.85f, 1.2f, 58f), 90f);

        public Vector3 Anchor(LevelPlan p) => p.At(7f, 14f);
    }
}
