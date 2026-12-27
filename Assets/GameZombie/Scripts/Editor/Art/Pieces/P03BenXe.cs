using System.Collections.Generic;
using GameZombie.Sim;
using UnityEngine;
using static GameZombie.Editor.EnvLevelArt;
using static GameZombie.Editor.LevelFurniture;

namespace GameZombie.Editor
{
    /// <summary>"Bến Xe": the yard of the bus station, where the radio stands and the last fight happens.</summary>
    internal sealed class P03BenXe : ILevelPiece
    {
        public void Plan(LevelPlan p)
        {
            p.Area("F", ZoneKind.Yard, 14, 58, 118, 154);
            p.BlindAlley(14, 128, Vector3.left);
            p.BlindAlley(58, 140, Vector3.right);
            p.BlindAlley(22, 154, Vector3.forward);
            p.BlindAlley(50, 154, Vector3.forward);
            p.BlindAlley(58, 124, Vector3.right);

            p.Obstacle("F", "Radio Table", 24f, 136f, 1f, 2f, LevelBuilder.TableHeight);
            p.Obstacle("F", "Bus 1", 20f, 147f, 10f, 2.5f, 3f);
            p.Obstacle("F", "Bus 2", 48f, 130f, 10f, 2.5f, 3f);
            p.Obstacle("F", "Barrier 1", 36f, 136f, 3f, 0.6f, 1.2f);
            p.Obstacle("F", "Barrier 2", 28f, 144f, 0.6f, 3f, 1.2f);
            p.Obstacle("F", "Barrier 3", 44f, 144f, 0.6f, 3f, 1.2f);
            p.Obstacle("F", "Barrier 4", 36f, 152f, 3f, 0.6f, 1.2f);

            p.Pickup(PickupKind.Medkit, 17f, 122f);
            p.Pickup(PickupKind.Medkit, 55f, 151f);
            p.Pickup(PickupKind.AmmoBox, 26f, 138f);
            p.Pickup(PickupKind.AmmoBox, 55f, 134f);

            p.Furnish(Furniture);
            p.Lamp("F", LampKind.Flood, 14, 137, 90, live: true);
            p.Lamp("F", LampKind.Flood, 58, 133, -90, live: true, shadows: true);
            p.Lamp("F", LampKind.Flood, 35, 154, 180, live: true);
            p.Lamp("F", LampKind.Pole, 27, 118, 0);
            p.Lamp("F", LampKind.Pole, 47, 118, 0);
            foreach ((float x, float z, float size) in new[] { (28.6f, 120.6f, 2.2f), (26.4f, 145.6f, 2.4f), (41.5f, 131.6f, 1.7f), (30.8f, 122.4f, 1.4f) }) p.Stain(x, z, size);
            foreach ((float x, float z) in new[] { (22.8f, 133.9f), (25.2f, 137.4f), (21.6f, 144.6f), (27f, 142.4f), (47.6f, 127.9f), (34.2f, 134.9f), (45.2f, 142.6f), (39.6f, 152.6f), (16.8f, 133.2f), (28f, 126.5f) })
                p.Litter.Add(p.At(x, z));
            // The coach hides whatever is written on the wall behind it.
            p.HidesSigns.Add((p.At(20f, 147f), 10f));
        }

        /// <summary>What a match needs from the yard, for Level_M1 and for the last stage alike.</summary>
        public static void Define(LevelPlan p, Host.LevelDefinition level)
        {
            level.RadioPosition = p.At(24f, 1f, 136f);
            level.RescueZoneCenter = p.At(36f, 144f);
            var points = new List<SpawnPose>();
            foreach ((float x, float z) in new[] { (31f, 139f), (41f, 139f), (31f, 149f), (41f, 149f), (36f, 140f) })
                points.Add(new SpawnPose { Position = p.At(x, z), Yaw = LevelBuilder.YawOf(p.At(x, z) - level.RescueZoneCenter) });
            level.HoldoutPoints = points.ToArray();
        }

