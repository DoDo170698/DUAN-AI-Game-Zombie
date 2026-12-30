using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>
    /// Nobody buys the same red basin as everybody else. For some pages of the library there are others with the same things in other paints; here each thing takes
    /// one of them. What is large chooses for itself, small things that stand together were bought together.
    /// </summary>
    internal static class LevelDressDye
    {
        private const float Large = 0.8f, Together = 0.9f;

        /// <summary>
        /// Pages whose small things are mixed everywhere: pots, basins, slippers. Of the others a whole piece of the town has the same paint, because every further
        /// one is another mesh to draw there.
        /// </summary>
        internal static string[] Mixed = { "HqGreen", "HqHomeC" };

        internal static void Run(DressSite site, string stage, DressSheet sheet)
        {
            if (HqStock.Empty) return;
            for (int i = 0; i < sheet.Pieces.Count; i++) sheet.Pieces[i] = Paint(stage, sheet.Pieces[i]);
            foreach ((int _, List<DressPiece> parts) in sheet.Swaps)
                for (int i = 0; i < parts.Count; i++) parts[i] = Paint(stage, parts[i]);
        }

        private static DressPiece Paint(string stage, DressPiece piece)
        {
            if (!piece.Piece.StartsWith(HqStock.Prefix, StringComparison.Ordinal)) return piece;
            HqThing thing = HqStock.Get(piece.Piece);
            if (thing.Dyes.Length == 0) return piece;
            string group = "", page = HqStock.Shape(piece.Piece, piece.Skip).Parts[0].Look;
            float step = Together;
            if (thing.Size.y * piece.Scale.y > Large) (group, step) = (piece.Piece, 0.2f);
            // The same squares as those of the melted meshes.
            else if (Array.IndexOf(Mixed, page) < 0) (group, step) = (page, DressSheet.Widest);
            var dice = new DressDice($"{stage} paint {group} {Mathf.FloorToInt(piece.Position.x / step)} {Mathf.FloorToInt(piece.Position.z / step)}");
            int pick = dice.Whole(0, thing.Dyes.Length + 1);
            if (pick > 0) piece.Dye = thing.Dyes[pick - 1];
            return piece;
        }
    }
}
