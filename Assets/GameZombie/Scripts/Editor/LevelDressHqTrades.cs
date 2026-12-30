using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>
    /// The trades of a street: here somebody cut hair, there somebody sewed or mended fans, and old men drank tea. Each is one thing that everybody knows from afar and a few
    /// small ones around it. The rules are those of the other clusters.
    /// </summary>
    internal static partial class LevelDressWalls
    {
        private static partial class Big
        {
            private const string LowSeats = "PaintedWoodenStool|WoodenStool01|ChineseStool", HighSeats = "PaintedWoodenChair01|PaintedWoodenChair02|ChineseArmchair|ChineseStool";
            private static readonly string[] Bolts = { "cloth_red", "cloth_blue", "cloth_green", "cloth_yellow", "cloth_white", "canvas", "eggplant" }, Broken = { "Television02", "Television01", "Boombox", "RiceCooker", "MetalToolbox", "CassettePlayer" };

            /// <summary>The mirror on its nail, one good chair before it, and stools for those who waited.</summary>
            internal static void Haircut(Spot s)
            {
                float side = Side(s);
                Barber(s);
                s.Stand("BarberShopChair01", s.Jitter(0.05f), 1.08f, 180f + s.Jitter(12f), most: 1200, solid: true);
                s.Stand("FanStanding", -side * 1.02f, 0.36f, side * 40f + s.Jitter(10f), most: 1300);
                for (int i = 0; i < 2; i++) s.Stand(s.Any(LowSeats), side * (0.72f + i * 0.44f), 0.32f + s.Jitter(0.04f), s.Jitter(14f), most: 340);
                if (!s.Roofed) Parasol(s, side * 0.82f, 1.04f);
            }

            /// <summary>She sat between the wall and her machine, with her face to the street and the finished things behind her.</summary>
            internal static void Tailor(Spot s)
            {
                float w = s.Width * 0.5f, side = Side(s), x = -side * (w - 0.78f);
                Clothes(s);
                s.Stand("SewingMachine", x, 0.98f, 180f + s.Jitter(5f), most: 1800, solid: true);
                s.Stand(s.Any(LowSeats), x + s.Jitter(0.08f), 0.36f, s.Jitter(16f), most: 340);
                // Bolts of cloth on end.
                for (int i = 0; i < 6; i++)
                    s.Mesh.Lathe(s.F.Moved(side * (0.3f + i * 0.13f), 0f, 0.2f + i % 2 * 0.06f).Turned(0f, -s.Dice.Range(3f, 6f), s.Jitter(3f)), 9, s.Dice.Pick(Bolts), 0.05f, 0f, 0.056f, 0.04f, 0.056f, 1.02f + i * 53 % 7 * 0.055f, 0.012f, 1.03f + i * 53 % 7 * 0.055f);
                s.Shadow(side * 0.62f, 0.2f, 0.85f, 0.22f);
                s.Stand("WickerBasket02", side * 0.5f, 0.66f, s.Jitter(40f), most: 560);
                s.Stand("FanStanding", side * (w - 0.3f), 0.72f, -side * 60f + s.Jitter(12f), most: 1300);
            }

            /// <summary>He mended what others had thrown away. Nobody came back for any of it.</summary>
            internal static void Mender(Spot s)
            {
                float w = s.Width * 0.5f, side = Side(s), left = -side * (w - 0.42f);
                s.Stand("FridgeOld", left, 0.42f, s.Jitter(4f), most: 900, solid: true);
                if (s.Stand("WashingMachine", left + side * 0.7f, 0.52f, s.Jitter(6f), most: 900, solid: true)) s.Top(s.Any("Television02|Television01"), 0f, s.Jitter(16f), most: 520);
                if (s.Stand(s.Any(Racks), side * 0.38f, 0.3f, s.Jitter(1.5f), most: 700, solid: true)) s.Load(0.5f, 360, false, Broken);
                s.Stand("FridgeOld", side * (w - 0.42f), 0.44f, -side * 90f + s.Jitter(5f), most: 900, solid: true);
                s.Stand("FanStanding", side * 0.3f, 0.92f, s.Jitter(50f), most: 800);
                s.Stand("MetalToolbox", -side * 0.12f, 1.02f, s.Jitter(40f), most: 560);
                Oil(s, 0f, 1f, 1.5f);
            }

            /// <summary>Where the old men of the street sat every evening. The tea is cold.</summary>
            internal static void Elders(Spot s)
            {
                float w = s.Width * 0.5f, side = Side(s), x = s.Jitter(0.08f);
                const float z = 0.98f;
                if (!s.Stand("ChineseTeaTable", x, z, s.Jitter(5f), most: 700)) return;
                s.Top("PlasticThermos", side * 0.24f, s.Jitter(180f), most: 400);
                s.Top(s.Any("PotEnamel01|MetalJug"), -side * 0.14f, s.Jitter(180f), most: 420);
                foreach ((float dx, float dz, float turn) in new[] { (-0.76f, 0.05f, 90f), (0.78f, -0.06f, -90f), (0.05f, -0.64f, 0f) }) s.Stand(s.Any(HighSeats), x + dx + s.Jitter(0.04f), z + dz, turn + s.Jitter(14f), most: 800);
                s.Solid("Tea table", x - 1f, x + 1f, 0.14f, 1.4f, 0.5f, false);
                s.Pot(s.Dice.Pick(s.Tall), -side * (w - 0.3f), 0.34f, s.Dice.Range(1.3f, 1.9f), 0.8f, 1100);
                s.Pot(s.Dice.Pick(s.Small), side * (w - 0.28f), 0.34f, 0.72f, 0.6f, 700);
            }

            /// <summary>The loudspeaker on wheels that a whole ward knows, the microphone still on it. Somebody had a birthday.</summary>
            internal static void Singers(Spot s)
            {
                float w = s.Width * 0.5f, side = Side(s), x = side * 0.42f;
                const float z = 1f;
                if (!s.Stand("StageSpeaker", -side * (w - 0.36f), 0.42f, side * 24f + s.Jitter(6f), most: 1800, solid: true)) return;
                s.Top("Microphone", 0.03f, s.Jitter(70f), 1.15f, 400);
                s.Old("St_Beer_Crates", -side * (w - 0.98f), 0.24f, s.Jitter(4f));
                s.Solid("Beer", -side * (w - 0.98f) - 0.23f, -side * (w - 0.98f) + 0.23f, 0.06f, 0.42f, 0.8f);
                string stool = s.Dice.Pick(StoolKinds);
                s.Old("St_Table_Beer", x, z, s.Dice.Chance(0.5f) ? 0f : 90f);
                s.Solid("Table", x - 0.36f, x + 0.36f, z - 0.36f, z + 0.36f, 0.72f);
                foreach ((float dx, float dz) in new[] { (-0.62f, 0.06f), (0.64f, -0.06f), (0.04f, 0.58f), (-0.05f, -0.6f), (0.52f, 0.5f) }) s.Old(stool, x + dx + s.Jitter(0.05f), z + dz + s.Jitter(0.04f), s.Jitter(45f));
                // What was drunk stands on the ground.
                for (int i = 0; i < 4; i++) s.Stand("WineBottles01", x + (i % 2 * 2 - 1) * (0.33f + i / 2 * 0.1f), z - 0.43f + s.Jitter(0.025f), s.Dice.Range(0f, 360f), 0.9f, most: 110);
                s.Stand("FanStanding", side * (w - 0.3f), 0.38f, -side * 50f + s.Jitter(12f), most: 1300);
            }

            /// <summary>The sofa that came down the stairs when a new one went up. Since then the whole lane has sat on it.</summary>
            internal static void Lounge(Spot s)
            {
                float w = s.Width * 0.5f, side = Side(s), x = -side * 0.34f;
                if (!s.Stand(s.Any("SofaLeatherRed|Sofa02"), x, 0.46f, s.Jitter(2.5f), most: 1100, solid: true)) return;
                HqThing sofa = s.Under;
                Vector3 middle = (sofa.Min + sofa.Max) * 0.5f;
                foreach (int k in new[] { -1, 1 })
                {
                    float seat = HqStock.Crest(sofa.Name, middle.x + k * 0.6f, middle.z - 0.02f);
                    if (seat > 0.2f && seat < 0.6f && s.Dice.Chance(0.6f)) s.Stand("ThrowPillows01", x + k * 0.6f, 0.36f, s.Jitter(20f), 0.72f, seat - 0.012f, -14f, most: 200);
                }
                if (s.Stand("ModernCoffeeTable01", x + s.Jitter(0.12f), 1.18f, s.Jitter(5f), 0.9f, most: 700))
                {
                    HqThing table = s.Under;
                    DressPiece on = s.On;
                    s.Top(s.Any("PlasticThermos|PotEnamel01|MetalJug"), side * 0.3f, s.Jitter(180f), most: 420);
                    (s.Under, s.On) = (table, on);
                    s.Top(s.Any("CassettePlayer|WineBottles01_2|AlarmClock01"), -side * 0.22f, s.Jitter(40f), most: 420);
                    s.Solid("Low table", x - 0.55f, x + 0.55f, 0.9f, 1.45f, 0.38f);
                }
                if (s.Stand(s.Any("ChineseStool|WoodenCrate01|PaintedWoodenStool"), side * (w - 0.36f), 0.36f, s.Jitter(8f), most: 450, solid: true)) s.Top(s.Any("Television02|Boombox"), 0f, s.Jitter(20f) - side * 20f, most: 520);
                s.Pot(s.Dice.Pick(s.Small), side * (w - 0.34f), 0.92f, 0.7f, 0.6f, 700);
            }

            /// <summary>A tree of the library with the foot of its trunk on x, z. It leans away from the wall. Null if there is none, or the purse is empty.</summary>
            private static DressPiece? Tree(Spot s, string family, float x, float z, float size, float lift)
            {
                HqThing[] kinds = HqStock.Kinds(HqStock.Prefix + family);
                if (kinds.Length == 0 || !s.Purse.Take(kinds[0].Triangles[0])) return null;
                DressPiece tree = HqSwap.Rooted(kinds[0], s.F.At(x, lift, z), s.Wall.Yaw + s.Jitter(24f), Vector3.one * size, int.MaxValue);
                tree.Casts = true;
                s.Sheet.Pieces.Add(tree);
                return tree;
            }

            /// <summary>What grows at the foot of a tree by itself.</summary>
            private static void Undergrowth(Spot s, float x, float z, float round, float soil, int count)
            {
                for (int i = 0; i < count; i++)
                {
                    float turn = s.Dice.Range(0f, Mathf.PI * 2f), far = s.Dice.Range(0.55f, 0.9f) * round;
                    s.Root(s.Any("GrassMedium02|GrassMedium01|WeedPlant02|NettlePlant"), x + Mathf.Sin(turn) * far, z + Mathf.Cos(turn) * far, 0.36f, 0.36f, 120, soil);
                }
            }

            /// <summary>A tree as the city plants them: a square of earth in the pavement, a trunk white with lime, and at its foot what people leave there.</summary>
            internal static void StreetTree(Spot s)
            {
                const float z = 1.35f, bed = 0.5f, rim = 0.045f;
                float side = Side(s), x = s.Jitter(0.08f), size = s.Dice.Range(1.12f, 1.32f);
                if (!(Tree(s, "TreeSmall02", x, z, size, 0.02f) is DressPiece tree)) return;
                foreach (int k in new[] { -1, 1 })
                {
                    s.Mesh.Box(s.F, x + k * bed, 0f, z, 0.09f, rim, bed * 2f + 0.09f, "concrete");
                    s.Mesh.Box(s.F, x, 0f, z + k * bed, bed * 2f - 0.09f, rim, 0.09f, "concrete");
                }
                s.Mesh.Quad(s.F.At(x - bed, 0.026f, z - bed), s.F.At(x - bed, 0.026f, z + bed), s.F.At(x + bed, 0.026f, z + bed), s.F.At(x + bed, 0.026f, z - bed), s.Mesh.Cell("wood_dark", bed * 2f, bed * 2f));
                // Lime up to the hip, against ants and lorries.
                var ring = new System.Collections.Generic.List<Vector3>();
                float round = 0f;
                for (int i = 0; i < 6; i++)
                {
                    (Vector3 middle, float thick) = HqStock.Trunk(tree.Piece, (0.03f + i * 0.19f) / size);
                    if (thick <= 0f) continue;
                    ring.Add(tree.Position + tree.Turn(middle * size));
                    round = Mathf.Max(round, thick * size);
                }
                s.Mesh.Tube(ring, round * 1.05f, 9, "cloth_white");
                Undergrowth(s, x, z, bed, 0.02f, 5);
                s.Solid("Tree", x - 0.16f, x + 0.16f, z - 0.16f, z + 0.16f, 2.4f, false);
                switch (s.Dice.Whole(0, 4))
                {
                    case 0:
                        // Iced tea was sold here.
                        s.Stand("WoodenCrate01", x + side * 0.12f, 0.42f, s.Jitter(8f), most: 450, solid: true);
                        s.Top("PlasticThermos", 0.2f, s.Jitter(180f), most: 400);
                        string stool = s.Dice.Pick(StoolKinds);
                        foreach (int k in new[] { -1, 1 }) s.Old(stool, x + k * 0.68f, 0.52f + s.Jitter(0.1f), s.Jitter(45f));
                        break;
                    case 1:
                        // Where one bag lies others come.
                        foreach ((float dx, float dz) in new[] { (0.3f, -0.32f), (-0.1f, -0.42f), (0.42f, 0.02f) }) s.Old("Trash_Bag", x + side * dx, z + dz, s.Dice.Range(0f, 360f), 0f, s.Dice.Range(0.75f, 0.95f));
                        break;
                    case 2:
                        s.Stand(s.Any("ChineseArmchair|PaintedWoodenChair01"), x - side * 0.45f, 0.5f, side * 25f + s.Jitter(15f), most: 700);
                        s.Stand("WoodenBroom", x + side * 0.16f, z - 0.24f, s.Jitter(20f), lean: 7f, most: 560);
                        break;
                    default:
                        s.Pot(s.Dice.Pick(s.Small), x + side * 0.55f, 0.5f, 0.7f, 0.6f, 700);
                        s.Pot(s.Dice.Pick(s.Small), x - side * 0.5f, 0.42f, 0.55f, 0.5f, 700);
                        break;
                }
            }

            /// <summary>The tree that was there before the street: a low wall around it to sit on, and incense for whoever lives in it.</summary>
            internal static void OldTree(Spot s)
            {
                const float half = 1.02f, deep = 2.1f, high = 0.36f, thick = 0.16f, z = 1.02f;
                if (Tree(s, "IslandTree02", 0f, z, s.Dice.Range(1.35f, 1.5f), high - 0.1f) == null) return;
                float side = Side(s), soil = high - 0.06f;
                string skin = s.Dice.Pick(new[] { "concrete", "meat", "ash" });
                s.Mesh.Box(s.F, 0f, 0f, deep - thick * 0.5f, half * 2f, high, thick, skin, "concrete");
                foreach (int k in new[] { -1, 1 }) s.Mesh.Box(s.F, k * (half - thick * 0.5f), 0f, (deep - thick) * 0.5f, thick, high, deep - thick, skin, "concrete");
                s.Mesh.Quad(s.F.At(-half + thick, soil, 0f), s.F.At(-half + thick, soil, deep - thick), s.F.At(half - thick, soil, deep - thick), s.F.At(half - thick, soil, 0f), s.Mesh.Cell("wood_dark", 0.44f, 0.44f));
                s.Shadow(0f, deep * 0.5f, half * 2f, deep);
                s.Solid("Bed", -half, half, 0f, deep, high + 0.06f, false);
                s.Solid("Tree", -0.4f, 0.4f, z - 0.4f, z + 0.4f, 2.6f, false);
                Undergrowth(s, 0f, z, half - thick, soil - 0.01f, 9);
                s.Stand("IncenseBurner", side * 0.5f, deep - 0.34f, s.Jitter(10f), lift: soil, most: 720);
                s.Stand("CeramicVase01", side * 0.24f, deep - 0.3f, s.Jitter(40f), 0.9f, soil, most: 430);
                s.Stand(s.Any("PlasticThermos|MetalJug"), -side * 0.6f, deep - thick * 0.5f, s.Jitter(60f), lift: high, most: 400);
            }

            /// <summary>A coach that has not left for years: weeds stand around its wheels.</summary>
            internal static void OldCoach(Spot s)
            {
                if (!s.Stand("BusAbandoned", s.Jitter(0.08f), 1.4f, 90f * Side(s) + s.Jitter(0.4f), most: 6000, solid: true)) return;
                for (int i = 0; i < 10; i++) s.Root(s.Any("GrassMedium02|GrassMedium01|NettlePlant"), s.Jitter(3.9f), s.Dice.Chance(0.4f) ? 0.12f : 2.72f, 0.32f, 0.4f, 120, 0f);
                Oil(s, s.Jitter(2f), 1.7f, 2.4f);
            }
        }
    }
}