        private static readonly Item[] Furniture =
        {
            // A bus station people waited in until they stopped waiting.
            new Item("F", "Ticket_Booth", 43.4f, 119.05f, 0f, Booth), new Item("F", "Shelter_Waiting", 50.6f, 119.33f, 0f, ShelterBack, 1.08f), new Item("F", "Bench_Waiting", 49.1f, 119.0f, 0f, Bench),
            new Item("F", "Bench_Waiting", 52.1f, 119.0f, 0f, Bench), new Item("F", "Luggage_Set", 54.9f, 119.3f, 20f), new Item("F", "Luggage_Set", 46.1f, 119.2f, -15f),
            new Item("F", "Motorbike_Fallen", 40.6f, 118.95f, 0f, Fallen), new Item("F", "Barricade_Furniture", 30.4f, 118.95f, 0f, Barricade), new Item("F", "Sandbag_Wall_2m", 14.55f, 135.6f, 90f, Sandbags),
            new Item("F", "Sandbag_Wall_2m", 14.55f, 137.7f, 90f, Sandbags), new Item("F", "Floodlight_Tripod", 30.4f, 152.9f, 170f, Mast), new Item("F", "Generator_Portable", 28.9f, 153.4f, 180f, Generator),
            new Item("F", "Floodlight_Tripod", 42.2f, 152.9f, 190f, Mast), new Item("F", "Clothesline", 57.3f, 131f, 90f), new Item("F", "Trash_Pile", 16.4f, 153.3f, 180f, Heap),
            new Item("F", "Trash_Pile", 57.3f, 147f, -90f, Heap), new Item("F", "Trash_Pile", 14.7f, 125f, 90f, Heap),
            // The corner of the ticket window, between the alley mouth and the sandbags, and the motorbikes beyond them.
            new Item("F", "Ticket_Booth", 15.05f, 132.4f, 90f, Booth), new Item("F", "Motorbike_Street", 15.2f, 140.3f, 6f, Parked), new Item("F", "Motorbike_Covered", 15.2f, 141.4f, 0f, Parked),
            new Item("F", "Motorbike_Street", 15.15f, 142.5f, -5f, Parked), new Item("F", "Motorbike_Fallen", 15.3f, 144.1f, 0f, Fallen),
            // Under the big sign on the north wall.
            new Item("F", "Bench_Waiting", 39.3f, 153.45f, 180f, Bench), new Item("F", "Motorbike_Street", 45.6f, 152.8f, 86f, Parked), new Item("F", "Motorbike_Street", 46.7f, 152.8f, 95f, Parked),
            // Against the coaches and the barriers, where the way was blocked already.
            new Item("F", "Motorbike_Street", 46.4f, 128.35f, 3f, Parked), new Item("F", "Motorbike_Fallen", 33.4f, 136.2f, 180f, Fallen), new Item("F", "Sandbag_Wall_2m", 36f, 135.3f, 180f, Sandbags),
            new Item("F", "Fence_Steel", 27.3f, 141.6f, 70f, Fence), new Item("F", "Fence_Steel", 44.8f, 146.4f, 75f, Fence), new Item("F", "Fence_Steel", 38.6f, 152.1f, 8f, Fence)
        };

