#if QA_NEXT
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace GameZombie.Qa
{
    /// <summary>
    /// Build 5.1, the reasons to come back (07-ly-do-quay-lai.md): three kinds of night, the run of the day, cards to open and
    /// the profile on the disk. Every start is one without any -gz option, or the game would keep the profile in memory (RP-15).
    /// "qa.py nights" puts the files beside the settings before each start and reads them afterwards.
    /// </summary>
    public sealed partial class QaAgent
    {
#if QA_CARDS24
        // 5.4: eleven of 24 are open as before, every new one wants something.
        private static readonly CardId[] ClosedAtFirst =
        {
            CardId.C02, CardId.C03, CardId.C05, CardId.C14, CardId.C09, CardId.C10, CardId.C11, CardId.C16, CardId.D3, CardId.D4, CardId.D6, CardId.D7, CardId.D8
        };
        private const int AllCards = 24;
#else
        private static readonly CardId[] ClosedAtFirst = { CardId.C02, CardId.C03, CardId.C05, CardId.C14 };
        private const int AllCards = 15;
#endif

        /// <summary>So much of everything that a challenge can ask for, or of one thing. Every kind of challenge is a number of the same name.</summary>
        private static ChallengeProgress Done(int amount, ChallengeKind? only = null)
        {
            object progress = new ChallengeProgress();
            foreach (System.Reflection.FieldInfo number in typeof(ChallengeProgress).GetFields())
                if (number.FieldType == typeof(int) && (only == null || number.Name == only.ToString())) number.SetValue(progress, amount);
            return (ChallengeProgress)progress;
        }
        /// <summary>Ten in the morning of the fifth of March 2027 in Vietnam. Every check of the run of the day is made at this time.</summary>
        private static readonly DateTime Fixed = new DateTime(2027, 3, 5, 3, 0, 0, DateTimeKind.Utc);
        private const int FixedDay = 20270305;

        /// <summary>What the last loading screen on the way into a stage has said.</summary>
        private List<string> _wayThere = new List<string>();

        private static string FileBeside(string name) => Path.Combine(Path.GetDirectoryName(SettingsStore.DefaultPath), name);
        private static string ProfilePath => FileBeside("profile.json");
        private static bool Has(uint pool, CardId card) => (pool & CardOffers.Bit(card)) != 0u;
        private static IEnumerable<CardId> Every => Enum.GetValues(typeof(CardId)).Cast<CardId>().Where(c => c != CardId.None);
        private string CardsIn(uint pool) => string.Join(" ", Every.Where(c => Has(pool, c)));
        private bool MenuHas(string text) => MenuTexts().Any(t => t == Plain(text));
        private List<CardId> CardsOnTheTable() => Every.Where(c => MenuTexts().Any(t => string.Equals(t, Plain(UiText.Card(c)), StringComparison.OrdinalIgnoreCase))).ToList();

        private IEnumerator TheMenu()
        {
            yield return Until(() => Shell != null && !Shell.IsLoading && Shell.Menu.Top is MainMenuScreen, LoadTimeout, "the main menu");
            PlugIn();
            yield return Seconds(0.6f);
        }

        private IEnumerator JudgeAtAllSizes(string name)
        {
            foreach (Vector2Int size in Sizes)
            {
                yield return Resize(size);
                yield return Judge(name + "-" + Screen.width + "x" + Screen.height);
            }
            yield return Resize(Sizes[0]);
        }

        /// <summary>To a button whose words begin like this, over both halves of a row.</summary>
        private IEnumerator WalkToHalf(string text)
        {
            bool There() => Plain(Focused()).StartsWith(Plain(text), StringComparison.Ordinal);
            for (int i = 0; i < 10 && !There(); i++) yield return Press(Key.UpArrow);
            for (int i = 0; i < 12 && !There(); i++)
            {
                string left = Focused();
                yield return Press(Key.RightArrow);
                if (There()) yield break;
                yield return Press(Key.LeftArrow);
                if (Focused() != left) break;
                yield return Press(Key.DownArrow);
            }
        }

        // Three kinds of night ---------------------------------------------------------------------------------------------------

        /// <summary>RP-01: the match has the numbers of that night, and the settings of the build have stayed as they were.</summary>
        private void NumbersOfTheNight(string name, byte difficulty, uint pool)
        {
            var wrong = new List<string>();
            var changed = new List<string>();
            int numbers = 0, all = 0;
            Differences("", new RunVariant(difficulty, pool).Apply(Shell.Config), View.Config, wrong, ref numbers, 0);
            Differences("", Shell.Config, View.Config, changed, ref all, 0);
            RunVariant here = Session.Stage.Variant;
            Check("RP-01", name + ": the match runs with exactly the numbers and the cards of that night", wrong.Count == 0 && here.Difficulty == difficulty && here.CardPool == pool,
                new Map { ["night"] = (int)here.Difficulty, ["cards"] = CardsIn(here.CardPool), ["not as it should be"] = wrong.Take(12).ToList(), ["other than on a usual night"] = changed });
        }

        private IEnumerator NightsFromTheMenu()
        {
            yield return TheMenu();
            PlayerProfile me = Shell.Profile.Current;
            uint own = Shell.OwnCards;
            _here["the files at the start"] = new Map { ["profile"] = File.Exists(ProfilePath), ["broken"] = Shell.Profile.FoundBroken, ["failed"] = Shell.Profile.Failed };
            Check("RP-12", "a new player has eleven of the " + AllCards + " cards; closed are " + string.Join(", ", ClosedAtFirst), CardOffersOf(own) == 11 && ClosedAtFirst.All(c => !Has(own, c)) && Shell.Config.Cards.cards.Count(c => c.enabled) == AllCards, CardsIn(own));
            var strange = new List<string>();
            CardConfig dealt = new RunVariant(RunVariant.Normal, own).Apply(Shell.Config).Cards;
            for (ulong seed = 1; seed <= 1000; seed++)
                for (int turn = 0; turn < 4; turn++)
                    for (int change = 0; change < 2; change++)
                    {
                        CardId[] three = Three(CardOffers.Personal(seed, 0, turn, change, 0u, dealt));
                        if (three.Distinct().Count() != 3 || three.Any(c => c == CardId.None || !Has(own, c))) strange.Add(seed + "/" + turn + "/" + change + ": " + string.Join(",", three));
                    }
            Check("RP-12", "1,000 seeds, four turns, with and without a change: always three different cards, never a closed one", strange.Count == 0, strange.Take(10).ToList());
            // The criterion speaks of four turns with an empty hand. A whole run has seven, and what was taken does not come back.
            var few = new int[CardsOfARun];
            for (ulong seed = 1; seed <= 1000; seed++)
            {
                uint taken = 0u;
                for (int turn = 0; turn < CardsOfARun; turn++)
                {
                    CardOffer offer = CardOffers.Personal(seed, 0, turn, 0, taken, dealt);
                    if (Three(offer).Any(c => c == CardId.None)) few[turn]++;
                    taken |= CardOffers.Bit(offer.A);
                }
            }
            Check("L-30", "a new player chooses from three cards in every one of the seven turns of a run", few.Sum() == 0, new Map { ["runs of 1,000 with fewer than three, turn by turn"] = few });
            var thresholds = new List<string>();
            foreach (CardId card in ClosedAtFirst)
            {
                CardUnlock unlock = CardUnlocks.Of(card, Shell.Config.Cards);
                if (unlock == null) { thresholds.Add(card + " has no challenge"); continue; }
                if (Done(1, unlock.challenge).Of(unlock.challenge) != 1) thresholds.Add(card + ": nothing counts for " + unlock.challenge);
                if (CardUnlocks.IsOpen(card, Shell.Config.Cards, Done(unlock.count - 1, unlock.challenge)) || !CardUnlocks.IsOpen(card, Shell.Config.Cards, Done(unlock.count, unlock.challenge))) thresholds.Add(card + " does not open at " + unlock.count);
                _here["challenge of " + card] = unlock.challenge + " " + unlock.count;
            }
            Check("RP-13", "each closed card stays closed with one too few and opens with the last one", thresholds.Count == 0, thresholds);

            Check("replay UI", "the menu begins with the run and has the match on its own, the collection and the sheet of the day; nothing is new yet",
                Plain(Focused()) == Plain(UiText.Run(Stages)) && MenuHas(UiText.Single) && MenuHas(UiText.Collection) && MenuHas(UiText.Daily) && Shell.NewCards == 0u, MenuTexts());
            yield return JudgeAtAllSizes("nights-menu");

            // The three boards -----------------------------------------------------------------------------------------------
            yield return Press(Key.Enter);
            GzScreen boards = Shell.Menu.Top;
            Check("replay UI", "a run asks for the kind of night first; for a new player the mild one has the focus and says so, and the third one says what it wants",
                boards is DifficultyScreen && UiText.Nights.All(MenuHas) && MenuHas(UiText.HardLocked) && MenuHas(UiText.GoodForFirst) && Focused().Contains(UiText.Nights[RunVariant.Easy]), new Map { ["focus"] = Focused(), ["says"] = MenuTexts() });
            yield return JudgeAtAllSizes("nights-boards");
            yield return Press(Key.RightArrow);
            yield return Press(Key.RightArrow);
            bool on = Focused().Contains(UiText.Nights[RunVariant.Hard]);
            yield return Press(Key.Enter);
            bool stays = Shell.Menu.Top == boards;
            yield return Tap(Key.Digit3);
            yield return Seconds(0.3f);
            Check("RP-04", "the third night stays closed, with Enter and with 3", on && stays && Shell.Menu.Top == boards && !me.MayPlay(RunVariant.Hard), Focused());
            yield return Shot("nights-closed");
            yield return Press(Key.Escape);
            Check("replay UI", "Esc goes back to the menu", Shell.Menu.Top is MainMenuScreen, Shell.Menu.Top?.GetType().Name);
            yield return WalkTo(UiText.Run(Stages));
            yield return Press(Key.Enter);
            yield return Seconds(0.4f);
            yield return Tap(Key.Digit1);
            yield return Seconds(0.3f);
            Check("replay UI", "1 takes the easy night, the profile keeps that, and three cards follow", AtTheStartingCards && me.lastDifficulty == RunVariant.Easy && File.Exists(ProfilePath), Shell.Menu.Top?.GetType().Name);
            List<CardId> first = CardsOnTheTable();
            yield return Shot("nights-opening");
            yield return Tap(Key.R);
            yield return Seconds(0.3f);
            List<CardId> second = CardsOnTheTable();
            Check("RP-12", "the three cards before the run and the three after a change are open ones", first.Count == 3 && second.Count == 3 && first.Concat(second).All(c => Has(own, c)), string.Join(",", first) + " -> " + string.Join(",", second));
            MatchSession old = Session;
            yield return TakeFirstCard();
            yield return Arrive(old, 0);
            Check("replay UI", "the loading screen says which night it is", _wayThere.Any(t => t.Contains(Plain(UiText.NightIs(RunVariant.Easy)))), _wayThere);
            NumbersOfTheNight("Dạo Đêm from the menu", RunVariant.Easy, own);
            yield return ToTheMenu();

            // A kept run keeps its night -----------------------------------------------------------------------------------------
            Shell.Choose();
            Shell.Run.Saves = true;
            Shell.Run.BeginAt(21, 2, WeaponId.Rifle, new RunVariant(RunVariant.Easy, own));
            RunCarry kept = Shell.Run.Carry;
            Shell.Run.StageEnded(MatchResult.StageCleared, kept);
            Shell.Run.Leave();
            Shell.Profile.Edit(p => { p.progress.Speakers = 3; p.lastDifficulty = RunVariant.Normal; });
            Shell.ShowMainMenu();
            yield return Seconds(0.7f);
            Check("replay UI", "a new card shows as a number on \"Bộ thẻ\"", Has(Shell.OwnCards, CardId.C02) && Shell.NewCards == CardOffers.Bit(CardId.C02) && MenuHas("1"), MenuTexts());
            yield return JudgeAtAllSizes("nights-menu-new-card");
            bool offered = Plain(Focused()) == GoOn(RunVariant.Easy);
            old = Session;
            yield return Press(Key.Enter);
            yield return Arrive(old, 1);
            Check("RP-06", "\"Chơi tiếp\" goes on with the night of the kept run, and the profile follows it", offered && Shell.Run.Carry.Difficulty == RunVariant.Easy && me.lastDifficulty == RunVariant.Easy, Shell.Run.Carry.Difficulty);
            NumbersOfTheNight("RP-06: a kept Dạo Đêm after a card has been opened", RunVariant.Easy, own);
            yield return ToTheMenu();

            // An easy night that is won opens cards but not the third night ---------------------------------------------------------
            Shell.Profile.Edit(p => p.progress = new ChallengeProgress { Speakers = 3, Helmets = 4, Headshots = 119, CloseKills = 149 });
            uint before = Shell.OwnCards;
            yield return WinTheLastStage(RunVariant.Easy);
            Check("RP-04", "an easy night that is won does not open the third one", me.wins[RunVariant.Easy] == 1 && me.wins[RunVariant.Normal] == 0 && !me.MayPlay(RunVariant.Hard), string.Join("/", me.wins));
            Check("RP-13", "one more head and one more close kill in the match open their cards on the results, for the next run", !Has(before, CardId.C14) && Has(Shell.OwnCards, CardId.C14) && Has(Shell.OwnCards, CardId.C05) && Has(Shell.Unlocked.Cards, CardId.C14),
                new Map { ["before"] = CardsIn(before), ["now"] = CardsIn(Shell.OwnCards), ["progress"] = me.progress.Helmets + "/" + me.progress.Speakers + "/" + me.progress.Headshots + "/" + me.progress.CloseKills });
            float shown = -1f;
            yield return Try(() => MenuTexts().Any(t => t.StartsWith(Word("Mở khóa:", "Unlocked:"), StringComparison.Ordinal)), 25f, (ok, s) => shown = ok ? s : -1f);
            Check("replay UI", "the results name what has been opened", shown >= 0f && MenuTexts().Any(t => t.StartsWith(Word("Mở khóa:", "Unlocked:"), StringComparison.Ordinal) && t.Contains(Plain(UiText.Card(CardId.C14)))), new Map { ["after"] = shown, ["says"] = MenuTexts() });
            yield return JudgeAtAllSizes("nights-unlocked");
            bool reached = false;
            for (int i = 0; i < 6 && !reached; i++)
            {
                yield return Press(i < 4 ? Key.RightArrow : Key.DownArrow);
                reached = Focused().Contains(UiText.Look);
            }
            if (!reached)
            {
                yield return Tap(Key.Tab);
                reached = Focused().Contains(UiText.Look);
            }
            Check("replay UI", "the keyboard reaches \"Xem\" beside the opened cards", reached, Focused());
            yield return LongestUnlocked();

            // A usual night that is won opens the third one ---------------------------------------------------------------------------
            yield return ToTheMenu();
            yield return WinTheLastStage(RunVariant.Normal);
            Check("RP-04", "the first usual night that is won opens the third one", me.wins[RunVariant.Normal] == 1 && me.MayPlay(RunVariant.Hard) && Shell.Unlocked.Hard, string.Join("/", me.wins));
            yield return Try(() => MenuTexts().Any(t => t.StartsWith(Word("Mở khóa:", "Unlocked:"), StringComparison.Ordinal)), 25f, (ok, s) => shown = ok ? s : -1f);
            Check("replay UI", "and the results say so", shown >= 0f && MenuTexts().Any(t => t.StartsWith(Word("Mở khóa:", "Unlocked:"), StringComparison.Ordinal) && t.Contains(UiText.Nights[RunVariant.Hard])), MenuTexts());
            yield return Judge("nights-hard-opened");
            yield return PictureOfTheTrip("nights-picture");

            // The collection ------------------------------------------------------------------------------------------------------------
            yield return ToTheMenu();
            yield return Collected();

            // The third night -----------------------------------------------------------------------------------------------------------
            yield return WalkTo(UiText.Run(Stages), Key.UpArrow);
            yield return Press(Key.Enter);
            yield return Seconds(0.4f);
            Check("replay UI", "all three nights are open now, and the last one that was played has the focus", Shell.Menu.Top is DifficultyScreen && !MenuHas(UiText.HardLocked) && Focused().Contains(UiText.Nights[RunVariant.Normal]), MenuTexts());
            yield return JudgeAtAllSizes("nights-boards-open");
            yield return Tap(Key.Digit3);
            yield return Seconds(0.3f);
            old = Session;
            uint now = Shell.OwnCards;
            yield return TakeFirstCard();
            yield return Arrive(old, 0);
            Check("replay UI", "the loading screen says which night it is, also for the third one", _wayThere.Any(t => t.Contains(Plain(UiText.NightIs(RunVariant.Hard)))), _wayThere);
            NumbersOfTheNight("Thức Trắng from the menu", RunVariant.Hard, now);
            yield return ToTheMenu();
            File.WriteAllText(ProfilePath + ".qa", File.ReadAllText(ProfilePath));
        }

        /// <summary>The game was closed and started again: nights, cards and the last choice are still there.</summary>
        private IEnumerator NightsAfterARestart()
        {
            yield return TheMenu();
            PlayerProfile me = Shell.Profile.Current;
            string truth = File.ReadAllText(ProfilePath + ".qa");
            Check("RP-15", "the second start finds the profile as the first one left it", me.ToJson() == truth && !Shell.Profile.FoundBroken && !Shell.Profile.Failed, me.ToJson().Substring(0, Math.Min(400, me.ToJson().Length)));
            Check("RP-04", "the third night is still open, and it is the one that was played last", me.MayPlay(RunVariant.Hard) && me.NextDifficulty == RunVariant.Hard && Shell.NextVariant.Difficulty == RunVariant.Hard, string.Join("/", me.wins));
            yield return WalkTo(UiText.Run(Stages), Key.UpArrow);
            yield return Press(Key.Enter);
            yield return Seconds(0.3f);
            Check("replay UI", "the boards begin with the night of the last time", Shell.Menu.Top is DifficultyScreen && Focused().Contains(UiText.Nights[RunVariant.Hard]), Focused());
            yield return Press(Key.Escape);
            File.Delete(ProfilePath + ".qa");
        }

        /// <summary>The last stage in the match of the session itself, because only that one counts for the profile. The player is a careful shot who cannot die.</summary>
        private IEnumerator WinTheLastStage(byte difficulty)
        {
            MatchSession old = Session;
            Shell.Choose();
            Shell.Run.Saves = true;
            Shell.Run.BeginAt(5, Stages, WeaponId.Rifle, new RunVariant(difficulty, Shell.OwnCards));
            Shell.LoadStage(Shell.Run.Stage);
            yield return Arrive(old, Stages - 1);
            yield return PlayedByAPerson();
            Check("CT-03", UiText.Nights[difficulty] + ": the last stage can be won", View.Match.Result == MatchResult.Won, new Map { ["result"] = View.Match.Result, ["seconds"] = View.Match.Elapsed, ["his kills"] = Me.Stats.Kills, ["heads"] = Me.Stats.Headshots });
            yield return Until(() => Shell.Menu.Top is ResultsScreen, 15f, "the results");
            yield return Seconds(1.2f);
        }

        private IEnumerator PlayedByAPerson()
        {
            _noZombies = false;
            Sim.Context.Debug.Invulnerable = true;
            Sim.Context.Debug.InfiniteReserve = true;
            Runner.SetBrain(_me, new Person(Sim, _me, "person sprint=1"));
            yield return Advance(1500f, stepsPerFrame: 120);
        }

        /// <summary>How many different colours a picture has, looked at in a grid of points.</summary>
        private static int Colours(Texture2D picture)
        {
            var seen = new HashSet<int>();
            Color32[] all = picture.GetPixels32();
            for (int i = 0; i < all.Length; i += 37) seen.Add(all[i].r << 16 | all[i].g << 8 | all[i].b);
            return seen.Count;
        }

        private static int ColoursOf(RenderTexture texture, string file)
        {
            var copy = new Texture2D(texture.width, texture.height, TextureFormat.RGB24, false);
            RenderTexture active = RenderTexture.active;
            RenderTexture.active = texture;
            copy.ReadPixels(new Rect(0f, 0f, texture.width, texture.height), 0, 0);
            RenderTexture.active = active;
            int colours = Colours(copy);
            if (file != null) File.WriteAllBytes(file, copy.EncodeToPNG());
            Destroy(copy);
            return colours;
        }

        private static Map Seen(VisualElement e) => new Map
        {
            ["type"] = e.GetType().Name, ["classes"] = string.Join(" ", e.GetClasses()), ["layout"] = e.layout, ["world"] = e.worldBound, ["display"] = e.resolvedStyle.display, ["opacity"] = e.resolvedStyle.opacity,
            ["visibility"] = e.resolvedStyle.visibility, ["background"] = e.resolvedStyle.backgroundColor, ["children"] = e.childCount
        };

        /// <summary>The picture of a won run, taken apart: what is in its panel, and when something of it appears in the texture.</summary>
        private IEnumerator PictureTakenApart()
        {
            yield return Until(() => Shell != null && Shell.Menu != null && !Shell.IsLoading, LoadTimeout, "the menu");
            yield return WonRunUpToTheResults();
            for (int i = 0; i < 5 && !Focused().Contains(UiText.TripPicture); i++) yield return Press(Key.RightArrow);
            yield return Press(Key.Enter);
            yield return Seconds(1f);
            Transform host = Shell.transform.Find("Trip picture");
            Check("replay UI", "the page of the picture has a panel of its own", host != null, Shell.Menu.Top?.GetType().Name);
            if (host == null) yield break;
            var document = host.GetComponent<UIDocument>();
            RenderTexture texture = document.panelSettings.targetTexture;
            var tree = new List<object>();
            foreach (VisualElement e in document.rootVisualElement.Query<VisualElement>().ToList().Take(40)) tree.Add(Seen(e));
            _here["document"] = new Map
            {
                ["settings are its own"] = document.panelSettings != Shell.Panel, ["texture"] = texture != null ? texture.width + "x" + texture.height + " " + texture.graphicsFormat : "none", ["parent"] = document.parentUI != null,
                ["panel is the one of the screen"] = document.rootVisualElement.panel == Shell.Menu.Top.panel, ["root is in a panel"] = document.rootVisualElement.panel != null, ["root"] = Seen(document.rootVisualElement),
                ["whole tree"] = document.rootVisualElement.panel != null ? Seen(document.rootVisualElement.panel.visualTree) : null
            };
            _here["tree"] = tree;
            if (texture == null) yield break;
            var steps = new List<object>();
            string File_(string name) => _shots == null ? null : Path.Combine(_shots, "picture-" + name + ".png");
            steps.Add(new Map { ["step"] = "as it is", ["colours"] = ColoursOf(texture, File_("0-as-it-is")) });
            VisualElement page = document.rootVisualElement.Children().FirstOrDefault();
            var words = new Label("QA 12345") { style = { fontSize = 80f, color = Color.white, position = Position.Absolute, left = 700f, top = 500f } };
            document.rootVisualElement.Add(words);
            for (int i = 0; i < 20; i++) yield return null;
            steps.Add(new Map { ["step"] = "a word on top of it", ["colours"] = ColoursOf(texture, File_("1-word")) });
            document.rootVisualElement.MarkDirtyRepaint();
            for (int n = 0; page != null && page.childCount > 0 && n < 14; n++)
            {
                VisualElement gone = page.ElementAt(page.childCount - 1);
                string what = gone.GetType().Name + " " + string.Join(" ", gone.GetClasses()) + " " + string.Join("/", Labels(gone).Take(2).Select(l => l.text));
                gone.RemoveFromHierarchy();
                for (int i = 0; i < 8; i++) yield return null;
                steps.Add(new Map { ["step"] = "without " + what, ["colours"] = ColoursOf(texture, File_("2-without-" + n)) });
            }
            _here["steps"] = steps;
        }

        /// <summary>
        /// Why the picture of a trip is empty in the build: panels that draw into a texture, each with one thing different, and what ends
        /// up in the texture.
        /// </summary>
        private IEnumerator PanelsInTextures()
        {
            yield return Until(() => Shell != null && Shell.Menu != null && Shell.Menu.Top != null && !Shell.IsLoading, LoadTimeout, "the menu");
            var rows = new List<object>();
            foreach (string kind in new[] { "as the game does it", "no clear colour", "linear texture", "pointer as usual", "enabled first", "no classes", "old panel settings", "one frame later", "sorted last" })
            {
                var texture = new RenderTexture(1920, 1080, 24, RenderTextureFormat.Default, kind == "linear texture" ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.Default) { name = "QA " + kind };
                PanelSettings settings = kind == "old panel settings" ? ScriptableObject.CreateInstance<PanelSettings>() : Instantiate(Shell.Panel);
                if (kind == "old panel settings") settings.themeStyleSheet = Shell.Panel.themeStyleSheet;
                settings.targetTexture = texture;
                settings.clearColor = kind != "no clear colour";
                settings.colorClearValue = Color.blue;
                if (kind == "sorted last") settings.sortingOrder = 100f;
                if (kind != "pointer as usual") settings.SetScreenToPanelSpaceFunction(_ => new Vector2(float.NaN, float.NaN));
                var host = new GameObject("QA panel");
                host.SetActive(kind == "enabled first");
                var document = host.AddComponent<UIDocument>();
                document.panelSettings = settings;
                host.SetActive(true);
                if (kind == "one frame later") yield return null;
                VisualElement root = document.rootVisualElement;
                var page = new VisualElement();
                if (kind != "no classes") page.AddToClassList("gz-root");
                page.StretchToParentSize();
                var box = new VisualElement();
                (box.style.width, box.style.height, box.style.backgroundColor) = (600f, 400f, Color.red);
                var words = new Label("Chuyến đi 12345") { style = { fontSize = 80f, color = Color.white } };
                page.Add(box);
                page.Add(words);
                root.Add(page);
                for (int i = 0; i < 12; i++) yield return null;
                yield return Seconds(0.3f);
                var copy = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                RenderTexture active = RenderTexture.active;
                RenderTexture.active = texture;
                copy.ReadPixels(new Rect(0f, 0f, 1920f, 1080f), 0, 0);
                RenderTexture.active = active;
                copy.Apply();
                rows.Add(new Map
                {
                    ["kind"] = kind, ["colours"] = Colours(copy), ["pixel in the box"] = copy.GetPixel(200, 1080 - 200), ["pixel beside it"] = copy.GetPixel(1500, 200), ["panel"] = root.panel != null,
                    ["same root"] = document.rootVisualElement == root, ["root"] = root.layout, ["box"] = box.worldBound, ["words"] = words.worldBound, ["visible tree"] = root.panel?.visualTree.layout,
                    ["children of the root"] = root.childCount, ["scale"] = root.panel?.scaledPixelsPerPoint, ["colour of the box"] = box.resolvedStyle.backgroundColor, ["display"] = root.resolvedStyle.display,
                    ["opacity"] = root.resolvedStyle.opacity
                });
                if (_shots != null) File.WriteAllBytes(Path.Combine(_shots, "panel-" + kind.Replace(' ', '-') + ".png"), copy.EncodeToPNG());
                Destroy(copy);
                host.SetActive(false);
                settings.targetTexture = null;
                Destroy(host);
                Destroy(settings);
                texture.Release();
                Destroy(texture);
                yield return null;
            }
            _here["panels"] = rows;
            _here["graphics"] = new Map { ["api"] = SystemInfo.graphicsDeviceType, ["threading"] = SystemInfo.renderingThreadingMode, ["scale mode"] = Shell.Panel.scaleMode, ["world"] = Shell.Panel.renderMode };
            Check("replay UI", "a panel with a texture of its own draws what is in it", rows.OfType<Map>().First()["colours"] is int seen && seen > 2, rows.OfType<Map>().First());
        }

        /// <summary>"Ảnh chuyến đi", saved beside the game. The button beside it opens a window of whoever sits here, so nobody presses it.</summary>
        private IEnumerator PictureOfTheTrip(string name)
        {
            for (int i = 0; i < 5 && !Focused().Contains(UiText.TripPicture); i++) yield return Press(Key.RightArrow);
            bool there = Focused().Contains(UiText.TripPicture);
            yield return Press(Key.Enter);
            Check("replay UI", "the results offer a picture of the trip", there && Shell.Menu.Top is PictureScreen, Shell.Menu.Top?.GetType().Name);
            if (!(Shell.Menu.Top is PictureScreen)) yield break;
            yield return Seconds(1f);
            yield return Judge(name);
            string folder = PictureScreen.Folder;
            var had = new HashSet<string>(Directory.Exists(folder) ? Directory.GetFiles(folder) : new string[0]);
            yield return Press(Key.Enter);
            float took = -1f;
            yield return Try(() => MenuTexts().Any(t => t.StartsWith(Plain(UiText.PictureSavedAs("")), StringComparison.Ordinal)), 15f, (ok, s) => took = ok ? s : -1f);
            string[] fresh = Directory.Exists(folder) ? Directory.GetFiles(folder).Where(f => !had.Contains(f)).ToArray() : new string[0];
            long bytes = fresh.Length > 0 ? new FileInfo(fresh[0]).Length : -1;
            Vector2Int size = default;
            int colours = 0;
            if (fresh.Length > 0)
            {
                var picture = new Texture2D(2, 2);
                if (picture.LoadImage(File.ReadAllBytes(fresh[0]))) (size, colours) = (new Vector2Int(picture.width, picture.height), Colours(picture));
                Destroy(picture);
                if (_shots != null) File.Copy(fresh[0], Path.Combine(_shots, name + "-saved" + Path.GetExtension(fresh[0])), true);
            }
            Check("replay UI", "\"Lưu ảnh\" puts one picture beside the game", took >= 0f && fresh.Length == 1 && size.x >= 1000, new Map { ["after"] = took, ["files"] = fresh, ["bytes"] = bytes, ["pixels"] = size });
            Check("replay UI", "there is something in the saved picture", colours > 100, colours + " colours");
            yield return Shot(name + "-told");
            yield return Press(Key.Escape);
            Check("replay UI", "Esc leads back to the results", Shell.Menu.Top is ResultsScreen, Shell.Menu.Top?.GetType().Name);
        }

        /// <summary>All cards with the arrows: every closed one says what it wants and how far it is, and what has been looked at is not new any more.</summary>
        private IEnumerator Collected()
        {
            yield return WalkToHalf(UiText.Collection);
            bool there = Plain(Focused()).StartsWith(Plain(UiText.Collection), StringComparison.Ordinal);
            uint fresh = Shell.NewCards;
            yield return Press(Key.Enter);
            Check("replay UI", "\"Bộ thẻ\" opens the collection, and it says how many are open", there && Shell.Menu.Top is CollectionScreen && MenuHas(UiText.CardsOpen(CardOffersOf(Shell.OwnCards), AllCards)), MenuTexts());
            if (!(Shell.Menu.Top is CollectionScreen)) yield break;
            yield return JudgeAtAllSizes("collection");
            for (int i = 0; i < AllCards; i++) yield return Press(Key.LeftArrow);
            var wrong = new List<string>();
            CardDef[] cards = Shell.Config.Cards.cards.Where(c => c.enabled).OrderBy(c => c.team).ThenBy(c => c.id.ToString(), StringComparer.Ordinal).ToArray();
            for (int i = 0; i < cards.Length; i++)
            {
                CardId card = cards[i].id;
                CardUnlock unlock = CardUnlocks.Of(card, Shell.Config.Cards);
                bool open = Has(Shell.OwnCards, card);
                bool says = open ? MenuHas(UiText.CardOpen) || MenuHas(UiText.CardNew) : MenuHas(UiText.Challenge(unlock, Shell.Config.Cards)) && MenuHas(UiText.ChallengeCount(unlock, Shell.Profile.Current.progress));
                if (!says || !MenuHas(UiText.Card(card))) wrong.Add(card + ": " + string.Join(" / ", MenuTexts().Skip(MenuTexts().Count - 8)));
                if (!open) yield return Judge("collection-closed-" + card);
                yield return Press(Key.RightArrow);
            }
            Check("replay UI", "every card can be reached with the arrows and says whether it is open or what it wants", wrong.Count == 0, wrong);
            yield return Press(Key.Escape);
            yield return Seconds(0.7f);
            Check("replay UI", "after a look at them no card is new any more", fresh != 0u && Shell.NewCards == 0u, CardsIn(fresh) + " -> " + CardsIn(Shell.NewCards));
        }

        // The run of the day ----------------------------------------------------------------------------------------------------------

        /// <summary>What a day has in store, whoever plays it: roads, doors and cards.</summary>
        private string PlanOf(int day)
        {
            ulong seed = DailyRun.SeedOf(day, RunContent.Version);
            MatchConfig rules = DailyRun.Variant.Apply(Shell.Config);
            var words = new List<string> { seed.ToString("x16") };
            for (int stage = 0; stage < Stages; stage++)
                for (int choices = 0; choices < 1 << stage; choices++)
                {
                    StagePlan plan = RunPlanner.Stage(seed, stage, (byte)choices, rules.Run);
                    words.Add(RunDirector.SceneFor(plan) + "/" + plan.Doors + "/" + plan.Mark);
                }
            for (int id = 0; id < 6; id++) for (int turn = 0; turn < 4; turn++) words.Add(string.Join(",", Three(CardOffers.Personal(seed, id, turn, 0, 0u, rules.Cards))));
            return string.Join(" ", words);
        }

        private IEnumerator DailyFromTheMenu()
        {
            yield return TheMenu();
            Check("RP-07", "the seeds of the two days in the design", DailyRun.SeedOf(20261227, 1) == 0x36627a8ab383e570UL && DailyRun.SeedOf(20261228, 1) == 0xd860538a7ea0f07dUL, DailyRun.SeedOf(20261227, 1).ToString("x16") + " " + DailyRun.SeedOf(20261228, 1).ToString("x16"));
            int evening = DailyRun.DayOf(new DateTime(2026, 12, 27, 16, 59, 59, DateTimeKind.Utc)), midnight = DailyRun.DayOf(new DateTime(2026, 12, 27, 17, 0, 0, DateTimeKind.Utc));
            Check("RP-07", "16:59:59 UTC is still the day, 17:00:00 the next one", evening == 20261227 && midnight == 20261228, evening + " " + midnight);
            Check("RP-10", "the two examples of the design", new RunScore(4, true, 5, 6, 1590.4, 8).Total == 5318 && new RunScore(1, false, 0, 0, 700, 3).Total == 850, new RunScore(4, true, 5, 6, 1590.4, 8).Total + " " + new RunScore(1, false, 0, 0, 700, 3).Total);
            Shell.UtcNow = () => Fixed;
            yield return Seconds(0.8f);
            Check("replay UI", "the sheet in the menu has the day and how long it lasts", Shell.Daily.Today == FixedDay && MenuHas(UiText.LongDay(FixedDay)) && MenuTexts().Any(t => t.StartsWith(Word("Chưa đi", "Not played yet"), StringComparison.Ordinal)), MenuTexts());
            yield return Press(Key.RightArrow);
            Check("replay UI", "the right arrow goes to the sheet", Focused().Contains(UiText.Daily), Focused());
            yield return Judge("daily-menu");
            yield return Press(Key.Enter);
            Check("replay UI", "Enter opens the run of the day: one turn, and what it costs", Shell.Menu.Top is DailyScreen && MenuHas(UiText.DailyFresh) && MenuHas(UiText.NoScores) && Focused().Contains(UiText.DailyGo), new Map { ["focus"] = Focused(), ["says"] = MenuTexts() });
            yield return JudgeAtAllSizes("daily-fresh");
            yield return Press(Key.Enter);
            yield return Seconds(0.3f);
            Check("replay UI", "it begins with three cards as well, and up to here the turn is not used", AtTheStartingCards && Shell.PlaysDaily && Shell.Profile.Current.Row(FixedDay) == null, Shell.Menu.Top?.GetType().Name);
            yield return Shot("daily-opening");
            MatchSession old = Session;
            yield return TakeFirstCard();
            yield return Arrive(old, 0);
            NumbersOfTheNight("the run of the day", RunVariant.Normal, RunVariant.EveryCard);
            Check("RP-08", "the seed of the run is the one of the day", Trip.Seed == DailyRun.SeedOf(FixedDay, RunContent.Version), Trip.Seed.ToString("x16"));
            DailyRow row = PlayerProfile.Parse(File.ReadAllText(ProfilePath), 0u, out bool complete)?.Row(FixedDay);
            Check("RP-09", "the row of the day is in the file as soon as the first stage has begun, open and with nothing in it", complete && row != null && !row.closed && row.score == 0 && row.stages == 0, File.ReadAllText(ProfilePath));
            File.WriteAllText(FileBeside("daily.qa"), PlanOf(FixedDay));
            yield return Shot("daily-stage-1", 0.5f);
            // Now the machine goes down in the middle of the stage.
            Write();
            yield return Seconds(0.3f);
            System.Diagnostics.Process.GetCurrentProcess().Kill();
        }

        /// <summary>The start after the crash, with another profile: cards have been opened since.</summary>
        private IEnumerator DailyAfterTheCrash()
        {
            yield return TheMenu();
            PlayerProfile me = Shell.Profile.Current;
            DailyRow row = me.Row(FixedDay);
            Check("RP-09", "after the crash the row of that day is there, closed and marked as left", row != null && row.closed && row.left && row.score == 0 && me.daily.Count == 1, me.ToJson());
            Check("RP-08", "a player with other cards has the same run on the same day: roads, doors, marks and offers", CardOffersOf(Shell.OwnCards) > 11 && PlanOf(FixedDay) == File.ReadAllText(FileBeside("daily.qa")), CardsIn(Shell.OwnCards));
            Shell.UtcNow = () => Fixed;
            Shell.ShowMainMenu();
            yield return Seconds(0.8f);
            Check("replay UI", "the sheet says that the day has been played", MenuTexts().Any(t => t.StartsWith(Word("Đã đi", "Done"), StringComparison.Ordinal)), MenuTexts());
            string file = File.ReadAllText(ProfilePath);
            yield return Press(Key.RightArrow);
            yield return Press(Key.Enter);
            Check("replay UI", "the board offers to play it again without points", Shell.Menu.Top is DailyScreen && Focused().Contains(UiText.DailyAgain) && MenuHas(UiText.DailyPractice), new Map { ["focus"] = Focused(), ["says"] = MenuTexts() });
            yield return JudgeAtAllSizes("daily-done");
            yield return Press(Key.Enter);
            yield return Seconds(0.3f);
            MatchSession old = Session;
            yield return TakeFirstCard();
            yield return Arrive(old, 0);
            Check("RP-09", "the second time is practice, and the HUD says so", Shell.Daily.Practice && HudTexts().Any(t => t.Contains(UiText.PracticePlate)), HudTexts());
            yield return Shot("daily-practice", 0.3f);
            yield return LeaveTheRun(UiText.LeavePracticeNote, "daily-leave-practice");
            Check("RP-09", "practice leaves the row of the day alone", File.ReadAllText(ProfilePath) == file && !File.Exists(FileBeside("run-daily.json")), File.ReadAllText(ProfilePath) == file);

            // The next day: the whole way, with points.
            Shell.UtcNow = () => Fixed.AddDays(1);
            yield return Seconds(0.8f);
            Check("RP-11", "the next day has a turn again", Shell.Daily.State == DailyState.Fresh && MenuTexts().Any(t => t.StartsWith(Word("Chưa đi", "Not played yet"), StringComparison.Ordinal)), MenuTexts());
            yield return Press(Key.RightArrow);
            yield return Press(Key.Enter);
            yield return Press(Key.Enter);
            yield return Seconds(0.3f);
            old = Session;
            yield return TakeFirstCard();
            int countered = 0;
            float seconds = 0f;
            for (int stage = 0; stage < Stages; stage++)
            {
                yield return Arrive(old, stage);
                if (stage == 1)
                {
                    // Between two stages: what a third start of the game would find.
                    File.Copy(FileBeside("run-daily.json"), FileBeside("run-daily.qa"), true);
                    File.Copy(ProfilePath, ProfilePath + ".qa", true);
                    DailyRow open = me.Row(DailyRun.DayOf(Fixed.AddDays(1)));
                    Check("RP-09", "after the first stage the row has its points and is still open", open != null && !open.closed && open.stages == 1 && open.score == Math.Max(0, 1000 + 50 * open.countered - 50 * open.downs), me.ToJson());
                }
                old = Session;
                yield return PlayedByAPerson();
                countered += _events.Count(e => e.Type == GameplayEventType.SpecialKilled && e.Param2 == 1);
                seconds += View.Match.Elapsed;
                if (View.Match.Result != (stage + 1 < Stages ? MatchResult.StageCleared : MatchResult.Won)) throw new InvalidOperationException("Stage " + (stage + 1) + " ended with " + View.Match.Result + " " + View.Match.Reason);
            }
            int downs = Enumerable.Range(0, 6).Sum(id => View.Survivor(id).Stats.TimesDowned), escaped = View.Match.EscapedCount;
            int points = Math.Max(0, 4000 + 200 * escaped + 50 * countered + 2 * (int)Math.Max(0.0, Math.Floor(1800.0 - seconds)) - 50 * downs);
            yield return Until(() => Shell.Menu.Top is ResultsScreen, 15f, "the results of the run of the day");
            yield return Seconds(1.2f);
            row = me.Row(DailyRun.DayOf(Fixed.AddDays(1)));
            Check("RP-10", "the points of a whole run: stages, people on the bus, special zombies brought down the right way, spare seconds, downs",
                row != null && row.closed && row.won && Math.Abs(row.score - points) <= 2 && row.escaped == escaped && row.countered == countered, new Map { ["row"] = row?.score, ["counted here"] = points, ["escaped"] = escaped, ["countered"] = countered + " and " + row?.countered, ["seconds"] = seconds, ["downs"] = downs });
            Check("replay UI", "the results have the points, part by part", MenuTexts().Any(t => t.Contains(Plain(UiText.Points(row?.score ?? 0))) && t.StartsWith(Word("Chặng +", "Stages +"), StringComparison.Ordinal)), MenuTexts());
            yield return JudgeAtAllSizes("daily-results");
            yield return PictureOfTheTrip("daily-picture");
            yield return ToTheMenu();
            Check("replay UI", "the sheet has the points of today", MenuTexts().Any(t => t.StartsWith(Word("Đã đi", "Done"), StringComparison.Ordinal) && t.Contains(Plain(UiText.Points(row?.score ?? 0)))), MenuTexts());

            yield return ClockBackAndForth();
            // For the third start: the game was closed between two stages.
            File.Copy(FileBeside("run-daily.qa"), FileBeside("run-daily.json"), true);
            File.Copy(ProfilePath + ".qa", ProfilePath, true);
            Shell.Profile.KeepFile();
        }

        /// <summary>RP-11: seventy starts with the clock forty days back and thirty days ahead.</summary>
        private IEnumerator ClockBackAndForth()
        {
            PlayerProfile me = Shell.Profile.Current;
            var wrong = new List<string>();
            int errors = _errorCount;
            for (int i = 0; i < 70; i++)
            {
                DateTime at = Fixed.AddDays(i < 40 ? -i : i - 39);
                Shell.UtcNow = () => at;
                Shell.Choose(daily: true);
                int day = Shell.Daily.Today;
                bool had = me.Row(day) != null;
                Shell.Daily.Choose();
                Shell.Daily.Begin();
                if (Shell.Daily.Practice != had) wrong.Add(day + " practice " + Shell.Daily.Practice + " although the row was " + (had ? "there" : "missing"));
                if (!had && me.Row(day) == null) wrong.Add(day + " has no row");
                Shell.Daily.Run.Leave();
                Shell.Daily.Check();
                if (me.daily.Count > PlayerProfile.MostDays || me.daily.Select(r => r.day).Distinct().Count() != me.daily.Count) wrong.Add(day + ": " + me.daily.Count + " rows");
                if (me.daily.Zip(me.daily.Skip(1), (a, b) => a.day > b.day).Any(sorted => !sorted)) wrong.Add(day + ": not in order");
                if (i % 10 == 0) yield return null;
            }
            Check("RP-11", "the clock goes back and forth: no error, one row a day, thirty at most, the newest first", wrong.Count == 0 && _errorCount == errors && me.daily.Count == PlayerProfile.MostDays, new Map { ["wrong"] = wrong.Take(10).ToList(), ["rows"] = me.daily.Count, ["errors"] = _errorCount - errors });
            DateTime last = Fixed.AddDays(1);
            Shell.UtcNow = () => last;
            Shell.Choose();
            Shell.ShowMainMenu();
            yield return Seconds(0.7f);
            yield return Press(Key.RightArrow);
            yield return Press(Key.Enter);
            yield return JudgeAtAllSizes("daily-full");
            yield return Press(Key.Escape);
        }

        /// <summary>The game was closed between two stages of the run of the day.</summary>
        private IEnumerator DailyGoesOn()
        {
            yield return TheMenu();
            PlayerProfile me = Shell.Profile.Current;
            int day = DailyRun.DayOf(Fixed.AddDays(1));
            Shell.UtcNow = () => Fixed.AddDays(1);
            yield return Seconds(0.8f);
            Check("replay UI", "the sheet says that a run is waiting", Shell.Daily.State == DailyState.Waiting && MenuHas(UiText.DailyWaiting), MenuTexts());
            yield return Press(Key.RightArrow);
            yield return Press(Key.Enter);
            Check("replay UI", "the board offers to go on", Shell.Menu.Top is DailyScreen && Focused().Contains(UiText.DailyGoOn) && MenuHas(UiText.DailyWaits(me.Row(day), 1, Stages, day)), new Map { ["focus"] = Focused(), ["says"] = MenuTexts() });
            yield return JudgeAtAllSizes("daily-waiting");
            yield return Press(Key.Escape);
            // On another day there is a second button.
            Shell.UtcNow = () => Fixed.AddDays(3);
            yield return Seconds(0.8f);
            yield return Press(Key.RightArrow);
            yield return Press(Key.Enter);
            Check("replay UI", "days later it can go on or be given up for the run of today", Shell.Menu.Top is DailyScreen && MenuHas(UiText.DailyGiveUp) && Focused().Contains(UiText.DailyGoOn), MenuTexts());
            yield return JudgeAtAllSizes("daily-waiting-older");
            // It stands right below "go on", so it asks first.
            yield return WalkTo(UiText.DailyGiveUp);
            yield return Press(Key.Enter);
            Check("replay UI", "\"Bỏ, sang hôm nay\" asks first, says what the points are and stands on \"Ở lại\"", Shell.Menu.Top is ConfirmDialog && MenuSays(UiText.DailyGiveUpAsk(me.Row(day))) && MenuSays(Plain(UiText.DailyGiveUpNote(me.Row(day)))) && Focused() == UiText.Stay,
                new Map { ["focus"] = Focused(), ["says"] = MenuTexts() });
            yield return JudgeAtAllSizes("daily-give-up");
            yield return Press(Key.Enter);
            Check("replay UI", "Enter there gives nothing up", Shell.Menu.Top is DailyScreen && Shell.Daily.State == DailyState.Waiting && me.Row(day) != null && !me.Row(day).closed, new Map { ["state"] = Shell.Daily.State, ["says"] = MenuTexts() });
            yield return WalkTo(UiText.DailyGoOn, Key.UpArrow);
            RunCarry kept = new RunSaveStore(FileBeside("run-daily.json"), GameZombie.Net.ConfigHash.Of(Shell.Config, null), Shell.Config).Peek();
            MatchSession old = Session;
            yield return Press(Key.Enter);
            yield return Arrive(old, 1);
            if (kept != null) Same("after \"Chơi tiếp\" of the run of the day", kept);
            Check("RP-09", "it goes on for the points of its own day", !Shell.Daily.Practice && Shell.Daily.Day == day && !File.Exists(FileBeside("run-daily.json")), new Map { ["practice"] = Shell.Daily.Practice, ["day"] = Shell.Daily.Day });
            yield return LeaveTheRun(UiText.LeaveDailyNote, "daily-leave");
            DailyRow row = me.Row(day);
            Check("RP-09", "leaving in the middle of a stage closes the row with the points of the stages before", row != null && row.closed && row.left && row.stages == 1 && row.score > 0, me.ToJson());
            foreach (string name in new[] { "daily.qa", "run-daily.qa", "profile.json.qa" }) if (File.Exists(FileBeside(name))) File.Delete(FileBeside(name));
        }

        // The file of the profile -------------------------------------------------------------------------------------------------------

        /// <summary>RP-15: whatever is in the file, the menu works. -qa-expect broken, partly, readonly, locked or auto says what qa.py has put there.</summary>
        private IEnumerator OddProfiles()
        {
            string kind = _args.Text("-qa-expect", "broken");
            yield return Until(() => Shell != null && !Shell.IsLoading && Shell.Menu.Top != null, LoadTimeout, "the game");
            PlugIn();
            PlayerProfile me = Shell.Profile.Current;
            _here["profile"] = me.ToJson();
            _here["kind"] = kind;
            if (kind == "auto")
            {
                Shell.Profile.Edit(p => { p.wins[RunVariant.Normal] = 7; p.lastDifficulty = RunVariant.Hard; });
                Check("RP-15", "started with an option of the automation the profile is only in memory", !Shell.Profile.Failed && !Shell.Profile.FoundBroken, me.wins[RunVariant.Normal]);
                yield break;
            }
            yield return Seconds(0.6f);
            Check("RP-15", kind + ": the game comes to its menu", Shell.Menu.Top is MainMenuScreen, Shell.Menu.Top?.GetType().Name);
            switch (kind)
            {
                case "broken":
                    Check("RP-15", "broken: the menu says so once, the old file is kept and a new profile begins", MenuHas(UiText.ProfileBroken) && File.Exists(FileBeside("profile.bad.json")) && me.wins.Sum() == 0 && CardOffersOf(Shell.OwnCards) == 11, MenuTexts());
                    yield return JudgeAtAllSizes("profile-broken");
                    Shell.ShowMainMenu();
                    yield return Seconds(0.4f);
                    Check("RP-15", "broken: the next menu does not mention it", !MenuHas(UiText.ProfileBroken));
                    break;
                case "partly":
                    Check("RP-15", "partly: a wrong value costs only itself", !MenuHas(UiText.ProfileBroken) && me.lastDifficulty == RunVariant.Normal && me.wins[0] == 2 && me.progress.Headshots == 0 && me.progress.Speakers == 3 && me.daily.Count == 1 && me.daily[0].score == 4321, me.ToJson());
                    break;
                case "upgrade":
                    // settings.json and run.json of build 5 lie beside the game: what he has set stays, and the run of the older rules is not offered.
                    GameSettings kept = Shell.Settings.Current;
                    Check("RP-15", "after an update the settings of the older build are used", Mathf.Approximately(kept.mouseSensitivity, 1.35f) && kept.masterVolume == 55 && kept.brightness == 62 && kept.qualityTier == GraphicsTier.Medium && kept.playerName == "Cô Ba" && kept.specialsLearned == 6 && !kept.motionBlur,
                        kept.ToJson());
                    Check("RP-15", "after an update a run of the older rules is not offered", !MenuTexts().Any(t => t.StartsWith(Word("Chơi tiếp", "Continue"), StringComparison.OrdinalIgnoreCase)), MenuTexts().ToList());
                    yield return Shot("menu-after-update");
                    AsBefore("build 5");
                    break;
                case "from51":
                    // The files of 5.1: only what is new may have changed.
                    GameSettings now = Shell.Settings.Current;
                    Check("RP-15", "after an update the settings of 5.1 are used", Mathf.Approximately(now.mouseSensitivity, 1.35f) && now.masterVolume == 55 && now.brightness == 62 && now.qualityTier == GraphicsTier.Medium && now.playerName == "Cô Ba" && now.motionBlur && now.micMode == MicMode.Hold && now.micThreshold == 35,
                        now.ToJson());
#if QA_VOICE
                    Check("VC-03", "whoever had the microphone on for the zombies in 5.1 is not heard by other people before he wants it", !now.voiceToTeam && now.voiceVolume == 100 && !Shell.Voice.View.ToTeam, new Map { ["to the team"] = now.voiceToTeam, ["volume"] = now.voiceVolume });
#endif
                    Check("RP-15", "the profile of 5.1 goes on: both nights won, the third one open", me.wins[0] == 1 && me.wins[1] == 1 && me.progress.Headshots == 77 && me.progress.Speakers == 3 && me.MayPlay(RunVariant.Hard), me.ToJson());
                    string rules = Regex.Match(File.ReadAllText(FileBeside("run.json")), "\"contentHash\"\\s*:\\s*\"([0-9a-f]+)\"").Groups[1].Value, own = GameZombie.Net.ConfigHash.Of(Shell.Config, null).ToString("x16");
                    bool offers = MenuTexts().Any(t => t.StartsWith(Word("Chơi tiếp", "Continue"), StringComparison.OrdinalIgnoreCase));
                    Check("RP-15", "a trip that was begun in 5.1 goes on if the rules are the same, and is not offered if they are not", offers == (rules == own), new Map { ["rules of the trip"] = rules, ["rules of this build"] = own, ["offered"] = offers, ["says"] = MenuTexts().ToList() });
                    yield return Shot("menu-after-5.1");
                    AsBefore("5.1");
                    break;
#if QA_CARDS24 && QA_KEYS && QA_LANG
                case "from53":
                    // The files of 5.3 of somebody who plays in English with keys of his own, talks to the others and was in the middle of the run of the day.
                    GameSettings his = Shell.Settings.Current;
                    Check("RP-15", "after an update the settings of 5.3 are used", Mathf.Approximately(his.mouseSensitivity, 1.35f) && his.masterVolume == 55 && his.brightness == 62 && his.qualityTier == GraphicsTier.Medium && his.playerName == "Cô Ba" && his.motionBlur && his.micMode == MicMode.Hold
                        && his.voiceToTeam && his.voiceVolume == 80 && Mathf.Approximately(his.padSensitivity, 1.2f) && his.padInvertY && !his.aimAssist && !his.rumble, his.ToJson());
                    Check("LANG", "after an update from 5.3 the game speaks English as before", InEnglish && Shell.Language == GameLanguage.En && MenuHas("Settings") && !MenuHas("Cài đặt"), new Map { ["language"] = Shell.Language, ["says"] = MenuTexts().ToList() });
                    KeyMap keys = Shell.Devices.Keys;
                    Check("KEYS", "after an update from 5.3 his keys are where he put them", keys[KeyAction.Reload] == "<Keyboard>/k" && keys[KeyAction.Mark] == "<Mouse>/backButton" && keys[KeyAction.Forward] == "<Keyboard>/s" && keys[KeyAction.Back] == "<Keyboard>/w", keys.ToText());
                    Check("RP-15", "the profile of 5.3 goes on: the 15 cards are his, the nine new ones are to be earned, nothing of it is called new", me.wins[0] == 2 && me.wins[1] == 1 && me.MayPlay(RunVariant.Hard) && CardOffersOf(Shell.OwnCards) == 15 && Shell.NewCards == 0u
                        && new[] { CardId.C02, CardId.C03, CardId.C05, CardId.C14 }.All(c => Has(Shell.OwnCards, c)), new Map { ["cards"] = CardsIn(Shell.OwnCards), ["new"] = CardsIn(Shell.NewCards), ["profile"] = me.ToJson() });
                    DailyRow today = me.Row(Shell.Daily.Today);
                    Check("RP-11", "the run of the day that was open in 5.3 has its final points, and the day before is still in the list", today != null && today.closed && today.left && today.score == 900 && me.daily.Count == 2 && me.daily[1].score == 3210 && Shell.Daily.State == DailyState.Done,
                        new Map { ["state"] = Shell.Daily.State.ToString(), ["profile"] = me.ToJson() });
                    string itsRules = File.Exists(FileBeside("run.json")) ? Regex.Match(File.ReadAllText(FileBeside("run.json")), "\"contentHash\"\\s*:\\s*\"([0-9a-f]+)\"").Groups[1].Value : "none", ours = GameZombie.Net.ConfigHash.Of(Shell.Config, null).ToString("x16");
                    bool goesOn = MenuTexts().Any(t => t.StartsWith("Continue", StringComparison.OrdinalIgnoreCase));
                    Check("RP-15", "a trip that was begun in 5.3 is not offered, because the rules are others", goesOn == (itsRules == ours), new Map { ["rules of the trip"] = itsRules, ["rules of this build"] = ours, ["offered"] = goesOn });
                    yield return Shot("menu-after-5.3");
                    Shell.Menu.Open(new DailyScreen(Shell));
                    yield return Seconds(0.7f);
                    Check("replay UI", "the board of the day says what became of the open run", today != null && MenuTexts().Any(t => t.Contains(Plain(UiText.DailyLost(today)))), MenuTexts());
                    yield return JudgeAtAllSizes("daily-after-5.3");
                    Shell.Menu.CloseTop();
                    Shell.Menu.Open(new CollectionScreen(Shell));
                    yield return Seconds(0.5f);
                    Check("replay UI", "the collection says 15 of 24", MenuHas(UiText.CardsOpen(15, 24)), MenuTexts());
                    yield return JudgeAtAllSizes("collection-after-5.3");
                    Shell.Menu.CloseTop();
                    yield return Seconds(0.3f);
                    break;
#endif
                case "readonly":
                case "locked":
                    Check("RP-15", kind + ": what is in the file " + (kind == "locked" ? "cannot be read and is left alone" : "is used"), kind == "locked" ? Shell.Profile.Failed && me.wins.Sum() == 0 : me.wins[1] == 1 && me.MayPlay(RunVariant.Hard), me.ToJson());
                    break;
            }
            // Through the boards, as somebody does who does not know about files.
            yield return WalkTo(UiText.Run(Stages), Key.UpArrow);
            yield return Press(Key.Enter);
            yield return Seconds(0.4f);
            yield return Tap(Key.Digit1);
            yield return Seconds(0.3f);
            Check("RP-15", kind + ": a night can be chosen all the same", AtTheStartingCards && me.lastDifficulty == RunVariant.Easy, Shell.Menu.Top?.GetType().Name);
            yield return Press(Key.Escape);
            yield return Press(Key.Escape);
            yield return Seconds(0.3f);
            if (kind != "readonly" && kind != "locked") yield break;
            yield return Press(Key.RightArrow);
            yield return Press(Key.Enter);
            Check("RP-15", kind + ": the board of the day says that points cannot be kept", Shell.Menu.Top is DailyScreen && Shell.Profile.Failed && MenuHas(UiText.ScoresFailed), new Map { ["failed"] = Shell.Profile.Failed, ["says"] = MenuTexts() });
            yield return JudgeAtAllSizes("profile-" + kind);
        }

        /// <summary>5.3 speaks English and lets every key be changed. Whoever has played before finds what he knows.</summary>
        private void AsBefore(string build)
        {
#if QA_LANG
            Check("LANG", "after an update from " + build + " the game still speaks Vietnamese", !InEnglish && Shell.Language == GameLanguage.Vi && MenuHas("Cài đặt") && !MenuHas("Settings"), new Map { ["language"] = Shell.Language, ["says"] = MenuTexts().ToList() });
#endif
#if QA_KEYS
            Check("KEYS", "after an update from " + build + " every key is where it was", Shell.Devices.Keys.IsDefault && Shell.Settings.Current.keys == "", Shell.Settings.Current.keys);
#endif
        }

        // The new screens at every size, with crafted players -------------------------------------------------------------------------

        /// <summary>Part of "screens", in a start with options: nothing is read from the disk and nothing is written.</summary>
        private IEnumerator ReplayScreens(string tag)
        {
            PlayerProfile me = Shell.Profile.Current;
            DailyRuns usual = Shell.Daily;
            Func<DateTime> clock = Shell.UtcNow;
            Shell.StagesRuns = true;
            Shell.UtcNow = () => Fixed;
            Shell.ShowMainMenu();
            yield return Judge("menu-runs-" + tag);
            Shell.Menu.Open(new DifficultyScreen(Shell));
            yield return Judge("nights-" + tag);
            Shell.Menu.CloseTop();
            Shell.Menu.Open(new CollectionScreen(Shell, CardId.C05));
            yield return Judge("collection-" + tag);
            Shell.Menu.CloseTop();
            // The longest words and numbers there can be.
            for (int i = 0; i < PlayerProfile.MostDays; i++)
                me.Add(new DailyRow { day = DailyRun.DayOf(Fixed.AddDays(-i)), version = 1, score = 12345 - i, stages = 4, escaped = 6, countered = 48, downs = 88, seconds = 1799, won = i % 3 == 0, closed = true, left = i % 3 == 1 });
            Shell.Menu.Open(new DailyScreen(Shell));
            yield return Judge("daily-" + tag);
            Shell.Menu.CloseTop();
            me.daily.Clear();
            Shell.StagesRuns = false;
            Shell.UtcNow = clock;
            Shell.Daily = usual;
            Shell.ShowMainMenu();
        }
    }
}
#endif
