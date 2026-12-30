using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>The parts of the dressing. Each has its own switch and does not know the others.</summary>
    [Flags]
    internal enum DressPart { None = 0, Overhead = 1, Walls = 2, Ground = 4, Rooms = 8, Far = 16, Hq = 32, All = Overhead | Walls | Ground | Rooms | Far | Hq }

    /// <summary>How far away a thing is still drawn: 30 m, 60 m, 95 m, or always.</summary>
    internal enum DressReach { Small, Middle, Wide, Always }

    /// <summary>Something that stands or hangs in the scene already: a piece of the kit, or a box that a match can feel.</summary>
    internal struct DressTaken
    {
        /// <summary>Name of the kit piece, and the group it is in: Walls, Upper, Street, Props, Frames, Signs, Cables, Lamps, Solid.</summary>
        public string Piece, Kind;
        public Vector3 Min, Max, Origin, Right, Up, Forward;
        /// <summary>A front with a light behind its window already.</summary>
        public bool Lit, Cold;
        /// <summary>A box of the level itself: it stands there in every match.</summary>
        public bool Fixed;
        /// <summary>For a box that comes with a match: the set of things that it belongs to. A match has one set.</summary>
        public string Group;
    }

    /// <summary>A box of the dressing that a match can feel, in the metres of the scene.</summary>
    internal struct DressSolid
    {
        public string Name;
        public Vector3 Min, Max;
        /// <summary>What stands in it is too low or too fine to throw a shadow of its own: the box does it for all.</summary>
        public bool Shade;
    }

    /// <summary>A piece of the kit to be put somewhere. Pictures only.</summary>
    internal struct DressPiece
    {
        public DressPart Part;
        public string Piece, From, To;
        public Vector3 Position, Scale;
        public float Yaw, Lean, Roll;
        /// <summary>Not zero: half the depth it may have. The middle keeps its shape, what sticks out is pressed flat: handlebars, mirrors, pedals.</summary>
        public float HalfDepth;
        public DressReach Reach;
        /// <summary>Its short side is x and not z: that is the one to press.</summary>
        public bool Across;
        /// <summary>How many of its finest levels are not used here.</summary>
        public int Skip;
        /// <summary>Not zero: its own picture shines this strongly, like paper with a bulb behind it.</summary>
        public float Glow;
        /// <summary>Large enough for a shadow under the lamps.</summary>
        public bool Casts;
        /// <summary>The letter of the page that it takes its paint from, or nothing for the first one.</summary>
        public char Dye;

        /// <summary>A direction of the piece in the metres of the scene, without its scale: roll first, then lean, then yaw.</summary>
        public Vector3 Turn(Vector3 v)
        {
            float s = Mathf.Sin(Roll * Mathf.Deg2Rad), c = Mathf.Cos(Roll * Mathf.Deg2Rad);
            v = new Vector3(v.x * c - v.y * s, v.x * s + v.y * c, v.z);
            (s, c) = (Mathf.Sin(Lean * Mathf.Deg2Rad), Mathf.Cos(Lean * Mathf.Deg2Rad));
            v = new Vector3(v.x, v.y * c - v.z * s, v.y * s + v.z * c);
            (s, c) = (Mathf.Sin(Yaw * Mathf.Deg2Rad), Mathf.Cos(Yaw * Mathf.Deg2Rad));
            return new Vector3(v.x * c + v.z * s, v.y, -v.x * s + v.z * c);
        }

        /// <summary>The box around the piece where it stands, from the corners that it has in its own metres.</summary>
        public (Vector3 Min, Vector3 Max) Corners(Vector3 min, Vector3 max)
        {
            Vector3 low = Vector3.positiveInfinity, high = Vector3.negativeInfinity;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = Position + Turn(Vector3.Scale(new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z), Scale));
                (low, high) = (Vector3.Min(low, corner), Vector3.Max(high, corner));
            }
            return (low, high);
        }
    }

    /// <summary>What a stage gets: pieces of the kit, and meshes by part, material, reach and cell.</summary>
    internal sealed class DressSheet
    {
        private static readonly float[] CellSizes = { 12f, 24f, Widest, Widest };
        internal const float Widest = 48f;

        public readonly List<DressPiece> Pieces = new List<DressPiece>();
        public readonly Dictionary<(DressPart Part, string Material, DressReach Reach, int X, int Z), DressMesh> Meshes =
            new Dictionary<(DressPart, string, DressReach, int, int), DressMesh>();
        /// <summary>Where water comes out of a wall, and which way it runs.</summary>
        public readonly List<(Vector3 Foot, float Yaw)> Drains = new List<(Vector3, float)>();
        /// <summary>Things of the library that take the place of an old one, by its number in the site.</summary>
        public readonly List<(int Index, List<DressPiece> Parts)> Swaps = new List<(int, List<DressPiece>)>();
        /// <summary>Those of them that are piles of things too low for a shadow: how high the pile is.</summary>
        public readonly Dictionary<int, float> Piles = new Dictionary<int, float>();
        /// <summary>What nobody walks through: cars, carts, stacks. Everything else is a picture only.</summary>
        public readonly List<DressSolid> Solids = new List<DressSolid>();
        /// <summary>Things of the library that are part of a mesh now, for whoever wants to know what the mesh is made of.</summary>
        public readonly List<DressPiece> Melted = new List<DressPiece>();
        /// <summary>Kinds of boxes and basins that have fruit in them. The fruit is a mesh, and what it lies in must not vanish before it does.</summary>
        public readonly HashSet<string> Carriers = new HashSet<string>();
        /// <summary>The power is cut here: bulbs, lanterns, screens and windows stay dark.</summary>
        public bool Dark;

        /// <summary>Everything that another sheet has comes to this one as well.</summary>
        public void Add(DressSheet other)
        {
            Pieces.AddRange(other.Pieces);
            Drains.AddRange(other.Drains);
            Solids.AddRange(other.Solids);
            Carriers.UnionWith(other.Carriers);
            foreach (var pair in other.Meshes)
            {
                if (!Meshes.TryGetValue(pair.Key, out DressMesh mesh)) Meshes[pair.Key] = mesh = new DressMesh();
                mesh.Add(pair.Value);
            }
        }

        public DressMesh Mesh(DressPart part, string material, Vector3 at, DressReach reach = DressReach.Small)
        {
            // A bulb that is off is painted like one; behind a dark window there is nothing to see.
            if (Dark && material == "DressWindow") return new DressMesh();
            if (Dark && material == "GlowWarm") material = "Swatch";
            float size = CellSizes[(int)reach];
            var key = (part, material, reach, Mathf.FloorToInt(at.x / size), Mathf.FloorToInt(at.z / size));
            if (!Meshes.TryGetValue(key, out DressMesh mesh)) Meshes[key] = mesh = new DressMesh();
            return mesh;
        }
    }

    /// <summary>One straight stretch of wall as seen from the area that it closes. Along is x for walls that run east.</summary>
    internal sealed class DressWall
    {
        internal struct Block
        {
            public string Piece, Kind;
            public float From, To, Low, High, Near, Far;
            /// <summary>Its number among all that stands in the scene, and one more. Zero for what was not there before.</summary>
            public int Thing;
            /// <summary>Fixed to this wall. Across a narrow alley the balconies of the other side are in reach as well.</summary>
            public bool Own => Near < 0.3f;
        }

        public Zone Zone;
        public bool AlongX;
        public float Line, From, To;
        public int Facing;
        /// <summary>Everything within a few metres in front of the wall, in its own terms: along it, height, metres from its face.</summary>
        public readonly List<Block> Blocks = new List<Block>();

        public float Yaw => AlongX ? Facing > 0 ? 0f : 180f : Facing > 0 ? 90f : -90f;
        public float Length => To - From;
        public Vector3 Normal => AlongX ? new Vector3(0f, 0f, Facing) : new Vector3(Facing, 0f, 0f);

        /// <summary>A point beside the wall: metres along it, height, metres in front of its face.</summary>
        public Vector3 At(float along, float height, float front)
        {
            float across = Line + Facing * (LevelBuilder.WallThickness * 0.5f + front);
            return AlongX ? new Vector3(along, height, across) : new Vector3(across, height, along);
        }

        public DressFrame Frame(float along, float height, float front) => new DressFrame(At(along, height, front), Yaw);

        /// <summary>The right of a frame on this wall runs along it, or against it.</summary>
        public float Right => AlongX == Facing > 0 ? 1f : -1f;

        public float AlongOf(Vector3 point) => AlongX ? point.x : point.z;
        public float FrontOf(Vector3 point) => ((AlongX ? point.z : point.x) - Line) * Facing - LevelBuilder.WallThickness * 0.5f;

        /// <summary>Is this the stretch that the gate of the rescue coach takes away when a match starts? What hangs there would float.</summary>
        public bool Gate(float along)
        {
            foreach (Block block in Blocks)
                if (block.Kind == "Gate" && block.From < along && block.To > along) return true;
            return false;
        }

        /// <summary>Is this piece of air empty? Wall modules do not count: see <see cref="Relief"/>.</summary>
        public bool Free(float from, float to, float low, float high, float far, float near = 0f)
        {
            if (from < From || to > To) return false;
            foreach (Block block in Blocks)
                if (block.From < to && block.To > from && block.Low < high && block.High > low && block.Near < far && block.Far > near) return false;
            return true;
        }

        /// <summary>How far the plaster, a pillar or a shutter box stands out from the face at this place, and whether it is flat all over the patch.</summary>
        public float Relief(float from, float to, float low, float high, out bool flat)
        {
            float least = float.MaxValue, most = 0f;
            foreach (Module module in Modules)
            {
                if (module.To < from || module.From > to) continue;
                DressRelief.Look(module.Piece, module.Local(Mathf.Max(from, module.From)), module.Local(Mathf.Min(to, module.To)), low, high, ref least, ref most);
            }
            flat = least != float.MaxValue && most - least < 0.012f;
            return most;
        }

        /// <summary>How far the greater part of the module stands out: its plaster, or its shutter.</summary>
        public float Face(float along) => ModuleAt(along) is Module module ? DressRelief.Face(module.Piece) : 0f;

        internal struct Module
        {
            public string Piece;
            public float Middle, From, To, Stretch;
            /// <summary>Along the wall in the metres of the piece itself.</summary>
            public float Local(float along) => (along - Middle) / Stretch;
        }

        public readonly List<Module> Modules = new List<Module>();
        /// <summary>Is a door, a window or a shutter in this stretch? What hangs on nails wants a plain wall.</summary>
        public bool Opens(float from, float to)
        {
            foreach (Module module in Modules)
            {
                if (!module.Piece.StartsWith("Facade_")) continue;
                float half = (module.Piece == "Facade_Louvre_4m" ? 0.95f : module.Piece == "Facade_Shutter_2m" ? 0.85f : 1.7f) * Mathf.Abs(module.Stretch);
                if (module.Middle - half < to && module.Middle + half > from) return true;
            }
            return false;
        }

        public Module? ModuleAt(float along) => Modules.Where(m => along >= m.From && along <= m.To).Select(m => (Module?)m).FirstOrDefault();

        /// <summary>Where the building over this place ends. Four metres and a bit if there is only a garden wall.</summary>
        public float TopAt(float along)
        {
            float top = 4f;
            foreach (Block block in Blocks)
                if (block.Own && block.Kind == "Upper" && block.From - 0.1f < along && block.To + 0.1f > along && (block.Piece == "Upper_Window_4m" || block.Piece == "Upper_Balcony_4m")) top = Mathf.Max(top, block.High);
            return top;
        }
    }

    /// <summary>A stage as the dressing sees it: its walls, what is in front of them and what must stay clear.</summary>
    internal sealed class DressSite
    {
        public readonly LevelPlan Plan;
        public readonly List<Zone> Zones;
        public readonly List<DressWall> Walls = new List<DressWall>();
        public readonly List<DressTaken> Taken;
        /// <summary>Things to pick up, switches, signs that show the way: nothing may hide them.</summary>
        public readonly List<(Vector3 Spot, float Reach)> Keep;
        /// <summary>Where somebody has to walk or stand: the way through the stage, its doors, the places where the dead come in and where the last fight is.</summary>
        public readonly List<(Vector3 Spot, float Reach)> Ways = new List<(Vector3, float)>();
        /// <summary>Water that stands on the ground already.</summary>
        public readonly List<(Vector3 Spot, float Radius)> Pools = new List<(Vector3, float)>();
        /// <summary>Pieces of the kit that may give up their place to one of the library, and all that lies ready to be picked up.</summary>
        public readonly List<HqSwap.Old> Old = new List<HqSwap.Old>();
        public readonly List<Vector3> Loot = new List<Vector3>();
        /// <summary>What this stage may spend on the library.</summary>
        public readonly HqPurse Purse = new HqPurse();
        /// <summary>Real plants stand here: the folded ones are not needed.</summary>
        public bool Green;
        /// <summary>Where ivy grows out of the ground: along the wall, the middle of the bed before it, and how high its earth lies.</summary>
        public readonly List<(DressWall Wall, float From, float To, float Front, float Soil)> Beds = new List<(DressWall, float, float, float, float)>();
        /// <summary>What stood along the walls before there was a library, in the order of the walls.</summary>
        public readonly List<DressStood> Stood = new List<DressStood>();

        public DressSite(LevelPlan plan, List<DressTaken> taken, List<(Vector3, float)> keep)
        {
            (Plan, Taken, Keep) = (plan, taken, keep);
            Zones = plan.AllZones().ToList();
            foreach (Zone zone in Zones)
            foreach (bool alongX in new[] { true, false })
            foreach (int facing in new[] { 1, -1 })
            {
                float line = alongX ? facing > 0 ? zone.Z0 : zone.Z1 : facing > 0 ? zone.X0 : zone.X1;
                float from = (alongX ? zone.X0 : zone.Z0) + LevelBuilder.WallThickness * 0.5f, to = (alongX ? zone.X1 : zone.Z1) - LevelBuilder.WallThickness * 0.5f;
                float start = float.NaN, end = 0f;
                void Close()
                {
                    if (!float.IsNaN(start) && end - start > 0.5f) Walls.Add(new DressWall { Zone = zone, AlongX = alongX, Line = line, Facing = facing, From = start, To = end });
                    start = float.NaN;
                }
                foreach (WallRun run in plan.Walls.Where(w => w.AlongX == alongX && Mathf.Abs(w.Line - line) < 0.01f && w.Bottom < 0.01f && w.Top > 3.9f).OrderBy(w => w.From))
                {
                    float a = Mathf.Max(from, run.From), b = Mathf.Min(to, run.To);
                    if (b - a < 0.05f) continue;
                    if (!float.IsNaN(start) && a - end > 0.05f) Close();
                    if (float.IsNaN(start)) start = a;
                    end = b;
                }
                Close();
            }
            foreach (DressWall wall in Walls) Look(wall);
        }

        /// <summary>Collects what is in front of a wall and which modules it is made of.</summary>
        private void Look(DressWall wall)
        {
            for (int i = 0; i < Taken.Count; i++) Look(wall, Taken[i], i + 1);
        }

        private static void Look(DressWall wall, DressTaken thing, int number)
        {
            float a = wall.AlongOf(thing.Min), b = wall.AlongOf(thing.Max);
            if (b < wall.From - 0.3f || a > wall.To + 0.3f) return;
            float n = wall.FrontOf(thing.Min), f = wall.FrontOf(thing.Max);
            if (n > f) (n, f) = (f, n);
            if (f < -0.02f || n > 6f) return;
            if (thing.Kind == "Walls")
            {
                // Only the row on this wall, seen from its front.
                if (Vector3.Dot(thing.Forward, wall.Normal) < 0.9f || Mathf.Abs(wall.FrontOf(thing.Origin) + LevelBuilder.WallThickness * 0.5f) > 0.05f) return;
                wall.Modules.Add(new DressWall.Module { Piece = thing.Piece, Middle = wall.AlongOf(thing.Origin), From = a, To = b, Stretch = wall.Right * thing.Right.magnitude });
                return;
            }
            // The storeys of the house on the other side of a corner stand behind this one.
            if (thing.Kind == "Upper" && f < 0.05f) return;
            wall.Blocks.Add(new DressWall.Block { Piece = thing.Piece, Kind = thing.Kind, From = a, To = b, Low = thing.Min.y, High = thing.Max.y, Near = n, Far = f, Thing = number });
        }

        /// <summary>From now on this box is taken, for everybody who asks and before every wall.</summary>
        public void Occupy(string piece, string kind, Vector3 min, Vector3 max)
        {
            var thing = new DressTaken { Piece = piece, Kind = kind, Min = min, Max = max, Origin = (min + max) * 0.5f, Right = Vector3.right, Up = Vector3.up, Forward = Vector3.forward };
            Taken.Add(thing);
            foreach (DressWall wall in Walls) Look(wall, thing, Taken.Count);
        }

        /// <summary>The sides of what stands free in an area, as if they were short walls: a cart may lean on a stall. Wider than the thing itself by this much at both ends.</summary>
        public IEnumerable<DressWall> Sides(Zone zone, float wider)
        {
            foreach (DressTaken thing in Taken.Where(t => t.Fixed && t.Max.y > 0.9f && t.Min.y < 0.3f && zone.Contains(t.Origin.x, t.Origin.z)).ToList())
            foreach (bool alongX in new[] { true, false })
            foreach (int facing in new[] { 1, -1 })
            {
                float line = alongX ? facing > 0 ? thing.Max.z : thing.Min.z : facing > 0 ? thing.Max.x : thing.Min.x, from = alongX ? thing.Min.x : thing.Min.z, to = alongX ? thing.Max.x : thing.Max.z;
                if (to - from < 0.7f) continue;
                var side = new DressWall { Zone = zone, AlongX = alongX, Line = line - facing * LevelBuilder.WallThickness * 0.5f, Facing = facing, From = from - wider, To = to + wider };
                Look(side);
                yield return side;
            }
        }

        /// <summary>
        /// The rescue coach comes in through a gate that is laid over the finished level: two pieces of the wall there disappear when a
        /// match starts, with what the kit has hung on them. The dressing is one mesh, so it stays off that stretch from the beginning.
        /// </summary>
        /// <param name="line">The middle of the wall in z.</param>
        public void Gate(float west, float east, float line)
        {
            // The same rule as the gate itself has: it comes only where exactly two pieces make room.
            if (Taken.Count(t => t.Kind == "Walls" && t.Origin.x >= west && t.Origin.x <= east && t.Origin.z >= line - 0.8f && t.Origin.z <= line + 0.3f) != 2) return;
            foreach (DressWall wall in Walls)
                if (wall.AlongX && Mathf.Abs(wall.Line - line) < 0.3f && wall.To > west && wall.From < east)
                    wall.Blocks.Add(new DressWall.Block { Piece = "Gate", Kind = "Gate", From = west - 0.3f, To = east + 0.3f, Low = 0f, High = 9f, Near = 0f, Far = 1.2f });
        }

        public Zone ZoneAt(Vector3 spot) => Zones.FirstOrDefault(zone => zone.Contains(spot.x, spot.z));

        /// <summary>Does a box on the ground come closer to a place that somebody needs than that place allows?</summary>
        public bool Bars(Vector3 min, Vector3 max)
        {
            foreach ((Vector3 at, float far) in Keep.Concat(Ways))
            {
                float x = Mathf.Max(0f, Mathf.Max(min.x - at.x, at.x - max.x)), z = Mathf.Max(0f, Mathf.Max(min.z - at.z, at.z - max.z));
                if (x * x + z * z < far * far) return true;
            }
            return false;
        }

        public bool Kept(Vector3 spot, float reach)
        {
            foreach ((Vector3 at, float far) in Keep)
            {
                float x = at.x - spot.x, z = at.z - spot.z;
                if (x * x + z * z < (far + reach) * (far + reach)) return true;
            }
            return false;
        }

        /// <summary>Does this box touch anything that is there? Floors, walls and roofs do not count.</summary>
        public bool Hits(Vector3 min, Vector3 max, Func<DressTaken, bool> counts = null)
        {
            foreach (DressTaken thing in Taken)
                if (thing.Min.x < max.x && thing.Max.x > min.x && thing.Min.y < max.y && thing.Max.y > min.y && thing.Min.z < max.z && thing.Max.z > min.z && (counts == null || counts(thing))) return true;
            return false;
        }

        /// <summary>The same number for the same words on every machine and in every version.</summary>
        internal static int Seed(string words)
        {
            uint hash = 2166136261;
            foreach (char letter in words) hash = (hash ^ letter) * 16777619;
            return (int)(hash & 0x7fffffff);
        }
    }

    /// <summary>The dice of one part in one area.</summary>
    internal sealed class DressDice
    {
        private readonly System.Random _random;
        public DressDice(string seed) => _random = new System.Random(DressSite.Seed(seed));
        public float Range(float from, float to) => from + (float)_random.NextDouble() * (to - from);
        public int Whole(int from, int beyond) => _random.Next(from, beyond);
        public bool Chance(float share) => _random.NextDouble() < share;
        public T Pick<T>(IReadOnlyList<T> list) => list[_random.Next(list.Count)];
    }
}
