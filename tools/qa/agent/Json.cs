using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace GameZombie.Qa
{
    public sealed class Map : Dictionary<string, object> { }

    internal static class Json
    {
        public static string Write(object value)
        {
            var text = new StringBuilder();
            Append(text, value, 0);
            return text.Append('\n').ToString();
        }

        private static void Append(StringBuilder text, object value, int depth)
        {
            switch (value)
            {
                case null: text.Append("null"); break;
                case string s: Quote(text, s); break;
                case bool b: text.Append(b ? "true" : "false"); break;
                case float f: text.Append(float.IsNaN(f) || float.IsInfinity(f) ? "null" : f.ToString("0.####", CultureInfo.InvariantCulture)); break;
                case double d: text.Append(double.IsNaN(d) || double.IsInfinity(d) ? "null" : d.ToString("0.####", CultureInfo.InvariantCulture)); break;
                case Vector3 v: Append(text, new object[] { v.x, v.y, v.z }, depth); break;
                case Vector2 v: Append(text, new object[] { v.x, v.y }, depth); break;
                case Vector2Int v: Append(text, new object[] { v.x, v.y }, depth); break;
                case Vector3Int v: Append(text, new object[] { v.x, v.y, v.z }, depth); break;
                case Enum e: Quote(text, e.ToString()); break;
                case IFormattable n when value.GetType().IsPrimitive || value is decimal: text.Append(n.ToString(null, CultureInfo.InvariantCulture)); break;
                // A colour, a rectangle: whatever C# makes of it, but as a text.
                case IFormattable n: Quote(text, n.ToString(null, CultureInfo.InvariantCulture)); break;
                case Map map: Object(text, map, depth); break;
                case IEnumerable list: List(text, list, depth); break;
                default: Quote(text, value.ToString()); break;
            }
        }

        private static void Object(StringBuilder text, Map map, int depth)
        {
            text.Append('{');
            bool first = true;
            foreach (KeyValuePair<string, object> pair in map)
            {
                if (!first) text.Append(',');
                first = false;
                if (depth < 2) text.Append('\n').Append(' ', depth * 2 + 2);
                Quote(text, pair.Key);
                text.Append(": ");
                Append(text, pair.Value, depth + 1);
            }
            text.Append('}');
        }

        private static void List(StringBuilder text, IEnumerable list, int depth)
        {
            text.Append('[');
            bool first = true;
            foreach (object item in list)
            {
                if (!first) text.Append(", ");
                first = false;
                if (item is Map && depth < 3) text.Append('\n').Append(' ', depth * 2 + 2);
                Append(text, item, depth + 1);
            }
            text.Append(']');
        }

        private static void Quote(StringBuilder text, string s)
        {
            text.Append('"');
            foreach (char c in s)
            {
                if (c == '"' || c == '\\') text.Append('\\').Append(c);
                else if (c == '\n') text.Append("\\n");
                else if (c < ' ') text.Append(' ');
                else text.Append(c);
            }
            text.Append('"');
        }
    }
}
