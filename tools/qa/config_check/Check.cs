using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;

namespace GameZombie.Qa
{
    /// <summary>
    /// Compares the files CFG_*.asset of a project with the defaults of its code, without Unity: compiled together with
    /// Scripts/Sim and the plain configuration classes of the client by tools/qa/config_check.py, which also decides what is
    /// allowed to differ. Writes one line for each finding: kind, tab, and what belongs to it.
    ///   same asset count of | diff path code asset file | is path value | old asset field | new asset field | broken what | points asset count | skip asset class
    /// </summary>
    internal static class Check
    {
        private sealed class Node { public string Value; public Dictionary<string, Node> Map; public List<Node> List; }
        private const BindingFlags Own = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static void Say(params string[] words) => Console.WriteLine(string.Join("\t", words));

        public static int Main(string[] args)
        {
            Console.OutputEncoding = new System.Text.UTF8Encoding(false);
            string folder = args[0];
            var classOf = new Dictionary<string, string>();
            var fileOf = new Dictionary<string, string>();
            foreach (string file in Directory.GetFiles(folder, "*.asset").OrderBy(f => f, StringComparer.Ordinal))
            {
                string name = Path.GetFileNameWithoutExtension(file);
                string[] lines = File.ReadAllLines(file);
                string kind = lines.FirstOrDefault(l => l.Contains("m_EditorClassIdentifier:"))?.Split(':').Last().Split('.').Last().Trim() ?? "";
                classOf[name] = kind;
                string meta = file + ".meta", guid = File.Exists(meta) ? File.ReadAllLines(meta).Select(l => Regex.Match(l, @"^guid: ([0-9a-f]{32})")).FirstOrDefault(m => m.Success)?.Groups[1].Value : null;
                if (guid == null) Say("broken", name + ".asset has no .meta with a guid");
                else fileOf[guid] = name;
                if (kind == "MatchConfigAsset") continue;
                try { Compare(name, kind, lines); }
                catch (Exception error) { Say("broken", name + ": " + (error.InnerException ?? error).Message); }
            }
            References(folder, classOf, fileOf);
            return 0;
        }

        private static void Compare(string name, string kind, string[] lines)
        {
            if (!kind.EndsWith("ConfigAsset") || !lines.Any(l => l.StartsWith("  _values:")))
            {
                Say("skip", name, kind);
                return;
            }
            string plain = kind.Substring(0, kind.Length - "Asset".Length);
            Type type = typeof(Check).Assembly.GetTypes().FirstOrDefault(t => t.Name == plain && !t.IsNested);
            if (type == null)
            {
                Say("skip", name, kind);
                return;
            }
            int at = Array.FindIndex(lines, l => l.StartsWith("  _values:")) + 1;
            Node values = Read(lines, ref at, 4);
            object code = Fresh(type, values), asset = Fresh(type, values);
            Fill(asset, values, name);
            Missing(asset, values, name);
            string section = name.StartsWith("CFG_") ? name.Substring(4).Replace('_', '.') : name;
            SortedDictionary<string, string> a = Flat(code, section), b = Flat(asset, section);
            int differ = 0;
            foreach (string key in a.Keys.Union(b.Keys).OrderBy(k => k, StringComparer.Ordinal))
            {
                a.TryGetValue(key, out string old);
                b.TryGetValue(key, out string now);
                if (old == now) continue;
                differ++;
                Say("diff", key, old ?? "-", now ?? "-", name);
            }
            // Everything that is a switch, whether it differs or not: the caller wants to know what is on.
            foreach (KeyValuePair<string, string> pair in b) if (pair.Key.EndsWith(".enabled") || pair.Key.EndsWith(".maxAlive") || pair.Key == "Roguelite.jobs" || pair.Key == "Run.morePairs") Say("is", pair.Key, pair.Value);
            Say("same", name, (b.Count - differ).ToString(), b.Count.ToString());
        }

        /// <summary>What a new asset would hold. A weapon knows from its id which one it is.</summary>
        private static object Fresh(Type type, Node values)
        {
            MethodInfo make = type.GetMethod("CreateDefault", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (make == null || make.GetParameters().Length != 1 || !make.GetParameters()[0].ParameterType.IsEnum) return Activator.CreateInstance(type, true);
            string id = values.Map.First(pair => Plain(pair.Key) == "id").Value.Value;
            return make.Invoke(null, new[] { Enum.ToObject(make.GetParameters()[0].ParameterType, long.Parse(id, CultureInfo.InvariantCulture)) });
        }

