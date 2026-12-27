using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>What one sees over the heads: rooms behind the upper windows where somebody left the light on, aerials and dishes on the roofs.</summary>
    internal static class LevelDressFar
    {
        /// <summary>The panes of the fronts, in metres of the piece: left, foot, width, height, depth.</summary>
        private static readonly Dictionary<string, float[][]> Panes = new Dictionary<string, float[][]>
        {
            ["Upper_Window_4m"] = new[] { new[] { 0.35f, 0.9f, 1.1f, 1.5f, 0.06f }, new[] { -1.45f, 0.9f, 1.1f, 1.5f, 0.06f } },
            ["Upper_Balcony_4m"] = new[] { new[] { -0.2f, 0.15f, 1.4f, 2.3f, 0.09f }, new[] { -1.6f, 1f, 0.9f, 1.3f, 0.06f } },
            ["Facade_House_4m"] = new[] { new[] { -1.45f, 1f, 1.2f, 1.3f, 0.06f } }
        };

        /// <summary>The rooms in the picture under a bulb and under a tube, without anybody in them.</summary>
        private static readonly int[] Warm = { 0, 1, 5, 8, 10, 11, 15 }, Cold = { 2, 7, 9, 12 };

        internal static void Run(DressSite site, string stage, DressSheet sheet)
        {
            var dice = new DressDice(stage + " far");
            foreach (DressTaken front in site.Taken.Where(t => Panes.ContainsKey(t.Piece)))
            {
                // Most people are gone. Where one window is lit, the other of the same flat often is too.
                bool home = dice.Chance(front.Piece == "Facade_House_4m" ? 0.22f : 0.3f);
                int room = dice.Whole(0, 16);
                // The kit has lit some panes itself, in one flat colour: a room of the same light goes there, so the baked glow around it stays true.
                int[] same = front.Cold ? Cold : Warm;
                if (front.Lit) room = same[room % same.Length];
                foreach (float[] pane in Panes[front.Piece])
                {
                    if (!front.Lit && (!home || !dice.Chance(0.62f))) continue;
                    Vector3 At(float x, float y) => front.Origin + front.Right * x + front.Up * y + front.Forward * (pane[4] + 0.008f);
                    float left = pane[0], right = pane[0] + pane[2], low = pane[1], top = pane[1] + pane[3];
                    int cell = dice.Chance(0.7f) ? room : dice.Whole(0, 16);
                    if (front.Lit && cell != room) cell = same[cell % same.Length];
                    var uv = new Rect(cell % 4 * 0.25f + 0.004f, 0.75f - cell / 4 * 0.25f + 0.004f, 0.242f, 0.242f);
                    // The front looks along Forward: seen from there the left of the piece is on the right.
                    sheet.Mesh(DressPart.Far, "DressWindow", front.Origin, DressReach.Always).Quad(At(right, low), At(right, top), At(left, top), At(left, low), uv);
                }
            }
            foreach (DressTaken roof in site.Taken.Where(t => t.Piece == "Upper_Parapet_4m"))
            {
                if (!dice.Chance(0.42f)) continue;
                Vector3 foot = roof.Origin + roof.Right * dice.Range(-1.6f, 1.6f) - roof.Forward.normalized * dice.Range(0.2f, 0.9f);
                foot.y = roof.Min.y + 0.4f;
                DressMesh mesh = sheet.Mesh(DressPart.Far, "Swatch", foot, DressReach.Always);
                var f = new DressFrame(foot, dice.Range(0f, 360f));
                if (dice.Chance(0.6f)) Aerial(mesh, f, dice);
                else Dish(mesh, f, dice);
            }
        }

        private static void Aerial(DressMesh mesh, DressFrame f, DressDice dice)
        {
            float high = dice.Range(2.2f, 4.2f), lean = dice.Range(-4f, 4f);
            f = f.Turned(0f, lean, dice.Range(-4f, 4f));
            mesh.Bar(f.At(0f, 0f, 0f), f.At(0f, high, 0f), 0.022f, 4, "metal_iron");
            for (int k = dice.Whole(1, 3); k > 0; k--)
            {
                float y = high - 0.1f - (k - 1) * 0.55f;
                mesh.Bar(f.At(0f, y, -0.7f), f.At(0f, y, 0.75f), 0.012f, 3, "metal_iron");
                for (int i = 0; i < 7; i++)
                {
                    float w = 0.42f - i * 0.035f;
                    mesh.Bar(f.At(-w, y, -0.65f + i * 0.21f), f.At(w, y, -0.65f + i * 0.21f), 0.008f, 3, "metal_iron");
                }
            }
            // Two stays.
            foreach (int side in new[] { -1, 1 }) mesh.Bar(f.At(0f, high * 0.7f, 0f), f.At(side * 1.1f, 0f, 0.3f), 0.005f, 3, "cable");
        }

        private static void Dish(DressMesh mesh, DressFrame f, DressDice dice)
        {
            mesh.Bar(f.At(0f, 0f, 0f), f.At(0f, 1.1f, 0f), 0.03f, 5, "metal_iron");
            DressFrame bowl = f.Moved(0f, 1.15f, 0.05f).Turned(0f, dice.Range(38f, 55f));
            mesh.Lathe(bowl, 12, "ash", 0.03f, 0f, 0.22f, 0.035f, 0.42f, 0.13f, 0.41f, 0.135f, 0.21f, 0.05f, 0.02f, 0.02f);
            mesh.Bar(bowl.At(0f, 0.02f, 0f), bowl.At(0f, 0.42f, 0f), 0.012f, 3, "metal_iron");
        }
    }
}
