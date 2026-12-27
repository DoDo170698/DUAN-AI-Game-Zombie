using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using GameZombie.Client;
using UnityEditor;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>AC-35: what the licences demand, read from THIRD_PARTY_ASSETS.md and from nowhere else.</summary>
    public static class CreditsBuilder
    {
        public const string Output = BuildPaths.UI + "/Credits.json";
        private const string Ledger = "THIRD_PARTY_ASSETS.md";

        private struct Row { public string Id, Licence, Credit, Evidence; }

        public static void Build()
        {
            // Files of one pack repeat the same line; it is shown once.
            string[] lines = Required().Select(row => row.Credit).Distinct().ToArray();
            string json = JsonUtility.ToJson(new CreditsFile { lines = lines }, true) + "\n";
            if (!File.Exists(Output) || File.ReadAllText(Output) != json)
            {
                File.WriteAllText(Output, json);
                AssetDatabase.ImportAsset(Output);
            }
            Debug.Log("Credits built: " + lines.Length + " lines.");
        }

        /// <summary>Full licence texts next to the game, one folder per source.</summary>
        public static void CopyLicences(string gameFolder)
        {
            string target = Path.Combine(gameFolder, "Licenses");
            if (Directory.Exists(target)) Directory.Delete(target, true);
            foreach (IGrouping<string, Row> source in Required().GroupBy(row => row.Evidence.TrimEnd('/')))
            {
                string[] texts = Directory.Exists(source.Key)
                    ? Directory.GetFiles(source.Key).Where(file => Regex.IsMatch(Path.GetFileName(file), "^(LICENSE|OFL)")).ToArray()
                    : Array.Empty<string>();
                Row withText = source.FirstOrDefault(row => Regex.IsMatch(row.Licence, "MIT|OFL"));
                if (texts.Length == 0 && withText.Id != null) throw new InvalidOperationException(withText.Id + ": no licence text in " + source.Key);
                foreach (string file in texts)
                {
                    string folder = Path.Combine(target, Path.GetFileName(source.Key));
                    Directory.CreateDirectory(folder);
                    File.Copy(file, Path.Combine(folder, Path.GetFileName(file)), true);
                }
            }
        }

        private static List<Row> Required()
        {
            var rows = new List<Row>();
            string[] header = null;
            foreach (string line in File.ReadAllLines(Ledger))
            {
                if (!line.StartsWith("|"))
                {
                    header = null;
                    continue;
                }
                // "\|" is a bar inside a cell.
                string[] parts = Regex.Split(line.Trim(), @"(?<!\\)\|");
                string[] cells = parts.Skip(1).Take(parts.Length - 2).Select(cell => cell.Trim().Replace("\\|", "|")).ToArray();
                if (header == null)
                {
                    header = cells;
                    continue;
                }
                if (!header.Contains("ID") || cells.All(cell => Regex.IsMatch(cell, "^:?-+:?$"))) continue;
                if (cells.Length != header.Length) throw new InvalidDataException(Ledger + ": wrong number of cells in " + cells.FirstOrDefault());
                string Cell(string column) => Array.IndexOf(header, column) is int at && at >= 0
                    ? cells[at] : throw new InvalidDataException(Ledger + " has no column " + column);
                if (Cell("Trạng thái") != "Được dùng" || Cell("Bắt buộc ghi công") != "Có") continue;
                var row = new Row { Id = Cell("ID"), Licence = Cell("Giấy phép"), Credit = Cell("Dòng ghi công"), Evidence = Cell("Bằng chứng") };
                if (row.Credit.Length == 0) throw new InvalidDataException(Ledger + ": " + row.Id + " needs a credit line.");
                rows.Add(row);
            }
            return rows.Count > 0 ? rows : throw new InvalidDataException(Ledger + " has no row that needs a credit.");
        }
    }
}