        /// <summary>CFG_Match has to point at an asset of the right class for everything it needs; the game does not start otherwise.</summary>
        private static void References(string folder, Dictionary<string, string> classOf, Dictionary<string, string> fileOf)
        {
            string match = classOf.FirstOrDefault(pair => pair.Value == "MatchConfigAsset").Key;
            if (match == null)
            {
                Say("broken", "there is no asset of the class MatchConfigAsset in " + folder);
                return;
            }
            int good = 0;
            foreach (string line in File.ReadAllLines(Path.Combine(folder, match + ".asset")))
            {
                Match field = Regex.Match(line, @"^  _(\w+): \{(.*)\}$");
                if (!field.Success) continue;
                string name = field.Groups[1].Value, guid = Regex.Match(field.Groups[2].Value, "guid: ([0-9a-f]{32})").Groups[1].Value;
                string wanted = name == "pistol" || name == "rifle" || name == "shotgun" || name == "smg" || name == "machete" ? "WeaponConfigAsset" : name == "cards" ? "CardConfigAsset" : name == "specials" ? "SpecialConfigAsset" : char.ToUpperInvariant(name[0]) + name.Substring(1) + "ConfigAsset";
                if (!fileOf.TryGetValue(guid, out string target)) Say("broken", match + "._" + name + " points at " + (guid == "" ? "nothing" : "an asset that is not there (" + guid + ")"));
                else if (classOf[target] != wanted) Say("broken", match + "._" + name + " points at " + target + ", a " + classOf[target]);
                else good++;
                classOf.Remove(target ?? "");
            }
            Say("points", match, good.ToString());
            foreach (var left in classOf.Where(pair => pair.Value.EndsWith("ConfigAsset") && pair.Value != "MatchConfigAsset" && typeof(Check).Assembly.GetType("GameZombie.Sim." + pair.Value.Replace("Asset", "")) != null)) Say("broken", "nobody points at " + left.Key + " (" + left.Value + ")");
        }

        // What Unity writes, and no more: maps, lists on the depth of their key, values on one line. ---------------------------

        private static int Depth(string line) => line.Length - line.TrimStart(' ').Length;

        private static Node Read(string[] lines, ref int at, int depth)
        {
            var map = new Dictionary<string, Node>();
            while (at < lines.Length && lines[at].Trim().Length > 0 && Depth(lines[at]) == depth && lines[at][depth] != '-')
            {
                string line = lines[at++].Substring(depth);
                int cut = line.IndexOf(':');
                string key = line.Substring(0, cut), value = line.Substring(cut + 1).Trim();
                if (value.Length > 0) map[key] = value == "[]" ? new Node { List = new List<Node>() } : new Node { Value = value };
                else if (at < lines.Length && Depth(lines[at]) == depth && lines[at].Substring(depth).StartsWith("- ")) map[key] = Items(lines, ref at, depth);
                else if (at < lines.Length && Depth(lines[at]) > depth) map[key] = Read(lines, ref at, Depth(lines[at]));
                else map[key] = new Node { Value = "" };
            }
            return new Node { Map = map };
        }

        private static Node Items(string[] lines, ref int at, int depth)
        {
            var list = new List<Node>();
            while (at < lines.Length && lines[at].Length > depth && Depth(lines[at]) == depth && lines[at].Substring(depth).StartsWith("- "))
            {
                string rest = lines[at].Substring(depth + 2);
                if (!rest.StartsWith("{") && (rest.Contains(": ") || rest.EndsWith(":")))
                {
                    lines[at] = new string(' ', depth + 2) + rest;
                    list.Add(Read(lines, ref at, depth + 2));
                }
                else
                {
                    list.Add(new Node { Value = rest.Trim() });
                    at++;
                }
            }
            return new Node { List = list };
        }

        // Into the objects of the code ---------------------------------------------------------------------------------------

        private static string Plain(string field) => field.StartsWith("<") ? field.Substring(1, field.IndexOf('>') - 1) : field.TrimStart('_');

        private static IEnumerable<FieldInfo> Fields(Type type)
        {
            for (Type t = type; t != null && t != typeof(object); t = t.BaseType)
                foreach (FieldInfo field in t.GetFields(Own | BindingFlags.DeclaredOnly))
                    if (!field.IsNotSerialized && (field.IsPublic || field.GetCustomAttributes().Any(x => x.GetType().Name == "SerializeField"))) yield return field;
        }

        private static void Fill(object target, Node node, string where)
        {
            foreach (KeyValuePair<string, Node> pair in node.Map)
            {
                FieldInfo field = Fields(target.GetType()).FirstOrDefault(f => f.Name == pair.Key);
                if (field == null) Say("old", where, Plain(pair.Key));
                else field.SetValue(target, Make(field.FieldType, pair.Value, field.GetValue(target), where + "." + Plain(pair.Key)));
            }
        }

