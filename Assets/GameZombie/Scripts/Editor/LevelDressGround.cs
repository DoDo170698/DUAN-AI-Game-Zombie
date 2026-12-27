using System.Linq;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>
    /// The skin of the ground: seams of old repairs, dirt along the walls, black water that mirrors the signs, streaks under the drain pipes, worn
    /// paint, covers of the drains, leaves and rubbish where the rain left them. One blended and one cut-out material for all of it.
    /// </summary>
    internal static class LevelDressGround
    {
        private const string Dirt = "DressGround", Paper = "DressPaper";
        // Blended patches are drawn in this order; the few tenths of a millimetre between them only keep it for those that look from above.
        private const float Low = 0.005f, Middle = 0.0056f, High = 0.0062f, Cut = 0.0078f;
        /// <summary>Not more than this share of an area is covered with blended patches: they are shaded twice.</summary>
        private const float Share = 0.42f;

        private static Rect Atlas(float x, float y, float w, float h) => LevelDressWalls.Atlas(x, y, w, h);

        internal static void Run(DressSite site, string stage, DressSheet sheet)
        {
            foreach (Zone zone in site.Zones)
            {
                if (zone.Kind == ZoneKind.Shop) continue;
                var area = new Area(site, zone, sheet, new DressDice($"{stage} ground {zone.Name}"));
                // Inside only the dirt that a broom leaves along the walls.
                if (zone.Kind == ZoneKind.Room || zone.Kind == ZoneKind.Hall) area.Feet();
                else area.Fill();
            }
        }

        private sealed class Area
        {
            private readonly DressSite _site;
            private readonly Zone _zone;
            private readonly DressSheet _sheet;
            private readonly DressDice _dice;
            private readonly float _wide, _long, _along;
            private readonly bool _tar;
            private float _left;

            public Area(DressSite site, Zone zone, DressSheet sheet, DressDice dice)
            {
                (_site, _zone, _sheet, _dice) = (site, zone, sheet, dice);
                (_wide, _long) = (zone.X1 - zone.X0, zone.Z1 - zone.Z0);
                // The way the street runs: patches of a trench and wheels follow it.
                _along = _wide > _long ? 90f : 0f;
                _tar = zone.Kind == ZoneKind.Alley || zone.Kind == ZoneKind.Cross || zone.Kind == ZoneKind.Passage || zone.Kind == ZoneKind.Alcove || zone.Kind == ZoneKind.Plaza;
                _left = _wide * _long * Share;
            }

            public void Fill()
            {
                float area = _wide * _long;
                Feet();
                if (_tar) Repairs(Mathf.RoundToInt(area / 52f));
                if (_zone.Kind == ZoneKind.Cross || _zone.Kind == ZoneKind.Alley && Mathf.Max(_wide, _long) > 14f) Paint();
                Covers();
                Puddles(area);
                Drains();
                for (int i = Mathf.RoundToInt(area / 38f); i > 0; i--)
                    Lay(Anywhere(0.8f), _dice.Range(0.7f, 1.7f), _dice.Range(0.7f, 1.4f), _dice.Range(0f, 360f), _dice.Chance(0.5f) ? Atlas(1024, 512, 512, 512) : Atlas(_dice.Chance(0.5f) ? 1536 : 1792, 512, 256, 256), Middle);
                for (int i = Mathf.RoundToInt(area / 60f); i > 0 && _tar; i--)
                    Lay(Anywhere(1f), _dice.Range(4f, 7f), 0.7f, _along + 90f + _dice.Range(-7f, 7f), Atlas(1024, 1536 + 128 * _dice.Whole(0, 2), 1024, 128), Middle);
                Litter(area);
            }

            private Vector3 Anywhere(float margin) => new Vector3(_dice.Range(_zone.X0 + margin, _zone.X1 - margin), 0f, _dice.Range(_zone.Z0 + margin, _zone.Z1 - margin));

            /// <summary>One patch, moved until it lies inside the area: a wall is thin, and the other side of it is somebody's kitchen.</summary>
            private bool Lay(Vector3 at, float w, float l, float yaw, Rect picture, float height, bool free = false, string look = Dirt)
            {
                float s = Mathf.Abs(Mathf.Sin(yaw * Mathf.Deg2Rad)), c = Mathf.Abs(Mathf.Cos(yaw * Mathf.Deg2Rad)), x = (c * w + s * l) * 0.5f + 0.13f, z = (s * w + c * l) * 0.5f + 0.13f;
                if (x * 2f > _wide || z * 2f > _long || !free && _left < w * l * 0.6f) return false;
                if (!free) _left -= w * l * 0.6f;
                at = new Vector3(Mathf.Clamp(at.x, _zone.X0 + x, _zone.X1 - x), 0f, Mathf.Clamp(at.z, _zone.Z0 + z, _zone.Z1 - z));
                _sheet.Mesh(DressPart.Ground, look, at, DressReach.Middle).Patch(at, w, l, yaw, picture, height);
                return true;
            }

            /// <summary>Dirt along every wall, thick at its foot and gone after half a metre; here and there it is wet.</summary>
            public void Feet()
            {
                foreach (DressWall wall in _site.Walls.Where(w => w.Zone.Name == _zone.Name))
                for (float at = wall.From; at < wall.To - 0.2f;)
                {
                    float length = Mathf.Min(wall.To - at, _dice.Range(2.2f, 4.2f)), depth = _dice.Range(0.55f, 1.05f);
                    bool wet = _dice.Chance(0.2f);
                    float from = _dice.Range(0f, 1f - length / 5f);
                    // The strip begins under the plaster, so no light line stays between the two.
                    Vector3 middle = wall.At(at + length * 0.5f, 0f, depth * 0.5f + 0.02f);
                    _sheet.Mesh(DressPart.Ground, Dirt, middle, DressReach.Middle).Patch(middle, length, depth, wall.Yaw + 180f, Atlas(1024f * from, wet ? 1280 : 1024, 1024f * length / 5f, 256), Low);
                    _left -= length * depth * 0.6f;
                    at += length;
                }
            }

            private void Repairs(int count)
            {
                for (int i = 0; i < count; i++)
                {
                    bool trench = _dice.Chance(0.4f);
                    // A trench for a pipe goes across the street or along it.
                    float w = trench ? _dice.Range(0.8f, 1.1f) : _dice.Range(1.1f, 2.2f), l = trench ? w * _dice.Range(1.9f, 2.5f) : _dice.Range(1f, 2.3f);
                    Lay(Anywhere(1f), w, l, _along + (_dice.Chance(0.5f) ? 90f : 0f) + _dice.Range(-2f, 2f), Atlas(_dice.Chance(0.5f) ? 0 : 512, 512, 512, 512), Low + 0.0003f);
                }
            }

            private void Paint()
            {
                float street = Mathf.Min(_wide, _long), length = Mathf.Max(_wide, _long);
                Vector3 middle = new Vector3((_zone.X0 + _zone.X1) * 0.5f, 0f, (_zone.Z0 + _zone.Z1) * 0.5f);
                Vector3 On(float along, float across) => middle + (_wide > _long ? new Vector3(along, 0f, across) : new Vector3(across, 0f, along));
                Rect Line() => Atlas(1024, 1280 + 128 * _dice.Whole(0, 2), 1024, 128);
                if (_zone.Kind == ZoneKind.Cross)
                {
                    // A crossing, one word that nobody ever minded, and between them the middle of the road in pieces.
                    float zebra = _dice.Range(-0.3f, 0.3f) * length, word = zebra + (_dice.Chance(0.5f) ? 6f : -6f);
                    for (float across = -street * 0.5f + 0.9f; across < street * 0.5f - 0.6f; across += 0.92f)
                        if (_dice.Chance(0.9f)) Lay(On(zebra + _dice.Range(-0.04f, 0.04f), across), 2.7f, 0.42f, _along + 90f, Line(), Middle, true);
                    // To be read by those who walk the way that the match goes: north.
                    Lay(On(word, 0f), Mathf.Min(3.4f, street - 1f), 2.1f, _along + (_wide > _long && _dice.Chance(0.5f) ? 180f : 0f), Atlas(0, 1536, 1024, 512), Middle, true);
                    for (float x = -length * 0.5f + 1f; x < length * 0.5f - 4f; x += _dice.Range(3.4f, 4.6f))
                        if (Mathf.Abs(x + 1.6f - zebra) > 3.2f && Mathf.Abs(x + 1.6f - word) > 2.9f && _dice.Chance(0.7f)) Lay(On(x + 1.6f, 0f), 2.6f, 0.17f, _along + 90f, Line(), Middle, true);
                }
                else
                {
                    float side = _dice.Chance(0.5f) ? 1f : -1f;
                    for (float x = -length * 0.5f + 1.5f; x < length * 0.5f - 4f; x += _dice.Range(3f, 7f)) Lay(On(x + 1.5f, side * (street * 0.5f - 0.95f)), 2.9f, 0.13f, _along + 90f, Line(), Middle, true);
                }
            }

            /// <summary>Slabs over the drain along one side, and round covers in the lane.</summary>
            private void Covers()
            {
                if (_zone.Kind == ZoneKind.Alley || _zone.Kind == ZoneKind.Cross)
                {
                    bool alongX = _wide > _long;
                    int facing = _dice.Chance(0.5f) ? 1 : -1;
                    foreach (DressWall wall in _site.Walls.Where(w => w.Zone.Name == _zone.Name && w.AlongX == alongX && w.Facing == facing && w.Length > 4f))
                    for (float at = wall.From + 1.1f; at < wall.To - 1f; at += 2.01f)
                    {
                        // Some slabs are missing or lie under the tar.
                        if (_dice.Chance(0.12f)) { at += 2.01f * _dice.Whole(0, 3); continue; }
                        Vector3 spot = wall.At(at, 0f, 0.74f);
                        if (_site.Kept(spot, 0.3f)) continue;
                        _sheet.Pieces.Add(new DressPiece { Part = DressPart.Ground, Piece = "Gutter_2m", Position = spot, Yaw = wall.Yaw + (_dice.Chance(0.5f) ? 180f : 0f), Scale = Vector3.one, Reach = DressReach.Small });
                        // Mud on the slabs, thick on the side of the wall; the bars of the grates stay above it.
                        _sheet.Mesh(DressPart.Ground, Dirt, spot, DressReach.Middle).Patch(spot, 1.96f, 0.45f, wall.Yaw + 180f, Atlas(1024f * _dice.Range(0f, 0.6f), _dice.Chance(0.3f) ? 1280 : 1024, 400, 220), 0.0125f);
                    }
                }
                if (_zone.Kind == ZoneKind.Alcove) return;
                for (int i = Mathf.Max(1, Mathf.RoundToInt(_wide * _long / 150f)); i > 0; i--)
                {
                    Vector3 spot = Anywhere(1.4f);
                    if (_site.Kept(spot, 0.6f) || _site.Hits(spot - new Vector3(0.5f, 0f, 0.5f), spot + new Vector3(0.5f, 0.5f, 0.5f), t => t.Kind != "Walls")) continue;
                    _sheet.Pieces.Add(new DressPiece { Part = DressPart.Ground, Piece = "Manhole", Position = spot, Yaw = _dice.Range(0f, 360f), Scale = new Vector3(0.88f, 1f, 0.88f), Reach = DressReach.Small });
                    Lay(spot + new Vector3(0.1f, 0f, 0.1f), 1.7f, 1.5f, _dice.Range(0f, 360f), Atlas(1536, 1792, 512, 256), Low + 0.0002f);
                }
            }

            /// <summary>Water stands where it mirrors something: before the signs and under the lamps. The rest lies anywhere.</summary>
            private void Puddles(float area)
            {
                int wanted = Mathf.Max(1, Mathf.RoundToInt(area / 24f));
                foreach (DressTaken thing in _site.Taken.Where(t => (t.Piece.StartsWith("Sign_") || t.Piece == "Lamp_Street" || t.Piece == "Lamp_Tube" || t.Piece == "Lamp_Bulb") && t.Min.y > 1.8f).ToList())
                {
                    Vector3 middle = (thing.Min + thing.Max) * 0.5f, front = thing.Forward.normalized, spot = new Vector3(middle.x, 0f, middle.z) + front * _dice.Range(1f, 2.6f) + new Vector3(front.z, 0f, -front.x) * _dice.Range(-1.6f, 1.6f);
                    if (!_zone.Contains(spot.x, spot.z) || !_dice.Chance(0.75f)) continue;
                    float size = _dice.Range(1.1f, 2.3f);
                    if (Water(spot, size)) wanted--;
                }
                for (int go = wanted * 3; wanted > 0 && go > 0; go--) if (Water(Anywhere(0.9f), _dice.Range(0.8f, 2.6f))) wanted--;
            }

            /// <summary>The water of the kit: the mirror of the street knows its four shapes, so a sign shows in it on a dry stage as well.</summary>
            private bool Water(Vector3 spot, float size)
            {
                float length = size * _dice.Range(0.55f, 0.95f), yaw = _dice.Range(0f, 360f);
                int shape = _dice.Whole(0, 4);
                // Two pools that touch are one pool: the second is not needed.
                foreach ((Vector3 there, float radius) in _site.Pools)
                    if (new Vector2(there.x - spot.x, there.z - spot.z).magnitude < radius + size * 0.5f + 0.3f) return false;
                _site.Pools.Add((spot, size * 0.5f));
                return Lay(spot, size, length, yaw, new Rect(shape % 2 * 0.5f, shape / 2 * 0.5f, 0.5f, 0.5f), High, false, _zone.Kind == ZoneKind.Market ? EnvMaterials.PuddleFloor : EnvMaterials.Puddle);
            }

            private void Drains()
            {
                foreach ((Vector3 foot, float yaw) in _sheet.Drains.Where(d => _zone.Contains(d.Foot.x, d.Foot.z)))
                {
                    float w = _dice.Range(0.5f, 0.9f), l = _dice.Range(1f, 2.2f);
                    Vector3 front = new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(yaw * Mathf.Deg2Rad));
                    // It begins at the pipe and runs to the middle of the lane, where it ends in a small pool.
                    Vector3 middle = foot + front * (l * 0.5f - 0.08f);
                    _sheet.Mesh(DressPart.Ground, Dirt, middle, DressReach.Middle).Patch(middle, w, l, yaw + 180f, Atlas(1536, 768, 512, 256), High - 0.0003f);
                    if (_dice.Chance(0.6f)) Water(foot + front * l, _dice.Range(0.6f, 1.2f));
                }
            }

            private void Drift(Vector3 spot, float w, float yaw, float height) =>
                _sheet.Mesh(DressPart.Ground, Paper, spot, DressReach.Middle).Patch(spot, w, w * _dice.Range(0.22f, 0.3f), yaw + (_dice.Chance(0.5f) ? 180f : 0f), Atlas(1024, 1440 + 256 * _dice.Whole(0, 2), 1024, 256), height);

            private void Litter(float area)
            {
                foreach (DressWall wall in _site.Walls.Where(w => w.Zone.Name == _zone.Name))
                for (float at = wall.From + _dice.Range(0.2f, 2.5f); at < wall.To - 0.7f; at += _dice.Range(1.7f, 4.4f))
                {
                    // The thick side lies at the wall, the rest was blown out of it.
                    float w = _dice.Range(0.8f, 1.7f), l = _dice.Range(0.5f, 1f);
                    if (at + w * 0.5f > wall.To || at - w * 0.5f < wall.From) continue;
                    Vector3 middle = wall.At(at, 0f, l * 0.5f + 0.09f);
                    _sheet.Mesh(DressPart.Ground, Paper, middle, DressReach.Middle).Patch(middle, w, l, wall.Yaw, Atlas(512 * _dice.Whole(0, 2), 1440, 512, 512), Cut);
                }
                // What the rain took along lies in long drifts, most of them over the gutter.
                foreach (DressWall wall in _site.Walls.Where(w => w.Zone.Name == _zone.Name))
                for (float at = wall.From + _dice.Range(0.3f, 5f); at < wall.To - 1.6f; at += _dice.Range(4f, 10f))
                {
                    float w = Mathf.Min(_dice.Range(1.5f, 3.2f), wall.To - at - 0.1f);
                    Drift(wall.At(at + w * 0.5f, 0f, _dice.Range(0.6f, 0.95f)), w, wall.Yaw + _dice.Range(-3f, 3f), 0.0225f);
                }
                for (int i = Mathf.RoundToInt(area / 85f); i > 0 && Mathf.Min(_wide, _long) > 3f; i--) Drift(Anywhere(1.4f), _dice.Range(1.2f, 2.2f), _along + 90f + _dice.Range(-14f, 14f), Cut);
            }
        }
    }
}
