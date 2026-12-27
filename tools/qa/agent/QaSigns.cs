#if QA_NEXT
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace GameZombie.Qa
{
    /// <summary>
    /// What came after 5.1: a sign over a gun that lies on a dark floor, one line of opened things that must fit whatever has been
    /// opened, and the same words on every machine of a room. A build without them fails these checks, which is how they were tried.
    /// </summary>
    public sealed partial class QaAgent
    {
        // Signs over guns ------------------------------------------------------------------------------------------------------------------

        private static readonly FieldInfo GunSigns = typeof(MarkerLayer).GetField("_guns", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo IconOfSign = typeof(GzIcon).GetField("_icon", BindingFlags.Instance | BindingFlags.NonPublic);

        private List<(string Icon, Vector2 At, float Opacity)> SignsOverGuns()
        {
            var signs = new List<(string, Vector2, float)>();
            var layer = Session.Hud.Root.Q<MarkerLayer>();
            if (layer == null || !(GunSigns?.GetValue(layer) is GzIcon[] all)) return signs;
            foreach (GzIcon sign in all)
                if (sign.resolvedStyle.display != DisplayStyle.None && sign.resolvedStyle.opacity > 0.02f) signs.Add((IconOfSign.GetValue(sign).ToString(), sign.worldBound.center, sign.resolvedStyle.opacity));
            return signs;
        }

        /// <summary>A place on the ground so far from something, from where it can be seen, or from where a wall hides it.</summary>
        private bool PlaceThatSees(Vector3 thing, float metres, bool sees, out Vector3 spot)
        {
            Vector3 aim = thing + Vector3.up * 0.3f;
            for (int ring = 0; ring < 5; ring++)
            {
                float away = metres + (ring % 2 == 0 ? 1 : -1) * ((ring + 1) / 2) * 0.25f;
                for (int step = 0; step < 48; step++)
                {
                    Vector3 wanted = thing + Quaternion.Euler(0f, step * 7.5f, 0f) * Vector3.back * away;
                    wanted.y = 0f;
                    if (!UnityEngine.AI.NavMesh.SamplePosition(wanted, out UnityEngine.AI.NavMeshHit hit, 0.3f, GateMask())) continue;
                    Vector3 eye = hit.position + Vector3.up * EyeHeight;
                    // From three heights of the thing, so that a table edge does not decide.
                    int blocked = 0;
                    foreach (float up in new[] { 0.1f, 0.35f, 0.7f }) if (Physics.Linecast(eye, thing + Vector3.up * up, GameLayers.WorldMask)) blocked++;
                    if (sees ? blocked > 0 : blocked < 3) continue;
                    spot = hit.position;
                    return true;
                }
            }
            spot = aim;
            return false;
        }

        /// <summary>L-33: a gun on a dark floor was easily walked past. Whoever is near and sees the place gets a sign, nobody else.</summary>
        private IEnumerator SignOver(WeaponId gun, Vector3 lies)
        {
            string name = UiText.Weapon(gun), wanted = gun == WeaponId.Machete ? "Blade" : "Gun";
            var seen = new Map();
            var wrong = new List<string>();
            foreach ((float metres, bool sees, bool shown, string what) in new[] { (1.2f, true, false, "at hand"), (3f, true, true, "3 m"), (6f, true, true, "6 m"), (8.8f, true, true, "8.8 m, fading"), (11f, true, false, "11 m"), (6f, false, false, "behind a wall") })
            {
                if (!PlaceThatSees(lies, metres, sees, out Vector3 spot)) { seen[what] = "no such place"; continue; }
                Put(0, spot);
                yield return FacePoint(lies + Vector3.up * 0.1f);
                yield return Seconds(0.25f);
                var signs = SignsOverGuns();
                Vector3 screen = Camera.main.WorldToScreenPoint(lies + Vector3.up * 0.3f);
                Rect panel = Session.Hud.Root.worldBound;
                var over = new Vector2(screen.x / Screen.width * panel.width, (1f - screen.y / Screen.height) * panel.height);
                var mine = signs.Where(s => Mathf.Abs(s.At.x - over.x) < 40f && s.At.y < over.y + 10f && s.At.y > over.y - 160f).ToList();
                seen[what] = signs.Count == 0 ? "none" : string.Join(", ", signs.Select(s => s.Icon + " " + s.Opacity.ToString("0.00") + " at " + s.At + " gun " + over));
                bool good = shown ? mine.Count == 1 && mine[0].Icon == wanted && (metres < 8f ? mine[0].Opacity > 0.98f : mine[0].Opacity > 0.1f && mine[0].Opacity < 0.95f) : mine.Count == 0;
                if (!good) wrong.Add(what);
                if (shown && metres < 7f) yield return Shot("sign-" + gun + "-" + metres.ToString("0") + "m", 0f);
                if (metres != 6f || !sees) continue;
                // Whoever aims wants to see the zombie, not signs.
                _right = true;
                yield return Until(() => Me.AdsProgress > 0.9f, 3f, "the sights");
                yield return Seconds(0.1f);
                seen["while aiming"] = SignsOverGuns().Count;
                if (SignsOverGuns().Count > 0) wrong.Add("while aiming");
                _right = false;
                yield return Until(() => Me.AdsProgress < 0.1f, 3f, "the sights to be down");
            }
            Check("found guns", name + ": a sign over it from 2 to 10 m, not at hand, not behind a wall, not while aiming", wrong.Count == 0, new Map { ["wrong"] = wrong, ["seen"] = seen });
        }

        // The line of opened things --------------------------------------------------------------------------------------------------------

        /// <summary>
        /// The results name what a trip has opened in one line. Which cards that are is luck, so the widest lines of all the possible
        /// ones are put on the results by the game's own code and looked at in every size of window.
        /// </summary>
        private IEnumerator LongestUnlocked()
        {
            MethodInfo show = typeof(ResultsScreen).GetMethod("ShowUnlocked", BindingFlags.Static | BindingFlags.NonPublic);
            FieldInfo then = typeof(GameShell).GetField("_cardsThen", BindingFlags.Instance | BindingFlags.NonPublic), hardThen = typeof(GameShell).GetField("_hardThen", BindingFlags.Instance | BindingFlags.NonPublic);
            VisualElement page = Shell.Menu.Top.Q(className: "gz-unlocked")?.parent;
            if (show == null || then == null || hardThen == null || page == null)
            {
                Check("AC-24", "the longest lines of opened things can be tried", false, "the results are built differently now");
                yield break;
            }
            var label = page.Q<Label>(className: "gz-unlocked__names");
            // Only what a challenge opens can be opened.
            List<CardDef> cards = Shell.Config.Cards.cards.Where(c => CardUnlocks.Of(c.id, Shell.Config.Cards) != null).ToList();
            var widest = new List<(float Width, uint Cards, bool Night, string Line)>();
            for (int set = 1; set < 2 << cards.Count; set++)
            {
                List<CardDef> some = cards.Where((_, i) => (set >> i & 1) != 0).ToList();
                bool night = (set >> cards.Count & 1) != 0;
                if (some.Count > 6) continue;
                List<string> names = some.Select(c => UiText.Card(c.id)).ToList();
                if (night) names.Add(UiText.Nights[RunVariant.Hard]);
                string line = UiText.Unlocked(names);
                float width = label.MeasureTextSize(line, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x;
                widest.Add((width, some.Aggregate(0u, (bits, c) => bits | CardOffers.Bit(c.id)), night, line));
            }
            // The widest with one, two and three pictures in front of it.
            int Pictures(uint bits) => Mathf.Min(3, cards.Count(c => (bits & CardOffers.Bit(c.id)) != 0u));
            var tried = widest.GroupBy(w => Pictures(w.Cards)).SelectMany(g => g.OrderByDescending(w => w.Width).Take(2)).ToList();
            object oldThen = then.GetValue(Shell), oldHard = hardThen.GetValue(Shell);
            ChallengeProgress progress = Shell.Profile.Current.progress;
            int won = Shell.Profile.Current.wins[RunVariant.Normal];
            var problems = new List<object>();
            foreach (Vector2Int size in Sizes)
            {
                yield return Resize(size);
                foreach ((float width, uint bits, bool night, string line) in tried)
                {
                    foreach (VisualElement old in page.Query(className: "gz-unlocked").ToList()) old.RemoveFromHierarchy();
                    // "Opened on this trip" is what he owns now and did not own before it.
                    Shell.Profile.Edit(p =>
                    {
                        p.progress = Done(99999);
                        p.wins[RunVariant.Normal] = Mathf.Max(1, won);
                    });
                    then.SetValue(Shell, Shell.OwnCards & ~bits);
                    hardThen.SetValue(Shell, !night);
                    show.Invoke(null, new object[] { page, Shell });
                    yield return Seconds(1f);
                    var strip = page.Q(className: "gz-unlocked");
                    var found = strip == null ? new List<object> { "no strip" } : TextProblems(strip);
                    if (strip != null && (strip.worldBound.xMax > page.worldBound.xMax + 1f || strip.worldBound.xMin < page.worldBound.xMin - 1f)) found.Add("wider than the page: " + strip.worldBound);
                    if (found.Count > 0) problems.Add(new Map { ["size"] = Screen.width + "x" + Screen.height, ["line"] = line, ["what"] = found });
                    if (width == tried.Max(t => t.Width)) yield return Shot("nights-unlocked-longest-" + Screen.width + "x" + Screen.height, 0f);
                }
            }
            yield return Resize(Sizes[0]);
            then.SetValue(Shell, oldThen);
            hardThen.SetValue(Shell, oldHard);
            Shell.Profile.Edit(p =>
            {
                p.progress = progress;
                p.wins[RunVariant.Normal] = won;
            });
            Check("AC-24", "the longest lines of opened things fit in every size of window (" + widest.Count + " possible ones, the " + tried.Count + " widest looked at)", problems.Count == 0, new Map { ["lines"] = tried.Select(t => t.Line).Cast<object>().ToList(), ["problems"] = problems });
        }

        // Who says what on every machine ---------------------------------------------------------------------------------------------------

        private static readonly FieldInfo DirectorOfVoices = typeof(BarkVoices).GetField("_director", BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>Every line of the teammates, the ward, the radio and the boss on this machine, for qa.py to compare with the other machines.</summary>
        private sealed class Listener
        {
            public readonly List<object> Said = new List<object>();
            private BarkVoices _voices;
            private BarkDirector _director;
            private uint _team, _others;

            public void Listen(BarkVoices voices)
            {
                if (voices == null) return;
                if (voices != _voices)
                {
                    _voices = voices;
                    _director = DirectorOfVoices.GetValue(voices) as BarkDirector;
                    _team = _others = 0;
                }
                if (_director == null) return;
                Take(_director.Team, ref _team);
                Take(_director.Others, ref _others);
            }

            private void Take(in Utterance line, ref uint heard)
            {
                if (line.Serial == 0 || line.Serial == heard) return;
                heard = line.Serial;
                Said.Add(line.Start + "," + line.Speaker + "," + line.Bark + "," + line.Line);
            }
        }
    }
}
#endif