        /// <summary>Fields the code has and the file does not know yet: they get the number of the code when the game loads.</summary>
        private static void Missing(object target, Node node, string where)
        {
            foreach (FieldInfo field in Fields(target.GetType()))
                if (!node.Map.ContainsKey(field.Name)) Say("new", where, Plain(field.Name));
        }

        private static object Make(Type type, Node node, object now, string where)
        {
            if (node.List != null)
            {
                Type of = type.IsArray ? type.GetElementType() : type.GetGenericArguments()[0];
                Array items = Array.CreateInstance(of, node.List.Count);
                for (int i = 0; i < items.Length; i++) items.SetValue(Make(of, node.List[i], null, where + "." + i), i);
                return type.IsArray ? items : Activator.CreateInstance(type, items);
            }
            if (node.Map != null)
            {
                object made = now ?? Activator.CreateInstance(type, true);
                Fill(made, node, where);
                return made;
            }
            string text = node.Value;
            if (type == typeof(string)) return text;
            if (type == typeof(bool)) return text == "1";
            if (type.IsEnum) return Enum.ToObject(type, long.Parse(text, CultureInfo.InvariantCulture));
            if (type.IsArray)
            {
                // Whole numbers stand in one hexadecimal block, the lowest byte first.
                Type of = type.GetElementType(), number = of.IsEnum ? Enum.GetUnderlyingType(of) : of;
                int size = number == typeof(int) || number == typeof(uint) ? 4 : number == typeof(short) || number == typeof(ushort) ? 2 : number == typeof(byte) || number == typeof(bool) ? 1 : throw new NotSupportedException(type + " in " + where);
                byte[] raw = Enumerable.Range(0, text.Length / 2).Select(i => Convert.ToByte(text.Substring(2 * i, 2), 16)).ToArray();
                Array all = Array.CreateInstance(of, raw.Length / size);
                for (int i = 0; i < all.Length; i++)
                {
                    long value = size == 4 ? BitConverter.ToInt32(raw, 4 * i) : size == 2 ? BitConverter.ToInt16(raw, 2 * i) : raw[i];
                    all.SetValue(of.IsEnum ? Enum.ToObject(of, value) : of == typeof(bool) ? value != 0 : number == typeof(uint) ? (uint)value : Convert.ChangeType(value, of), i);
                }
                return all;
            }
            if (text.StartsWith("{"))
            {
                object made = now ?? Activator.CreateInstance(type);
                foreach (string part in text.Trim('{', '}').Split(','))
                {
                    string[] sides = part.Split(':');
                    FieldInfo field = type.GetField(sides[0].Trim(), Own) ?? throw new NotSupportedException(type + " in " + where);
                    field.SetValue(made, Convert.ChangeType(sides[1].Trim(), field.FieldType, CultureInfo.InvariantCulture));
                }
                return made;
            }
            return Convert.ChangeType(text, type, CultureInfo.InvariantCulture);
        }

        // Every number as path = value ----------------------------------------------------------------------------------------

        private static SortedDictionary<string, string> Flat(object config, string path)
        {
            var all = new SortedDictionary<string, string>(StringComparer.Ordinal);
            Walk(config, path, all);
            return all;
        }

        private static void Walk(object at, string path, SortedDictionary<string, string> all)
        {
            if (at == null)
            {
                all[path] = "-";
                return;
            }
            Type type = at.GetType();
            if (type.IsPrimitive || type.IsEnum || at is string)
            {
                all[path] = at is float f ? f.ToString("0.######", CultureInfo.InvariantCulture) : at is bool b ? b ? "1" : "0" : Convert.ToString(at, CultureInfo.InvariantCulture);
                return;
            }
            if (at is IList list)
            {
                all[path + ".Count"] = list.Count.ToString();
                for (int i = 0; i < list.Count; i++) Walk(list[i], path + "." + NameOf(list[i], i), all);
                return;
            }
            foreach (FieldInfo field in Fields(type)) Walk(field.GetValue(at), path + "." + Plain(field.Name), all);
        }

        /// <summary>A card or a line is easier to find by its name than by its place.</summary>
        private static string NameOf(object item, int index)
        {
            FieldInfo id = item == null || item.GetType().IsPrimitive ? null : Fields(item.GetType()).FirstOrDefault(f => f.FieldType.IsEnum && (Plain(f.Name) == "id" || Plain(f.Name) == "bark"));
            return id == null ? index.ToString() : id.GetValue(item).ToString();
        }
    }
}
