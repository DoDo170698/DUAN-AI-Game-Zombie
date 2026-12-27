using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>AC-36: every art, sound and font file under Assets/ needs a row in the ledger that allows its use. Blocks the build.</summary>
    public static class AssetLedgerAudit
    {
        public const string LedgerFile = "THIRD_PARTY_ASSETS.md";
        private const string RestrictedFolder = BuildPaths.Root + "/Restricted/";

        private static readonly HashSet<string> Extensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".png", ".jpg", ".jpeg", ".tga", ".tif", ".tiff", ".psd", ".bmp", ".gif", ".webp", ".svg", ".dds", ".exr", ".hdr",
            ".fbx", ".obj", ".blend", ".dae", ".glb", ".gltf", ".3ds", ".max", ".ma", ".mb", ".abc", ".usd", ".usdz", ".anim",
            ".wav", ".ogg", ".mp3", ".flac", ".aif", ".aiff", ".m4a", ".ttf", ".otf", ".ttc"
        };

        [MenuItem("GameZombie/Audit Asset Ledger")]
        public static void Run()
        {
            AssetLedger ledger = AssetLedger.Parse(File.ReadAllText(LedgerFile));
            Check(ledger, ProjectFiles(), out List<string> errors, out List<string> warnings);
            if (warnings.Count > 0) Debug.LogWarning("Asset ledger: " + warnings.Count + " rows name files that are not in the project yet.\n" + string.Join("\n", warnings));
            if (errors.Count > 0) throw new InvalidOperationException("Asset ledger: " + errors.Count + " errors.\n" + string.Join("\n", errors));
            Debug.Log("Asset ledger: OK.");
        }

        public static string[] ProjectFiles() =>
            Directory.EnumerateFiles("Assets", "*", SearchOption.AllDirectories).Select(path => path.Replace('\\', '/')).Where(NeedsRow)
                .OrderBy(path => path, StringComparer.Ordinal).ToArray();

        public static bool NeedsRow(string path)
        {
            string name = Path.GetFileName(path);
            return Extensions.Contains(Path.GetExtension(name)) || name.StartsWith("ZA_") && name.EndsWith(".asset");
        }

        public static void Check(AssetLedger ledger, IReadOnlyList<string> files, out List<string> errors, out List<string> warnings)
        {
            errors = new List<string>(ledger.Errors);
            warnings = new List<string>();
            var covered = new HashSet<string>();
            foreach (AssetLedger.Row row in ledger.Rows.Concat(ledger.Own))
            {
                string label = row.Id == "own" ? "Line " + row.Line : row.Id;
                if (row.Ai == "") errors.Add(label + ": the AI cell is empty.");
                foreach (string pattern in row.Files)
                {
                    string[] matches = files.Where(file => AssetLedger.Matches(pattern, file)).ToArray();
                    if (matches.Length == 0) warnings.Add(label + ": " + pattern);
                    foreach (string file in matches)
                    {
                        covered.Add(file);
                        if (row.State != AssetLedger.Used) errors.Add(file + ": " + label + " is '" + row.State + "', not '" + AssetLedger.Used + "'.");
                        if (row.Restricted && !file.StartsWith(RestrictedFolder)) errors.Add(file + ": " + label + " may not be passed on, so it belongs in " + RestrictedFolder);
                    }
                }
            }
            foreach (string file in files)
                if (!covered.Contains(file)) errors.Add(file + ": no row in " + LedgerFile + ".");
        }
    }
}
