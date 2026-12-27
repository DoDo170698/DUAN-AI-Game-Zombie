using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using GameZombie.Sim;

namespace GameZombie.Qa
{
    /// <summary>
    /// Other numbers for a match, in memory only: "Holdout.finalWaveSize=40; curve.hordeSize*1.2; Weapons.1.damage=20; Cards.C14=0; cards=0".
    /// Weapons.1 is the rifle, Cards.C14=0 takes one card out of the offers and cards=0 all of them. The same for the agent inside a
    /// copy of the build and for the bench outside Unity.
    /// </summary>
    internal static class Changes
    {
        /// <param name="first">Collects the value everything had before, for <see cref="Undo"/>.</param>
        public static void Apply(MatchConfig config, string changes, Dictionary<string, object> first = null)
        {
            if (string.IsNullOrEmpty(changes)) return;
            foreach (string change in changes.Split(';').Select(c => c.Trim()).Where(c => c.Length > 0))
            {
                bool times = change.Contains("*");
                string[] sides = change.Split(times ? '*' : '=');
                float value = float.Parse(sides[1], CultureInfo.InvariantCulture);
                string left = sides[0].Trim();
                // "Boss.wayZombies?=0": only where this build has the number.
                if (left.EndsWith("?"))
                {
                    left = left.TrimEnd('?').Trim();
                    if (!Exists(config, left)) continue;
                }
#if QA_ROGUE
                if (left == "cards")
                {
                    foreach (CardDef card in config.Cards.cards) Set(config, "Cards." + card.id, times, value, first);
                    continue;
                }
#endif
                if (!left.StartsWith("curve."))
                {
                    Set(config, left, times, value, first);
                    continue;
                }
                FieldInfo field = typeof(DifficultyPoint).GetField(left.Substring(6));
                PropertyInfo curve = Find(config, "Director.difficultyCurve", out object director);
                object now = curve.GetValue(director);
                Remember(first, "Director.difficultyCurve", now);
                curve.GetSetMethod(true).Invoke(director, new object[] { ((IReadOnlyList<DifficultyPoint>)now).Select(point =>
                {
                    object boxed = point;
                    float next = times ? Convert.ToSingle(field.GetValue(boxed)) * value : value;
                    field.SetValue(boxed, field.FieldType == typeof(int) ? (object)(int)Math.Round(next) : next);
                    return (DifficultyPoint)boxed;
                }).ToArray() });
            }
        }

        public static void Undo(MatchConfig config, Dictionary<string, object> first)
        {
            foreach (KeyValuePair<string, object> value in first) Find(config, value.Key, out object owner).GetSetMethod(true).Invoke(owner, new[] { value.Value });
        }

        private static bool Exists(MatchConfig config, string name)
        {
            try { return Find(config, name, out _) != null; }
            catch (ArgumentException) { return false; }
        }

        private static void Remember(Dictionary<string, object> first, string name, object value)
        {
            if (first != null && !first.ContainsKey(name)) first[name] = value;
        }

        private static void Set(MatchConfig config, string name, bool times, float value, Dictionary<string, object> first)
        {
            PropertyInfo property = Find(config, name, out object target);
            object now = property.GetValue(target);
            Remember(first, name, now);
            double wanted = times ? Convert.ToDouble(now) * value : value;
            property.GetSetMethod(true).Invoke(target, new[] { now is int ? (int)Math.Round(wanted) : now is bool ? (object)(wanted != 0) : (float)wanted });
        }

        private static PropertyInfo Find(MatchConfig config, string name, out object target)
        {
            string[] path = name.Split('.');
            string last = path[path.Length - 1];
#if QA_ROGUE
            if (path[0] == "Cards" && Enum.TryParse(last, out CardId card))
            {
                target = config.Cards.Find(card);
                return typeof(CardDef).GetProperty(nameof(CardDef.enabled));
            }
#endif
            target = config;
            // Everything between the first and the last word, for example Specials.Helmet.health, Weapons.1.damage or Run.stages.3.ammoBoxes.
            for (int i = 0; i + 1 < path.Length && target != null; i++)
                target = int.TryParse(path[i], out int index) ? ((System.Collections.IList)target)[index] : target.GetType().GetProperty(path[i])?.GetValue(target);
            return target?.GetType().GetProperty(last) ?? throw new ArgumentException("The config has no " + name);
        }
    }
}
