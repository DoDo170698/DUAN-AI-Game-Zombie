using System.Collections.Generic;
using GameZombie.Sim;
using UnityEngine;
using static GameZombie.Editor.LevelFurniture;

namespace GameZombie.Editor
{
    /// <summary>"Sân Chợ": a market hall without a roof, 24 stalls, and two narrow ways out of it that meet in a cross street.</summary>
    internal sealed class P02SanCho : IStagePiece
    {
        private static readonly float[] Doors = { 10f, 30f, 50f };
        private readonly bool _stage;

        /// <param name="stage">False builds exactly the middle of Level_M1.</param>
        public P02SanCho(bool stage) => _stage = stage;

        // The market is 2 m deeper in a stage, so that every piece is 60 m long.
        private float South => _stage ? 58f : 60f;

        public string Sign => "Sign_Wide_ChoBenSuong";

        public Vector3 ShiftTo(float south) => new Vector3(-Doors[1], 0f, south - South);

        public void Plan(LevelPlan p)
        {
            p.Area("C", ZoneKind.Market, 5, 55, South, 96);
            p.Area("D", ZoneKind.Hall, 24, 36, 96, 112);
            p.Area("D2", ZoneKind.Passage, 44, 48, 96, 112);
            float west = _stage ? 8f : 24f, east = _stage ? 52f : 48f;
            p.Area("E", ZoneKind.Cross, west, east, 112, 118);

            p.BlindAlley(5, 68, Vector3.left);
            p.BlindAlley(5, 88, Vector3.left);
            p.BlindAlley(55, 66, Vector3.right);
            p.BlindAlley(55, 86, Vector3.right);
            p.BlindAlley(12, 96, Vector3.forward);
            p.BlindAlley(west, 115, Vector3.left);
            p.BlindAlley(east, 115, Vector3.right);

            p.DoorAlongX(96, 28, 30, LevelBuilder.DoorHeight);
            p.DoorAlongX(112, 30, 32, LevelBuilder.DoorHeight);
            p.DoorAlongX(96, 44, 48);
            p.DoorAlongX(112, 44, 48);

            p.InnerWallAlongX("D", 104f, 24f, 26.2f, 0f, 3f);
            p.InnerWallAlongX("D", 104f, 27.8f, 36f, 0f, 3f);
            p.InnerWallAlongX("D", 104f, 26.2f, 27.8f, LevelBuilder.DoorHeight, 3f);
            p.Solid("D", "Ceiling", new Vector3(30f, 3.1f, 104f), new Vector3(11.7f, 0.2f, 15.7f), "M_Wall");

            int stall = 0;
            foreach (float z in new[] { 68f, 75f, 82f, 89f })
            foreach (float x in new[] { 12f, 18.5f, 25f, 31.5f, 38f, 44.5f })
                p.Obstacle("C", "Stall " + ++stall, x, z, 2.4f, 1.2f, 1.2f);
            p.Obstacle("C", "Shelf 1", 15f, 78.5f, 4f, 0.8f, 2.4f);
            p.Obstacle("C", "Shelf 2", 48f, 78.5f, 4f, 0.8f, 2.4f);
            int column = 0;
            foreach (float x in new[] { 22f, 41f })
            foreach (float z in new[] { 71.5f, 85.5f })
                p.Obstacle("C", "Column " + ++column, x, z, 0.8f, 0.8f, 4f, "M_Wall");
            // In a stage a door of the north wall opens where the first one stands in Level_M1.
            p.Obstacle("E", "Barrier 1", _stage ? 20.5f : 29f, 115f, 3f, 0.6f, 1.2f);
            p.Obstacle("E", "Barrier 2", _stage ? 40f : 43f, 115f, 3f, 0.6f, 1.2f);

            p.Pickup(PickupKind.Medkit, 8f, 93f);
            p.Pickup(PickupKind.Medkit, 34f, 101f);
            p.Pickup(PickupKind.AmmoBox, 52f, 63f);
            p.Pickup(PickupKind.AmmoBox, 30f, 78.5f);
            p.Pickup(PickupKind.AmmoBox, 8f, 80f);
            p.Pickup(PickupKind.AmmoBox, 26f, 110f);
            p.Pickup(PickupKind.AmmoBox, _stage ? 37f : 46.5f, 116.5f);
            p.HouseSpawn(24.8f, 96.8f, 35.2f, 111.2f);

            p.Furnish(Furniture);
            Lamps(p);
        }

