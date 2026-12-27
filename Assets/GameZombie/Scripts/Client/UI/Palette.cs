using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>Colours of 04-ui-spec.md section 2.1 for what is drawn or tinted by code. The same values are in GameZombie.uss.</summary>
    internal static class Palette
    {
        public static readonly Color Ink = new Color32(0x0E, 0x14, 0x18, 0xFF);
        public static readonly Color Scrim = new Color32(14, 20, 24, 224);
        public static readonly Color Surface = new Color32(0x1C, 0x26, 0x2B, 0xFF);
        public static readonly Color SurfaceDark = new Color32(0x16, 0x1E, 0x22, 0xFF);
        public static readonly Color Text = new Color32(0xF4, 0xF1, 0xEA, 0xFF);
        public static readonly Color Text2 = new Color32(0xB9, 0xC2, 0xC4, 0xFF);
        public static readonly Color Line = new Color32(0x8A, 0x95, 0x99, 0xFF);
        public static readonly Color Action = new Color32(0x7C, 0xFF, 0x9B, 0xFF);
        public static readonly Color Warn = new Color32(0xFF, 0xD2, 0x3F, 0xFF);
        public static readonly Color Danger = new Color32(0xFF, 0x3B, 0x30, 0xFF);
        public static readonly Color DangerText = new Color32(0xFF, 0x7A, 0x70, 0xFF);
        public static readonly Color Lamp = new Color32(0xFF, 0xA6, 0x4D, 0xFF);
        // Cards (roguelite-run/04-ui-spec.md section 1.4), in the order of CardRarity.
        private static readonly Color[] Papers = { new Color32(0xD9, 0xCB, 0xA3, 0xFF), new Color32(0xE3, 0xA0, 0x8F, 0xFF), new Color32(0x16, 0x18, 0x1A, 0xFF) };
        private static readonly Color[] CardInks = { new Color32(0x1D, 0x2A, 0x3A, 0xFF), new Color32(0x3A, 0x0F, 0x22, 0xFF), new Color32(0xF2, 0xE6, 0xB8, 0xFF) };

        // Names in front of a subtitle, in the order of Speaker. On the plate of a panel, even over a white wall, each has a contrast of at least 4.5.
        private static readonly Color[] SpeakerNames =
        {
            new Color32(0x9F, 0xD8, 0xFF, 0xFF), new Color32(0xFF, 0xC2, 0xD6, 0xFF), new Color32(0xD9, 0xC6, 0xFF, 0xFF), new Color32(0xFF, 0xCB, 0xA0, 0xFF),
            new Color32(0xA8, 0xEB, 0xDD, 0xFF), new Color32(0xE6, 0xE0, 0x8F, 0xFF), new Color32(0xD8, 0xDD, 0xE0, 0xFF), new Color32(0xC3, 0xE6, 0xB0, 0xFF),
            new Color32(0xFF, 0x9F, 0xC8, 0xFF)
        };

        public static Color Of(Speaker speaker) => SpeakerNames[(int)speaker];
        public static Color CardPaper(CardRarity rarity) => Papers[(int)rarity];
        public static Color CardInk(CardRarity rarity) => CardInks[(int)rarity];
        public static Color Fade(Color color, float alpha) => new Color(color.r, color.g, color.b, color.a * alpha);
    }
}
