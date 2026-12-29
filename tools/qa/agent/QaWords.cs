#if QA_LANG || QA_KEYS
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using GameZombie.Client;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Qa
{
    /// <summary>
    /// Reads along, four times a second, whatever stands on the screen in any scenario: a text in the other language, a key that this
    /// player does not have, a button of a gamepad for somebody at the keyboard. Every text is judged once per language and device.
    /// </summary>
    public sealed partial class QaAgent
    {
        /// <summary>People and places keep their names, and the switch for the language is found by whoever cannot read the language of the moment.</summary>
        private static readonly string[] NamesThatStay =
            { "Tâm", "Hạnh", "Khoa", "Bảy", "Linh", "Vinh", "Bầu Sô", "Mận", "Chợ Khuya", "Ngôn ngữ", "Tiếng Việt", "Mở Đường Máu" };
        private static readonly Regex VietnameseLetters = new Regex("[\u00C0-\u00D6\u00D8-\u00F6\u00F8-\u024F\u1E00-\u1EFF]");
        private static readonly Regex EnglishWords = new Regex(@"\b(the|your|you|with|and|press|hold|team|night|stage|card|cards|zombies|health|ammo|reload|switch|wait|open|close|back|settings|play|quit|loading|room|join)\b", RegexOptions.IgnoreCase);
        /// <summary>The keys of a new game as a sentence or a sign says them. Digits are left to the signs: a text is full of other numbers.</summary>
        private static readonly Regex UsualKeys = new Regex(@"(?<![\p{L}\d'-])(?:E|R|F|T|V|WASD|W A S D|Tab|Ctrl|Shift|Space|Phím cách|[Cc]huột (?:trái|phải|giữa)|[Ll]eft (?:mouse|click)|[Rr]ight (?:mouse|click)|[Mm]iddle mouse)(?![\p{L}\d'])");
        private static readonly Regex PadNames = new Regex(@"(?<![\p{L}\d])(?:RT|LT|RB|LB|D-pad|[Ll]eft stick|[Rr]ight stick|cần trái|cần phải|[Cc]hữ thập)(?![\p{L}\d])");

        private readonly HashSet<string> _judged = new HashSet<string>();
        private readonly List<object> _wrongWords = new List<object>();
        private float _nextLook;
        private int _textsRead;
        private bool _keepsReading = true;

        /// <summary>Texts a person typed or a test put there itself, and pages that name the keys of both devices on purpose.</summary>
        private bool Excused(Label label)
        {
            for (VisualElement e = label; e != null; e = e.hierarchy.parent)
                if (e is TextField || e.name == "qa") return true;
            // The credits are quoted as their owners wrote them, and "modified / đã sửa đổi" is there in both languages on purpose.
            return Shell != null && Shell.Menu.Top is CreditsScreen && (label.text.Contains("http") || label.text.Contains("License"));
        }

        private void ReadTheScreen()
        {
            if (!_keepsReading || Now < _nextLook) return;
            _nextLook = Now + 0.25f;
            string mode = InEnglish ? "en" : "vi";
#if QA_KEYS
            mode += UiText.ForPad ? " pad" : _hands == Hands.Other ? " other keys" : " keys";
            bool listsKeys = InMenu && Shell.Menu.Top.GetType().Name.Contains("Control") || InMenu && Labels(Shell.Menu.Top).Any(l => l.text == UiText.KeysTitle);
#endif
            foreach (UIDocument document in FindObjectsByType<UIDocument>())
            {
                VisualElement root = document.rootVisualElement;
                if (root?.panel == null) continue;
                foreach (Label label in Labels(root))
                {
                    if (!_judged.Add(mode + "|" + label.text) || Excused(label)) continue;
                    _textsRead++;
                    string text = Plain(label.text);
                    if (InEnglish && IsVietnamese(text)) Blame("Vietnamese in the English game", text, label);
                    if (!InEnglish && !VietnameseLetters.IsMatch(text) && EnglishWords.Matches(text).Count >= 2) Blame("English in the Vietnamese game", text, label);
#if QA_KEYS
                    if (listsKeys) continue;
                    if (UiText.ForPad && UsualKeys.Match(text) is Match key && key.Success) Blame("the key \"" + key.Value + "\" for somebody with a gamepad", text, label);
                    if (!UiText.ForPad && _hands == Hands.Other && UsualKeys.Match(text) is Match old && old.Success) Blame("the old key \"" + old.Value + "\" after all keys were changed", text, label);
                    if (!UiText.ForPad && PadNames.Match(text) is Match button && button.Success) Blame("the button \"" + button.Value + "\" for somebody at the keyboard", text, label);
#endif
                }
#if QA_KEYS
                if (listsKeys || InMenu && !(Shell.Menu.Top is PauseScreen)) continue;
                foreach (KeySign sign in root.Query<KeySign>().ToList())
                    if (sign.Sign != null && Shown(sign) && _judged.Add(mode + "#" + sign.Sign) && !KnownSign(sign.Sign)) Blame("a sign with a key this player does not have", sign.Sign, sign);
#endif
            }
        }

        private static bool IsVietnamese(string text) =>
            VietnameseLetters.IsMatch(NamesThatStay.Aggregate(text, (rest, name) => Regex.Replace(rest, Regex.Escape(name), "", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)));

#if QA_KEYS
        /// <summary>What may stand on a sign in a match and in the pause menu, which lists all of them.</summary>
        private static bool KnownSign(string sign)
        {
            for (int i = 0; i < KeyMap.Count; i++) if (UiText.Key((KeyAction)i) == sign) return true;
            return sign == UiText.PauseKey || sign == UiText.RerollKey || UiText.ForPad && sign == UiText.PadTakes || UiText.Controls.Any(row => row.Key == sign);
        }
#endif

        private void Blame(string what, string text, VisualElement where)
        {
            var path = new List<string>();
            for (VisualElement e = where; e != null && path.Count < 6; e = e.hierarchy.parent) path.Add(e.GetType().Name + (e.GetClasses().Any() ? "." + e.GetClasses().First() : ""));
            _wrongWords.Add(new Map { ["what"] = what, ["text"] = text, ["scenario"] = _scenario, ["screen"] = InMenuName(), ["in"] = string.Join(" < ", path) });
        }

        private string InMenuName() => Shell == null ? "start" : Shell.IsLoading ? "loading" : Shell.Menu.Count > 0 ? Shell.Menu.Top.GetType().Name : "match";

        /// <summary>At the end of every scenario.</summary>
        private void WordsOfTheScenario(int from)
        {
            List<object> wrong = _wrongWords.Skip(from).ToList();
            Check("words", "every text on the screen is in the language of the player and names only keys he has", wrong.Count == 0, new Map { ["texts read so far"] = _textsRead, ["wrong"] = wrong });
        }
    }
}
#endif
