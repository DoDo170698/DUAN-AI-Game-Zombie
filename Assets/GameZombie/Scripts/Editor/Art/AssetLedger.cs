using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace GameZombie.Editor
{
    /// <summary>THIRD_PARTY_ASSETS.md as data: one table of third-party assets, one of files made by this project.</summary>
    public sealed class AssetLedger
    {
        public sealed class Row
        {
            public int Line;
            public string Id, State, Ai;
            public bool Restricted;
            public string[] Files;
        }

        private static readonly string[] Needed =
            { "ID", "Tên", "Tác giả", "Giấy phép", "Bắt buộc ghi công", "Cấm phát lại tệp gốc", "Dòng ghi công", "Tệp trong dự án", "AI", "Trạng thái" };
        public static readonly string[] States = { "Chờ duyệt", Used, Trial, "Đã gỡ" };
        public const string Used = "Được dùng", Trial = "Chỉ thử nghiệm";
        private const string OwnPath = "Đường dẫn", OwnMaker = "Script hoặc người tạo";

        public readonly List<Row> Rows = new List<Row>();
        /// <summary>Path or pattern of a file made by this project, and whether its AI cell is filled.</summary>
        public readonly List<Row> Own = new List<Row>();
        public readonly List<string> Errors = new List<string>();

        public static AssetLedger Parse(string text)
        {
            var ledger = new AssetLedger();
            string[] header = null;
            bool third = false, own = false;
            int seenThird = 0, seenOwn = 0;
            string[] lines = text.Replace("\r\n", "\n").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                if (!lines[i].TrimStart().StartsWith("|"))
                {
                    header = null;
                    continue;
                }
                string[] cells = Cells(lines[i]);
                if (header == null)
                {
                    header = cells ?? Array.Empty<string>();
                    third = header.Contains("ID");
                    own = !third && header.Contains(OwnPath);
                    if (third) seenThird++;
                    if (own) seenOwn++;
                    foreach (string column in third ? Needed : own ? new[] { OwnPath, OwnMaker, "AI" } : Array.Empty<string>())
                        if (!header.Contains(column)) ledger.Errors.Add($"Line {i + 1}: column '{column}' is missing.");
                    if (!third && !own) ledger.Errors.Add($"Line {i + 1}: unknown table.");
                    if (header.Distinct().Count() != header.Length) ledger.Errors.Add($"Line {i + 1}: two columns share a name.");
                    continue;
                }
                if (cells == null || cells.Length != header.Length)
                {
                    ledger.Errors.Add($"Line {i + 1}: expected {header.Length} cells.");
                    continue;
                }
                if (cells.All(cell => Regex.IsMatch(cell, "^:?-+:?$"))) continue;
                string Cell(string column) => Array.IndexOf(header, column) is int at && at >= 0 ? cells[at] : "";
                if (own) ledger.Own.Add(new Row { Line = i + 1, Id = "own", State = Used, Ai = Cell("AI"), Files = Split(Cell(OwnPath)) });
                if (third) ledger.AddThird(i + 1, Cell);
            }
            if (seenThird != 1 || seenOwn != 1) ledger.Errors.Add($"Expected one third-party and one own table, found {seenThird} and {seenOwn}.");
            return ledger;
        }

        private void AddThird(int line, Func<string, string> cell)
        {
            var row = new Row { Line = line, Id = cell("ID"), State = cell("Trạng thái"), Ai = cell("AI"), Restricted = cell("Cấm phát lại tệp gốc") == "Có", Files = Split(cell("Tệp trong dự án")) };
            if (!Regex.IsMatch(row.Id, @"^TPA-\d{3,}$")) Errors.Add($"Line {line}: '{row.Id}' is not an ID.");
            if (Rows.Any(other => other.Id == row.Id)) Errors.Add($"Line {line}: {row.Id} is used twice.");
            if (!States.Contains(row.State)) Errors.Add($"Line {line} ({row.Id}): unknown state '{row.State}'.");
            foreach (string column in new[] { "Bắt buộc ghi công", "Cấm phát lại tệp gốc" })
                if (cell(column) != "Có" && cell(column) != "Không") Errors.Add($"Line {line} ({row.Id}): '{column}' must be Có or Không.");
            if (cell("Bắt buộc ghi công") == "Có" && cell("Dòng ghi công") == "") Errors.Add($"Line {line} ({row.Id}): the credit line is empty.");
            Rows.Add(row);
        }

        private static string[] Split(string cell) => cell.Split(';').Select(part => part.Trim()).Where(part => part != "").ToArray();

        private static string[] Cells(string line)
        {
            // "\|" is a bar inside a cell.
            string[] parts = Regex.Split(line.Trim(), @"(?<!\\)\|");
            if (parts.Length < 3 || parts[0] != "" || parts[parts.Length - 1] != "") return null;
            return parts.Skip(1).Take(parts.Length - 2).Select(part => part.Trim().Replace("\\|", "|")).ToArray();
        }

        /// <summary>"**" crosses folders, "*" stays inside one. A leading "**/" also matches no folder at all.</summary>
        public static bool Matches(string pattern, string path)
        {
            var regex = new StringBuilder("^");
            for (int i = 0; i < pattern.Length; i++)
            {
                if (string.CompareOrdinal(pattern, i, "**/", 0, 3) == 0) { regex.Append("(?:.*/)?"); i += 2; }
                else if (string.CompareOrdinal(pattern, i, "**", 0, 2) == 0) { regex.Append(".*"); i++; }
                else regex.Append(pattern[i] == '*' ? "[^/]*" : Regex.Escape(pattern[i].ToString()));
            }
            return Regex.IsMatch(path, regex.Append('$').ToString());
        }
    }
}
