using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>What an area is. Walls, height of the houses, ground, clutter and reflections follow from it.</summary>
    internal enum ZoneKind { Plaza, Alley, Cross, Market, Yard, Passage, Room, Hall, Shop, Alcove }

    internal enum LampKind { Wall, Pole, Flood }

    internal sealed class Zone
    {
        public string Name;
        public ZoneKind Kind;
        public float X0, X1, Z0, Z1;
        public Vector3 Center => new Vector3((X0 + X1) * 0.5f, 0f, (Z0 + Z1) * 0.5f);
        public Vector3 Size => new Vector3(X1 - X0, 0f, Z1 - Z0);
        public bool Indoors => Kind == ZoneKind.Room || Kind == ZoneKind.Hall || Kind == ZoneKind.Shop;
        public bool Contains(float x, float z) => x > X0 && x < X1 && z > Z0 && z < Z1;
    }

    /// <summary>A gap in the wall along one line. Lintel is the height where the wall starts again, 0 for a full gap.</summary>
    internal struct Opening
    {
        public bool AlongX;
        public float Line, From, To, Lintel;
        /// <summary>A leaf slides up behind the lintel, which is therefore twice as high.</summary>
        public bool Leaf;
    }

    /// <summary>One wall box as it was built, for the level art. A lintel starts above the ground.</summary>
    internal struct WallRun
    {
        public bool AlongX;
        public float Line, From, To, Bottom, Top;
    }

    internal struct LampSpot
    {
        public string Zone;
        public LampKind Kind;
        /// <summary>On the axis of a wall; the yaw points into the street.</summary>
        public float X, Z, Yaw;
        public bool Live, Shadows;
    }

    /// <summary>
    /// One part of the map. It writes its boxes and lamps into a plan and adds the pictures that are its own. P01, P02 and
    /// P03 are written in the metres of Level_M1, where they lie side by side; a stage moves them with the shift of the plan.
    /// The light of a scene depends on the files of its own pieces only, so everything about a piece stays in its file.
    /// </summary>
    internal interface ILevelPiece
    {
        void Plan(LevelPlan plan);
        /// <summary>Pictures only. Called with the same shift as Plan, after the walls, the ground and the furniture.</summary>
        void Dress(LevelPlan plan);
    }

    /// <summary>A piece that can stand in one of the two places of a stage. Doors go from west to east.</summary>
    internal interface IStagePiece : ILevelPiece
    {
        /// <summary>Shift that puts the piece where its south edge lies on this line of the stage and its middle door on x 0.</summary>
        Vector3 ShiftTo(float south);
        /// <summary>The name over the way into it.</summary>
        string Sign { get; }
        /// <summary>From behind the south door to where the ways to the north doors part.</summary>
        IEnumerable<RouteNode> Enter(LevelPlan plan, int door);
        /// <summary>On to a place before the north door.</summary>
        IEnumerable<RouteNode> Leave(LevelPlan plan, int door);
        /// <summary>The wall behind the switch of a north door, and the way it faces.</summary>
        (Vector3 Back, float Yaw) Switch(LevelPlan plan, int door);
        Vector3 Anchor(LevelPlan plan);
    }

    /// <summary>
    /// Everything a scene is built from: the boxes a match can feel and what the art needs to know about them. Its methods
    /// take places in the metres of the piece that calls them and add Shift.
    /// </summary>
    internal sealed class LevelPlan
    {
        internal struct Box { public string Zone, Name, Material; public Vector3 Center, Size; }
        internal struct Alcove { public string Name; public Vector3 Mouth, Inward; }
        internal struct InnerWall { public string Zone; public bool AlongX; public float Line, From, To, Bottom, Top; }
        internal struct Tube { public string Zone; public Vector3 Back; public float Yaw, Strength; }
        internal struct Thing { public string Zone, Piece; public Vector3 Position; public float Yaw; }

        /// <summary>For messages and for the names of its meshes.</summary>
        public readonly string Scene;
        public readonly List<(ILevelPiece Piece, Vector3 Shift)> Pieces = new List<(ILevelPiece, Vector3)>();
        public Vector3 Shift;
        /// <summary>Where baked light is remembered for things that move.</summary>
        public Bounds Probes;

        public readonly List<Zone> Zones = new List<Zone>();
        public readonly List<Alcove> Alcoves = new List<Alcove>();
        public readonly List<Opening> Openings = new List<Opening>();
        public readonly List<InnerWall> InnerWalls = new List<InnerWall>();
        public readonly List<WallRun> Walls = new List<WallRun>();
        public readonly List<Box> Boxes = new List<Box>();
        public readonly List<LevelFurniture.Item> Furniture = new List<LevelFurniture.Item>();
        public readonly List<(PickupKind Kind, Vector3 Position)> Pickups = new List<(PickupKind, Vector3)>();
        /// <summary>Two places beside the door of a house, where nobody outside can look.</summary>
        public readonly List<(Vector3, Vector3)> HouseSpawns = new List<(Vector3, Vector3)>();
        public readonly List<LampSpot> Lamps = new List<LampSpot>();
        public readonly List<Tube> Tubes = new List<Tube>();
        public readonly List<Thing> Shrines = new List<Thing>(), Things = new List<Thing>();
        public readonly List<(string Name, Vector3 Back, float Yaw)> Switches = new List<(string, Vector3, float)>();
        public readonly List<(Vector3 Spot, float Size)> Blood = new List<(Vector3, float)>();
        public readonly List<Vector3> Litter = new List<Vector3>();
        /// <summary>Something high stands here before a wall; a shop sign behind it would be a waste.</summary>
        public readonly List<(Vector3 Spot, float Reach)> HidesSigns = new List<(Vector3, float)>();

        /// <summary>Zones without shop fronts: the piece hangs its own doors and windows on the walls.</summary>
        public readonly HashSet<string> PlainWalls = new HashSet<string>();

        public LevelPlan(string scene) => Scene = scene;

        public void Add(ILevelPiece piece, Vector3 shift)
        {
            Pieces.Add((piece, shift));
            Shift = shift;
            piece.Plan(this);
            Shift = Vector3.zero;
        }

        public Vector3 At(float x, float z) => At(x, 0f, z);
        public Vector3 At(float x, float y, float z) => new Vector3(x, y, z) + Shift;

        public void Area(string name, ZoneKind kind, float x0, float x1, float z0, float z1) =>
            Zones.Add(new Zone { Name = name, Kind = kind, X0 = x0 + Shift.x, X1 = x1 + Shift.x, Z0 = z0 + Shift.z, Z1 = z1 + Shift.z });

        /// <summary>A blind alley where zombies come from. x and z are the middle of its mouth.</summary>
        public void BlindAlley(float x, float z, Vector3 inward) => Alcoves.Add(new Alcove { Name = "S" + (Alcoves.Count + 1), Mouth = At(x, z), Inward = inward });

        public void DoorAlongX(float z, float from, float to, float lintel = 0f, bool leaf = false) =>
            Openings.Add(new Opening { AlongX = true, Line = z + Shift.z, From = from + Shift.x, To = to + Shift.x, Lintel = lintel, Leaf = leaf });

        public void DoorAlongZ(float x, float from, float to, float lintel = 0f) =>
            Openings.Add(new Opening { Line = x + Shift.x, From = from + Shift.z, To = to + Shift.z, Lintel = lintel });

        /// <summary>A partition inside a house, along x.</summary>
        public void InnerWallAlongX(string zone, float z, float from, float to, float bottom, float top) =>
            InnerWalls.Add(new InnerWall { Zone = zone, AlongX = true, Line = z + Shift.z, From = from + Shift.x, To = to + Shift.x, Bottom = bottom, Top = top });

        public void Solid(string zone, string name, Vector3 center, Vector3 size, string material) =>
            Boxes.Add(new Box { Zone = zone, Name = name, Center = center + Shift, Size = size, Material = material });

        /// <summary>A box on the ground.</summary>
        public void Obstacle(string zone, string name, float x, float z, float sizeX, float sizeZ, float height, string material = "M_Stall") =>
            Solid(zone, name, new Vector3(x, height * 0.5f, z), new Vector3(sizeX, height, sizeZ), material);

        public void Furnish(IEnumerable<LevelFurniture.Item> items) => Furniture.AddRange(items.Select(item => item.Moved(Shift)));

        /// <summary>A bulb that somebody left on over a doorway, so that the dark between two street lamps keeps its shape. Back is on the wall.</summary>
        public void Porch(Transform parent, float x, float z, float yaw, float strength = 2.6f)
        {
            Vector3 front = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            EnvLevelArt.Place(parent, "Lamp_Bulb", At(x, 3.15f, z) + front * 0.55f, yaw);
            EnvLevelArt.Light(parent, "Porch", LightType.Point, At(x, 2.45f, z) + front * 0.95f, Vector3.down, EnvLevelArt.Warm, strength, 7.5f);
        }

        public void Pickup(PickupKind kind, float x, float z, float y = 0f) => Pickups.Add((kind, At(x, y, z)));

        public void HouseSpawn(float x1, float z1, float x2, float z2) => HouseSpawns.Add((At(x1, z1), At(x2, z2)));

        public void Lamp(string zone, LampKind kind, float x, float z, float yaw, bool live = false, bool shadows = false) =>
            Lamps.Add(new LampSpot { Zone = zone, Kind = kind, X = x + Shift.x, Z = z + Shift.z, Yaw = yaw, Live = live, Shadows = shadows });

        public void TubeLamp(string zone, float x, float y, float z, float yaw, float strength) => Tubes.Add(new Tube { Zone = zone, Back = At(x, y, z), Yaw = yaw, Strength = strength });

        public void ShrineLamp(string zone, float x, float z, float yaw) => Shrines.Add(new Thing { Zone = zone, Position = At(x, z), Yaw = yaw });

        /// <summary>A small thing one walks through or around without noticing.</summary>
        public void Put(string zone, string piece, float x, float z, float yaw) => Things.Add(new Thing { Zone = zone, Piece = piece, Position = At(x, z), Yaw = yaw });

        public void Stain(float x, float z, float size) => Blood.Add((At(x, z), size));

        public RouteNode Node(float x, float z, InteractKind interact = InteractKind.None, int target = 0) =>
            new RouteNode { Position = At(x, z), Interact = interact, TargetId = target };

        public Zone ZoneAt(Vector3 spot) => AllZones().FirstOrDefault(zone => zone.Contains(spot.x, spot.z));

        /// <summary>The areas of the pieces, then the blind alleys.</summary>
        public IEnumerable<Zone> AllZones() => Zones.Concat(AlcoveZones());

        public IEnumerable<Zone> AlcoveZones()
        {
            foreach (Alcove alcove in Alcoves)
            {
                Vector3 side = Vector3.Cross(Vector3.up, alcove.Inward) * (LevelBuilder.AlcoveWidth * 0.5f);
                Vector3 a = alcove.Mouth - side, b = alcove.Mouth + side + alcove.Inward * LevelBuilder.AlcoveLength;
                yield return new Zone
                {
                    Name = alcove.Name, Kind = ZoneKind.Alcove, X0 = Mathf.Min(a.x, b.x), X1 = Mathf.Max(a.x, b.x), Z0 = Mathf.Min(a.z, b.z), Z1 = Mathf.Max(a.z, b.z)
                };
            }
        }

        /// <summary>Two areas that share ground would be walled off from each other; the numbers of a piece are wrong then.</summary>
        public void Check()
        {
            Zone[] all = AllZones().ToArray();
            for (int a = 0; a < all.Length; a++)
            {
                for (int b = a + 1; b < all.Length; b++)
                {
                    if (all[a].Name == all[b].Name) throw new InvalidOperationException(Scene + ": two areas are called " + all[a].Name);
                    if (all[a].X0 < all[b].X1 - 0.01f && all[b].X0 < all[a].X1 - 0.01f && all[a].Z0 < all[b].Z1 - 0.01f && all[b].Z0 < all[a].Z1 - 0.01f)
                        throw new InvalidOperationException(Scene + ": the areas " + all[a].Name + " and " + all[b].Name + " overlap.");
                }
            }
        }
    }
}
