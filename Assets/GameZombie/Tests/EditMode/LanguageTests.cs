using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Net;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>The game in Vietnamese and in English: every text has both, and what decides which one is read.</summary>
    public class LanguageTests
    {
        /// <summary>People and places keep their names. The setting itself has to be found by whoever cannot read the language of the moment.</summary>
        private static readonly string[] Names = { "Tâm", "Hạnh", "Khoa", "Bảy", "Linh", "Vinh", "Bầu Sô", "Mận", "Chợ Khuya", "Ngôn ngữ", "Tiếng Việt" };
        /// <summary>The letters English does not have, without the signs for times and divided by that stand between them.</summary>
        private static readonly Regex Accents = new Regex("[\u00C0-\u00D6\u00D8-\u00F6\u00F8-\u024F\u1E00-\u1EFF]");

        private readonly List<string> _files = new List<string>();

        [TearDown]
        public void TearDown()
        {
            UiText.English = false;
            UiText.Room = null;
            foreach (string file in _files) File.Delete(file);
        }

        private static string In(bool english, Func<string> read)
        {
            UiText.English = english;
            try { return read(); }
            finally { UiText.English = false; }
        }

        private static bool IsVietnamese(string text) => Accents.IsMatch(Names.Aggregate(text, (rest, name) => rest.Replace(name, "")));

        // Every text --------------------------------------------------------------------------------------

        /// <summary>What to ask a text about. A type that is not here has to be added, so that nothing goes unseen.</summary>
        private static object[] Samples(ParameterInfo of)
        {
            Type type = of.ParameterType.IsByRef ? of.ParameterType.GetElementType() : of.ParameterType;
            if (type.IsEnum) return Enum.GetValues(type).Cast<object>().ToArray();
            if (type == typeof(bool)) return new object[] { false, true };
            if (type == typeof(int))
                switch (of.Name)
                {
                    case "id": case "by": case "who": case "you": case "reviverId": case "targetId": return new object[] { 0, 1 };
                    case "difficulty": case "index": return new object[] { 0, 1, 2 };
                    case "playerId": return new object[] { -1, 0 };
                    case "day": case "today": return new object[] { 20261227, 20270309 };
                    default: return new object[] { 1, 2, 65 };
                }
            if (type == typeof(string)) return new object[] { "Xyz" };
            if (type == typeof(float)) return new object[] { 0.5f, 0.4f, 2f };
            if (type == typeof(uint)) return new object[] { 0u, CardKit.Bit(CardId.C01) | CardKit.Bit(CardId.C14) };
            if (type == typeof(ulong)) return new object[] { 77ul };
            if (type == typeof(TimeSpan)) return new object[] { new TimeSpan(4, 5, 30) };
            if (type == typeof(IReadOnlyList<string>)) return new object[] { new[] { "a" }, new[] { "a", "b", "c", "d", "e" } };
            var config = RunVariantTests.AllCards(new MatchConfig());
            if (type == typeof(MatchConfig)) return new object[] { config };
            if (type == typeof(RunConfig)) return new object[] { config.Run };
            if (type == typeof(CardConfig)) return new object[] { config.Cards };
            if (type == typeof(CardUnlock)) return config.Cards.unlocks.Cast<object>().ToArray();
            if (type == typeof(ChallengeProgress)) return new object[] { new ChallengeProgress { Helmets = 2, Headshots = 7 } };
            if (type == typeof(RunScore)) return new object[] { new RunScore(4, true, 5, 6, 1590.4, 8), new RunScore(1, false, 4, 0, 700, 3) };
            if (type == typeof(RunStage)) return Enumerable.Range(1, 6).Select(seed => (object)new RunStage((ulong)seed, (byte)(seed % 4), 0)).ToArray();
            if (type == typeof(StagePlan))
                return Enum.GetValues(typeof(RouteMark)).Cast<RouteMark>().SelectMany(mark => new[] { (RoutePiece.P01, RoutePiece.P02), (RoutePiece.P04, RoutePiece.P06), (RoutePiece.P05, RoutePiece.P06), (RoutePiece.P02, RoutePiece.P07), (RoutePiece.P03, RoutePiece.None) }
                    .Select(piece => (object)new StagePlan { Mark = mark, First = piece.Item1, Second = piece.Item2 })).ToArray();
            if (type == typeof(RunViewState)) return new object[] { new RunViewState { Seed = 77, Stage = 1, StageCount = 4 } };
            if (type == typeof(IMatchView))
            {
                MatchFixture armed = CardKit.Calm();
                armed.Arm(0, GearKind.Grenade);
                return new object[] { CardKit.Calm().Sim, armed.Sim };
            }
            if (type == typeof(WeaponState))
                return Enum.GetValues(typeof(WeaponId)).Cast<WeaponId>().Select(gun => new WeaponState { Id = gun, Magazine = 1 }).Append(new WeaponState { Id = WeaponId.Rifle }).Cast<object>().ToArray();
            if (type == typeof(WeaponId?)) return new object[] { null, WeaponId.Shotgun, WeaponId.Smg };
            if (type == typeof(PickupState))
                return new[] { new PickupState { Kind = PickupKind.Medkit }, new PickupState { Kind = PickupKind.AmmoBox }, new PickupState { Kind = PickupKind.AmmoHalf }, new PickupState { Kind = PickupKind.Gun, Gun = new WeaponState { Id = WeaponId.Smg, Magazine = 9 } } }
                    .Concat(Enum.GetValues(typeof(GearKind)).Cast<GearKind>().Select(gear => new PickupState { Kind = PickupKind.Gear, Gear = gear, Count = 1 })).Cast<object>().ToArray();
            if (type == typeof(DailyRow))
                return new object[] { new DailyRow { day = 20261227 }, new DailyRow { day = 20261227, score = 5318, stages = 4, won = true, closed = true }, new DailyRow { day = 20261227, closed = true }, new DailyRow { day = 20261227, closed = true, left = true } };
            if (type == typeof(DailyRuns)) return new object[] { new DailyRuns(new ProfileStore(null, RunVariantTests.NewPool), new RunDirector(config, null), () => new DateTime(2026, 12, 27, 5, 0, 0, DateTimeKind.Utc)) };
            if (type == typeof(RoomNews)) return News();
            if (type == typeof(Moment)) return Enum.GetValues(typeof(MomentKind)).Cast<MomentKind>().SelectMany(kind => new object[] { new Moment(kind, 0, 1, 1, 1, 65, 1, 1f), new Moment(kind, -1, -1, 8, 12, 754, 2, 1f) }).ToArray();
            throw new AssertionException("LanguageTests.Samples has nothing for " + of.Member.Name + "(" + type.Name + " " + of.Name + ").");
        }

        private static object[] News()
        {
            RoomState With(SeatHolder holder, string name, byte difficulty)
            {
                var room = new RoomState { NextIsRun = true, Next = new RunVariant(difficulty, RunVariant.EveryCard) };
                room.Seats[room.HostSeat] = new RoomSeat { Holder = SeatHolder.Person, Name = "Xyz" };
                room.Seats[3] = new RoomSeat { Holder = holder, Name = name };
                return room;
            }
            RoomState[] states = { With(SeatHolder.Bot, null, 0), With(SeatHolder.Person, "Abc", 1), With(SeatHolder.Away, "Abc", 2) };
            var all = new List<RoomNews>();
            var some = new List<RoomNews>();
            foreach (RoomState before in states)
                foreach (RoomState after in states)
                {
                    RoomNews.Compare(before, after, 5, some);
                    all.AddRange(some);
                }
            return all.Cast<object>().ToArray();
        }

        private static IEnumerable<object[]> Combinations(ParameterInfo[] parameters) =>
            parameters.Aggregate((IEnumerable<object[]>)new[] { new object[0] }, (all, p) => all.SelectMany(before => Samples(p).Select(value => before.Append(value).ToArray())).ToArray());

        private static string[] Texts(object value)
        {
            switch (value)
            {
                case string one: return new[] { one };
                case string[] many: return many;
                case (string Key, string Does)[] pairs: return pairs.SelectMany(p => new[] { p.Key, p.Does }).ToArray();
                default: return new string[0];
            }
        }

        /// <summary>Everything UiText has to say, asked in one language and then in the other.</summary>
        private static List<(string Where, string Vietnamese, string English)> Everything()
        {
            const BindingFlags Own = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            var all = new List<(string, string, string)>();
            void Add(string where, Func<object> read)
            {
                string[] Read(bool english)
                {
                    UiText.English = english;
                    try { return Texts(read()); }
                    catch (TargetInvocationException error) { throw new AssertionException(where + " in " + (english ? "English" : "Vietnamese") + ": " + error.InnerException); }
                    finally { UiText.English = false; }
                }
                string[] vietnamese = Read(false), english = Read(true);
                Assert.AreEqual(vietnamese.Length, english.Length, where);
                for (int i = 0; i < vietnamese.Length; i++) all.Add((vietnamese.Length > 1 ? where + "[" + i + "]" : where, vietnamese[i], english[i]));
            }
            foreach (PropertyInfo property in typeof(UiText).GetProperties(Own)) Add(property.Name, () => property.GetValue(null));
            foreach (FieldInfo field in typeof(UiText).GetFields(Own).Where(f => (f.IsLiteral || f.IsPublic) && !f.Name.Contains("<"))) Add(field.Name, () => field.GetValue(null));
            foreach (MethodInfo method in typeof(UiText).GetMethods(Own).Where(m => !m.IsSpecialName && !m.Name.Contains("<") && m.Name != nameof(UiText.T) && m.ReturnType == typeof(string)))
                foreach (object[] values in Combinations(method.GetParameters()))
                    Add(method.Name + "(" + string.Join(", ", values) + ")", () => method.Invoke(null, values));
            return all;
        }

        [Test]
        public void EveryTextHasBothLanguages()
        {
            List<(string Where, string Vietnamese, string English)> all = Everything();
            Assert.Greater(all.Select(t => t.Vietnamese).Distinct().Count(), 500, "They are not found any more.");
            string[] wrong = all.Where(t => string.IsNullOrEmpty(t.Vietnamese) != string.IsNullOrEmpty(t.English)).Select(t => t.Where + ": \"" + t.Vietnamese + "\" / \"" + t.English + "\"").ToArray();
            CollectionAssert.IsEmpty(wrong, string.Join("\n", wrong));
        }

        [Test]
        public void NoVietnameseIsLeftInTheEnglishTexts()
        {
            string[] wrong = Everything().Where(t => t.Where != nameof(UiText.OtherTitle) && t.English != null && IsVietnamese(t.English)).Select(t => t.Where + ": " + t.English).Distinct().ToArray();
            CollectionAssert.IsEmpty(wrong, string.Join("\n", wrong));
        }

        /// <summary>As on the poster of an imported film. It is the only place where the other language is left standing.</summary>
        [Test]
        public void TheNameOfTheGameInTheOtherLanguageStandsBelowItsOwn()
        {
            string vietnamese = In(false, () => UiText.GameTitle), english = In(true, () => UiText.GameTitle);
            Assert.AreNotEqual(vietnamese, english);
            Assert.AreEqual((english, vietnamese), (In(false, () => UiText.OtherTitle), In(true, () => UiText.OtherTitle)));
        }

        /// <summary>Seconds, metres, rounds and points come from the same config, so a number that stands in one language only is a wrong sentence.</summary>
        [Test]
        public void BothLanguagesSayTheSameNumbers()
        {
            string[] months = { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };
            string Numbers(string text)
            {
                // These are words in one of the languages.
                text = (text ?? "").Replace("gấp đôi", "2").Replace("gấp rưỡi", "1,5");
                for (int i = 0; i < months.Length; i++) text = Regex.Replace(text, @"(?<=\d )" + months[i] + @"\b", (i + 1).ToString());
                return string.Join(" ", Regex.Matches(text, @"\d+").Cast<Match>().Select(m => m.Value).OrderBy(n => n, StringComparer.Ordinal));
            }
            string[] wrong = Everything().Where(t => Numbers(t.Vietnamese) != Numbers(t.English)).Select(t => t.Where + ": " + t.Vietnamese + " / " + t.English).Distinct().ToArray();
            CollectionAssert.IsEmpty(wrong, string.Join("\n", wrong));
        }

        /// <summary>Whoever adds a sentence to a screen has to bring it here, where the English one stands beside it.</summary>
        [Test]
        public void NothingToReadIsWrittenOutsideOfTheTexts()
        {
            string scripts = Path.Combine(Application.dataPath, "GameZombie/Scripts");
            var wrong = new List<string>();
            foreach (string folder in new[] { "Sim", "Host", "Net", "Client" })
                foreach (string file in Directory.GetFiles(Path.Combine(scripts, folder), "*.cs", SearchOption.AllDirectories))
                {
                    string name = Path.GetFileName(file);
                    // The word for people without a name goes through the network as it is, and UiText.Called translates it.
                    if (name.StartsWith("UiText") || name == "PlayerName.cs") continue;
                    // Comments go, strings stay.
                    foreach (Match part in Regex.Matches(File.ReadAllText(file), "//[^\n]*|/\\*.*?\\*/|\\$?@?\"(?:[^\"\\\\]|\\\\.)*\"", RegexOptions.Singleline))
                        if (part.Value[0] != '/' && IsVietnamese(part.Value)) wrong.Add(name + ": " + part.Value);
                }
            CollectionAssert.IsEmpty(wrong, string.Join("\n", wrong));
        }

        // Numbers, days and names ---------------------------------------------------------------------------

        [Test]
        public void NumbersAndDaysAreWrittenAsInTheLanguage()
        {
            Assert.AreEqual(("1,5", "1.5"), (In(false, () => UiText.Decimal(1.5f)), In(true, () => UiText.Decimal(1.5f))));
            Assert.AreEqual(("12.345.678", "12,345,678"), (In(false, () => UiText.Thousands(12345678)), In(true, () => UiText.Thousands(12345678))));
            Assert.AreEqual(("Chủ nhật, 27/12", "Sunday, 27 Dec"), (In(false, () => UiText.LongDay(20261227)), In(true, () => UiText.LongDay(20261227))));
            Assert.AreEqual(("9/3/2027", "9 Mar 2027"), (In(false, () => UiText.ShortDay(20270309, 20261227)), In(true, () => UiText.ShortDay(20270309, 20261227))));
            Assert.AreEqual(("Chủ nhật, 27/12/2026", "Sunday, 27 Dec 2026"), (In(false, () => UiText.FullDay(20261227)), In(true, () => UiText.FullDay(20261227))));
            Assert.DoesNotThrow(() => In(true, () => UiText.LongDay(20261332)), "A file may hold anything.");
        }

        [Test]
        public void SomebodyWithoutANameIsCalledPlayerInEnglish()
        {
            var people = new List<string>();
            foreach (int seat in Enumerable.Range(0, RoomState.SeatCount)) people.Add(PlayerName.MakeUnique(PlayerName.Default, people));
            CollectionAssert.AreEqual(new[] { "Người chơi", "Người chơi 2", "Người chơi 3", "Người chơi 4", "Người chơi 5", "Người chơi 6" }, people.Select(name => In(false, () => UiText.Called(name))));
            CollectionAssert.AreEqual(new[] { "Player", "Player 2", "Player 3", "Player 4", "Player 5", "Player 6" }, people.Select(name => In(true, () => UiText.Called(name))));
            Assert.AreEqual(("Người chơi", "Player"), (In(false, () => UiText.NoName), In(true, () => UiText.NoName)));
            Assert.AreEqual("Bé Na Của Mẹ", In(true, () => UiText.Called("Bé Na Của Mẹ")), "A name is a name.");
            Assert.IsNull(In(true, () => UiText.Called(null)));
        }

        /// <summary>The words of the cards with their numbers, one of each kind of sentence.</summary>
        [TestCase(CardId.C01, "Golden Voice")]
        [TestCase(CardId.D5, "All for One")]
        public void TheCardsKeepTheirRulesInEnglish(CardId card, string name)
        {
            var config = new MatchConfig();
            Assert.AreEqual(name, In(true, () => UiText.Card(card)));
            string rule = In(true, () => UiText.CardEffect(card, config)), price = In(true, () => UiText.CardPrice(card, config));
            Assert.IsNotEmpty(rule);
            Assert.IsNotEmpty(price);
            // A number and its unit never stand on two lines.
            Assert.IsFalse(Regex.IsMatch(rule + " " + price, @"\d (?:s|m|HP|rounds?|seconds?)\b"), rule + price);
        }

        // The setting ---------------------------------------------------------------------------------------

        [TestCase("{ }", GameLanguage.Vi)]
        [TestCase("{ \"masterVolume\": 35, \"subtitles\": false }", GameLanguage.Vi)]
        [TestCase("{ \"language\": \"en\" }", GameLanguage.En)]
        [TestCase("{ \"language\": \"vi\" }", GameLanguage.Vi)]
        [TestCase("{ \"language\": \"fr\" }", GameLanguage.Vi)]
        [TestCase("{ \"language\": 1 }", GameLanguage.Vi)]
        [TestCase("not json", GameLanguage.Vi)]
        public void SomebodyWhoPlayedBeforeKeepsVietnameseUntilHeChooses(string file, GameLanguage language) => Assert.AreEqual(language, GameSettings.Parse(file, out _).language);

        [Test]
        public void TheLanguageIsKeptWithTheOtherSettings()
        {
            string path = Path.GetFullPath(".tmp/test-results/language.json");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            _files.Add(path);
            File.WriteAllText(path, "{ \"masterVolume\": 35 }");
            var store = new SettingsStore(path);
            Assert.AreEqual((GameLanguage.Vi, 35), (store.Current.language, store.Current.masterVolume));
            store.Edit(s => s.language = GameLanguage.En);
            Assert.IsTrue(store.Save());
            StringAssert.Contains("\"language\": \"en\"", File.ReadAllText(path));
            Assert.AreEqual((GameLanguage.En, 35), (new SettingsStore(path).Current.language, new SettingsStore(path).Current.masterVolume));
            store.Reset();
            Assert.AreEqual((GameLanguage.En, 80), (store.Current.language, store.Current.masterVolume), "Whoever resets the volume can still read the screen.");
        }

        private const string Pacific = "Pacific Standard Time";

        [TestCase(SystemLanguage.Vietnamese, "en-US", WindowsLanguage.UnitedStates, Pacific, GameLanguage.Vi)]
        [TestCase(SystemLanguage.English, "vi-VN", WindowsLanguage.UnitedStates, Pacific, GameLanguage.Vi)]
        [TestCase(SystemLanguage.English, "en-US", WindowsLanguage.Vietnam, Pacific, GameLanguage.Vi)]
        [TestCase(SystemLanguage.English, "en-US", WindowsLanguage.UnitedStates, Pacific, GameLanguage.En)]
        [TestCase(SystemLanguage.French, "fr-FR", 84, "Romance Standard Time", GameLanguage.En)]
        [TestCase(SystemLanguage.Unknown, "", -1, null, GameLanguage.En)]
        [TestCase(SystemLanguage.English, "vienna", -1, null, GameLanguage.En)]
        [TestCase(SystemLanguage.English, null, -1, null, GameLanguage.En)]
        // Left as it came, but the clock is that of Hanoi.
        [TestCase(SystemLanguage.English, "en-US", WindowsLanguage.UnitedStates, WindowsLanguage.Hanoi, GameLanguage.Vi)]
        [TestCase(SystemLanguage.English, "en-US", -1, WindowsLanguage.Hanoi, GameLanguage.Vi)]
        [TestCase(SystemLanguage.English, "en-US", -1, WindowsLanguage.Saigon, GameLanguage.Vi)]
        [TestCase(SystemLanguage.English, "en-US", -1, "Asia/Bangkok", GameLanguage.En)]
        [TestCase(SystemLanguage.English, "en-001", WindowsLanguage.World, WindowsLanguage.Hanoi, GameLanguage.Vi)]
        [TestCase(SystemLanguage.English, null, WindowsLanguage.UnitedStates, WindowsLanguage.Hanoi, GameLanguage.Vi)]
        // The neighbours in the same time zone.
        [TestCase(SystemLanguage.English, "en-US", 227, WindowsLanguage.Hanoi, GameLanguage.En, TestName = "TheFirstStartAsksWindows(Thailand)")]
        [TestCase(SystemLanguage.English, "en-US", 111, WindowsLanguage.Hanoi, GameLanguage.En, TestName = "TheFirstStartAsksWindows(Indonesia)")]
        [TestCase(SystemLanguage.English, "th-TH", WindowsLanguage.UnitedStates, WindowsLanguage.Hanoi, GameLanguage.En)]
        [TestCase(SystemLanguage.French, "en-US", WindowsLanguage.UnitedStates, WindowsLanguage.Hanoi, GameLanguage.En)]
        public void TheFirstStartAsksWindows(SystemLanguage windows, string format, int country, string zone, GameLanguage language) =>
            Assert.AreEqual(language, WindowsLanguage.Suggested(windows, format, country, zone));

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [Test]
        public void WindowsSaysWhereItIs()
        {
            string zone = WindowsLanguage.Place().Zone;
            Assert.AreEqual(TimeZoneInfo.Local.BaseUtcOffset, TimeZoneInfo.FindSystemTimeZoneById(zone).BaseUtcOffset, zone);
        }
#endif

        [Test]
        public void TheCommandLineCanChooseForOneStart()
        {
            Assert.IsNull(AutomationOptions.Parse(new string[0]).Language);
            AutomationOptions player = AutomationOptions.Parse(new[] { "DeadWayOut.exe", "-gz-language", "en" });
            Assert.AreEqual(((GameLanguage?)GameLanguage.En, true, false, false), (player.Language, player.Plain, player.SkipsMenu, player.Automated), "Still a player with his own files.");
            AutomationOptions tour = AutomationOptions.Parse(new[] { "-gz-uitour", "-gz-language", "vi" });
            Assert.AreEqual(((GameLanguage?)GameLanguage.Vi, false, true), (tour.Language, tour.Plain, tour.Automated));
            foreach (string wrong in new[] { "-gz-language", "-gz-language fr", "-gz-language EN" }) Assert.Throws<ArgumentException>(() => AutomationOptions.Parse(wrong.Split(' ')), wrong);
        }
    }
}
