using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using GameZombie.Client;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace GameZombie.Qa
{
    /// <summary>
    /// Build 5.3, two languages: the small button of the main menu, the row in the settings, a change in the middle of a match, every page
    /// there and back again, and which language a start begins with. Whether a text fits and belongs to the language is judged in every
    /// scenario (QaWords.cs); the usual scenarios are played in English with --extra "-gz-language en".
    /// </summary>
    public sealed partial class QaAgent
    {
        /// <summary>Words a check looks for, in the language of the moment.</summary>
        private static string Word(string vietnamese, string english) => InEnglish ? english : vietnamese;

        private static bool InEnglish =>
#if QA_LANG
            UiText.English;
#else
            false;
#endif

        /// <summary>Whether this start reads and writes the files beside the game.</summary>
        private bool KeepsFiles => typeof(SettingsStore).GetField("_path", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(Shell.Settings) != null;

        private static string Sentence(VisualElement element) =>
            Plain(string.Join(" ", Labels(element).Select(l => l.text)) + (element is TextElement self && !(element is Label) ? self.text : "")).Trim();

        /// <summary>The shortest way with the arrows from the focus to a control, or null. The focus is where it was afterwards.</summary>
        private IEnumerator Way(Func<VisualElement, bool> wanted, Action<List<Key>> result)
        {
            VisualElement page = Shell.Menu.Top;
            if (!(page.focusController.focusedElement is VisualElement start))
            {
                result(null);
                yield break;
            }
            var ways = new Dictionary<VisualElement, List<Key>> { [start] = new List<Key>() };
            var queue = new Queue<VisualElement>();
            queue.Enqueue(start);
            List<Key> found = wanted(start) ? ways[start] : null;
            while (found == null && queue.Count > 0 && ways.Count < 80)
            {
                VisualElement from = queue.Dequeue();
                foreach (Key key in new[] { Key.DownArrow, Key.UpArrow, Key.RightArrow, Key.LeftArrow })
                {
                    if ((key == Key.RightArrow || key == Key.LeftArrow) && from is IAdjustable) continue;
                    from.Focus();
                    using (EventBase e = Navigation(key))
                    {
                        e.target = from;
                        from.SendEvent(e);
                    }
                    yield return Frames(2);
                    if (Shell.Menu.Top != page || !(page.focusController.focusedElement is VisualElement to) || ways.ContainsKey(to)) continue;
                    ways[to] = new List<Key>(ways[from]) { key };
                    queue.Enqueue(to);
                    if (!wanted(to)) continue;
                    found = ways[to];
                    break;
                }
            }
            start.Focus();
            yield return Frames(2);
            result(found);
        }

#if QA_LANG
        private static readonly Regex Digits = new Regex(@"\d+");
        private static List<string> Wording(VisualElement root) => Labels(root).Select(l => Digits.Replace(Plain(l.text), "0")).ToList();

        /// <summary>A page in Vietnamese, in English and in Vietnamese again: as many controls and texts, the focus on the same one, and nothing of the other language stays behind.</summary>
        private IEnumerator InBoth(string name, Func<VisualElement> page)
        {
            int Place() => page().Query(className: "gz-control").ToList().IndexOf(page().focusController?.focusedElement as VisualElement);
            Shell.Speak(GameLanguage.Vi);
            yield return Seconds(0.4f);
            List<string> first = Wording(page());
            int controls = page().Query(className: "gz-control").ToList().Count, place = Place(), pages = Shell.Menu.Count;
            string kind = Shell.Menu.Count > 0 ? Shell.Menu.Top.GetType().Name : "none";
            Shell.Speak(GameLanguage.En);
            yield return Seconds(0.4f);
            List<string> english = Wording(page());
            bool same = page().Query(className: "gz-control").ToList().Count == controls && Place() == place && Shell.Menu.Count == pages && (Shell.Menu.Count > 0 ? Shell.Menu.Top.GetType().Name : "none") == kind;
            yield return Shot("B-" + name + "-en", 0f);
            Shell.Speak(GameLanguage.Vi);
            yield return Seconds(0.4f);
            List<string> again = Wording(page());
            string[] left = again.Except(first).ToArray(), unmoved = first.Intersect(english).Where(t => t.Count(char.IsLetter) > 1).ToArray();
            Check("LANG", name + ": in the other language the page is the same one, and back again every word is as it was", same && first.Count == english.Count && left.Length == 0,
                new Map { ["same controls and focus"] = same, ["texts"] = first.Count + " / " + english.Count + " / " + again.Count, ["new after the way back"] = left, ["the same in both languages"] = unmoved });
        }

        /// <summary>A page that nobody can change the language on, because no settings lie above it: opened once in each. As many controls and texts, and what stayed the same is listed for a person to read.</summary>
        private IEnumerator OpenedInBoth(string name, Func<GzScreen> open)
        {
            var words = new List<string>[2];
            var controls = new int[2];
            for (int i = 0; i < 2; i++)
            {
                Shell.Speak((GameLanguage)i);
                yield return Seconds(0.3f);
                Shell.Menu.Open(open());
                yield return Seconds(0.5f);
                words[i] = Wording(Shell.Menu.Top);
                controls[i] = Shell.Menu.Top.Query(className: "gz-control").ToList().Count;
                List<object> problems = TextProblems(Shell.Menu.Top);
                Check("LANG", name + (i == 0 ? " in Vietnamese" : " in English") + ": every text fits and overlaps nothing", problems.Count == 0, problems);
                if (i == 1) yield return Shot("B-" + name + "-en", 0f);
                while (Shell.Menu.Count > 1) Shell.Menu.CloseTop();
            }
            Check("LANG", name + ": opened in the other language it is the same page", controls[0] == controls[1] && words[0].Count == words[1].Count,
                new Map { ["controls"] = controls[0] + " / " + controls[1], ["texts"] = words[0].Count + " / " + words[1].Count, ["the same in both languages"] = words[0].Intersect(words[1]).Where(w => w.Count(char.IsLetter) > 1).ToArray() });
        }

        private IEnumerator Tongue()
        {
            yield return TheMenu();
            if (InEnglish) Shell.Speak(GameLanguage.Vi);
            yield return Seconds(0.4f);
            string file = SettingsStore.DefaultPath;
            string Written() => File.Exists(file) ? File.ReadAllText(file) : "";

            // The small button, for whoever cannot read the page.
            List<Key> way = null;
            yield return Way(e => Sentence(e) == "English", w => way = w);
            Check("LANG", "the arrows lead to the small button \"English\" of the main menu", way != null, way?.Select(k => k.ToString()).ToArray());
            if (way == null) Shell.Menu.Top.Query<Button>().ToList().FirstOrDefault(b => Sentence(b) == "English")?.Focus();
            else foreach (Key key in way) yield return Press(key);
            Check("LANG", "it has the focus", Plain(Focused()) == "English", Focused());
            yield return JudgeAtAllSizes("tongue-menu-vi");
            float after = -1f, from = Now;
            StartCoroutine(Press(Key.Enter));
            yield return Try(() => MenuHas("Settings") && !MenuHas("Cài đặt"), 1f, (ok, s) => after = ok ? s : -1f);
            yield return Seconds(0.3f);
            Check("LANG", "one press and the whole menu is in English, without loading, with the focus on the button for the way back",
                after >= 0f && after < 0.3f && InEnglish && !Shell.IsLoading && Shell.Menu.Top is MainMenuScreen && Shell.Menu.Count == 1 && Plain(Focused()) == "Tiếng Việt", new Map { ["after"] = after, ["focus"] = Focused(), ["menu"] = MenuTexts() });
            if (KeepsFiles) Check("LANG", "and it is written down at once", Written().Contains("\"language\": \"en\""), Written());
            yield return JudgeAtAllSizes("tongue-menu-en");

            // The row in the settings, above all others.
            yield return WalkTo(UiText.Settings);
            yield return Press(Key.Enter);
            yield return Seconds(0.3f);
            Check("LANG", "the settings begin with the speed of the mouse, not with the language", Shell.Menu.Top is SettingsScreen && RowWith(UiText.Sensitivity)?.Contains(FocusOf(Shell.Menu.Top)) == true, FocusOf(Shell.Menu.Top)?.GetType().Name);
            for (int i = 0; i < 6 && RowWith(UiText.Language)?.Contains(FocusOf(Shell.Menu.Top)) != true; i++) yield return Press(Key.UpArrow);
            bool there = RowWith(UiText.Language)?.Contains(FocusOf(Shell.Menu.Top)) == true;
            yield return Press(Key.LeftArrow);
            yield return Seconds(0.3f);
            Check("LANG", "left on the row \"Ngôn ngữ · Language\" is Vietnamese, and the focus stays on the row", there && !InEnglish && MenuHas("Cài đặt") && RowWith(UiText.Language)?.Contains(FocusOf(Shell.Menu.Top)) == true, new Map { ["found"] = there, ["focus"] = FocusOf(Shell.Menu.Top)?.GetType().Name, ["says"] = MenuTexts().Take(8).ToList() });
            yield return Press(Key.RightArrow);
            yield return Seconds(0.3f);
            Check("LANG", "right is English again", InEnglish && MenuHas("Settings") && RowWith(UiText.Language)?.Contains(FocusOf(Shell.Menu.Top)) == true, MenuTexts().Take(8).ToList());
            Shell.Settings.Reset();
            yield return Seconds(0.3f);
            Check("LANG", "whoever asks for the defaults can still read what he gets", InEnglish && Shell.Settings.Current.language == GameLanguage.En);
            yield return Tap(Key.Escape, 0.06f);
            yield return Seconds(0.3f);

            // Every page there and back.
            yield return InBoth("menu", () => Shell.Menu.Top);
            foreach ((string name, Func<GzScreen> open) in Pages()) yield return OpenedInBoth(name, open);
            Shell.Speak(GameLanguage.Vi);
            yield return Seconds(0.3f);

            // In the middle of a match.
            yield return Fresh(1, quietBots: true, noZombies: true);
            StandBeside(View.Level.Gates[0].SwitchPosition, 1f, out Vector3 spot);
            Put(_me, spot);
            yield return FacePoint(View.Level.Gates[0].SwitchPosition);
            yield return Seconds(1f);
            yield return InBoth("match", () => Session.Hud.Root);
            Hold(Key.Tab);
            yield return Seconds(0.4f);
            yield return InBoth("cards", () => Session.Hud.Root);
            LetGo();
            yield return Seconds(0.3f);
            List<string> before = HudTexts();
            uint tick = View.Match.Tick;
            yield return Tap(Key.Escape, 0.06f);
            yield return Seconds(0.3f);
            yield return InBoth("pause", () => Shell.Menu.Top);
            yield return WalkTo(UiText.Settings);
            yield return Press(Key.Enter);
            yield return Seconds(0.3f);
            for (int i = 0; i < 6 && RowWith(UiText.Language)?.Contains(FocusOf(Shell.Menu.Top)) != true; i++) yield return Press(Key.UpArrow);
            yield return Press(Key.RightArrow);
            yield return Seconds(0.3f);
            bool changed = InEnglish && Runner.Paused;
            yield return Tap(Key.Escape, 0.06f);
            yield return Seconds(0.2f);
            bool pause = Shell.Menu.Top is PauseScreen && MenuHas(UiText.Resume);
            yield return Tap(Key.Escape, 0.06f);
            yield return Seconds(0.6f);
            Check("LANG", "changed in the pause of a match: the match goes on in English, with as many texts on the HUD as before", changed && pause && Shell.Menu.Count == 0 && !Runner.Paused && View.Match.Tick > tick && HudTexts().Count == before.Count,
                new Map { ["changed"] = changed, ["pause"] = pause, ["before"] = before, ["after"] = HudTexts() });
            yield return Shot("tongue-match-en");
            List<object> problems = TextProblems(Session.Hud.Root);
            Check("AC-24", "the HUD in English: every text fits and overlaps nothing", problems.Count == 0, problems);
        }

        private VisualElement RowWith(string title) => Shell.Menu.Top.Query(className: "gz-setting").ToList().FirstOrDefault(row => Labels(row).Any(l => Plain(l.text) == Plain(title)));
        private static VisualElement FocusOf(VisualElement page) => page.focusController?.focusedElement as VisualElement;

        private IEnumerable<(string, Func<GzScreen>)> Pages()
        {
            yield return ("settings", () => new SettingsScreen(Shell));
            yield return ("co-op", () => new CoopScreen(Shell));
            yield return ("collection", () => new CollectionScreen(Shell));
            yield return ("credits", () => new CreditsScreen(Shell));
            yield return ("daily", () => new DailyScreen(Shell));
            yield return ("question", () => new ConfirmDialog(UiText.ResetAsk, null, UiText.Cancel, UiText.ResetYes, Shell.Menu, () => { }));
#if QA_KEYS
            yield return ("keys", () => new ControlsScreen(Shell));
#endif
        }

        /// <summary>One start with a settings.json that qa.py has put there. -qa-expect says in which language it has to begin.</summary>
        private IEnumerator TongueAtTheStart()
        {
            string kind = _args.Text("-qa-kind", "?");
            GameLanguage wanted = _args.Text("-qa-expect") == "en" ? GameLanguage.En : GameLanguage.Vi;
            yield return Until(() => Shell != null, LoadTimeout, "the shell");
            // Read along since the first picture: a flash of the other language before the menu would be blamed by "words".
            bool begins = Shell.Language == wanted && InEnglish == (wanted == GameLanguage.En);
            yield return TheMenu();
            Check("LANG start", kind + ": the game begins in " + (wanted == GameLanguage.En ? "English" : "Vietnamese") + ", and stays so", begins && Shell.Language == wanted && MenuHas(wanted == GameLanguage.En ? "Settings" : "Cài đặt"),
                new Map { ["at first"] = begins, ["language"] = Shell.Language, ["menu"] = MenuTexts(), ["windows"] = Application.systemLanguage, ["formats"] = System.Globalization.CultureInfo.CurrentCulture.Name });
            _here["settings"] = Shell.Settings.Current.ToJson();
            yield return Shot("start-" + kind);
        }
#endif
    }
}
