using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>
    /// What nobody planted, and what somebody planted upstairs: ivy on closed walls, pots on balconies and in the cages of windows, crowns of trees behind the garden walls,
    /// grass where the wall meets the ground, ferns where water runs. The small things are melted into one mesh for each cell.
    /// </summary>
    internal static partial class LevelDressWalls
    {
        /// <summary>This part of the purse waits for the end.</summary>
        private const float Wild = 0.14f;

        private static bool Outside(Zone zone) => zone != null && zone.Kind != ZoneKind.Room && zone.Kind != ZoneKind.Hall && zone.Kind != ZoneKind.Shop;

        internal static void Growth(DressSite site, string stage, DressSheet sheet)
        {
            if (HqStock.Empty) return;
            // Each may take what the one before has left, but not all of it.
            site.Purse.Floor = Mathf.RoundToInt(site.Purse.Left * 0.68f);
            Crowns(site, stage, sheet);
            site.Purse.Floor = Mathf.RoundToInt(site.Purse.Left * 0.6f);
            Upstairs(site, stage, sheet);
            site.Purse.Floor = Mathf.Max(0, site.Purse.Left - 26000);
            Weeds(site, stage, sheet);
            site.Purse.Floor = 0;
            Rats(site, stage, sheet);
            Earth(site, sheet);
        }

        // ---- Pots ----

        /// <summary>A plant that stands on this spot with its stem, in the pot that it has or in one of clay. False if there is none, or the purse is empty.</summary>
        private static bool Potted(DressSite site, DressSheet sheet, DressDice dice, string family, Vector3 foot, float tall, float wide, int most)
        {
            HqThing[] kinds = HqStock.Kinds(HqStock.Prefix + family).Where(k => k.Size.y > 0.12f).ToArray();
            if (kinds.Length == 0) return false;
            HqThing plant = dice.Pick(kinds), pot = HqSwap.Bare(plant.Name) ? HqStock.Kinds("Hq_PlanterPotClay").FirstOrDefault() : null;
            if (pot == null && HqSwap.Bare(plant.Name)) return false;
            float across = Mathf.Max(plant.Size.x, plant.Size.z), scale = Mathf.Min(1.15f, Mathf.Min((tall - (pot != null ? 0.18f : 0f)) / plant.Size.y, wide / across));
            if (scale < 0.35f) return false;
            float round = pot == null ? 1f : Mathf.Clamp(across * scale * 0.5f / pot.Size.x, 0.7f, 1.5f);
            // Upstairs one sees no more of it than its rim.
            int clay = foot.y > 2.2f ? 100 : 400;
            if (!site.Purse.Take(plant.Triangles[plant.Skip(most)] + (pot == null ? 0 : pot.Triangles[pot.Skip(clay)]))) return false;
            if (pot != null)
            {
                sheet.Pieces.Add(HqSwap.Rooted(pot, foot, dice.Range(0f, 360f), Vector3.one * round, clay));
                foot += Vector3.up * (HqSwap.Soil(pot) * round);
            }
            sheet.Pieces.Add(HqSwap.Rooted(plant, foot, dice.Range(0f, 360f), Vector3.one * scale, most));
            return true;
        }

        /// <summary>The pots of clay are hollow. Those that one may look into from above get earth, as far as they are not things that come and go with a match.</summary>
        private static void Earth(DressSite site, DressSheet sheet)
        {
            (string look, Vector2 spot, float reach) = HqStock.Earth();
            if (look.Length == 0) return;
            var patch = new Rect(spot.x - reach, spot.y - reach, reach * 2f, reach * 2f);
            foreach (DressPiece pot in sheet.Pieces.Concat(sheet.Swaps.Where(swap => !site.Old[swap.Index].Rogue).SelectMany(swap => swap.Parts)).Where(p => p.Piece == "Hq_PlanterPotClay" && p.Position.y < 2.2f))
            {
                HqThing thing = HqStock.Get(pot.Piece);
                Vector3 middle = Vector3.Scale(new Vector3((thing.Min.x + thing.Max.x) * 0.5f, HqSwap.Soil(thing), (thing.Min.z + thing.Max.z) * 0.5f), pot.Scale);
                sheet.Mesh(DressPart.Hq, look, pot.Position, DressReach.Wide).Disc(new DressFrame(pot.Position + pot.Turn(middle), pot.Yaw), thing.Size.x * 0.42f * pot.Scale.x, 8, patch);
            }
        }

        // ---- On the walls ----

        /// <summary>Ivy on a wall without doors. Its stems come out of a low bed that nothing hides; things may stand beside that, but nobody glues a paper on the leaves.</summary>
        private static void Climb(DressSite site, DressWall wall, DressSheet sheet, DressDice dice, float chance)
        {
            HqThing[] kinds = HqStock.Kinds("Hq_Ivy").Where(k => k.Size.z < 0.9f && k.Size.y > 1.5f).ToArray();
            if (kinds.Length == 0 || !dice.Chance(chance)) return;
            const float soil = 0.13f, thick = 0.05f, deep = 0.24f;
            for (float at = wall.From + dice.Range(0.2f, 1.5f); at < wall.To - 1.3f; at += 0.6f)
            {
                HqThing thing = dice.Pick(kinds);
                float scale = Mathf.Min((3.9f - soil) / thing.Max.y, Mathf.Min(wall.To - 0.05f - at, dice.Range(2.2f, 4.2f)) / thing.Size.x);
                if (scale < 0.6f) continue;
                // It may be drawn out a little to come higher up.
                float wide = thing.Size.x * scale, middle = at + wide * 0.5f, front = Mathf.Max(0f, wall.Face(middle)), tall = scale * Mathf.Clamp((dice.Range(3.2f, 3.9f) - soil) / (thing.Max.y * scale), 1f, 1.3f);
                var piece = new DressPiece { Part = DressPart.Hq, Piece = thing.Name, Yaw = wall.Yaw, Scale = new Vector3(scale * (dice.Chance(0.5f) ? 1f : -1f), tall, Mathf.Min(scale, 0.2f / thing.Size.z)), Skip = thing.Skip(850) };
                // The roots of the model reach below its origin: that is where the earth is.
                piece.Position = Onto(wall, piece, thing, middle, soil + thing.Min.y * tall, front - 0.01f);
                float a = float.PositiveInfinity, b = float.NegativeInfinity;
                foreach (Vector3 point in HqStock.Shape(thing.Name, 0).Points)
                    if (point.y < 0.02f) (a, b) = (Mathf.Min(a, wall.AlongOf(piece.Position + piece.Turn(Vector3.Scale(point, piece.Scale)))), Mathf.Max(b, wall.AlongOf(piece.Position + piece.Turn(Vector3.Scale(point, piece.Scale)))));
                (a, b) = (Mathf.Max(wall.From + 0.02f, a - 0.12f), Mathf.Min(wall.To - 0.02f, b + 0.12f));
                if (a > b || wall.Opens(at, at + wide) || !wall.Free(at, at + wide, 0.5f, 3.9f, 0.22f) || !wall.Free(a, b, 0f, 1.4f, 0.4f) || wall.Relief(a, b, 0f, 0.3f, out _) > 0.15f || site.Kept(wall.At(middle, 0f, 0.2f), wide * 0.5f) || !site.Purse.Take(thing.Triangles[thing.Skip(850)])) continue;
                sheet.Pieces.Add(piece);
                DressFrame f = wall.Frame((a + b) * 0.5f, 0f, front);
                DressMesh mesh = sheet.Mesh(DressPart.Hq, Stuff, f.At(0f, 0f, 0f), DressReach.Middle);
                float w = (b - a) * 0.5f;
                string skin = dice.Pick(new[] { "concrete", "meat", "ash" });
                mesh.Box(f, 0f, 0f, deep, w * 2f, soil + 0.03f, thick, skin, "concrete");
                foreach (int k in new[] { -1, 1 }) mesh.Box(f, k * (w - thick * 0.5f), 0f, (deep - thick * 0.5f) * 0.5f, thick, soil + 0.03f, deep - thick * 0.5f, skin, "concrete");
                mesh.Quad(f.At(-w + thick, soil, 0f), f.At(-w + thick, soil, deep), f.At(w - thick, soil, deep), f.At(w - thick, soil, 0f), mesh.Cell("wood_dark", 0.44f, 0.24f));
                site.Beds.Add((wall, a + 0.1f, b - 0.1f, front + 0.12f, soil));
                wall.Blocks.Add(new DressWall.Block { Piece = "Dress ivy", Kind = "Dress", From = at, To = at + wide, Low = 1.4f, High = 3.95f, Near = 0f, Far = 0.22f });
                wall.Blocks.Add(new DressWall.Block { Piece = "Dress bed", Kind = "Dress", From = a, To = b, Low = 0f, High = 1.4f, Near = 0f, Far = front + deep + thick });
                return;
            }
        }

        // ---- Upstairs ----

        /// <summary>The balconies and window cages that one sees from the street, on the first storey.</summary>
        private static void Upstairs(DressSite site, string stage, DressSheet sheet)
        {
            foreach (DressTaken house in site.Taken.Where(t => t.Kind == "Upper" && (t.Piece == "Upper_Balcony_4m" || t.Piece == "Upper_Window_4m") && t.Origin.y < 4.6f))
            {
                Vector3 front = house.Forward.normalized, look = house.Origin + front * 1.7f;
                Zone zone = site.ZoneAt(new Vector3(look.x, 0f, look.z));
                if (!Outside(zone)) continue;
                var dice = new DressDice($"{stage} upstairs {Mathf.RoundToInt(house.Origin.x * 10f)} {Mathf.RoundToInt(house.Origin.z * 10f)}");
                Trade trade = TradeOf(site, zone);
                bool balcony = house.Piece == "Upper_Balcony_4m";
                if (!dice.Chance((trade == Trade.Home || trade == Trade.Yard ? 0.8f : 0.5f) * (balcony ? 1f : 0.4f))) continue;
                Vector3 On(float x, float y, float z) => house.Origin + house.Right * x + house.Up * y + house.Forward * z;
                if (balcony)
                {
                    // The left part of the slab is free of washing.
                    for (float x = dice.Range(0.35f, 0.6f); x < 1.7f; x += dice.Range(0.42f, 0.8f))
                        Potted(site, sheet, dice, dice.Pick(new[] { "PottedPlant02", "SnakePlant", "Fern02", "PottedPlant01", "PachiraAquatica01", "AnthuriumBotany01", "PeriwinklePlant" }), On(x, 0.13f, dice.Range(0.62f, 0.78f)), dice.Range(0.6f, 1.35f), 0.62f, 520);
                }
                else
                    for (float x = dice.Range(-1.45f, -1.2f); x < -0.2f; x += dice.Range(0.3f, 0.6f))
                        Potted(site, sheet, dice, dice.Pick(new[] { "PottedPlant04", "PeriwinklePlant", "HousePlant", "CalatheaOrbifolia01", "AnthuriumBotany01" }), On(x, 0.692f, 0.47f), dice.Range(0.35f, 0.6f), 0.36f, 380);
            }
        }

        // ---- Behind the garden walls ----

        /// <summary>Where there is no house behind a wall, a tree looks over it.</summary>
        private static void Crowns(DressSite site, string stage, DressSheet sheet)
        {
            string[] trees = { "TreeSmall02", "BananaPlant", "IslandTree02", "Bamboo", "FanPalm" };
            if (!trees.Any(name => HqStock.Has(HqStock.Prefix + name))) return;
            var stand = new List<Vector3>();
            foreach (DressWall wall in site.Walls.Where(w => Outside(w.Zone)))
            {
                var dice = new DressDice($"{stage} crowns {wall.Zone.Name} {wall.AlongX} {wall.Facing} {Mathf.RoundToInt(wall.From * 10f)}");
                for (float at = wall.From + dice.Range(0.3f, 2.5f); at < wall.To; at += dice.Range(1.5f, 3.5f))
                {
                    HqThing[] kinds = HqStock.Kinds(HqStock.Prefix + dice.Pick(trees));
                    if (kinds.Length == 0) continue;
                    HqThing tree = dice.Pick(kinds);
                    float top = dice.Range(5.1f, 6.4f), scale = Mathf.Clamp(dice.Range(3.4f, 4.6f) / tree.Size.y, 0.75f, 1.9f), reach = Mathf.Max(tree.Size.x, tree.Size.z) * scale * 0.5f, back = Mathf.Min(reach * 0.72f, 1.7f) + 0.2f;
                    Vector3 spot = wall.At(at, 0f, -LevelBuilder.WallThickness - back);
                    // Not in somebody's house, not in the next street, not through a roof, and not two in one place.
                    if (wall.Gate(at) || wall.TopAt(at - 1f) > 4.1f || wall.TopAt(at + 1f) > 4.1f || stand.Any(s => (s - spot).sqrMagnitude < 9f)) continue;
                    bool free = true;
                    for (int i = 0; i < 9 && free; i++) free = site.ZoneAt(spot + new Vector3(i % 3 - 1f, 0f, i / 3 - 1f) * 0.8f) == null;
                    var half = new Vector3(reach * 0.75f, 0f, reach * 0.75f);
                    // No leaves come through the walls of the karaoke house. A stem is not always in the middle of its crown.
                    float leaves = reach * 1.4f;
                    if (!free || site.Zones.Any(z => Singing(z) && spot.x + leaves > z.X0 && spot.x - leaves < z.X1 && spot.z + leaves > z.Z0 && spot.z - leaves < z.Z1) || site.Hits(spot - half + Vector3.up * 4.1f, spot + half + Vector3.up * top, t => t.Kind == "Upper" || t.Kind == "Walls" || t.Kind == "Lamps") || !site.Purse.Take(tree.Triangles[tree.Skip(1200)])) continue;
                    stand.Add(spot);
                    sheet.Pieces.Add(HqSwap.Rooted(tree, spot + Vector3.up * (top - tree.Size.y * scale), dice.Range(0f, 360f), Vector3.one * scale, 1200));
                }
            }
        }

        // ---- On the ground ----

        /// <summary>A small thing melted into the mesh of its cell.</summary>
        private static bool Melt(DressSite site, DressSheet sheet, HqThing thing, Vector3 foot, float yaw, Vector3 scale, int most)
        {
            int level = thing.Skip(most);
            if (!site.Purse.Take(thing.Triangles[level])) return false;
            HqShape shape = HqStock.Shape(thing.Name, level);
            Vector3 stem = Vector3.Scale(HqStock.Stem(thing.Name), scale);
            DressFrame at = new DressFrame(foot, yaw).Moved(-stem.x, -stem.y, -stem.z);
            foreach ((string look, int[] corners) in shape.Parts) sheet.Mesh(DressPart.Hq, look, foot, DressReach.Wide).Add(shape, corners, at, scale);
            return true;
        }

        /// <summary>Grass and weeds at the foot of the walls: thick here, nothing there. Nothing grows where a door opens or something is to be picked up.</summary>
        private static void Weeds(DressSite site, string stage, DressSheet sheet)
        {
            HqThing[] grass = new[] { "GrassMedium01", "GrassMedium02" }.SelectMany(name => HqStock.Kinds(HqStock.Prefix + name)).Where(k => k.Size.y > 0.08f && k.Size.x < 0.6f).ToArray();
            HqThing[] weeds = new[] { "NettlePlant", "WeedPlant02" }.SelectMany(name => HqStock.Kinds(HqStock.Prefix + name)).ToArray(), ferns = HqStock.Kinds("Hq_Fern02"), flat = HqStock.Kinds("Hq_WeedPlant02").Where(k => k.Size.y < 0.09f).ToArray();
            if (grass.Length + weeds.Length + ferns.Length == 0) return;
            foreach (Zone zone in site.Zones.Where(Outside))
            {
                var dice = new DressDice($"{stage} weeds {zone.Name}");
                List<DressWall> walls = site.Walls.Where(w => w.Zone.Name == zone.Name).ToList();
                foreach ((DressWall wall, float from, float to, float front, float soil) in site.Beds.Where(b => b.Wall.Zone.Name == zone.Name))
                    for (float at = from; at < to && grass.Length > 0; at += dice.Range(0.12f, 0.34f))
                    {
                        HqThing blade = dice.Pick(grass);
                        float size = Mathf.Min(0.24f / blade.Size.y, 0.22f / Mathf.Max(blade.Size.x, blade.Size.z)) * dice.Range(0.7f, 1f);
                        Melt(site, sheet, blade, wall.At(at, soil - 0.004f, front + dice.Range(-0.03f, 0.04f)), dice.Range(0f, 360f), Vector3.one * size, 120);
                    }
                // Where many feet go little grows, and a market is swept.
                float wild = zone.Kind == ZoneKind.Alcove ? 0.75f : zone.Kind == ZoneKind.Yard ? 0.6f : zone.Kind == ZoneKind.Market ? 0.2f : zone.Kind == ZoneKind.Cross ? 0.34f : 0.5f;
                foreach (DressWall wall in walls)
                    for (float at = wall.From + 0.08f; at < wall.To - 0.1f;)
                    {
                        if (!dice.Chance(wild))
                        {
                            at += dice.Range(0.8f, 3.2f);
                            continue;
                        }
                        float end = Mathf.Min(at + dice.Range(0.5f, 2.8f), wall.To - 0.06f), thick = dice.Range(0.5f, 1f), tall = dice.Range(0.55f, 1f);
                        for (; at < end; at += dice.Range(0.1f, 0.24f) / thick) Tuft(wall, at, dice.Range(0.03f, 0.13f), tall * dice.Range(0.6f, 1f));
                        at += dice.Range(0.5f, 3f);
                    }
                // Low leaves that the seams of the tar let through.
                if (flat.Length > 0)
                    foreach (DressWall wall in walls)
                        for (float at = wall.From + dice.Range(0.5f, 4f); at < wall.To - 0.3f; at += dice.Range(2.5f, 8f) / wild * 0.5f)
                            for (int i = dice.Whole(1, 5); i > 0; i--)
                            {
                                HqThing leaf = dice.Pick(flat);
                                Vector3 spot = wall.At(at + dice.Range(-0.5f, 0.5f), 0f, dice.Range(0.35f, 1.1f));
                                if (!zone.Contains(spot.x, spot.z) || site.Kept(spot, 0.1f)) continue;
                                Melt(site, sheet, leaf, spot, dice.Range(0f, 360f), Vector3.one * Mathf.Min(1.1f, 0.048f / leaf.Size.y) * dice.Range(0.75f, 1f), 70);
                            }
                // Where a pipe drips it is never dry.
                foreach ((Vector3 foot, float yaw) in sheet.Drains.Where(d => zone.Contains(d.Foot.x, d.Foot.z)).ToList())
                {
                    if (ferns.Length == 0 || !dice.Chance(0.6f) || site.Kept(foot, 0.2f)) continue;
                    DressWall wall = walls.Where(w => Mathf.Abs(Mathf.DeltaAngle(w.Yaw, yaw)) < 1f && Mathf.Abs(w.FrontOf(foot)) < 0.6f && w.AlongOf(foot) > w.From && w.AlongOf(foot) < w.To).FirstOrDefault();
                    if (wall == null) continue;
                    HqThing fern = dice.Pick(ferns);
                    float side = wall.AlongOf(foot) + (dice.Chance(0.5f) ? 0.2f : -0.2f), size = dice.Range(0.24f, 0.4f) / Mathf.Max(fern.Size.x, fern.Size.z);
                    if (side > wall.From + 0.15f && side < wall.To - 0.15f && !wall.Opens(side - 0.15f, side + 0.15f)) Melt(site, sheet, fern, wall.At(side, 0f, Mathf.Max(0f, wall.Relief(side - 0.1f, side + 0.1f, 0f, 0.3f, out _)) + 0.13f), dice.Range(0f, 360f), new Vector3(size, size * 1.15f, size), 180);
                }

                void Tuft(DressWall wall, float at, float front, float tall)
                {
                    if (wall.Opens(at - 0.12f, at + 0.12f) || site.Kept(wall.At(at, 0f, 0.1f), 0.12f)) return;
                    // Between pots and boxes a little, under what is solid nothing.
                    bool taken = false;
                    foreach (DressWall.Block block in wall.Blocks)
                        if (block.From < at + 0.05f && block.To > at - 0.05f && block.Low < 0.12f && block.Near < 0.2f && block.Kind != "Calm")
                        {
                            if (block.Kind != "Dress" || !dice.Chance(0.4f)) return;
                            taken = true;
                        }
                    float relief = Mathf.Max(0f, wall.Relief(at - 0.05f, at + 0.05f, 0f, 0.3f, out _));
                    if (relief > 0.2f) return;
                    bool weed = weeds.Length > 0 && (grass.Length == 0 || dice.Chance(0.3f)), fern = !weed && ferns.Length > 0 && dice.Chance(0.05f);
                    HqThing thing = dice.Pick(weed ? weeds : fern ? ferns : grass);
                    float size = Mathf.Min((fern ? 0.3f : 0.27f) / thing.Size.y, Mathf.Min(1.3f, 0.32f / Mathf.Max(thing.Size.x, thing.Size.z))) * tall;
                    Melt(site, sheet, thing, wall.At(at, -0.004f, relief + (taken ? 0.03f : front)), dice.Range(0f, 360f), new Vector3(size, size * dice.Range(0.85f, 1.15f), size), fern ? 180 : 120);
                }
            }
        }

        /// <summary>One or two by the rubbish of a street. They sit still: in this light nobody sees more of them.</summary>
        private static void Rats(DressSite site, string stage, DressSheet sheet)
        {
            HqThing rat = HqStock.Kinds("Hq_StreetRat").FirstOrDefault();
            if (rat == null) return;
            var dice = new DressDice(stage + " rats");
            int left = 6;
            foreach (DressWall wall in site.Walls.Where(w => Outside(w.Zone)))
            foreach (DressWall.Block heap in wall.Blocks.Where(b => b.Piece == "Dress rubbish" || b.Piece == "Dress boxes" || b.Piece == "Dress cooking").ToList())
            {
                if (left == 0 || !dice.Chance(0.4f) || !site.Purse.Take(rat.Triangles[rat.Skip(700)])) continue;
                float at = dice.Chance(0.5f) ? heap.From - 0.12f : heap.To + 0.12f;
                if (at < wall.From + 0.1f || at > wall.To - 0.1f) continue;
                sheet.Pieces.Add(HqSwap.Rooted(rat, wall.At(at, 0f, dice.Range(0.16f, 0.34f)), dice.Range(0f, 360f), Vector3.one * dice.Range(1.05f, 1.25f), 700));
                left--;
            }
        }
    }
}
