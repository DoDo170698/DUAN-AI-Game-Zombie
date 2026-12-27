using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Host;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GameZombie.Editor
{
    /// <summary>
    /// Dresses the boxes of a built scene with the environment kit. Adds pictures only: no collider, nothing the match can
    /// feel. The grey boxes keep their colliders and lose their renderers. Everything random comes from one fixed seed.
    /// This part holds walls, upper floors, ground and ceilings; props and lamps are in the other parts.
    /// </summary>
    internal static partial class EnvLevelArt
    {
        private const float Face = LevelBuilder.WallThickness * 0.5f, Storey = 3.2f, WallTop = LevelBuilder.WallHeight;
        private const float MinBuildingDepth = 2.5f, MaxBuildingDepth = 7f;

        /// <summary>One side of a wall line, as seen from the zone it closes. Along is x for walls that run east.</summary>
        private sealed class Side
        {
            public bool AlongX;
            public float Line, From, To, Depth;
            public int Facing;
            public Zone Area;
            public string Zone => Area.Name;
            public readonly List<House> Houses = new List<House>();
            public float Yaw => AlongX ? Facing > 0 ? 0f : 180f : Facing > 0 ? 90f : -90f;
            public Vector3 Normal => AlongX ? new Vector3(0f, 0f, Facing) : new Vector3(Facing, 0f, 0f);
            /// <summary>A point beside the wall: metres along it, height, metres in front of the plaster.</summary>
            public Vector3 At(float along, float height, float front = 0f)
            {
                float across = Line + Facing * (Face + front);
                return AlongX ? new Vector3(along, height, across) : new Vector3(across, height, along);
            }
        }

        private sealed class House
        {
            public float From, To;
            public string Colour;
            public int Floors;
        }

        /// <summary>The main plaster slot of each piece that comes in several colours.</summary>
        private static readonly Dictionary<string, string> Plaster = new Dictionary<string, string>
        {
            ["Wall_Plain_1m"] = "PlasterOchre", ["Wall_Plain_2m"] = "PlasterOchre", ["Wall_Plain_4m"] = "PlasterOchre", ["Wall_Detail_4m"] = "PlasterOchre",
            ["Wall_Tile_4m"] = "PlasterCream", ["Wall_Breeze_2m"] = "PlasterOchre", ["Facade_Shutter_4m"] = "PlasterOchre", ["Facade_Shutter_2m"] = "PlasterTeal",
            ["Facade_Accordion_4m"] = "PlasterCream", ["Facade_House_4m"] = "PlasterTeal", ["Facade_Louvre_4m"] = "PlasterOchre", ["Upper_Balcony_4m"] = "PlasterOchre",
            ["Upper_Window_4m"] = "PlasterTeal", ["Upper_Parapet_4m"] = "PlasterCement", ["Wall_End"] = "PlasterCement", ["Column_0p8m"] = "PlasterCream",
            ["Frame_Door_1p6m"] = "PlasterCream", ["Frame_Door_2p0m"] = "PlasterCream", ["Frame_DoorInner_1p6m"] = "PlasterCream", ["Frame_Gate_4m"] = "PlasterCream",
            ["Frame_Gate_5m"] = "PlasterCream"
        };

        // Four-metre modules by kind of zone; a name written twice is twice as common.
        private static readonly string[] AlleyFronts =
            { "Facade_Shutter_4m", "Facade_House_4m", "Facade_Louvre_4m", "Facade_Accordion_4m", "Wall_Detail_4m", "Facade_Shutter_4m", "Facade_House_4m", "Wall_Brick_4m" };
        private static readonly string[] MarketFronts = { "Facade_Shutter_4m", "Wall_Tile_4m", "Facade_Shutter_4m", "Facade_Accordion_4m", "Wall_Tile_4m", "Wall_Detail_4m" };
        private static readonly string[] YardFronts = { "Wall_Detail_4m", "Wall_Plain_4m", "Facade_Shutter_4m", "Wall_Plain_4m", "Wall_Detail_4m", "Facade_Louvre_4m" };
        private static readonly string[] BackFronts = { "Wall_Brick_4m", "Wall_Plain_4m", "Wall_Detail_4m", "Wall_Plain_4m" };
        private static readonly string[] HouseColours = { "PlasterOchre", "PlasterTeal", "PlasterCream", "PlasterOchre", "PlasterCement" };

        private static System.Random s_Random;
        private static Transform s_Root;
        private static string s_LastFront;
        private static List<Zone> s_Zones;
        private static LevelPlan s_Plan;

        internal static float Range(float from, float to) => from + (float)s_Random.NextDouble() * (to - from);
        internal static bool Chance(float share) => s_Random.NextDouble() < share;
        private static T Pick<T>(IReadOnlyList<T> list) => list[s_Random.Next(list.Count)];

        public static void Dress(Transform level, LevelPlan plan, LevelDefinition definition)
        {
            Transform boxes = level.Find("Collision");
            s_Plan = plan;
            if (Begin(boxes, plan.Scene)) BuildArt(boxes);
            DressObjects(definition, level.Find("Objects"));
            HideBoxes(boxes);
            Verify(level);
        }

        private static void BuildArt(Transform boxes)
        {
            s_Zones = s_Plan.AllZones().ToList();
            List<Side> sides = Sides();
            foreach (Side side in sides)
            {
                PlanHouses(side);
                BuildUpperFloors(side);
            }
            foreach (WallRun run in s_Plan.Walls) BuildRun(run, sides);
            BuildOpenings();
            BuildGround();
            BuildCeilings();
            BuildObstacles(boxes);
            BuildFurniture();
            foreach ((ILevelPiece piece, Vector3 shift) in s_Plan.Pieces)
            {
                s_Plan.Shift = shift;
                piece.Dress(s_Plan);
            }
            s_Plan.Shift = Vector3.zero;
            DressStreets(sides);
            BuildPuddles();
            BuildLitter(sides);
            BuildLamps();
            BuildReflections();
        }

        /// <summary>The performance scene has the stalls of the market but no plan, so its boxes are dressed one by one.</summary>
        public static void DressSquare(Transform world, float width, float depth)
        {
            s_Plan = SquarePlan(width, depth);
            if (Begin(world, BuildPaths.PerfScene)) BuildSquareArt(world, width, depth);
            HideBoxes(world);
            Verify(world);
        }

        private static void BuildSquareArt(Transform world, float width, float depth)
        {
            s_Zones = s_Plan.AllZones().ToList();
            var sides = new List<Side>();
            foreach (bool alongX in new[] { true, false })
            foreach (int facing in new[] { -1, 1 })
            {
                float half = (alongX ? depth : width) * 0.5f, end = (alongX ? width : depth) * 0.5f - Face;
                var side = new Side { AlongX = alongX, Line = -facing * half, From = -end, To = end, Facing = facing, Area = s_Zones[0], Depth = MaxBuildingDepth };
                sides.Add(side);
                PlanHouses(side);
                BuildUpperFloors(side);
                Modules(side, side.From, side.To);
            }
            BuildGround();
            BuildObstacles(world);
            DressStreets(sides);
            BuildPuddles();
            BuildLitter(sides);
            BuildSquareLamps(width, depth);
        }

        /// <summary>False when the art of the last build, with its baked light, is still right for these boxes.</summary>
        private static bool Begin(Transform boxes, string scene)
        {
            string meshes = System.IO.Path.GetFileNameWithoutExtension(scene);
            if (EnvBake.Keeps(boxes, scene, out GameObject kept))
            {
                s_Root = kept.transform;
                EnvMeshes.Use(meshes);
                return false;
            }
            s_Random = new System.Random(20261226);
            s_LastFront = null;
            s_Fronts.Clear();
            s_Spills.Clear();
            s_Dropped.Clear();
            s_Root = new GameObject(EnvBake.ArtRoot).transform;
            EnvMeshes.Reset(meshes);
            return true;
        }

        // ---- Walls

        private static string ZoneName(float x, float z) => (ZoneAt(x, z) ?? s_Zones[0]).Name;
        private static Zone ZoneAt(float x, float z) => s_Zones.FirstOrDefault(zone => x > zone.X0 && x < zone.X1 && z > zone.Z0 && z < zone.Z1);

        private static IEnumerable<(bool AlongX, float Line)> Lines() =>
            s_Plan.Walls.Where(run => run.Top >= WallTop).Select(run => (run.AlongX, run.Line)).Distinct();

        /// <summary>Every stretch of wall line that borders one zone. Doors are part of the stretch, alcove mouths and gates end it.</summary>
        private static List<Side> Sides()
        {
            var sides = new List<Side>();
            foreach ((bool alongX, float line) in Lines())
            foreach (int facing in new[] { -1, 1 })
            foreach (Zone zone in s_Zones)
            {
                float edge = alongX ? facing > 0 ? zone.Z0 : zone.Z1 : facing > 0 ? zone.X0 : zone.X1;
                if (edge != line) continue;
                float from = alongX ? zone.X0 : zone.Z0, to = alongX ? zone.X1 : zone.Z1;
                var gaps = s_Plan.Walls.Where(run => run.AlongX == alongX && run.Line == line && run.Top >= WallTop && run.Top < WallTop + 1f)
                    .Select(run => (From: Mathf.Max(run.From, from), To: Mathf.Min(run.To, to))).Where(run => run.To > run.From + 0.01f).OrderBy(run => run.From).ToList();
                for (int i = 0; i < gaps.Count; i++)
                {
                    (float start, float end) = gaps[i];
                    while (i + 1 < gaps.Count && gaps[i + 1].From - end < 0.05f) end = gaps[++i].To;
                    if (start <= from + 0.01f && Covered(alongX, from, line, facing)) start = from + Face;
                    if (end >= to - 0.01f && Covered(alongX, to, line, facing)) end = to - Face;
                    if (end - start < 0.2f) continue;
                    sides.Add(new Side { AlongX = alongX, Line = line, From = start, To = end, Facing = facing, Area = zone });
                }
            }
            foreach (Side side in sides) side.Depth = side.Area.Indoors ? 0f : BuildingDepth(side);
            return sides;
        }

        /// <summary>Is there a wall at a right angle in the corner of the zone, so that this side has to stop in front of it?</summary>
        private static bool Covered(bool alongX, float corner, float line, int facing)
        {
            float probe = line + facing * 0.4f;
            return s_Plan.Walls.Any(run => run.AlongX != alongX && run.Line == corner && run.Bottom == 0f && run.From < probe && run.To > probe);
        }

        /// <summary>How far a building may reach back before it stands in another street.</summary>
        private static float BuildingDepth(Side side)
        {
            float depth = MaxBuildingDepth;
            for (float along = side.From + 0.3f; along < side.To; along += 0.5f)
            for (float back = 0.4f; back < depth; back += 0.4f)
            {
                Vector3 point = side.At(along, 0f, -Face - back);
                Zone zone = ZoneAt(point.x, point.z);
                if (zone != null && !zone.Indoors) depth = Mathf.Max(0f, back - 0.4f);
            }
            return depth;
        }

        private static void PlanHouses(Side side)
        {
            float length = side.To - side.From;
            // Both safe rooms of a stage are the same room, so nothing in them may come from the dice.
            if (side.Area.Kind == ZoneKind.Shop)
            {
                side.Houses.Add(new House { From = side.From, To = side.To, Colour = "PlasterTeal" });
                return;
            }
            int units = Mathf.Max(1, Mathf.RoundToInt(length / 4f));
            float width = length / units;
            bool back = side.Area.Kind == ZoneKind.Alcove || side.Area.Kind == ZoneKind.Passage;
            for (int unit = 0; unit < units;)
            {
                int wide = units - unit > 1 && Chance(0.45f) ? 2 : 1;
                int floors = side.Depth < MinBuildingDepth || side.Area.Kind == ZoneKind.Alcove ? 0
                    : side.Area.Kind == ZoneKind.Alley ? 1 + s_Random.Next(3) : side.Area.Kind == ZoneKind.Yard ? Chance(0.45f) ? 1 : 0 : Chance(0.12f) ? 3 : 1 + s_Random.Next(2);
                string colour = back ? Pick(new[] { "PlasterMossy", "PlasterCement", "PlasterCement" }) : side.Area.Kind == ZoneKind.Hall ? "PlasterTeal" : side.Area.Indoors ? "PlasterCream" : Pick(HouseColours);
                if (side.Houses.Count > 0 && !back && !side.Area.Indoors && colour == side.Houses[side.Houses.Count - 1].Colour)
                    colour = HouseColours[(Array.IndexOf(HouseColours, colour) + 1) % 3];
                side.Houses.Add(new House { From = side.From + unit * width, To = side.From + (unit + wide) * width, Colour = colour, Floors = floors });
                unit += wide;
            }
        }

        private static House HouseAt(Side side, float along) => side.Houses.FirstOrDefault(house => along <= house.To) ?? side.Houses[side.Houses.Count - 1];

        /// <summary>Balconies would swallow the lamp posts and long signs.</summary>
        private static bool KeepClear(Side side, float along)
        {
            foreach (LampSpot lamp in s_Plan.Lamps)
                if (Vector3.Distance(side.At(along, 0f), new Vector3(lamp.X, 0f, lamp.Z)) < 2.7f) return true;
            return false;
        }

        private static void BuildUpperFloors(Side side)
        {
            if (side.Area.Indoors) return;
            Transform parent = Group(side.Zone, "Upper");
            foreach (House house in side.Houses)
            {
                int units = Mathf.Max(1, Mathf.RoundToInt((house.To - house.From) / 4f));
                float width = (house.To - house.From) / units;
                for (int unit = 0; unit < units; unit++)
                {
                    float along = house.From + (unit + 0.5f) * width;
                    var scale = new Vector3(width / 4f, 1f, 1f);
                    for (int floor = 0; floor < house.Floors; floor++)
                    {
                        string piece = Chance(0.5f) || KeepClear(side, along) ? "Upper_Window_4m" : "Upper_Balcony_4m";
                        GameObject storey = Place(parent, piece, side.At(along, WallTop + floor * Storey, -Face), side.Yaw, scale, house.Colour);
                        // Somebody is still up there, or left in a hurry.
                        if (Chance(0.17f)) Swap(storey, "GlassDark", Chance(0.7f) ? EnvMaterials.WindowWarm : EnvMaterials.WindowCold);
                    }
                    // Low walls between two streets stay bare in the alcoves, where nobody looks up.
                    if (side.Area.Kind != ZoneKind.Alcove && (house.Floors > 0 || side.Facing > 0 || side.Depth >= MinBuildingDepth))
                        Place(parent, "Upper_Parapet_4m", side.At(along, WallTop + house.Floors * Storey, -Face), side.Yaw, scale, house.Floors > 0 ? house.Colour : "PlasterCement");
                    if (house.Floors > 0 && side.Depth > 3f && Chance(0.16f))
                        Place(parent, "Water_Tank", side.At(along, WallTop + house.Floors * Storey + 0.5f, -1.6f), side.Yaw + 90f, Vector3.one * 1.1f);
                }
            }
            DressBodies(parent, side);
            EnvMeshes.Mass(parent, side.Zone + (side.AlongX ? " z" : " x") + side.Line + " " + side.From.ToString("0"),
                side.Houses.Where(house => house.Floors > 0).Select(house => Block(side, house)).ToList());
        }

        /// <summary>
        /// Windows on the backs and on the ends that stand free, and tin on some roofs: seen across a square, a bare body
        /// is a box.
        /// </summary>
        private static void DressBodies(Transform parent, Side side)
        {
            if (side.Depth < MinBuildingDepth) return;
            for (int i = 0; i < side.Houses.Count; i++)
            {
                House house = side.Houses[i];
                int units = Mathf.Max(1, Mathf.RoundToInt((house.To - house.From) / 4f));
                float width = (house.To - house.From) / units;
                for (int unit = 0; unit < units && house.Floors > 0; unit++)
                {
                    float along = house.From + (unit + 0.5f) * width;
                    for (int floor = 0; floor < house.Floors; floor++)
                        if (Chance(0.6f)) FarWindow(parent, side.At(along, WallTop + floor * Storey, -Face - side.Depth), side.Yaw + 180f, width / 4f, house.Colour);
                    if (side.Depth > 4.3f && Chance(0.45f))
                        Swap(Place(parent, "Roof_Tin_4m", side.At(along, WallTop + house.Floors * Storey + 0.42f, -Face), side.Yaw, new Vector3(width / 4f, 1f, Mathf.Min(1.5f, side.Depth / 4.2f))),
                            "TinRust", Chance(0.5f) ? "TinRust" : "TinGrey");
                }
                foreach (int end in new[] { -1, 1 })
                {
                    int next = i + end;
                    int beside = next >= 0 && next < side.Houses.Count ? side.Houses[next].Floors : 0;
                    for (int floor = beside; floor < house.Floors; floor++)
                    {
                        if (!Chance(0.7f)) continue;
                        Vector3 middle = side.At(end < 0 ? house.From : house.To, WallTop + floor * Storey, -Face - side.Depth * 0.5f);
                        // The end faces along the wall line, in world terms +x or +z for the far one.
                        float yaw = side.AlongX ? end * 90f : end > 0 ? 0f : 180f;
                        FarWindow(parent, middle, yaw, Mathf.Min(1f, side.Depth / 4.2f), house.Colour);
                    }
                }
            }
        }

        private static void FarWindow(Transform parent, Vector3 foot, float yaw, float width, string colour)
        {
            GameObject window = Place(parent, "Upper_Window_4m", foot, yaw, new Vector3(width, 1f, 1f), colour);
            if (Chance(0.2f)) Swap(window, "GlassDark", Chance(0.7f) ? EnvMaterials.WindowWarm : EnvMaterials.WindowCold);
        }

        private static Bounds Block(Side side, House house)
        {
            float top = WallTop + house.Floors * Storey, depth = side.Depth;
            var block = new Bounds(side.At(house.From, WallTop - 0.05f, -Face), Vector3.zero);
            block.Encapsulate(side.At(house.To, top, -Face - depth));
            return block;
        }

        private static void BuildRun(WallRun run, List<Side> sides)
        {
            if (run.Bottom > 0f) return;
            if (run.Top < WallTop)
            {
                // The partition of house D is not a zone border: plain wall on both faces, cut to its height.
                foreach (int facing in new[] { -1, 1 })
                {
                    var side = new Side { AlongX = run.AlongX, Line = run.Line, From = run.From, To = run.To, Facing = facing, Area = ZoneAt(run.AlongX ? (run.From + run.To) * 0.5f : run.Line, run.AlongX ? run.Line : (run.From + run.To) * 0.5f) };
                    side.Houses.Add(new House { From = run.From, To = run.To, Colour = "PlasterTeal" });
                    Modules(side, run.From, run.To, run.Top / WallTop, new[] { "Wall_Plain_4m" });
                }
                return;
            }
            foreach (Side side in sides)
                if (side.AlongX == run.AlongX && side.Line == run.Line)
                {
                    float from = Mathf.Max(side.From, run.From), to = Mathf.Min(side.To, run.To);
                    if (to - from > 0.05f) Modules(side, from, to);
                }
        }

        private static string[] Fronts(ZoneKind kind)
        {
            switch (kind)
            {
                case ZoneKind.Alcove: case ZoneKind.Passage: return BackFronts;
                case ZoneKind.Hall: return new[] { "Wall_Tile_4m" };
                case ZoneKind.Room: case ZoneKind.Shop: return new[] { "Wall_Plain_4m" };
                case ZoneKind.Market: return MarketFronts;
                case ZoneKind.Yard: return YardFronts;
                default: return AlleyFronts;
            }
        }

        /// <summary>Fills a stretch with modules of 4, 2 and 1 m, all stretched a little so that they fit.</summary>
        private static void Modules(Side side, float from, float to, float height = 1f, string[] fronts = null)
        {
            Transform parent = Group(side.Zone, "Walls");
            fronts ??= s_Plan.PlainWalls.Contains(side.Zone) ? new[] { "Wall_Plain_4m" } : Fronts(side.Area.Kind);
            float length = to - from;
            int units = Mathf.Max(1, Mathf.RoundToInt(length));
            float stretch = length / units;
            var widths = new List<int>();
            for (int left = units; left > 0; left -= widths[widths.Count - 1]) widths.Add(left >= 4 ? 4 : left >= 2 ? 2 : 1);
            // The odd short module goes to a random place.
            for (int i = widths.Count - 1; i > 0 && side.Area.Kind != ZoneKind.Shop; i--)
            {
                int j = s_Random.Next(i + 1);
                (widths[i], widths[j]) = (widths[j], widths[i]);
            }
            float along = from;
            bool dressed = fronts.Length > 1 && fronts != BackFronts;
            foreach (int width in widths)
            {
                float middle = along + width * stretch * 0.5f;
                string piece = width == 1 ? "Wall_Plain_1m" : width == 2 ? !dressed ? "Wall_Plain_2m" : Pick(new[] { "Facade_Shutter_2m", "Wall_Plain_2m", "Wall_Breeze_2m" }) : Pick(fronts);
                if (width == 4 && fronts.Length > 1 && piece == s_LastFront) piece = Pick(fronts);
                if (side.Area.Kind != ZoneKind.Shop) s_LastFront = piece;
                GameObject wall = Place(parent, piece, side.At(middle, 0f, -Face), side.Yaw, new Vector3(stretch, height, 1f), HouseAt(side, middle).Colour);
                if (piece == "Facade_Shutter_4m") Swap(wall, "ShutterGrey", Pick(new[] { "ShutterGrey", "ShutterBlue", "ShutterGreen" }));
                if (piece == "Facade_Shutter_2m") Swap(wall, "ShutterBlue", Pick(new[] { "ShutterGrey", "ShutterBlue", "ShutterGreen" }));
                if (dressed) s_Fronts.Add((side, middle, width * stretch, piece));
                along += width * stretch;
            }
        }

        private static readonly List<(Side Side, float Along, float Width, string Piece)> s_Fronts = new List<(Side, float, float, string)>();

        private static void BuildOpenings()
        {
            foreach (Opening gap in s_Plan.Openings)
            {
                Transform parent = Group("Openings", "Frames");
                float middle = (gap.From + gap.To) * 0.5f, width = gap.To - gap.From;
                Vector3 position = gap.AlongX ? new Vector3(middle, 0f, gap.Line) : new Vector3(gap.Line, 0f, middle);
                float yaw = gap.AlongX ? 0f : 90f;
                if (gap.Lintel <= 0f)
                {
                    Pillars(parent, gap);
                    continue;
                }
                string frame = width > 4.5f ? "Frame_Gate_5m" : width > 3.5f ? "Frame_Gate_4m" : width > 1.8f ? "Frame_Door_2p0m" : "Frame_Door_1p6m";
                Place(parent, frame, position, yaw, Vector3.one, "PlasterCement");
            }
            foreach (LevelPlan.Alcove alcove in s_Plan.Alcoves)
            {
                bool alongX = alcove.Inward.x == 0f;
                float x = alcove.Mouth.x, z = alcove.Mouth.z;
                Pillars(Group("Openings", "Frames"), new Opening { AlongX = alongX, Line = alongX ? z : x, From = (alongX ? x : z) - 2f, To = (alongX ? x : z) + 2f });
            }
            // Free ends of the tin partitions need nothing: the piece is closed all round.
            foreach (Transform baffle in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude).Where(t => t.name.StartsWith("Baffle ", StringComparison.Ordinal))
                         .OrderBy(t => t.position.x).ThenBy(t => t.position.z))
            {
                bool alongX = baffle.localScale.x > baffle.localScale.z;
                GameObject tin = Place(Group(baffle.parent.name, "Walls"), "Partition_Tin_2p5m", new Vector3(baffle.position.x, 0f, baffle.position.z), alongX ? 0f : 90f, Vector3.one);
                if (Chance(0.6f)) Swap(tin, "TinGrey", "TinRust");
            }
        }

        /// <summary>Closes the raw ends of the walls beside a full gap.</summary>
        private static void Pillars(Transform parent, Opening gap)
        {
            foreach (float end in new[] { gap.From, gap.To })
            {
                float outward = end == gap.From ? -1f : 1f;
                // In a corner the pillar stands on the crossing of both walls, otherwise just inside the end of its own.
                bool corner = s_Plan.Walls.Any(run => run.AlongX != gap.AlongX && run.Line == end && run.Bottom == 0f && run.From <= gap.Line + 0.2f && run.To >= gap.Line - 0.2f);
                float along = corner ? end : end + outward * Face;
                Place(parent, "Wall_End", gap.AlongX ? new Vector3(along, 0f, gap.Line) : new Vector3(gap.Line, 0f, along), 0f, new Vector3(0.9f, 1f, 0.9f), "PlasterCement");
            }
        }

        // ---- Ground and ceilings

        private static string GroundOf(Zone zone)
        {
            switch (zone.Kind)
            {
                case ZoneKind.Room: return zone.Name == "A2" ? "TileWhite" : "FloorPattern";
                case ZoneKind.Hall: case ZoneKind.Shop: return "FloorPattern";
                case ZoneKind.Market: return "ConcreteFloor";
                case ZoneKind.Plaza: case ZoneKind.Passage: case ZoneKind.Alcove: return "AsphaltDamp";
                default: return "AsphaltWet";
            }
        }

        private static void BuildGround()
        {
            foreach (Zone zone in s_Zones)
                EnvMeshes.Floor(Group(zone.Name, "Ground"), zone.Name, zone.X0, zone.X1, zone.Z0, zone.Z1, GroundOf(zone));
        }

        private static void BuildCeilings()
        {
            foreach (Zone zone in s_Zones.Where(zone => zone.Indoors))
            {
                int across = Mathf.RoundToInt(zone.Size.x / 4f), deep = Mathf.RoundToInt(zone.Size.z / 4f);
                float width = zone.Size.x / across, depth = zone.Size.z / deep;
                for (int i = 0; i < across; i++)
                for (int j = 0; j < deep; j++)
                    Place(Group(zone.Name, "Walls"), "Ceiling_4m", new Vector3(zone.X0 + (i + 0.5f) * width, zone.Kind == ZoneKind.Hall ? 3f : 3.4f, zone.Z0 + (j + 0.5f) * depth), 0f,
                        new Vector3(width / 4f, 1f, depth / 4f));
                // The roof keeps moonlight and the sky out of the room.
                EnvMeshes.Mass(Group(zone.Name, "Upper"), zone.Name + " roof", new List<Bounds>
                    { new Bounds(new Vector3(zone.Center.x, WallTop - 0.1f, zone.Center.z), new Vector3(zone.Size.x, 0.2f, zone.Size.z)) });
            }
        }

        // ---- Shared

        internal static Transform Group(string zone, string kind)
        {
            Transform area = s_Root.Find(zone);
            if (area == null)
            {
                area = new GameObject(zone).transform;
                area.SetParent(s_Root, false);
            }
            Transform group = area.Find(kind);
            if (group != null) return group;
            group = new GameObject(kind).transform;
            group.SetParent(area, false);
            return group;
        }

        internal static GameObject Place(Transform parent, string piece, Vector3 position, float yaw, Vector3? scale = null, string colour = null)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(EnvKit.Prefab(piece), parent);
            instance.name = piece;
            instance.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            instance.transform.localScale = scale ?? Vector3.one;
            if (colour != null && Plaster.TryGetValue(piece, out string slot)) Swap(instance, slot, colour);
            return instance;
        }

        /// <summary>A piece made of parts: the shelf with its goods, the cooler with its pane and its light.</summary>
        internal static void PlaceAll(Transform parent, string piece, Vector3 position, float yaw)
        {
            foreach ((string part, Vector3 offset) in EnvKit.Parts(piece)) Place(parent, part, position + Quaternion.Euler(0f, yaw, 0f) * offset, yaw);
        }

        internal static void Swap(GameObject instance, string slot, string material)
        {
            if (slot == material) return;
            string from = "M_Env_" + slot;
            Material to = EnvKit.Material(material);
            bool found = false;
            foreach (MeshRenderer renderer in instance.GetComponentsInChildren<MeshRenderer>(true))
            {
                Material[] materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i].name != from) continue;
                    materials[i] = to;
                    found = true;
                }
                renderer.sharedMaterials = materials;
            }
            if (!found) throw new InvalidOperationException(instance.name + " has no slot " + slot);
        }
    }
}
