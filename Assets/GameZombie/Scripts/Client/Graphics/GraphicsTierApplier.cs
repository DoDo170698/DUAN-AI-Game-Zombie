using System;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GameZombie.Client
{
    /// <summary>In the order of the Quality Levels that RenderSetupBuilder creates under the same names.</summary>
    public enum GraphicsTier { Low, Medium, High, Ultra }

    /// <summary>How many of the nearest zombies may use each LOD; everything after them uses the last one.</summary>
    public readonly struct ZombieLodCaps
    {
        private readonly int _lod0, _lod1, _lod2;

        public ZombieLodCaps(int lod0, int lod1, int lod2)
        {
            _lod0 = lod0;
            _lod1 = lod0 + lod1;
            _lod2 = lod0 + lod1 + lod2;
        }

        public byte LodOfRank(int rank) => (byte)(rank < _lod0 ? 0 : rank < _lod1 ? 1 : rank < _lod2 ? 2 : 3);

        /// <summary>A shadow needs the outline only.</summary>
        public int ShadowLod(float distance) => distance < 6f ? 1 : distance < 16f ? 2 : 3;
    }

    /// <summary>The only place that switches Quality Levels. A tier changes how the match looks, never what happens in it.</summary>
    public static class GraphicsTierApplier
    {
        public static string CurrentName => QualitySettings.names[QualitySettings.GetQualityLevel()].ToLowerInvariant();

        /// <summary>Share of the window's width and height that is really rendered; -1 without URP.</summary>
        public static float RenderScale =>
            GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset ? asset.renderScale : -1f;

        /// <summary>07-rendering-plan.md section 3.3; the last level is the best one.</summary>
        private static readonly ZombieLodCaps[] ZombieCaps =
            { new ZombieLodCaps(4, 20, 60), new ZombieLodCaps(8, 30, 60), new ZombieLodCaps(12, 38, 60), new ZombieLodCaps(24, 60, 60) };

        public static ZombieLodCaps ZombieLods => ZombieCaps[Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, ZombieCaps.Length - 1)];

        public static void Apply(GraphicsTier tier)
        {
            int level = Array.IndexOf(QualitySettings.names, tier.ToString());
            if (level < 0) throw new InvalidOperationException("No Quality Level named " + tier + ". Run RenderSetupBuilder.Build.");
            QualitySettings.SetQualityLevel(level, true);
            StreetMirrorFeature.Forget();
            StreetAirFeature.Forget();
            // Every level starts without a limit, for measuring. A person gets no tearing and a menu that does not run the
            // GPU flat out.
            QualitySettings.vSyncCount = s_measured ? 0 : 1;
        }

        /// <summary>
        /// The tier for the first start, before the player has chosen. Measured on a GTX 1660 SUPER with 6 GB, which gets High;
        /// older cards that have more memory but are no faster are named here.
        /// </summary>
        internal static GraphicsTier Suggested(string card, int megabytes)
        {
            // A Mac shares its memory with the graphics, so the size says little. Not measured on one: the plain chips start on Medium, Pro and larger on High.
            if (card.StartsWith("Apple", StringComparison.OrdinalIgnoreCase)) return Regex.IsMatch(card, @"\b(Pro|Max|Ultra)\b") ? GraphicsTier.High : GraphicsTier.Medium;
            // Drivers round the memory down a little. Cards with 6 GB start on High: Ultra keeps 60 frames there in most streets, not in the rain.
            GraphicsTier most = megabytes >= 6500 ? GraphicsTier.Ultra : megabytes >= 3600 ? GraphicsTier.High : megabytes >= 1800 ? GraphicsTier.Medium : GraphicsTier.Low;
            bool shared = Regex.IsMatch(card, @"Intel.*(UHD|HD |Iris)|Radeon(\(TM\))? (Vega|Graphics)|Radeon(\(TM\))? \d+M\b", RegexOptions.IgnoreCase);
            if (shared) return most > GraphicsTier.Low ? GraphicsTier.Medium : GraphicsTier.Low;
            bool slow = Regex.IsMatch(card, @"GTX (9\d0|10[0-6]0|1630|1650)|RX (4\d0|5[0-9]0\b|6[45]00)|RTX [23]050|Arc.*A3|Radeon Pro", RegexOptions.IgnoreCase);
            return slow && most > GraphicsTier.High ? GraphicsTier.High : most;
        }

        private static bool s_measured;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ApplyCommandLine()
        {
            AutomationOptions options;
            try
            {
                options = AutomationOptions.FromCommandLine();
            }
            catch (Exception)
            {
                // The session of the first scene parses the same line, reports the mistake and quits.
                return;
            }
            s_measured = options.Automated;
            if (options.Quality.HasValue) Apply(options.Quality.Value);
            else QualitySettings.vSyncCount = s_measured ? 0 : 1;
        }
    }
}
