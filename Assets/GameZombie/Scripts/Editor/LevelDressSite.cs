using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>The parts of the dressing. Each has its own switch and does not know the others.</summary>
    [Flags]
    internal enum DressPart { None = 0, Overhead = 1, Walls = 2, Ground = 4, Rooms = 8, Far = 16, All = Overhead | Walls | Ground | Rooms | Far }

    /// <summary>How far away a thing is still drawn: 30 m, 60 m, or always.</summary>
    internal enum DressReach { Small, Middle, Always }

    /// <summary>Something that stands or hangs in the scene already: a piece of the kit, or a box that a match can feel.</summary>
    internal struct DressTaken
    {
        /// <summary>Name of the kit piece, and the group it is in: Walls, Upper, Street, Props, Frames, Signs, Cables, Lamps, Solid.</summary>
        public string Piece, Kind;
        public Vector3 Min, Max, Origin, Right, Up, Forward;
        /// <summary>A front with a light behind its window already.</summary>
        public bool Lit, Cold;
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
    }

    /// <summary>What a stage gets: pieces of the kit, and meshes by part, material, reach and cell.</summary>
    internal sealed class DressSheet
    {
        private static readonly float[] CellSizes = { 12f, 24f, 48f };

        public readonly List<DressPiece> Pieces = new List<DressPiece>();
        public readonly Dictionary<(DressPart Part, string Material, DressReach Reach, int X, int Z), DressMesh> Meshes =
            new Dictionary<(DressPart, string, DressReach, int, int), DressMesh>();
        /// <summary>Where water comes out of a wall, and which way it runs.</summary>
        public readonly List<(Vector3 Foot, float Yaw)> Drains = new List<(Vector3, float)>();

        public DressMesh Mesh(DressPart part, string material, Vector3 at, DressReach reach = DressReach.Small)
        {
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
        /// <summary>Water that stands on the ground already.</summary>
        public readonly List<(Vector3 Spot, float Radius)> Pools = new List<(Vector3, float)>();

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
            foreach (DressTaken thing in Taken)
            {
                float a = wall.AlongOf(thing.Min), b = wall.AlongOf(thing.Max);
                if (b < wall.From - 0.3f || a > wall.To + 0.3f) continue;
                float n = wall.FrontOf(thing.Min), f = wall.FrontOf(thing.Max);
                if (n > f) (n, f) = (f, n);
                if (f < -0.02f || n > 6f) continue;
                if (thing.Kind == "Walls")
                {
                    // Only the row on this wall, seen from its front.
                    if (Vector3.Dot(thing.Forward, wall.Normal) < 0.9f || Mathf.Abs(wall.FrontOf(thing.Origin) + LevelBuilder.WallThickness * 0.5f) > 0.05f) continue;
                    wall.Modules.Add(new DressWall.Module { Piece = thing.Piece, Middle = wall.AlongOf(thing.Origin), From = a, To = b, Stretch = wall.Right * thing.Right.magnitude });
                    continue;
                }
                // The storeys of the house on the other side of a corner stand behind this one.
                if (thing.Kind == "Upper" && f < 0.05f) continue;
                wall.Blocks.Add(new DressWall.Block { Piece = thing.Piece, Kind = thing.Kind, From = a, To = b, Low = thing.Min.y, High = thing.Max.y, Near = n, Far = f });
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