        private void Lamps(LevelPlan p)
        {
            p.Lamp("C", LampKind.Pole, _stage ? 15 : 13, South, 0, live: true);
            p.Lamp("C", LampKind.Pole, 40, South, 0, live: true);
            p.Lamp("C", LampKind.Pole, 5, 78, 90);
            p.Lamp("C", LampKind.Pole, 55, 76, -90);
            p.Lamp("C", LampKind.Pole, 20, 96, 180, live: true, shadows: true);
            p.Lamp("C", LampKind.Pole, 40, 96, 180);
            p.Lamp("D2", LampKind.Wall, 44, 103, 90);
            p.Lamp("E", LampKind.Wall, 27.5f, 112, 0);
            p.Lamp("E", LampKind.Wall, 40.8f, 118, 180, live: true);
            if (_stage)
            {
                p.Lamp("E", LampKind.Wall, 16f, 112, 0);
                p.Stain(17.4f, 116.2f, 1.8f);
            }
            p.TubeLamp("D", 24.15f, 2.6f, 99f, 90f, 7f);
            p.TubeLamp("D", 35.85f, 2.6f, 108.5f, -90f, 7f);
            p.TubeLamp("D", 35.85f, 2.6f, 100f, -90f, 5f);
            p.TubeLamp("C", 29f, 2.78f, 95.85f, 180f, 3.4f);
            p.TubeLamp("E", 31f, 2.78f, 112.15f, 0f, 3.4f);
            p.Stain(27.3f, 102.6f, 1.8f);
            p.Stain(27.4f, 105.6f, 1.5f);
            p.Stain(46f, 109.6f, 1.6f);
            p.Stain(50.4f, 93.2f, 1.9f);
            p.Stain(18.5f, 71f, 1.8f);

            p.Put("D", "Cardboard_Box", 24.5f, 97f, 85f);
            p.Put("D", "Trash_Bag", 35.5f, 100.6f, 30f);
            p.Put("D", "Foam_Box", 35.6f, 104.7f, 92f);
            p.Put("D", "Crate_Open", 24.5f, 110.5f, 80f);
            p.Put("D", "Debris_Paper", 29f, 100f, 40f);
            p.Put("D", "Debris_Paper", 29f, 108f, 140f);
        }

        private static readonly Item[] Furniture =
        {
            // D: the darkest house. A television is all the light in the front room.
            new Item("D", "TV_CRT", 24.4f, 101f, 90f, Tv), new Item("D", "Sofa_Wood", 35.42f, 98.2f, -90f, Sofa), new Item("D", "Wardrobe_Wood", 35.53f, 102.8f, -90f, Wardrobe),
            new Item("D", "Altar_Wall", 31.5f, 103.85f, 180f, y: 1.75f), new Item("D", "Calendar_Wall", 33f, 103.85f, 180f, y: 2f), new Item("D", "Curtain_Door", 27f, 103.75f, 180f),
            new Item("D", "Kitchen_Counter", 35.53f, 106.6f, -90f, Kitchen), new Item("D", "Fridge_Small", 35.52f, 108.3f, -90f, Fridge), new Item("D", "Barricade_Furniture", 24.95f, 107.2f, 90f, Barricade),
            // Streets
            new Item("D2", "Motorbike_Fallen", 44.85f, 107.5f, 90f, Fallen), new Item("C", "Motorbike_Fallen", 51.6f, 95.1f, 0f, Fallen),
            new Item("C", "Trash_Pile", 6f, 94.9f, 90f, Heap), new Item("C", "Trash_Pile", 54.3f, 71f, -90f, Heap)
        };

        public void Dress(LevelPlan p) =>
            EnvLevelArt.Place(EnvLevelArt.Group("Openings", "Frames"), "Frame_DoorInner_1p6m", p.At(27f, 104f), 0f, Vector3.one, "PlasterTeal");

        // --- the way of the team in a stage

        public IEnumerable<RouteNode> Enter(LevelPlan p, int door)
        {
            yield return p.Node(Doors[door], 61f);
            yield return p.Node(28.5f, 71.5f);
            yield return p.Node(28.5f, 93f);
        }

        public IEnumerable<RouteNode> Leave(LevelPlan p, int door)
        {
            // The way through the house for the west and the middle, the passage beside it for the east.
            if (door == 2)
            {
                yield return p.Node(46f, 98f);
                yield return p.Node(46.3f, 111f);
                yield break;
            }
            yield return p.Node(29f, 98f);
            yield return p.Node(27f, 104f);
            yield return p.Node(31f, 110f);
        }

        // On the side of the door that faces the way the team comes from.
        public (Vector3 Back, float Yaw) Switch(LevelPlan p, int door) => (p.At(Doors[door] + (door == 2 ? -3f : 3f), 1.2f, 117.85f), 180f);

        public Vector3 Anchor(LevelPlan p) => p.At(28.5f, 71.5f);
    }
}
