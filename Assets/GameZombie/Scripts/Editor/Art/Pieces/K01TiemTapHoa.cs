using GameZombie.Sim;
using UnityEngine;
using static GameZombie.Editor.EnvLevelArt;
using static GameZombie.Editor.LevelFurniture;

namespace GameZombie.Editor
{
    /// <summary>
    /// "Tiệm Tạp Hóa": the safe room, a corner shop of 12 x 12 m. It stands at both ends of a stage and the team is moved from
    /// one to the other in the dark, so both have to look the same to the last bottle: nothing here uses the dice, and both
    /// doors of both rooms are shut while the light is baked. Written with its middle at x 0 and its south wall at z 0.
    /// </summary>
    internal sealed class K01TiemTapHoa : ILevelPiece
    {
        internal const float Depth = 12f, DoorWidth = 2f;
        private const float Half = 6f;
        private readonly string _name;

        /// <param name="name">K1 for the room in the south, K2 for the one in the north.</param>
        public K01TiemTapHoa(string name) => _name = name;

        public void Plan(LevelPlan p)
        {
            p.Area(_name, ZoneKind.Shop, -Half, Half, 0, Depth);
            p.DoorAlongX(0f, -DoorWidth * 0.5f, DoorWidth * 0.5f, LevelBuilder.DoorHeight, leaf: true);
            p.DoorAlongX(Depth, -DoorWidth * 0.5f, DoorWidth * 0.5f, LevelBuilder.DoorHeight, leaf: true);

            // The counter: two glass cases end to end, the goods behind them. The boards with the two roads stand on it.
            p.Obstacle(_name, "Counter 1", -3.3f, 5f, 1f, 2f, LevelBuilder.TableHeight);
            p.Obstacle(_name, "Counter 2", -3.3f, 7f, 1f, 2f, LevelBuilder.TableHeight);
            foreach ((string _, float x, float z, float yaw) in Shelves)
                p.Obstacle(_name, "Goods " + x + " " + z, x, z, yaw == 90f ? 0.8f : 4f, yaw == 90f ? 4f : 0.8f, 2.4f);
            p.Obstacle(_name, "Island", 3.2f, 5.9f, 0.8f, 2f, 1.3f);
            p.Obstacle(_name, "Coolers", -Back + 0.35f, 2.9f, 0.72f, 1.7f, 1.9f);
            p.Obstacle(_name, "Rice", -4.6f, 0.45f, 1.4f, 0.5f, 0.6f);
            p.Furnish(new[]
            {
                new Item(_name, "TV_CRT", -5.5f, 8.9f, 90f, Tv), new Item(_name, "Bench_Waiting", 5.45f, 8.3f, -90f, Bench), new Item(_name, "Mirror_Small", 5.85f, 9.9f, -90f, y: 1.6f)
            });
            foreach ((string piece, float x, float z, float yaw) in new[]
                     {
                         ("Sack_Rice", -5.4f, 1.35f, 90f), ("Sack_Rice", -3.4f, 0.55f, 4f), ("Crate_Bottle", 5.45f, 1.7f, 90f), ("Crate_Bottle", 5.45f, 2.2f, 86f), ("Foam_Box", 5.4f, 10.4f, 92f),
                         ("Gas_Cylinder", 5.5f, 6.3f, 0f), ("Basket_Tomato", 1.35f, 10.5f, 0f), ("Basket_Chayote", 1.35f, 9.9f, 30f), ("Bucket_Set", -1.35f, 10.9f, 0f), ("Trash_Bin", -1.4f, 11.45f, 180f),
                         ("Stool_Red", 4.4f, 9.4f, 0f), ("Stool_Blue", 2f, 3.2f, 20f), ("Stool_Red", 2.5f, 2.6f, 50f), ("Chair_Plastic", -4.4f, 6.4f, 100f), ("Debris_Paper", 0.9f, 7.5f, 30f)
                     })
                p.Put(_name, piece, x, z, yaw);

        }

        /// <summary>Distance from the middle of the room to the back of what stands against a wall.</summary>
        private const float Back = 5.84f;
        private static readonly (string Piece, float X, float Z, float Yaw)[] Shelves =
        {
            ("K01_Shelf_Wall_A", -5.44f, 6f, 90f), ("K01_Shelf_Wall_B", 3.6f, 11.44f, 180f), ("K01_Shelf_Wall_A", -3.7f, 11.44f, 180f), ("K01_Shelf_Wall_A", 3.6f, 0.56f, 0f)
        };

