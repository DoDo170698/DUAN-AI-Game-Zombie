using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using GameZombie.Client;
using GameZombie.Net;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>The keys the player has changed, the names on the signs, and everything a gamepad does that needs no gamepad to be tried.</summary>
    public class KeysTests
    {
        private const string Board = "<Keyboard>/", Mouse = "<Mouse>/";
        private const float Frame = 1f / 60f;

        private static readonly KeyAction[] All = (KeyAction[])Enum.GetValues(typeof(KeyAction));

        [SetUp]
        public void AsForANewPlayer()
        {
            UiText.English = false;
            UiText.UseKeys(new KeyMap(), false);
        }

        [TearDown]
        public void LeaveNothingBehind() => AsForANewPlayer();

        private static void EveryActionHasItsOwnKey(KeyMap map)
        {
            Assert.AreEqual(KeyMap.Count, All.Select(a => map[a]).Distinct().Count(), map.ToText());
            foreach (KeyAction action in All) Assert.IsTrue(KeyMap.MayBind(map[action]), action + ": " + map[action]);
        }

        // Changing keys ----------------------------------------------------------------------------

        [Test]
        public void ANewPlayerHasTheKeysThereAlwaysWere()
        {
            var map = new KeyMap();
            Assert.AreEqual(All.Length, KeyMap.Count);
            EveryActionHasItsOwnKey(map);
            Assert.IsTrue(map.IsDefault);
            Assert.AreEqual("", map.ToText());
            Assert.AreEqual("w s a d leftShift leftCtrl space leftButton rightButton r f g 1 2 3 e 4 t middleButton v tab q", string.Join(" ", All.Select(a => map[a].Substring(map[a].IndexOf('/') + 1))));
        }

        [Test]
        public void AKeyThatIsTakenChangesPlaces()
        {
            var map = new KeyMap();
            Assert.AreEqual(KeyAction.Shove, map.Bind(KeyAction.Reload, Board + "f"));
            Assert.AreEqual((Board + "f", Board + "r"), (map[KeyAction.Reload], map[KeyAction.Shove]));
            Assert.IsNull(map.Bind(KeyAction.Reload, Mouse + "backButton"), "Nobody had it.");
            Assert.IsNull(map.Bind(KeyAction.Reload, Mouse + "backButton"), "It is there already.");
            Assert.AreEqual(KeyAction.Attack, map.Bind(KeyAction.Jump, Mouse + "leftButton"));
            Assert.AreEqual(Board + "space", map[KeyAction.Attack]);
            EveryActionHasItsOwnKey(map);
            Assert.AreEqual("Jump=<Mouse>/leftButton;Attack=<Keyboard>/space;Reload=<Mouse>/backButton;Shove=<Keyboard>/r", map.ToText());
        }

        /// <summary>Else every click on a card would deal three others first.</summary>
        [Test]
        public void InAMenuTheLeftMouseButtonBelongsToThePointer()
        {
            var map = new KeyMap();
            Assert.AreEqual(KeyAction.Attack, map.Bind(KeyAction.Reload, Mouse + "leftButton"));
            UiText.UseKeys(map, false);
            Assert.AreEqual((Mouse + "leftButton", Board + "r"), (map[KeyAction.Reload], map.InMenus(KeyAction.Reload)));
            Assert.AreEqual(("Chuột trái", "R"), (UiText.RerollKey, UiText.OpeningRerollKey), "In the match the pointer is away.");
            map.Bind(KeyAction.Reload, Mouse + "backButton");
            UiText.UseKeys(map, false);
            Assert.AreEqual((Mouse + "backButton", "Chuột 4", "Chuột 4"), (map.InMenus(KeyAction.Reload), UiText.RerollKey, UiText.OpeningRerollKey));
        }

        /// <summary>One press would take a card and also deal three others, and nobody gets those twice.</summary>
        [TestCase("enter")]
        [TestCase("space")]
        [TestCase("w")]
        [TestCase("rightArrow")]
        [TestCase("1")]
        [TestCase("numpad3")]
        public void AKeyThatChoosesInAMenuDoesNotDealOtherCardsThere(string key)
        {
            var map = new KeyMap();
            map.Bind(KeyAction.Reload, Board + key);
            UiText.UseKeys(map, false);
            Assert.AreEqual((Board + key, Board + "r", "R"), (map[KeyAction.Reload], map.InMenus(KeyAction.Reload), UiText.OpeningRerollKey));
        }

        /// <summary>In the lobby the same press would say "ready" as well.</summary>
        [TestCase("enter", null, "v", "r")]
        [TestCase("space", null, "v", "r")]
        [TestCase("tab", null, "v", "r")]
        [TestCase("k", null, "k", "r")]
        [TestCase("enter", "v", "r", "v")]
        [TestCase("r", "enter", "r", "v")]
        [TestCase("space", "enter", "v", "r")]
        public void TalkingChoosesNothingInAMenu(string talk, string reload, string talkThere, string reloadThere)
        {
            var map = new KeyMap();
            map.Bind(KeyAction.Talk, Board + talk);
            if (reload != null) map.Bind(KeyAction.Reload, Board + reload);
            Assert.AreEqual((Board + talk, Board + talkThere, Board + reloadThere), (map[KeyAction.Talk], map.InMenus(KeyAction.Talk), map.InMenus(KeyAction.Reload)));
        }

        [Test]
        public void EscAndTheKeysOfWindowsStayWhatTheyAre()
        {
            foreach (string path in new[] { Board + "escape", Board + "leftMeta", Board + "rightMeta", Board + "contextMenu", Board + "printScreen", Board + "anyKey", Board + "nonsense", Mouse + "scroll", "<Gamepad>/buttonSouth", "w", "", null })
            {
                var map = new KeyMap();
                Assert.IsFalse(KeyMap.MayBind(path), path);
                Assert.IsNull(map.Bind(KeyAction.Reload, path));
                Assert.IsTrue(map.IsDefault, path);
            }
        }

        [Test]
        public void WhateverIsChangedNoActionIsWithoutAKeyAndTheFileGivesItBack()
        {
            var random = new System.Random(5);
            string[] keys = Enumerable.Range('a', 26).Select(c => Board + (char)c).Concat(Enumerable.Range(0, 10).Select(i => Board + i)).Concat(Enumerable.Range(1, 12).Select(i => Board + "f" + i))
                .Concat(new[] { "tab", "space", "enter", "leftShift", "upArrow", "downArrow" }.Select(k => Board + k)).Concat(new[] { "leftButton", "rightButton", "middleButton", "backButton", "forwardButton" }.Select(b => Mouse + b)).ToArray();
            var map = new KeyMap();
            for (int i = 0; i < 4000; i++)
            {
                KeyAction action = All[random.Next(All.Length)];
                string key = keys[random.Next(keys.Length)], old = map[action];
                KeyAction? other = map.Bind(action, key);
                Assert.AreEqual(key, map[action]);
                if (other.HasValue) Assert.AreEqual(old, map[other.Value]);
                EveryActionHasItsOwnKey(map);
                KeyMap read = KeyMap.Parse(map.ToText());
                foreach (KeyAction each in All) Assert.AreEqual(map[each], read[each], each + " in " + map.ToText());
            }
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase(";;;=;==")]
        [TestCase("Reload=<Keyboard>/escape")]
        [TestCase("Reload=;Shove;=<Keyboard>/k")]
        [TestCase("Fly=<Keyboard>/k")]
        [TestCase("9=<Keyboard>/k")]
        [TestCase("Reload=<Gamepad>/buttonSouth")]
        [TestCase("reload=<Keyboard>/k")]
        public void ABrokenLineChangesNothing(string text) => Assert.IsTrue(KeyMap.Parse(text).IsDefault);

        [TestCase("Reload=<Keyboard>/k;Shove=<Keyboard>/k")]
        [TestCase("Reload=<Keyboard>/f;Shove=<Keyboard>/f;Reload=<Keyboard>/f")]
        [TestCase("Reload=<Keyboard>/w;Fly=<Keyboard>/s;Attack=<Mouse>/scroll")]
        [TestCase("Cards=<Keyboard>/v;Cards=<Keyboard>/t;Cards=<Keyboard>/v")]
        public void TwoWishesForOneKeyLeaveEverybodyWithOne(string text) => EveryActionHasItsOwnKey(KeyMap.Parse(text));

        // Settings ---------------------------------------------------------------------------------

        private static string FreshPath(string name)
        {
            string path = Path.Combine(".tmp/test-results", "keys-" + name + ".json");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.Delete(path);
            return path;
        }

        [Test]
        public void TheKeysAndTheGamepadAreKeptInTheSettings()
        {
            string path = FreshPath("kept");
            var store = new SettingsStore(path);
            var map = new KeyMap();
            map.Bind(KeyAction.Reload, Board + "f");
            map.Bind(KeyAction.Mark, Mouse + "forwardButton");
            store.Edit(s =>
            {
                s.keys = map.ToText();
                s.padSensitivity = 1.6f;
                s.padInvertY = true;
                s.aimAssist = s.rumble = false;
            });
            Assert.IsTrue(store.Save());
            GameSettings read = GameSettings.Parse(File.ReadAllText(path), out bool complete);
            Assert.IsTrue(complete);
            Assert.AreEqual("Reload=<Keyboard>/f;Shove=<Keyboard>/r;Mark=<Mouse>/forwardButton", read.keys);
            Assert.AreEqual((1.6f, true, false, false), (read.padSensitivity, read.padInvertY, read.aimAssist, read.rumble));
        }

        [Test]
        public void AFileFromBeforeTheKeysOrABrokenOneOpensTheGame()
        {
            GameSettings old = GameSettings.Parse("{ \"mouseSensitivity\": 1.4, \"masterVolume\": 35 }", out _);
            Assert.AreEqual((1.4f, 35, "", 1f, false, true, true), (old.mouseSensitivity, old.masterVolume, old.keys, old.padSensitivity, old.padInvertY, old.aimAssist, old.rumble));
            foreach (string keys in new[] { "7", "null", "\"Reload=<Keyboard>/escape\"", "\"Reload=\\\"\"", "\"\\u0000\"", "[1]", "\"Reload=<Keyboard>/k", "{}" })
            {
                GameSettings read = GameSettings.Parse("{ \"keys\": " + keys + ", \"masterVolume\": 35, \"padSensitivity\": 900, \"rumble\": \"loud\" }", out _);
                Assert.AreEqual((35, "", GameSettings.MaxSensitivity, true), (read.masterVolume, read.keys, read.padSensitivity, read.rumble), keys);
            }
            GameSettings half = GameSettings.Parse("{ \"keys\": \"Fly=<Keyboard>/k;Reload=<Keyboard>/k\" }", out _);
            Assert.AreEqual("Reload=<Keyboard>/k", half.keys, "What is good in it stays.");
        }

        [Test]
        public void ResettingTheSettingsLeavesTheKeysAlone()
        {
            var store = new SettingsStore(null);
            store.Edit(s => (s.keys, s.padSensitivity, s.padInvertY, s.aimAssist, s.rumble, s.masterVolume) = ("Reload=<Keyboard>/k", 2f, true, false, false, 5));
            store.Reset();
            GameSettings now = store.Current;
            Assert.AreEqual(("Reload=<Keyboard>/k", 2f, true, false, false, 80), (now.keys, now.padSensitivity, now.padInvertY, now.aimAssist, now.rumble, now.masterVolume));
        }

        // Signs ------------------------------------------------------------------------------------

        /// <summary>Every sentence of the game that names a key, by the actions in it.</summary>
        private static (string Text, KeyAction[] Names)[] Sentences(MatchConfig config) => new[]
        {
            (UiText.Hints[(int)Hint.Move], new[] { KeyAction.Forward, KeyAction.Back, KeyAction.Left, KeyAction.Right, KeyAction.Sprint }),
            (UiText.Hints[(int)Hint.Take], new[] { KeyAction.Interact }), (UiText.Hints[(int)Hint.Throw], new[] { KeyAction.Throw }),
            (UiText.Hints[(int)Hint.Shove], new[] { KeyAction.Shove }), (UiText.Hints[(int)Hint.Heal], new[] { KeyAction.UseMedkit }),
            (UiText.Hints[(int)Hint.Reload], new[] { KeyAction.Reload }), (UiText.Hints[(int)Hint.Revive], new[] { KeyAction.Interact }),
            (UiText.SpectatingTip, new[] { KeyAction.Attack, KeyAction.Aim }), (UiText.TakeBody, new[] { KeyAction.Interact }), (UiText.HintShelf, new[] { KeyAction.UseMedkit }),
            (UiText.HintCards, new[] { KeyAction.Cards }), (UiText.AlertCabinet, new[] { KeyAction.Cards }), (UiText.NoticeBotCards, new[] { KeyAction.Cards }),
            (UiText.SpecialHints[(int)SpecialKind.Helmet], new[] { KeyAction.Shove }), (UiText.SpecialHints[(int)SpecialKind.Guard], new[] { KeyAction.Shove }),
            (UiText.SpecialHints[(int)SpecialKind.Cable], new[] { KeyAction.Shove }),
            (UiText.Objective(Goal.PickCards), new[] { KeyAction.Cards }), (UiText.Objective(Goal.PickTeamCard), new[] { KeyAction.Cards }),
            (UiText.MicModes[(int)MicMode.Hold], new[] { KeyAction.Talk }), (UiText.VoiceHint(MicMode.Hold), new[] { KeyAction.Talk }), (UiText.VoiceHint(MicMode.Hold, true), new[] { KeyAction.Talk }),
            (UiText.CardEffect(CardId.C01, config), new[] { KeyAction.Whistle }), (UiText.CardEffect(CardId.C03, config), new[] { KeyAction.Shove }),
            (string.Join(" ", UiText.Controls.Select(c => c.Key)), All.Where(a => a != KeyAction.ThirdCard).ToArray()),
            (UiText.TalkKey, new[] { KeyAction.Talk }), (UiText.WordsLetGo, new[] { KeyAction.Words }), (UiText.BoardKey, new[] { KeyAction.Cards }), (UiText.WhistleKey, new[] { KeyAction.Whistle }), (UiText.RerollKey, new[] { KeyAction.Reload }),
            (UiText.CardKey(0) + UiText.CardKey(1) + UiText.CardKey(2), new[] { KeyAction.SelectPrimary, KeyAction.SelectPistol, KeyAction.ThirdCard })
        };

        [Test]
        public void WhoChangesNothingReadsWhatWasThereBefore()
        {
            CollectionAssert.AreEqual(new[]
            {
                ("W A S D", "Di chuyển"), ("Chuột trái", "Bắn"), ("Shift", "Chạy"), ("Chuột phải", "Ngắm (bật/tắt)"), ("Space", "Nhảy"),
                ("R", "Nạp đạn"), ("Ctrl", "Ngồi (giữ)"), ("F", "Đẩy lùi"), ("G", "Ném (giữ để ngắm)"), ("E", "Tương tác, giữ để cứu"), ("1 / 2 / lăn chuột", "Đổi súng"),
                ("4", "Băng bó (giữ)"), ("Tab", "Thẻ (giữ hoặc chạm)"), ("T", "Thổi còi"), ("Chuột giữa", "Chỉ mục tiêu"), ("Q", "Câu nhanh (giữ)"), ("Esc", "Tạm dừng"), ("V", "Nói (khi bật micro trong Cài đặt)")
            }, UiText.Controls);
            CollectionAssert.AreEqual(new[]
            {
                "WASD để đi, Shift để chạy", "Súng nằm trên tấm bạt: lại gần rồi nhấn E để lấy", "F để đẩy lùi", "Giữ G để ngắm, thả ra là ném", "Giữ 4 để tự băng bó",
                "Nhắm vào đầu để hạ nhanh hơn", "R để nạp đạn", "Lại gần và giữ E để cứu"
            }, UiText.Hints);
            CollectionAssert.AreEqual(new[]
            {
                "", "Nón Bảo Hiểm: bấm F đẩy cho rơi mũ, rồi bắn đầu.", "Kẹo Kéo: bắn vỡ loa để choáng cả bầy.",
                "Ma-nơ-canh: phải có người nhìn thì nó mới đứng im. Đẩy cho nứt vỏ rồi bắn.",
                "Ông Gác: đừng nói to, tránh đèn. Hắn đưa còi lên thì bấm F đẩy.", "Bầu Sô: gây ồn dụ vào vòng đèn, bật điện, rồi bắn loa.",
                "Câu Điện: hắn nạp điện thì tản ra hoặc bấm F đẩy. Hạ xong đừng lại gần.", "Gánh: bắn vỡ cả hai thúng trước rồi mới bắn thân. Thấy gồng lên thì lùi lại."
            }, UiText.SpecialHints);
            CollectionAssert.AreEqual(new[] { "Tắt", "Giữ phím V", "Luôn mở" }, UiText.MicModes);
            Assert.AreEqual("Chuột trái/phải để đổi người", UiText.SpectatingTip);
            Assert.AreEqual("Nhấn E để chơi tiếp bằng một BOT", UiText.TakeBody);
            Assert.AreEqual("Giữ 4 để tự băng bó. Túi dùng trong phòng này được bù lại.", UiText.HintShelf);
            Assert.AreEqual("Bạn còn thẻ chưa chọn. Giữ Tab.", UiText.HintCards);
            Assert.AreEqual("Tủ đồ đã mở. Giữ Tab để chọn thẻ.", UiText.AlertCabinet);
            Assert.AreEqual("BOT đã chọn thẻ. Giữ Tab để xem.", UiText.NoticeBotCards);
            Assert.AreEqual("Giữ V để nói với đồng đội. Càng to, zombie càng dễ nghe thấy.", UiText.VoiceHint(MicMode.Hold, true));
            Assert.AreEqual("Giữ V để nói. Càng to, zombie ở càng xa càng nghe thấy.", UiText.VoiceHint(MicMode.Hold));
            Assert.AreEqual("Vào trận rồi bấm Esc để vừa chỉnh vừa nhìn cảnh.", UiText.BrightnessNote);
            Assert.AreEqual(("Tab", "R", "T", "V", "Lăn chuột: đổi trang", "Lăn chuột: thẻ của đội"), (UiText.BoardKey, UiText.RerollKey, UiText.WhistleKey, UiText.TalkKey, UiText.OtherPage, UiText.TeamPage));
            StringAssert.StartsWith("Thổi còi (T): zombie thường trong ", UiText.CardEffect(CardId.C01, new MatchConfig()));
            StringAssert.StartsWith("Giữ F: ném vung xa ", UiText.CardEffect(CardId.C03, new MatchConfig()));
            Assert.AreEqual("Tab: chọn thẻ của bạn", UiText.Objective(Goal.PickCards));
        }

        [Test]
        public void EverySentenceNamesTheKeyThatIsBoundNow([Values(false, true)] bool english)
        {
            UiText.English = english;
            var map = new KeyMap();
            // The last one is free again as soon as walking has got another.
            string free = "bchijklmnopuxyz567890w";
            for (int i = 0; i < All.Length; i++) Assert.IsNull(map.Bind(All[i], Board + free[i]));
            UiText.UseKeys(map, false);
            var config = new MatchConfig();
            foreach ((string text, KeyAction[] names) in Sentences(config))
                foreach (KeyAction action in names)
                    StringAssert.Contains(free[(int)action].ToString().ToUpperInvariant(), text, action + " in: " + text);
            string all = string.Join(" ", Sentences(config).Select(s => " " + s.Text));
            foreach (string gone in new[] { "WASD", "W A S D", "Shift", "Tab", "Ctrl", "Space", " F ", " G ", " E ", " V ", "(T)", "Chuột trái", "Chuột phải", "Chuột giữa", "Left mouse", "Right mouse", "Middle mouse" })
                StringAssert.DoesNotContain(gone, all);
        }

        [Test]
        public void WhoHoldsAGamepadReadsItsButtons([Values(false, true)] bool english)
        {
            UiText.English = english;
            UiText.UseKeys(new KeyMap(), true);
            string all = string.Join(" ", Sentences(new MatchConfig()).Select(s => " " + s.Text)) + " " + UiText.BrightnessNote + " " + UiText.OtherPage + " " + UiText.TeamPage;
            foreach (string gone in new[] { "WASD", "W A S D", "Shift", "Tab", "Ctrl", "Space", "Esc", " F ", " G ", " E ", " V ", "(T)", " 4 ", "huột", "mouse", "wheel" }) StringAssert.DoesNotContain(gone, all);
            foreach (string there in new[] { "LB", "RB", "RT", "LT", "X", "Y", "View", "Menu" }) StringAssert.Contains(there, all);
            Assert.AreEqual(("View", "X", "LB"), (UiText.BoardKey, UiText.RerollKey, UiText.Key(KeyAction.Shove)));
            foreach (KeyAction action in new[] { KeyAction.UseMedkit, KeyAction.Whistle, KeyAction.Talk, KeyAction.Words })
            {
                Assert.AreEqual(1, UiText.Key(action).Length, "The cross is drawn.");
                Assert.GreaterOrEqual(UiText.Key(action)[0], UiText.CrossSign);
                Assert.Greater(UiText.KeyInText(action).Length, 5, "In a sentence it needs words.");
            }
        }

        [Test]
        public void WhoHoldsAPlayStationGamepadReadsWhatStandsOnThatOne([Values(false, true)] bool english, [Values(PadMake.DualShock, PadMake.DualSense)] PadMake make)
        {
            UiText.English = english;
            UiText.UseKeys(new KeyMap(), true, make: make);
            string all = string.Join(" ", Sentences(new MatchConfig()).Select(s => " " + s.Text)) + " " + UiText.BrightnessNote;
            string cards = make == PadMake.DualSense ? "Create" : "Share";
            foreach (string gone in new[] { "LB", "RB", "RT", "LT", "View", "Menu", " X ", " Y ", " F ", " G ", " E ", "Esc", "huột" }) StringAssert.DoesNotContain(gone, all);
            foreach (string there in new[] { "L1", "R1", "L2", "R2", cards, "Options" }) StringAssert.Contains(there, all);
            Assert.AreEqual((cards, "Options", "L1", "R1", "L2", "R2"), (UiText.BoardKey, UiText.PauseKey, UiText.Key(KeyAction.Shove), UiText.Key(KeyAction.Reload), UiText.Key(KeyAction.Aim), UiText.Key(KeyAction.Attack)));

            string Shape(int index) => ((char)(UiText.ShapeSign + index)).ToString();
            Assert.AreEqual((Shape(0), Shape(1), Shape(2), Shape(3)), (UiText.Key(KeyAction.Jump), UiText.Key(KeyAction.Crouch), UiText.Key(KeyAction.Interact), UiText.Key(KeyAction.SelectPistol)));
            Assert.AreEqual((Shape(0), Shape(2), Shape(2)), (UiText.PadTakes, UiText.RerollKey, UiText.OpeningRerollKey));
            Assert.AreEqual(english ? ("Cross", "Circle", "Square", "Triangle") : ("nút X", "nút tròn", "nút vuông", "nút tam giác"),
                (UiText.KeyInText(KeyAction.Jump), UiText.KeyInText(KeyAction.Crouch), UiText.KeyInText(KeyAction.Interact), UiText.KeyInText(KeyAction.SelectPrimary)), "In a sentence they need words.");
            Assert.AreEqual(english ? "Press Square to play on as a BOT" : "Nhấn nút vuông để chơi tiếp bằng một BOT", UiText.TakeBody);
            StringAssert.EndsWith(english ? "Circle: cancel." : "Nút tròn: thôi.", UiText.PressNewKeyNote(KeyAction.Reload));
            Assert.AreEqual(UiText.CrossSign.ToString(), UiText.Key(KeyAction.UseMedkit), "The cross for the thumb is the same on both.");
        }

        /// <summary>A sign that only a drawing can show must never get into a sentence: there it would be an empty box.</summary>
        [Test]
        public void WhatIsDrawnStaysOutOfTheSentences([Values(false, true)] bool english, [Values] PadMake make)
        {
            UiText.English = english;
            UiText.UseKeys(new KeyMap(), true, make: make);
            var texts = Sentences(new MatchConfig()).Select(s => s.Text).Where(t => t.Length > 1).ToList();
            // Two entries of that list are rows of signs and no sentences.
            texts.Remove(string.Join(" ", UiText.Controls.Select(c => c.Key)));
            texts.Remove(UiText.CardKey(0) + UiText.CardKey(1) + UiText.CardKey(2));
            texts.AddRange(UiText.Hints);
            texts.AddRange(UiText.SpecialHints);
            texts.AddRange(UiText.Controls.Select(c => c.Does));
            texts.AddRange(All.Select(UiText.KeyInText));
            foreach (KeyAction action in All) texts.AddRange(new[] { UiText.PressNewKeyNote(action), UiText.KeyChanged(action), UiText.KeysSwapped(action, KeyAction.Jump) });
            foreach (string text in texts)
                foreach (char letter in text) Assert.IsTrue(letter < UiText.CrossSign || letter > UiText.ShapeSign + 3, text);
            foreach ((string key, string does) in UiText.Controls) Assert.IsTrue(key.Length == 1 || key.All(c => c < UiText.CrossSign), does);
        }

        [Test]
        public void EnglishHasNoVietnameseLeft()
        {
            UiText.English = true;
            foreach ((bool pad, PadMake make) in new[] { (false, PadMake.Xbox), (true, PadMake.Xbox), (true, PadMake.DualShock), (true, PadMake.DualSense) })
            {
                UiText.UseKeys(new KeyMap(), pad, make: make);
                var texts = new List<string>(Sentences(new MatchConfig()).Where(s => s.Text != UiText.Objective(Goal.PickCards) && s.Text != UiText.Objective(Goal.PickTeamCard)
                    && !s.Text.Contains("ném vung") && !s.Text.Contains("còi")).Select(s => s.Text));
                texts.AddRange(All.Select(UiText.ActionName));
                texts.AddRange(UiText.SpecialHints);
                texts.AddRange(UiText.Controls.Select(c => c.Does));
                foreach (KeyAction action in All) texts.AddRange(new[] { UiText.PressNewKey(action), UiText.PressNewKeyNote(action), UiText.KeyChanged(action), UiText.KeysSwapped(action, KeyAction.Jump) });
                texts.AddRange(new[]
                {
                    UiText.ControlSettings, UiText.KeysTitle, UiText.KeysNote, UiText.PadTitle, UiText.PadNote, UiText.PadSpeed, UiText.PadInvert, UiText.PadInvertNote, UiText.PadHelp, UiText.PadHelpNote,
                    UiText.Rumble, UiText.ResetKeys, UiText.ResetKeysAsk, UiText.ResetKeepsKeys, UiText.KeyIsTaken, UiText.PadUnplugged, UiText.OtherPage, UiText.TeamPage, UiText.BrightnessNote
                });
                foreach (string text in texts)
                    foreach (char letter in text.Replace("Bầu Sô", "")) Assert.IsTrue(letter < '\u00C0' || letter >= UiText.CrossSign && letter < UiText.ShapeSign + 4, text);
            }
        }

        [Test]
        public void SignsShowWhatIsPrintedOnTheKeyButDigitsStayDigits()
        {
            var french = new Dictionary<string, string> { [Board + "w"] = "Z", [Board + "a"] = "q", [Board + "semicolon"] = "m", [Board + "1"] = "&", [Board + "4"] = "'", [Board + "leftShift"] = "Maj" };
            string Print(string path) => french.TryGetValue(path, out string text) ? text : null;
            var map = new KeyMap();
            map.Bind(KeyAction.Whistle, Board + "semicolon");
            UiText.UseKeys(map, false, Print);
            Assert.AreEqual(("Z", "Q", "S", "M", "1", "4", "Shift"), (UiText.Key(KeyAction.Forward), UiText.Key(KeyAction.Left), UiText.Key(KeyAction.Back), UiText.Key(KeyAction.Whistle),
                UiText.Key(KeyAction.SelectPrimary), UiText.Key(KeyAction.UseMedkit), UiText.Key(KeyAction.Sprint)));
            StringAssert.StartsWith("ZQSD để đi", UiText.Hints[0]);
            // The Vietnamese layout of Windows has letters where the digits are, and signs no font has must not come through.
            UiText.UseKeys(map, false, path => path.EndsWith("/1") ? "ă" : "\u2190");
            Assert.AreEqual(("1", "W", ";"), (UiText.Key(KeyAction.SelectPrimary), UiText.Key(KeyAction.Forward), UiText.Key(KeyAction.Whistle)));
        }

        [Test]
        public void ArrowsAreDrawnOnSignsAndSpelledInSentences()
        {
            var map = new KeyMap();
            map.Bind(KeyAction.Shove, Board + "upArrow");
            map.Bind(KeyAction.Attack, Mouse + "forwardButton");
            UiText.UseKeys(map, false);
            Assert.AreEqual(UiText.ArrowSign.ToString(), UiText.Key(KeyAction.Shove));
            StringAssert.StartsWith("Mũi tên lên để đẩy", UiText.Hints[(int)Hint.Shove]);
            StringAssert.Contains("bấm mũi tên lên đẩy", UiText.SpecialHints[1]);
            Assert.AreEqual("Chuột 5, chuột phải để đổi người", UiText.SpectatingTip);
            string[] keys = { "upArrow", "downArrow", "leftArrow", "rightArrow" };
            map = new KeyMap();
            for (int i = 0; i < 4; i++) map.Bind(KeyAction.Forward + i, Board + keys[i]);
            UiText.UseKeys(map, false);
            StringAssert.StartsWith("Các phím mũi tên để đi", UiText.Hints[0]);
        }

        [Test]
        public void WhoeverShowsASignIsToldOnceForEveryChange()
        {
            int told = 0;
            void Count() => told++;
            UiText.KeysChanged += Count;
            try
            {
                UiText.TellKeys();
                Assert.AreEqual(0, told);
                UiText.UseKeys(new KeyMap(), true);
                UiText.TellKeys();
                Assert.AreEqual(1, told);
                UiText.English = true;
                UiText.TellKeys();
                UiText.TellKeys();
                Assert.AreEqual(2, told, "Another language is another name.");
                Assert.AreEqual("D-pad left", UiText.KeyInText(KeyAction.Whistle));
            }
            finally
            {
                UiText.KeysChanged -= Count;
            }
        }

        // The right stick --------------------------------------------------------------------------

        [Test]
        public void TheDeadZoneIsRoundAndTheCurveBeginsAtNothing()
        {
            float before = 0f;
            for (int step = 0; step <= 100; step++)
            {
                float way = step / 100f, first = -1f;
                for (int turn = 0; turn < 48; turn++)
                {
                    float angle = turn * Mathf.PI / 24f;
                    var stick = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * way;
                    Vector2 shape = StickLook.Shape(stick);
                    if (way < StickLook.DeadZone + 0.005f)
                    {
                        Assert.Less(shape.magnitude, 1e-4f);
                        continue;
                    }
                    if (first < 0f) first = shape.magnitude;
                    Assert.AreEqual(first, shape.magnitude, 1e-4f, "The same in every direction.");
                    Assert.Less(Vector2.Angle(stick, shape), 0.05f, "No direction snaps to an axis.");
                }
                if (first < 0f) continue;
                Assert.GreaterOrEqual(first, before);
                Assert.Less(first - before, 0.03f, "No jump at " + way);
                before = first;
            }
            Assert.AreEqual(1f, before, 1e-4f);
            Assert.Less(StickLook.Shape(new Vector2(0.5f, 0f)).x, 0.3f, "Small movements stay small.");
        }

        private static float TurnFor(float seconds, float rate, Vector2 stick, float speed = 1f, float aim = 0f, float help = 1f)
        {
            var look = new StickLook();
            float turned = 0f;
            int frames = Mathf.RoundToInt(seconds * rate);
            for (int i = 0; i < frames; i++) turned += look.Turn(stick, 1f / rate, speed, false, aim, help).x;
            return turned;
        }

        [Test]
        public void ASecondTurnsAsFarAtAnyFrameRate()
        {
            foreach (Vector2 stick in new[] { Vector2.right, new Vector2(0.7f, 0f), new Vector2(0.4f, 0.4f) })
            {
                float at60 = TurnFor(1f, 60f, stick);
                foreach (float rate in new[] { 20f, 30f, 144f, 240f }) Assert.AreEqual(at60, TurnFor(1f, rate, stick), at60 * 0.001f, rate + " frames, " + stick);
            }
            float full = TurnFor(1f, 60f, Vector2.right);
            Assert.AreEqual(StickLook.YawSpeed + StickLook.YawExtra * (1f - StickLook.ExtraSeconds * 0.5f), full, 0.5f);
            Assert.AreEqual(2f * full, TurnFor(1f, 60f, Vector2.right, speed: 2f), 0.01f);
            Assert.AreEqual(StickLook.YawSpeed * StickLook.AimScale, TurnFor(1f, 60f, Vector2.right, aim: 1f), 0.01f, "With the gun at the eye it is slow and stays slow.");
            Assert.AreEqual(0.5f * full, TurnFor(1f, 60f, Vector2.right, help: 0.5f), 0.01f);
        }

        [Test]
        public void TheExtraSpeedGoesWithTheStickAndAHitchDoesNotTurnTheViewAround()
        {
            var look = new StickLook();
            Vector2 Now(Vector2 stick, float dt = Frame) => look.Turn(stick, dt, 1f, false, 0f, 1f);
            float first = Now(Vector2.right).x;
            for (int i = 0; i < 60; i++) Now(Vector2.right);
            Assert.Greater(Now(Vector2.right).x, first * 1.5f);
            Now(new Vector2(0.5f, 0f));
            Assert.AreEqual(first, Now(Vector2.right).x, first * 0.02f, "It begins anew.");
            Assert.AreEqual(Vector2.zero, Now(new Vector2(0.03f, -0.03f)));
            Assert.LessOrEqual(new StickLook().Turn(Vector2.right, 3f, 1f, false, 0f, 1f).x, (StickLook.YawSpeed + StickLook.YawExtra) * 0.1f);
            Vector2 up = new StickLook().Turn(Vector2.up, Frame, 1f, false, 0f, 1f), down = new StickLook().Turn(Vector2.up, Frame, 1f, true, 0f, 1f);
            Assert.Greater(up.y, 0f);
            Assert.AreEqual(-up.y, down.y, 1e-5f);
        }

        // Aim assist -------------------------------------------------------------------------------

        private static float Help(Night night, Vector3 forward, bool active = true, bool hidden = false, int frames = 30)
        {
            var assist = new AimAssist((from, to) => hidden);
            float help = 1f;
            for (int i = 0; i < frames; i++) help = assist.Update(night, new Vector3(0f, 1.6f, 0f), forward, active, Frame);
            return help;
        }

        [Test]
        public void TurningSlowsDownOnlyOverALivingZombieInSight()
        {
            Vector3 At(float x, float y, float z) => new Vector3(x, y, z).normalized;
            var night = new Night();
            for (int i = 0; i < night.Horde.Length; i++) night.Horde[i] = default;
            Assert.AreEqual(1f, Help(night, Vector3.forward), "Nobody there.");
            night.Horde[0] = new ZombieState { Mode = ZombieMode.Chase, Position = new Vector3(0f, 0f, 10f), Generation = 1, Health = 50 };
            Assert.AreEqual(AimAssist.Slowest, Help(night, Vector3.forward), 1e-4f);
            Assert.AreEqual(AimAssist.Slowest, Help(night, At(0.4f, -0.6f, 10f)), 1e-4f, "The shoulder counts too.");
            Assert.AreEqual(1f, Help(night, At(2f, 0f, 10f)), "Beside him.");
            Assert.AreEqual(1f, Help(night, At(0f, 3f, 10f)), "Above him.");
            Assert.AreEqual(1f, Help(night, Vector3.back), "Behind the back.");
            Assert.AreEqual(1f, Help(night, Vector3.up));
            Assert.AreEqual(1f, Help(night, Vector3.forward, hidden: true), "Behind a wall.");
            night.Horde[0].Position.z = AimAssist.Range + 1f;
            Assert.AreEqual(1f, Help(night, Vector3.forward), "Too far.");
            night.Horde[0].Position.z = 10f;
            night.Horde[0].Mode = ZombieMode.Inactive;
            Assert.AreEqual(1f, Help(night, Vector3.forward), "Dead.");
        }

        [Test]
        public void TheOneThatPlaysDeadIsNotGivenAway()
        {
            var night = new Night();
            for (int i = 0; i < night.Horde.Length; i++) night.Horde[i] = default;
            night.Put(0, 0, SpecialKind.Mannequin, new Vector3(0f, 0f, 8f), SpecialPhase.Dormant);
            night.Horde[0].Mode = ZombieMode.Idle;
            Assert.AreEqual(1f, Help(night, Vector3.forward));
            night.Put(0, 0, SpecialKind.Mannequin, new Vector3(0f, 0f, 8f), SpecialPhase.Active);
            night.Horde[0].Mode = ZombieMode.Chase;
            Assert.AreEqual(AimAssist.Slowest, Help(night, Vector3.forward), 1e-4f);
        }

        [Test]
        public void AMouseNeverFeelsTheHelpAndItNeverTurnsByItself()
        {
            var night = new Night();
            night.Horde[0] = new ZombieState { Mode = ZombieMode.Chase, Position = new Vector3(0f, 0f, 10f), Generation = 1, Health = 50 };
            bool asked = false;
            var assist = new AimAssist((from, to) => asked = true);
            for (int i = 0; i < 30; i++) Assert.AreEqual(1f, assist.Update(night, new Vector3(0f, 1.6f, 0f), Vector3.forward, false, Frame));
            Assert.IsFalse(asked, "Without a stick nobody even looks.");
            assist = new AimAssist((from, to) => false);
            float before = 1f;
            for (int i = 0; i < 30; i++)
            {
                float now = assist.Update(night, new Vector3(0f, 1.6f, 0f), Vector3.forward, true, Frame);
                Assert.LessOrEqual(now, before);
                Assert.Less(before - now, 0.2f, "Not all at once.");
                before = now;
            }
            Assert.AreEqual(1f, assist.Update(night, new Vector3(0f, 1.6f, 0f), Vector3.forward, false, Frame), "Gone with the stick.");
            Assert.AreEqual(Vector2.zero, new StickLook().Turn(Vector2.zero, Frame, 1f, false, 0f, AimAssist.Slowest), "A stick at rest turns nothing, whatever stands there.");
        }

        // The buttons ------------------------------------------------------------------------------

        private sealed class Hands
        {
            public readonly PadRules Rules = new PadRules();
            public bool Board, Covered, Room;
            private PadButtons _held;

            public Hands() => Step();

            public PlayerInput Step(PadButtons held = PadButtons.None, float forward = 0f, float dt = Frame)
            {
                var input = new PlayerInput();
                Rules.Read(ref input, new PadFrame { Held = held, Pressed = held & ~_held, Move = new Vector2(0f, forward) }, Board, Covered, Room, dt);
                _held = held;
                return input;
            }
        }

        [TestCase(PadButtons.RightTrigger, CommandButtons.Fire)]
        [TestCase(PadButtons.LeftTrigger, CommandButtons.Aim)]
        [TestCase(PadButtons.RightShoulder, CommandButtons.Reload)]
        [TestCase(PadButtons.LeftShoulder, CommandButtons.Shove)]
        [TestCase(PadButtons.A, CommandButtons.Jump)]
        [TestCase(PadButtons.X, CommandButtons.Interact)]
        [TestCase(PadButtons.Up, CommandButtons.UseMedkit)]
        [TestCase(PadButtons.Left, CommandButtons.Whistle)]
        [TestCase(PadButtons.RightStick, CommandButtons.Mark)]
        public void AButtonIsHeldForAsLongAsItIsDown(PadButtons button, CommandButtons does)
        {
            var hands = new Hands();
            PlayerInput input = hands.Step(button);
            Assert.AreEqual((does, does, true), (input.Held, input.Pressed, input.AnyKey));
            input = hands.Step(button);
            Assert.AreEqual((does, CommandButtons.None, false, true), (input.Held, input.Pressed, input.AnyKey, input.Any));
            Assert.AreEqual(CommandButtons.None, hands.Step().Held);
        }

        /// <summary>There is no button left for throwing. Which of the two it does is decided when it goes down.</summary>
        [Test]
        public void WhileAimingTheButtonThatReloadsThrows()
        {
            var hands = new Hands();
            const PadButtons Aims = PadButtons.LeftTrigger, Reloads = PadButtons.RightShoulder;
            hands.Step(Aims);
            PlayerInput input = hands.Step(Aims | Reloads);
            Assert.AreEqual((CommandButtons.Aim | CommandButtons.Throw, CommandButtons.Throw), (input.Held, input.Pressed));
            Assert.AreEqual(CommandButtons.Throw, hands.Step(Reloads).Held, "The other finger may let go first.");
            Assert.AreEqual(CommandButtons.None, hands.Step().Held, "That is the throw.");
            Assert.AreEqual(CommandButtons.Reload, hands.Step(Reloads).Held);
            Assert.AreEqual(CommandButtons.Aim | CommandButtons.Reload, hands.Step(Aims | Reloads).Held, "It began as reloading.");
        }

        /// <summary>The arm on the screen goes up and down at the moments at which the match thinks so too.</summary>
        [Test]
        public void TheHandIsUpWhileTheKeyToThrowIsHeldUntilAimingOrShovingTakesItDown([Values(CommandButtons.Aim, CommandButtons.Shove)] CommandButtons stops)
        {
            var brain = new HumanBrain(0f, 0f);
            bool Raises(CommandButtons held, CommandButtons pressed = CommandButtons.None)
            {
                brain.Sample(new PlayerInput { Held = held, Pressed = pressed });
                return brain.RaisesThrow;
            }
            Assert.IsFalse(Raises(CommandButtons.None));
            Assert.IsTrue(Raises(CommandButtons.Throw, CommandButtons.Throw) && Raises(CommandButtons.Throw));
            Assert.IsFalse(Raises(CommandButtons.Throw | stops, stops));
            Assert.IsFalse(Raises(CommandButtons.Throw), "It stays down although the key does.");
            Assert.IsFalse(Raises(CommandButtons.None));
            Assert.IsTrue(Raises(CommandButtons.Throw, CommandButtons.Throw), "The next press is a new one.");
            brain.Blocked = true;
            Assert.IsFalse(brain.RaisesThrow, "Nobody throws behind a menu.");
        }

        [Test]
        public void YChangesGunsAndTheCrossTalks()
        {
            var hands = new Hands();
            Assert.IsTrue(hands.Step(PadButtons.Y).SwitchWeapon);
            Assert.IsFalse(hands.Step(PadButtons.Y).SwitchWeapon);
            Assert.IsTrue(hands.Step(PadButtons.Right).Talk && hands.Step(PadButtons.Right).Talk);
            Assert.IsFalse(hands.Step().Talk);
            Assert.IsTrue(hands.Step(PadButtons.Down).WordsHeld && hands.Step(PadButtons.Down).WordsHeld);
            Assert.IsFalse(hands.Step().WordsHeld);
            PlayerInput view = hands.Step(PadButtons.View);
            Assert.IsTrue(view.BoardHeld && view.BoardPressed);
        }

        [Test]
        public void BCrouchesUntilSomethingEndsIt()
        {
            var hands = new Hands();
            Assert.AreEqual(CommandButtons.Crouch, hands.Step(PadButtons.B).Held);
            Assert.AreEqual(CommandButtons.Crouch, hands.Step().Held, "Nobody holds the button.");
            hands.Step(PadButtons.B);
            Assert.AreEqual(CommandButtons.None, hands.Step().Held);

            hands.Step(PadButtons.B);
            Assert.AreEqual(CommandButtons.None, hands.Step(PadButtons.A).Held, "Getting up is not a jump.");
            Assert.AreEqual(CommandButtons.None, hands.Step(PadButtons.A).Held, "Nor is it one while the thumb stays.");
            hands.Step();
            Assert.AreEqual(CommandButtons.Jump, hands.Step(PadButtons.A).Held);

            hands.Step(PadButtons.B);
            Assert.AreEqual(CommandButtons.Sprint, hands.Step(PadButtons.LeftStick, forward: 1f).Held, "Running gets up.");
            hands.Step(PadButtons.B);
            hands.Rules.LetGo();
            Assert.AreEqual(CommandButtons.None, hands.Step().Held, "Down, dead, or somebody else.");
        }

        /// <summary>The gamepad is put down, or its battery is empty: there is no B any more.</summary>
        [TestCase(CommandButtons.Crouch)]
        [TestCase(CommandButtons.Jump)]
        [TestCase(CommandButtons.Sprint)]
        public void WhoGoesOverToTheKeyboardGetsUp(CommandButtons key)
        {
            var rules = new PadRules();
            PlayerInput Step(PadButtons pad, CommandButtons held, CommandButtons pressed)
            {
                var input = new PlayerInput { Held = held, Pressed = pressed };
                rules.Read(ref input, new PadFrame { Held = pad, Pressed = pad }, false, false, false, Frame);
                return input;
            }
            Step(PadButtons.None, CommandButtons.None, CommandButtons.None);
            Assert.AreEqual(CommandButtons.Crouch, Step(PadButtons.B, CommandButtons.None, CommandButtons.None).Held);
            Assert.AreEqual(CommandButtons.Crouch | CommandButtons.Fire, Step(PadButtons.None, CommandButtons.Fire, CommandButtons.Fire).Held);
            Assert.AreEqual(key, Step(PadButtons.None, key, key).Held);
            Assert.AreEqual(CommandButtons.None, Step(PadButtons.None, CommandButtons.None, CommandButtons.None).Held);
        }

        [Test]
        public void SprintingLastsWhileTheStickPointsForward()
        {
            var hands = new Hands();
            Assert.AreEqual(CommandButtons.Sprint, hands.Step(PadButtons.LeftStick, forward: 1f).Held);
            for (int i = 0; i < 100; i++) Assert.AreEqual(CommandButtons.Sprint, hands.Step(forward: 1f).Held);
            Assert.AreEqual(CommandButtons.None, hands.Step(forward: 0.2f).Held);
            Assert.AreEqual(CommandButtons.None, hands.Step(forward: 1f).Held);
            hands.Step(PadButtons.LeftStick, forward: 1f);
            Assert.AreEqual(CommandButtons.Fire, hands.Step(PadButtons.RightTrigger, forward: 1f).Held);
            Assert.AreEqual(CommandButtons.None, hands.Step(forward: 1f).Held, "Shooting ends it for good.");
            Assert.AreEqual(CommandButtons.None, hands.Step(PadButtons.LeftStick).Held, "Nobody sprints on the spot.");
        }

        [Test]
        public void WhoCrouchesAndGoesAwayIsNotThereAnyMore()
        {
            var hands = new Hands { Room = true };
            hands.Step(PadButtons.B);
            PlayerInput input = hands.Step();
            Assert.AreEqual(CommandButtons.Crouch, input.Held);
            Assert.IsFalse(input.Any, "No finger is on anything.");
            for (float t = 0f; t < PadRules.LatchSeconds + 0.1f; t += 0.1f) input = hands.Step(dt: 0.1f);
            Assert.AreEqual(CommandButtons.None, input.Held, "The host counts every command as somebody who is there.");

            hands = new Hands();
            hands.Step(PadButtons.B);
            for (float t = 0f; t < 60f; t += 0.1f) input = hands.Step(dt: 0.1f);
            Assert.AreEqual(CommandButtons.Crouch, input.Held, "Alone nobody is replaced, and nobody has to get up.");
        }

        [Test]
        public void TheButtonThatClosedAMenuDoesNothingInTheMatch()
        {
            foreach (PadButtons button in new[] { PadButtons.A, PadButtons.B, PadButtons.X, PadButtons.Y, PadButtons.Up, PadButtons.Left, PadButtons.Right })
            {
                // The menu goes before the match reads the same press, or after it.
                foreach (bool before in new[] { true, false })
                {
                    var hands = new Hands { Covered = true };
                    hands.Step();
                    if (before) hands.Covered = false;
                    for (int i = 0; i < 3; i++)
                    {
                        PlayerInput input = hands.Step(button);
                        Assert.AreEqual((CommandButtons.None, CommandButtons.None, false, false), (input.Held, input.Pressed, input.Talk, input.SwitchWeapon), button + " " + before);
                        hands.Covered = false;
                    }
                    hands.Step();
                    PlayerInput again = hands.Step(button);
                    Assert.IsTrue(again.Held != CommandButtons.None || again.Talk || again.SwitchWeapon, button + " works again.");
                }
            }
        }

        [Test]
        public void OnTheBoardTheButtonsBelongToTheCards()
        {
            var hands = new Hands { Board = true };
            PlayerInput input = hands.Step(PadButtons.Right);
            Assert.AreEqual((1, false, CommandButtons.None), (input.CardStep, input.Talk, input.Held));
            Assert.AreEqual(0, hands.Step(PadButtons.Right).CardStep, "One step for one press.");
            Assert.AreEqual(-1, hands.Step(PadButtons.Left).CardStep);
            input = hands.Step(PadButtons.Down);
            Assert.AreEqual((1, false), (input.TurnPage, input.WordsHeld));
            Assert.AreEqual(0, hands.Step().TurnPage);
            Assert.AreEqual(-1, hands.Step(PadButtons.Up).TurnPage);
            input = hands.Step(PadButtons.A);
            Assert.AreEqual((true, CommandButtons.None), (input.TakeCard, input.Held | input.Pressed));
            input = hands.Step(PadButtons.X);
            Assert.AreEqual((true, CommandButtons.None), (input.ChangeCards, input.Held | input.Pressed));
            input = hands.Step(PadButtons.B);
            Assert.AreEqual((true, CommandButtons.None), (input.CloseBoard, input.Held | input.Pressed));
            hands.Board = false;
            Assert.AreEqual(CommandButtons.None, hands.Step(PadButtons.B).Held, "The board is gone, the thumb is still there.");
            Assert.AreEqual(CommandButtons.None, hands.Step().Held);

            // The rest goes on: nobody stands still to read.
            hands.Board = true;
            Assert.AreEqual(CommandButtons.Fire | CommandButtons.Reload, hands.Step(PadButtons.RightTrigger | PadButtons.RightShoulder).Held);
        }

        [Test]
        public void WhatBeganBeforeTheBoardGoesOnBehindIt()
        {
            var hands = new Hands();
            Assert.AreEqual(CommandButtons.UseMedkit, hands.Step(PadButtons.Up).Held);
            hands.Board = true;
            PlayerInput input = hands.Step(PadButtons.Up);
            Assert.AreEqual((CommandButtons.UseMedkit, 0), (input.Held, input.TurnPage));
            Assert.AreEqual(CommandButtons.None, hands.Step().Held);
        }

        // Which device, and the motors -------------------------------------------------------------

        [Test]
        public void TheSignsFollowTheDeviceButNotEveryNudge()
        {
            var choice = new DeviceChoice();
            int changes = 0;
            void For(float seconds, bool keys = false, float mouse = 0f, bool pad = false)
            {
                for (float t = 0f; t < seconds; t += Frame) if (choice.Update(keys, mouse, pad, Frame)) changes++;
            }
            For(1f);
            Assert.IsFalse(choice.Pad, "A keyboard until a gamepad is used.");
            For(Frame, pad: true);
            Assert.IsTrue(choice.Pad);
            For(3f, mouse: 0.3f);
            Assert.IsTrue(choice.Pad, "A table that trembles.");
            For(0.3f, mouse: 20f);
            Assert.IsFalse(choice.Pad, "A stroke of the mouse.");
            changes = 0;
            For(4f, keys: true, pad: true);
            Assert.AreEqual(0, changes, "Both at once change nothing.");
            for (int i = 0; i < 240; i++) if (choice.Update(i % 2 == 0, 0f, i % 2 == 1, Frame)) changes++;
            Assert.LessOrEqual(changes, 1 + Mathf.CeilToInt(240 * Frame / DeviceChoice.Pause), "Never faster than anybody can read.");
        }

        [Test]
        public void AnotherKindOfGamepadHasOtherNamesAtOnce()
        {
            var choice = new DeviceChoice();
            bool For(float seconds, bool keys, bool pad, PadMake make)
            {
                bool changed = false;
                for (float t = 0f; t < seconds; t += Frame) changed |= choice.Update(keys, 0f, pad, Frame, make);
                return changed;
            }
            Assert.IsTrue(For(1f, false, true, PadMake.DualSense));
            Assert.AreEqual((true, PadMake.DualSense), (choice.Pad, choice.Make));
            Assert.IsFalse(For(2f, false, true, PadMake.DualSense), "Nothing new.");
            Assert.IsFalse(For(2f, false, false, PadMake.Xbox), "Nobody touches anything.");
            Assert.AreEqual(PadMake.DualSense, choice.Make);
            Assert.IsTrue(For(Frame, false, true, PadMake.Xbox), "The other one that is plugged in.");
            Assert.AreEqual((true, PadMake.Xbox), (choice.Pad, choice.Make));
            Assert.IsFalse(For(DeviceChoice.Pause * 0.5f, false, true, PadMake.DualShock), "Never faster than anybody can read.");
            Assert.IsTrue(For(1f, true, false, PadMake.Xbox));
            Assert.IsFalse(choice.Pad);
            Assert.IsTrue(For(1f, false, true, PadMake.DualShock));
            Assert.AreEqual((true, PadMake.DualShock), (choice.Pad, choice.Make));
            choice.Set(false);
            Assert.IsFalse(choice.Pad, "It was unplugged.");
        }

        [Test]
        public void EveryShakeFadesAndTheStrongestCounts()
        {
            var levels = new RumbleLevels();
            Assert.IsTrue(levels.Still);
            levels.Shot(WeaponId.Pistol);
            float pistol = levels.Low;
            levels.Stop();
            levels.Shot(WeaponId.Shotgun);
            float shotgun = levels.Low;
            Assert.Greater(shotgun, pistol);
            levels.Shot(WeaponId.Pistol);
            Assert.AreEqual(shotgun, levels.Low);
            for (int i = 0; i < 60; i++) levels.Update(Frame);
            Assert.IsTrue(levels.Still, "A second later nothing turns.");
            levels.Hurt(10);
            float scratch = levels.Low;
            levels.Hurt(80);
            Assert.Greater(levels.Low, scratch);
            Assert.LessOrEqual(levels.Low, 1f);
            levels.Stop();
            levels.Stomp(RumbleLevels.StompRange + 5f);
            Assert.IsTrue(levels.Still, "Too far away.");
            levels.Stomp(0f);
            Assert.AreEqual(1f, levels.Low, 1e-4f);
            levels.Stop();
            Assert.IsTrue(levels.Still);
        }
    }
}
