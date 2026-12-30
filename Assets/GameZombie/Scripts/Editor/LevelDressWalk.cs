using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>
    /// Does everybody still get through? The ground of a stage in cells of a quarter of a metre, and for every set of things that a match may bring how far each cell is
    /// from the next box. A new box is good only if the widest way between any two places that somebody needs stays as wide as it was without all the new boxes; more than
    /// 3.5 m nobody asks.
    /// </summary>
    internal sealed class DressWalk
    {
        private const float Step = 0.25f, Look = 1.8f, Around = 0.8f;
        /// <summary>Two centimetres of a way are one shade; the last number is 3.5 m.</summary>
        private const int Shades = 181, Enough = 175;

        private readonly float _x, _z;
        private readonly int _wide, _long;
        /// <summary>For every set: metres to the next box, and the widest way from each place to each other one before anything new stood there.</summary>
        private readonly List<float[]> _near = new List<float[]>();
        private readonly List<int[,]> _ways = new List<int[,]>();
        private readonly List<int[]> _places = new List<int[]>();
        private readonly int[] _root, _size, _order, _from = new int[Shades];

        public DressWalk(DressSite site)
        {
            _x = site.Zones.Min(z => z.X0) - 1f;
            _z = site.Zones.Min(z => z.Z0) - 1f;
            _wide = Mathf.CeilToInt((site.Zones.Max(z => z.X1) + 1f - _x) / Step) + 1;
            _long = Mathf.CeilToInt((site.Zones.Max(z => z.Z1) + 1f - _z) / Step) + 1;
            _root = new int[_wide * _long];
            _size = new int[_root.Length];
            _order = new int[_root.Length];
            foreach ((Vector3 spot, float _) in site.Ways.Concat(site.Keep))
                if (spot.y < 2f && site.ZoneAt(spot) != null) _places.Add(Close(spot));
            string[] sets = site.Taken.Where(t => t.Group != null && t.Group.StartsWith("Obstacles", StringComparison.Ordinal)).Select(t => t.Group).Distinct().OrderBy(g => g, StringComparer.Ordinal).ToArray();
            bool jam = site.Taken.Any(t => t.Group == LevelJamBuilder.RootName);
            foreach (string set in sets.Prepend(""))
                foreach (bool stuck in jam ? new[] { false, true } : new[] { false })
                {
                    var near = new float[_wide * _long];
                    for (int i = 0; i < near.Length; i++) near[i] = Look;
                    foreach (WallRun wall in site.Plan.Walls)
                        if (wall.Bottom < 1f)
                        {
                            const float half = LevelBuilder.WallThickness * 0.5f;
                            Mark(near, wall.AlongX ? new Vector3(wall.From, 0f, wall.Line - half) : new Vector3(wall.Line - half, 0f, wall.From), wall.AlongX ? new Vector3(wall.To, 0f, wall.Line + half) : new Vector3(wall.Line + half, 0f, wall.To));
                        }
                    foreach (DressTaken thing in site.Taken)
                        if (thing.Kind == "Solid" && thing.Max.y > 0.3f && thing.Min.y < 1.6f && (thing.Fixed || thing.Group == set || stuck && thing.Group == LevelJamBuilder.RootName)) Mark(near, thing.Min, thing.Max);
                    _near.Add(near);
                    _ways.Add(Ways(near));
                }
        }

        /// <summary>The cells around a place: it may lie beside a stall, and one still gets to it.</summary>
        private int[] Close(Vector3 spot)
        {
            var cells = new List<int>();
            int reach = Mathf.CeilToInt(Around / Step), x = Mathf.RoundToInt((spot.x - _x) / Step), z = Mathf.RoundToInt((spot.z - _z) / Step);
            for (int i = -reach; i <= reach; i++)
            for (int j = -reach; j <= reach; j++)
                if (x + i >= 0 && z + j >= 0 && x + i < _wide && z + j < _long) cells.Add(x + i + (z + j) * _wide);
            return cells.ToArray();
        }

        /// <summary>A box stands here. Is anything nearer to a box now?</summary>
        private bool Mark(float[] near, Vector3 min, Vector3 max)
        {
            bool any = false;
            int x0 = Mathf.Max(0, Mathf.FloorToInt((min.x - Look - _x) / Step)), x1 = Mathf.Min(_wide - 1, Mathf.CeilToInt((max.x + Look - _x) / Step));
            int z0 = Mathf.Max(0, Mathf.FloorToInt((min.z - Look - _z) / Step)), z1 = Mathf.Min(_long - 1, Mathf.CeilToInt((max.z + Look - _z) / Step));
            for (int j = z0; j <= z1; j++)
            for (int i = x0; i <= x1; i++)
            {
                float x = _x + i * Step, z = _z + j * Step, dx = Mathf.Max(0f, Mathf.Max(min.x - x, x - max.x)), dz = Mathf.Max(0f, Mathf.Max(min.z - z, z - max.z)), far = Mathf.Sqrt(dx * dx + dz * dz);
                if (far >= near[i + j * _wide]) continue;
                near[i + j * _wide] = far;
                any = true;
            }
            return any;
        }

        /// <summary>How wide the widest way from each place to each other one is. The ground fills up from its widest spots to its narrowest: where two pieces of it meet, all places of one find the way to all of the other.</summary>
        private int[,] Ways(float[] near)
        {
            static int Shade(float far) => Mathf.Min(Shades - 1, (int)(far * 100f + 0.001f));
            Array.Clear(_from, 0, Shades);
            foreach (float far in near) _from[Shade(far)]++;
            for (int shade = Shades - 1, at = 0; shade >= 0; shade--) (_from[shade], at) = (at, at + _from[shade]);
            for (int i = 0; i < near.Length; i++)
            {
                _order[_from[Shade(near[i])]++] = i;
                _root[i] = -1;
            }
            // Of several ways that come near a place, the widest one counts.
            var homes = new Dictionary<int, List<int>>();
            for (int p = 0; p < _places.Count; p++)
            {
                int best = _places[p][0];
                foreach (int cell in _places[p])
                    if (near[cell] > near[best]) best = cell;
                if (!homes.TryGetValue(best, out List<int> home)) homes[best] = home = new List<int>();
                home.Add(p);
            }
            var ways = new int[_places.Count, _places.Count];
            foreach (int cell in _order)
            {
                int shade = Shade(near[cell]), x = cell % _wide;
                if (shade == 0) break;
                (_root[cell], _size[cell]) = (cell, 1);
                if (homes.TryGetValue(cell, out List<int> here)) Meet(here, here, shade);
                if (x > 0) Join(cell, cell - 1, shade);
                if (x < _wide - 1) Join(cell, cell + 1, shade);
                if (cell >= _wide) Join(cell, cell - _wide, shade);
                if (cell + _wide < near.Length) Join(cell, cell + _wide, shade);
            }
            return ways;

            void Meet(List<int> some, List<int> others, int shade)
            {
                foreach (int a in some)
                foreach (int b in others) ways[a, b] = ways[b, a] = shade;
            }

            void Join(int one, int other, int shade)
            {
                if (_root[other] < 0) return;
                int a = Root(one), b = Root(other);
                if (a == b) return;
                if (_size[a] < _size[b]) (a, b) = (b, a);
                _root[b] = a;
                _size[a] += _size[b];
                if (!homes.TryGetValue(b, out List<int> less)) return;
                homes.Remove(b);
                if (homes.TryGetValue(a, out List<int> more))
                {
                    Meet(more, less, shade);
                    more.AddRange(less);
                }
                else homes[a] = less;
            }
        }

        private int Root(int cell)
        {
            while (_root[cell] != cell) cell = _root[cell] = _root[_root[cell]];
            return cell;
        }

        /// <summary>May a box stand here? If it may, it does from now on.</summary>
        public bool Add(Vector3 min, Vector3 max)
        {
            var with = new List<float[]>();
            for (int set = 0; set < _near.Count; set++)
            {
                var near = (float[])_near[set].Clone();
                with.Add(near);
                if (!Mark(near, min, max)) continue;
                int[,] before = _ways[set], now = Ways(near);
                for (int a = 0; a < _places.Count; a++)
                for (int b = 0; b < a; b++)
                    if (now[a, b] < Mathf.Min(before[a, b], Enough)) return false;
            }
            for (int set = 0; set < _near.Count; set++) _near[set] = with[set];
            return true;
        }
    }
}