        /// <summary>What makes the goals of the match stand out from afar: the radio post, the marked yard, the name of the station.</summary>
        public void Dress(LevelPlan p)
        {
            Transform yard = Group("F", "Props");
            Place(yard, "Radio_Field", p.At(24f, 0.8f, 136f), 90f);
            Place(yard, "Umbrella_Market", p.At(23.75f, 0f, 136f), 20f);
            Place(yard, "Lamp_Bulb", p.At(24.05f, 2.45f, 136f), 0f);
            // It looks down past the pole: a lamp that shines sideways burns the pole out from half a metre.
            Light(yard, "Bulb", LightType.Spot, p.At(24.5f, 2.35f, 136f), new Vector3(0.12f, -1f, 0f).normalized, Warm, 11f, 9f, 118f);
            // The name of the station over the north wall, seen from anywhere in the yard, and once more over the ticket window.
            Place(yard, "Sign_Wide_BenXe", p.At(39.4f, 5.35f, 153.5f), 180f, new Vector3(1.45f, 1.45f, 1f));
            Place(yard, "Sign_Wide_BenXe", p.At(14.46f, 3.5f, 132.4f), 90f, new Vector3(0.8f, 0.8f, 1f));
            foreach (float x in new[] { 37.4f, 41.4f }) Light(yard, "Sign", LightType.Point, p.At(x, 4.3f, 152.2f), Vector3.down, Warm, 7f, 11f);
            Light(yard, "Sign", LightType.Point, p.At(16f, 3.4f, 132.4f), Vector3.down, Warm, 4f, 8f);
            // Bulbs on a wire, from the ticket window over the radio to the north wall: somebody kept this place alive for a while.
            Bulbs(yard, p.At(14.2f, 4.5f, 134.4f), p.At(23.75f, 3.1f, 136f), 0.5f, 9);
            Bulbs(yard, p.At(23.75f, 3.1f, 136f), p.At(34.6f, 5.6f, 153.7f), 0.7f, 17);
            Bulbs(yard, p.At(23.75f, 3.1f, 136f), p.At(33.4f, 4.6f, 118.2f), 0.6f, 16);
            Bulbs(yard, p.At(14.2f, 4.2f, 139.2f), p.At(14.2f, 4.2f, 145.4f), 0.35f, 7);
            foreach (Vector3 spot in new[] { p.At(29.3f, 3.6f, 145f), p.At(28.6f, 3.2f, 127f), p.At(16f, 3.3f, 142f) })
                Light(yard, "Bulbs", LightType.Point, spot, Vector3.down, Warm, 4.5f, 9f);
            // What people put down when they ran for the coach. Small things: one walks through them.
            foreach ((string piece, float x, float z, float yaw) in new[]
                     {
                         ("Luggage_Set", 24.3f, 134.1f, 200f), ("Sack_Rice", 23.4f, 138f, 30f), ("Cardboard_Box", 24.4f, 138.1f, 70f), ("Chair_Plastic", 22.6f, 135.4f, 100f),
                         ("Stool_Red", 22.7f, 136.8f, 0f), ("Luggage_Set", 20.8f, 145.1f, 170f), ("Sack_Rice", 18.6f, 145.3f, 12f), ("Cardboard_Box", 23.6f, 145.2f, 35f),
                         ("Trash_Bag", 24.4f, 145.4f, 60f), ("Luggage_Set", 48.9f, 128.1f, 185f), ("Sack_Rice", 51f, 128.3f, 100f), ("Cardboard_Box", 44.4f, 128.2f, 15f),
                         ("Luggage_Set", 27f, 143.4f, 260f), ("Cardboard_Box", 27.2f, 145.1f, 50f), ("Sack_Rice", 45f, 143.6f, 80f), ("Trash_Bag", 45f, 144.6f, 0f),
                         ("Luggage_Set", 37.8f, 135.2f, 160f), ("Chair_Plastic", 44.6f, 153f, 150f), ("Trash_Bin", 41.2f, 153.4f, 180f), ("Trash_Bin", 14.6f, 134.05f, 90f),
                         ("Potted_Plant", 37.5f, 153.5f, 180f), ("Tire_Stack", 25.3f, 149f, 10f), ("Tire_Stack", 42.4f, 131.9f, 60f), ("Tire_Stack", 34f, 135.7f, 0f),
                         ("Crate_Open", 30.2f, 153.4f, 170f), ("Foam_Box", 14.65f, 130.95f, 95f)
                     })
                Place(yard, piece, p.At(x, 0f, z), yaw);
            // Amber lamps on the barriers around the place where the rescue comes.
            foreach (Vector3 top in new[]
                     {
                         p.At(34.7f, 1.28f, 136f), p.At(37.3f, 1.28f, 136f), p.At(28f, 1.28f, 142.7f), p.At(28f, 1.28f, 145.3f),
                         p.At(44f, 1.28f, 142.7f), p.At(44f, 1.28f, 145.3f), p.At(34.7f, 1.28f, 152f), p.At(37.3f, 1.28f, 152f)
                     })
                Glowing(yard, "Beacon", top, Vector3.one * 0.17f, "GlowSodium");

            var paint = new List<EnvMeshes.Patch>();
            void Line(float x, float z, float sizeX, float sizeZ) => paint.Add(new EnvMeshes.Patch(p.At(x, 0f, z), new Vector2(sizeX, sizeZ), 0f, new Rect(x * 0.31f, z * 0.31f, sizeX * 0.5f, sizeZ * 0.5f)));
            foreach (float z in new[] { 145f, 149f }) Line(20.5f, z, 11.5f, 0.16f);
            foreach (float z in new[] { 128f, 132f }) Line(47.5f, z, 11.5f, 0.16f);
            foreach (float x in new[] { -1f, 1f })
            foreach (float z in new[] { -1f, 1f })
            {
                Line(36f + x * 5.4f, 144f + z * 6.6f, 2.4f, 0.28f);
                Line(36f + x * 6.6f, 144f + z * 5.4f, 0.28f, 2.4f);
            }
            Line(36f, 144f, 0.45f, 3f);
            Line(34.9f, 144f, 0.45f, 3f);
            Line(35.45f, 144f, 0.65f, 0.45f);
            // Parking bays along the east wall.
            foreach (float z in new[] { 129.5f, 133f, 136.5f, 143.5f, 147f, 150.5f }) Line(55.4f, z, 4.4f, 0.14f);
            EnvMeshes.Patches(Group("F", "Ground"), "Paint F", paint, EnvMaterials.Paint, 0.004f);

            // Where the last coach came in and turned, and where one wheel of another slid.
            var tyres = new List<EnvMeshes.Patch>();
            void Track(Vector2 centre, float radius, float from, float to, params float[] wheels)
            {
                foreach (float wheel in wheels)
                {
                    float r = radius + wheel, step = 1.5f / r * Mathf.Rad2Deg;
                    for (float angle = from; angle < to; angle += step)
                    {
                        float a = (angle + step * 0.5f) * Mathf.Deg2Rad;
                        tyres.Add(new EnvMeshes.Patch(p.At(centre.x + Mathf.Cos(a) * r, 0f, centre.y + Mathf.Sin(a) * r), new Vector2(0.2f, 1.5f), -angle - step * 0.5f,
                            new Rect(0f, (angle - from) / (to - from), 1f, Mathf.Min(step, to - angle) / (to - from))));
                    }
                }
            }
            Track(new Vector2(26f, 128f), 19f, 20f, 88f, -0.95f, 0.95f);
            Track(new Vector2(53f, 140.5f), 10.5f, 182f, 268f, 0.95f);
            EnvMeshes.Patches(Group("F", "Ground"), "Tyres F", tyres, EnvMaterials.Tyre, 0.003f);
            // Leaves and paper that the wind drove against the walls.
            for (float z = 122f; z < 152f; z += Range(2.5f, 5f)) Place(yard, "Debris_Paper", p.At(Chance(0.5f) ? 15f : 57f, 0.004f, z), Range(0f, 360f));
            for (float x = 17f; x < 56f; x += Range(2.5f, 5f)) Place(yard, "Debris_Paper", p.At(x, 0.004f, Chance(0.6f) ? 153f : 119.6f), Range(0f, 360f));
            BusLights(p.At(25.05f, 0.82f, 147f), 1f);
            BusLights(p.At(42.95f, 0.82f, 130f), -1f);
        }

        /// <summary>The coaches were left with their lights on. They shine across the yard where the last stand happens.</summary>
        private static void BusLights(Vector3 nose, float direction)
        {
            Transform parent = Group("F", "Lamps");
            Light(parent, "Headlight", LightType.Spot, nose + Vector3.right * direction * 0.15f, new Vector3(direction, -0.05f, 0f).normalized, Warm, 260f, 28f, 74f, true);
            foreach (float side in new[] { -0.92f, 0.92f })
                Glowing(parent, "Headlight Lens", nose + new Vector3(0f, 0f, side), new Vector3(0.08f, 0.2f, 0.26f), "GlowWarm");
        }
    }
}