        public void Dress(LevelPlan p)
        {
            Transform props = Group(_name, "Props"), lamps = Group(_name, "Lamps"), goods = Group(_name, "Goods");
            foreach ((string piece, float x, float z, float yaw) in Shelves) PlaceAll(goods, piece, p.At(x, 0f, z), yaw);
            foreach (float z in new[] { 5f, 7f }) PlaceAll(goods, "K01_Counter", p.At(-3.3f, 0f, z), 90f);
            PlaceAll(goods, "K01_Shelf_Island", p.At(3.2f, 0f, 5.9f), 90f);
            foreach (float z in new[] { 2.47f, 3.33f }) PlaceAll(goods, "K01_Cooler", p.At(-Back + 0.35f, 0f, z), 90f);
            foreach (float z in new[] { 0f, Depth })
                foreach (string part in new[] { "K01_RollerDoor_Frame", "K01_RollerDoor_Chain" }) Place(goods, part, p.At(0f, 0f, z), z == 0f ? 180f : 0f);
            foreach ((string piece, float x, float y, float z, float yaw) in new[]
                     {
                         ("K01_Rice_Open", -4.6f, 0f, 0.45f, 0f), ("K01_Cartons", -2.35f, 0f, 0.42f, 0f), ("K01_Hammock", 5.2f, 0f, 4.2f, 90f),
                         // On the counter, with room for the two boards at z 5.2 and 6.8.
                         ("K01_Scale", -3.3f, 0.8f, 6f, 90f), ("K01_AmmoCarton", -3.35f, 0.8f, 7.6f, 78f), ("K01_Sachet_Rail", -3.55f, 2.7f, 4.5f, 90f), ("K01_Sachet_Rail", -3.55f, 2.7f, 7.5f, 90f),
                         ("K01_Card_NoCredit", -2.79f, 0.5f, 7.5f, 90f), ("K01_Card_TakeFree", Back, 1.62f, 6.55f, -90f), ("K01_Medicine", Back, 1.5f, 7.2f, -90f), ("K01_PriceBoard", Back, 1.6f, 2.6f, -90f),
                         ("K01_CalendarBloc", Back, 1.7f, 5.6f, -90f), ("K01_Fan_Wall", Back, 2.3f, 8.4f, -90f), ("K01_Fan_Wall_Blades", Back, 2.3f, 8.4f, -90f), ("K01_Clock", 0f, 2.85f, Depth - 0.16f, 180f),
                         ("K01_Sachets_B", 1.7f, 2.9f, 11.0f, 180f), ("K01_Sachets_D", -1.55f, 2.9f, 11.0f, 180f)
                     })
                PlaceAll(props, piece, p.At(x, y, z), yaw);
            // The red lamp of the house shrine and the cold light of the coolers are how the room is known from afar.
            Place(props, "Shrine", p.At(-5.45f, 0f, 10.4f), 90f);
            Light(lamps, "Shrine", LightType.Point, p.At(-5f, 0.45f, 10.4f), Vector3.right, new Color32(0xFF, 0x3A, 0x22, 0xFF), 1.5f, 3f);
            Light(lamps, "Coolers", LightType.Point, p.At(-4.75f, 1.35f, 2.9f), Vector3.right, new Color32(0xBF, 0xE6, 0xFF, 0xFF), 2.6f, 5f);

            // Tubes on the long walls. Their light starts a metre out: right at the wall it burns a hole into it.
            foreach ((float side, float z, float strength) in new[] { (-1f, 6f, 4f), (1f, 3.2f, 4f), (1f, 9.6f, 3f) })
            {
                Place(lamps, "Lamp_Tube", p.At(side * 5.85f, 2.9f, z), side * -90f, new Vector3(1.3f, 1f, 1f));
                Light(lamps, "Tube", LightType.Point, p.At(side * 4.75f, 2.6f, z), Vector3.down, EnvLevelArt.Tube, strength, 9f);
            }
            // Over the way out, so that the first steps of the stage are not taken in the dark.
            if (_name == "K1") p.Porch(props, 1.7f, Depth + 0.15f, 0f, 3.2f);

            // The warm middle of the room.
            foreach ((float x, float z, float strength) in new[] { (0f, 3.4f, 4.5f), (0f, 8.6f, 4.5f), (-3.1f, 6f, 3f), (3.9f, 6.6f, 3.6f) })
            {
                Place(lamps, "Lamp_Bulb", p.At(x, 3.05f, z), 0f);
                Light(lamps, "Bulb", LightType.Point, p.At(x, 2.4f, z), Vector3.down, Warm, strength, 9f);
            }
            Light(lamps, "Television", LightType.Point, p.At(-4.95f, 0.85f, 8.9f), Vector3.right, EnvLevelArt.Screen, 1.6f, 5f);
            foreach (float z in new[] { 0f, Depth }) BakeOnlyDoor(props, p.At(0f, LevelBuilder.DoorHeight * 0.5f, z), new Vector3(DoorWidth, LevelBuilder.DoorHeight, 0.2f));
        }
    }
}
