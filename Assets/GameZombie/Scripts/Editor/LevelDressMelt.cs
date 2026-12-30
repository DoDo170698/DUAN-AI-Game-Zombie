using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>
    /// A street with a hundred kinds of things in it would ask for a hundred draws in one picture. What costs most triangles, because there are many of it, stays as
    /// copies with their levels of detail, and the card draws all of them at once. Everything else melts: all things of one page of the library are one mesh for each
    /// piece of the town, and the pieces of the town with only a few of them share one. At last the meshes of all parts of the dressing that have the same material,
    /// reach and cell become one.
    /// </summary>
    internal static class LevelDressMelt
    {
        /// <summary>So many triangles may melt in a stage: about 30 bytes for each. What is finer than this keeps its levels of detail in any case.</summary>
        internal static int Most = 130000;
        /// <summary>With the karaoke house in the stage. What melts is drawn from far away and through walls, and that house leaves little to spare for it.</summary>
        internal static int Fewer = 72000;
        private const int Heavy = 2200;
        /// <summary>Of each page the cells with the least in them are one mesh, up to so many triangles. It is drawn from everywhere, but once instead of five times.</summary>
        internal static int Crumbs = 12000;
        /// <summary>What lies on the ground comes first, then the shadows of what stands on it.</summary>
        private static readonly DressPart[] Order = { DressPart.Ground, DressPart.Walls, DressPart.Rooms, DressPart.Overhead, DressPart.Far, DressPart.Hq };

        internal static void Run(DressSite site, string stage, DressSheet sheet)
        {
            if (!HqStock.Empty) Things(site, sheet);
            Join(sheet);
            Sweep(sheet);
        }

        private static bool Library(DressPiece piece) => piece.Piece.StartsWith(HqStock.Prefix, StringComparison.Ordinal);

        private static void Things(DressSite site, DressSheet sheet)
        {
            static bool Soft(DressPiece piece) => piece.Part == DressPart.Hq && Library(piece) && piece.Glow <= 0f && !piece.Casts && piece.HalfDepth <= 0f && !HqStock.Get(piece.Piece).Glass && HqSwap.Cost(piece) <= Heavy;
            // What took the place of an old thing may melt as well if it does not come and go with a match, and is too low for a shadow.
            bool Lies(int index, DressPiece piece) => !site.Old[index].Rogue && HqStock.Get(piece.Piece).Size.y * piece.Scale.y < HqSwap.Low && Soft(piece);
            var all = new Dictionary<string, (int Soft, int Hard)>();
            void Count(DressPiece piece, bool soft)
            {
                if (!Library(piece)) return;
                all.TryGetValue(piece.Piece, out (int Soft, int Hard) had);
                all[piece.Piece] = soft ? (had.Soft + HqSwap.Cost(piece), had.Hard) : (had.Soft, had.Hard + 1);
            }
            foreach (DressPiece piece in sheet.Pieces) Count(piece, Soft(piece));
            foreach ((int index, List<DressPiece> parts) in sheet.Swaps)
                foreach (DressPiece piece in parts) Count(piece, Lies(index, piece));
            Dictionary<string, HashSet<string>> rests = Rests(sheet);
            // First what fruit lies in, then the rarest. A kind of which some copies have to stay as they are is drawn anyhow: it comes last.
            int Turn(string kind) => sheet.Carriers.Contains(kind) && !HqStock.Bears(kind) ? 0 : all[kind].Hard > 0 ? 2 : 1;
            var melts = new HashSet<string>();
            int left = site.Zones.Any(LevelDressWalls.Singing) ? Fewer : Most;
            foreach (string kind in all.Keys.Where(k => all[k].Soft > 0).OrderBy(Turn).ThenBy(k => all[k].Soft).ThenBy(k => k, StringComparer.Ordinal).ToList())
            {
                if (melts.Contains(kind)) continue;
                // A copy vanishes in the distance and a melted thing does not: what it stands on has to come with it.
                var group = new List<string> { kind };
                for (int i = 0; i < group.Count; i++)
                    if (rests.TryGetValue(group[i], out HashSet<string> under))
                        group.AddRange(under.Where(k => !melts.Contains(k) && !group.Contains(k) && !HqStock.Bears(k) && all.TryGetValue(k, out (int Soft, int Hard) cost) && cost.Soft > 0).OrderBy(k => k, StringComparer.Ordinal).ToList());
                int wanted = group.Sum(k => all[k].Soft);
                if (wanted > left) continue;
                left -= wanted;
                melts.UnionWith(group);
            }
            sheet.Pieces.RemoveAll(piece => Library(piece) && melts.Contains(piece.Piece) && Soft(piece) && Melt(sheet, piece));
            foreach ((int index, List<DressPiece> parts) in sheet.Swaps) parts.RemoveAll(piece => melts.Contains(piece.Piece) && Lies(index, piece) && Melt(sheet, piece));
        }

        /// <summary>Which kinds stand on or in which others.</summary>
        private static Dictionary<string, HashSet<string>> Rests(DressSheet sheet)
        {
            var cells = new Dictionary<(int, int), List<(string Kind, Vector3 Min, Vector3 Max)>>();
            var all = new List<(string Kind, Vector3 Min, Vector3 Max)>();
            foreach (DressPiece piece in sheet.Pieces.Concat(sheet.Swaps.SelectMany(swap => swap.Parts)))
            {
                if (!Library(piece)) continue;
                HqThing thing = HqStock.Get(piece.Piece);
                (Vector3 min, Vector3 max) = piece.Corners(thing.Min, thing.Max);
                all.Add((piece.Piece, min, max));
                // Nothing stands on leaves.
                if (HqStock.Boards(piece.Piece).Count == 0 || HqStock.Pot(piece.Piece) > 0f) continue;
                for (int x = Mathf.FloorToInt(min.x); x <= Mathf.FloorToInt(max.x); x++)
                for (int z = Mathf.FloorToInt(min.z); z <= Mathf.FloorToInt(max.z); z++)
                {
                    if (!cells.TryGetValue((x, z), out List<(string, Vector3, Vector3)> cell)) cells[(x, z)] = cell = new List<(string, Vector3, Vector3)>();
                    cell.Add((piece.Piece, min, max));
                }
            }
            var rests = new Dictionary<string, HashSet<string>>();
            foreach ((string kind, Vector3 min, Vector3 max) in all)
            {
                float x = (min.x + max.x) * 0.5f, z = (min.z + max.z) * 0.5f;
                if (min.y < 0.03f || !cells.TryGetValue((Mathf.FloorToInt(x), Mathf.FloorToInt(z)), out List<(string Kind, Vector3 Min, Vector3 Max)> cell)) continue;
                foreach ((string under, Vector3 low, Vector3 high) in cell)
                {
                    if (under == kind || x < low.x || x > high.x || z < low.z || z > high.z || min.y < low.y + 0.05f || min.y > high.y + 0.03f) continue;
                    if (!rests.TryGetValue(kind, out HashSet<string> set)) rests[kind] = set = new HashSet<string>();
                    set.Add(under);
                }
            }
            return rests;
        }

        private static bool Melt(DressSheet sheet, DressPiece piece)
        {
            HqShape shape = HqStock.Shape(piece.Piece, piece.Skip);
            Vector3 scale = piece.Scale;
            bool turned = scale.x * scale.y * scale.z < 0f;
            foreach ((string look, int[] corners) in shape.Parts)
            {
                DressMesh mesh = sheet.Mesh(DressPart.Hq, HqStock.Dyed(look, piece.Dye), piece.Position, DressReach.Wide);
                var placed = new Dictionary<int, int>();
                for (int i = 0; i < corners.Length; i++)
                {
                    // Of a thing that is a mirror image the other side of every triangle is its front.
                    int corner = corners[!turned || i % 3 == 0 ? i : i % 3 == 1 ? i + 1 : i - 1];
                    if (!placed.TryGetValue(corner, out int index))
                    {
                        placed[corner] = index = mesh.Points.Count;
                        Vector3 n = shape.Normals[corner];
                        mesh.Points.Add(piece.Position + piece.Turn(Vector3.Scale(shape.Points[corner], scale)));
                        mesh.Normals.Add(piece.Turn(new Vector3(n.x / scale.x, n.y / scale.y, n.z / scale.z)).normalized);
                        mesh.Uvs.Add(shape.Uvs[corner]);
                    }
                    mesh.Triangles.Add(index);
                }
            }
            sheet.Melted.Add(piece);
            return true;
        }

        private static void Join(DressSheet sheet)
        {
            foreach (var same in sheet.Meshes.Keys.GroupBy(key => (key.Material, key.Reach, key.X, key.Z)).Where(group => group.Count() > 1).ToList())
            {
                var keys = same.OrderBy(key => Array.IndexOf(Order, key.Part)).ToList();
                DressMesh whole = sheet.Meshes[keys[0]];
                foreach (var key in keys.Skip(1))
                {
                    whole.Add(sheet.Meshes[key]);
                    sheet.Meshes.Remove(key);
                }
            }
        }

        /// <summary>The cells of a page with the least in them become one mesh.</summary>
        private static void Sweep(DressSheet sheet)
        {
            foreach (var page in sheet.Meshes.Keys.Where(key => key.Reach == DressReach.Wide).GroupBy(key => key.Material).ToList())
            {
                int left = Crumbs * 3;
                var few = page.OrderBy(key => sheet.Meshes[key].Triangles.Count).ThenBy(key => key.X).ThenBy(key => key.Z).TakeWhile(key => (left -= sheet.Meshes[key].Triangles.Count) >= 0).ToList();
                if (few.Count < 2) continue;
                DressMesh whole = sheet.Mesh(DressPart.Hq, page.Key, Vector3.zero, DressReach.Always);
                foreach (var key in few)
                {
                    whole.Add(sheet.Meshes[key]);
                    sheet.Meshes.Remove(key);
                }
            }
        }
    }
}
