using System;
using System.IO;
using System.Linq;
using GameZombie.Client;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;
using GraphicsTier = GameZombie.Client.GraphicsTier;

namespace GameZombie.Tests
{
    /// <summary>The parts of the interface that need no screen: settings, objective rows, answers, spectating, music levels.</summary>
    public class InterfaceTests
    {
        private const string Folder = ".tmp/test-results/settings";

        private static string FreshPath(string name)
        {
            Directory.CreateDirectory(Folder);
            string path = Folder + "/" + name + ".json";
            if (File.Exists(path)) File.Delete(path);
            return path;
        }

        /// <summary>Reads the ledger in its own way, so a mistake of the builder cannot hide itself.</summary>
        [Test]
        public void AC35_CreditsHoldEveryLineTheLedgerDemands()
        {
            string[] table = File.ReadAllLines("THIRD_PARTY_ASSETS.md").Where(l => l.StartsWith("| ID |") || l.StartsWith("| TPA-")).ToArray();
            string[] Cells(string line) => line.Replace("\\|", "\u0001").Split('|').Select(c => c.Trim().Replace('\u0001', '|')).ToArray();
            string[] header = Cells(table[0]);
            int state = Array.IndexOf(header, "Trạng thái"), must = Array.IndexOf(header, "Bắt buộc ghi công"), credit = Array.IndexOf(header, "Dòng ghi công");
            string[] demanded = table.Skip(1).Select(Cells).Where(c => c[state] == "Được dùng" && c[must] == "Có").Select(c => c[credit]).Distinct().ToArray();
            Assert.Greater(demanded.Length, 0);
            string[] shown = CreditsFile.Read(UnityEditor.AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/GameZombie/UI/Credits.json"));
            CollectionAssert.AreEqual(demanded, shown, "The ledger has changed: run CreditsBuilder.Build.");
        }

        [Test]
        public void BreakPointsDoNotChangeACreditLine()
        {
            const string line = "\"A\" by B (https://sketchfab.com/3d-models/shotgun-remington-model-31-in-3-types-d95413fcdc9844aa9a09c413dfa4b293), CC BY 4.0";
            string shown = CreditsScreen.Breakable(line);
            Assert.AreNotEqual(line, shown);
            Assert.AreEqual(line, shown.Replace("\u200B", ""));
        }

        [Test]
        public void SixGunsAtOnceStayBelowFullScale()
        {
            const int rate = 48000;
            var random = new System.Random(5);
            float[] Shots(float level)
            {
                var data = new float[rate * 2];
                for (int gun = 0; gun < 6; gun++)
                    for (int start = gun * 37; start < rate; start += 4800 + gun * 211)
                        for (int i = 0; i < 6000 && start + i < rate; i++)
                        {
                            float value = level * Mathf.Exp(-i / 900f) * ((float)random.NextDouble() * 2f - 1f);
                            data[(start + i) * 2] += value;
                            data[(start + i) * 2 + 1] += value * 0.7f;
                        }
                return data;
            }
            void Run(Limiter limiter, float[] data)
            {
                var block = new float[2048];
                for (int at = 0; at < data.Length; at += block.Length)
                {
                    int count = Math.Min(block.Length, data.Length - at);
                    Array.Clear(block, 0, block.Length);
                    Array.Copy(data, at, block, 0, count);
                    limiter.Process(block, 2);
                    Array.Copy(block, 0, data, at, count);
                }
            }
            float[] loud = Shots(0.9f), before = (float[])loud.Clone();
            Assert.Greater(before.Max(v => Math.Abs(v)), 1.5f, "The guns must really overload the output.");
            var limited = new Limiter(rate);
            Run(limited, loud);
            Assert.LessOrEqual(loud.Max(v => Math.Abs(v)), Limiter.Ceiling);
            // A clipped peak would sit exactly on the ceiling many times in a row.
            int flat = 0;
            for (int i = 2; i < loud.Length; i += 2) flat += Mathf.Abs(loud[i]) >= Limiter.Ceiling && Mathf.Abs(loud[i - 2]) >= Limiter.Ceiling ? 1 : 0;
            Assert.Less(flat, 3);

            float[] quiet = Shots(0.1f), same = (float[])quiet.Clone();
            var idle = new Limiter(rate);
            Run(idle, quiet);
            for (int i = idle.LookAhead * 2; i < quiet.Length; i++) Assert.AreEqual(same[i - idle.LookAhead * 2], quiet[i]);
        }

        [Test]
        public void SettingsSurviveARestart()
        {
            string path = FreshPath("roundtrip");
            var store = new SettingsStore(path);
            int changes = 0;
            store.Changed += () => changes++;
            store.Edit(s =>
            {
                s.mouseSensitivity = 1.7f;
                s.keys = "Reload=<Keyboard>/f;Shove=<Keyboard>/r";
                s.padSensitivity = 2.2f;
                s.padInvertY = true;
                s.aimAssist = s.rumble = false;
                s.masterVolume = 35;
                s.speechVolume = 55;
                s.voiceVolume = 45;
                s.micMode = MicMode.Hold;
                s.voiceToTeam = true;
                s.subtitles = s.ownTalk = false;
                s.teamTalk = TeamTalk.Important;
                s.soundCaptions = s.longWarnings = true;
                s.reduceFlashes = s.reduceCameraShake = s.reduceGore = true;
                s.flashlight = false;
                s.qualityTier = GraphicsTier.Low;
                s.brightness = 65;
                s.playerName = "Bảy \"A\\B\", {";
                s.lastAddress = "10.0.0.5:27016";
                s.roomsOnline = false;
            });
            Assert.AreEqual(1, changes);
            Assert.IsFalse(File.Exists(path), "Nothing is written before Save.");
            Assert.IsTrue(store.Save());
            Assert.IsFalse(File.Exists(path + ".tmp"));
            GameSettings read = new SettingsStore(path).Current;
            foreach (System.Reflection.FieldInfo field in typeof(GameSettings).GetFields().Where(f => !f.IsLiteral))
                Assert.AreEqual(field.GetValue(store.Current), field.GetValue(read), field.Name);
        }

        [TestCase("NVIDIA GeForce GTX 1660 SUPER", 5966, GraphicsTier.High)]
        [TestCase("NVIDIA GeForce RTX 4060", 7957, GraphicsTier.Ultra)]
        [TestCase("NVIDIA GeForce GTX 1060 6GB", 6052, GraphicsTier.High)]
        [TestCase("NVIDIA GeForce GTX 1650", 3935, GraphicsTier.High)]
        [TestCase("Radeon RX 580 Series", 8151, GraphicsTier.High)]
        [TestCase("NVIDIA GeForce GTX 960", 1990, GraphicsTier.Medium)]
        [TestCase("Intel(R) UHD Graphics 630", 8130, GraphicsTier.Medium)]
        [TestCase("Apple M1", 5461, GraphicsTier.Medium)]
        [TestCase("Apple M2", 16384, GraphicsTier.Medium)]
        [TestCase("Apple M3 Pro", 27648, GraphicsTier.High)]
        [TestCase("AMD Radeon Pro 5500M", 8176, GraphicsTier.High)]
        [TestCase("AMD Radeon(TM) Graphics", 512, GraphicsTier.Low)]
        public void TheFirstStartPicksATierForTheCard(string card, int megabytes, GraphicsTier tier) =>
            Assert.AreEqual(tier, GraphicsTierApplier.Suggested(card, megabytes));

        [Test]
        public void EverySettingHasItsAgreedKeyAndDefault()
        {
            string json = new GameSettings().ToJson();
            foreach (string line in new[]
                     {
                         "\"mouseSensitivity\": 1.0", "\"keys\": \"\"", "\"padSensitivity\": 1.0", "\"padInvertY\": false", "\"aimAssist\": true", "\"rumble\": true", "\"masterVolume\": 80", "\"speechVolume\": 100", "\"voiceVolume\": 100", "\"subtitles\": true", "\"teamTalk\": \"full\"", "\"ownTalk\": true",
                         "\"micMode\": \"off\"", "\"voiceToTeam\": false", "\"soundCaptions\": false", "\"longWarnings\": false", "\"reduceFlashes\": false", "\"reduceCameraShake\": false",
                         "\"flashlight\": true", "\"qualityTier\": \"high\"", "\"motionBlur\": false", "\"brightness\": 50", "\"reduceGore\": false",
                         "\"playerName\": \"Người chơi\"", "\"lastAddress\": \"\"", "\"roomsOnline\": true"
                     })
                StringAssert.Contains(line, json);
            GameSettings.Parse(json, out bool complete);
            Assert.IsTrue(complete);
            StringAssert.DoesNotContain("primaryWeapon", json, "Nobody chooses a gun any more.");
            GameSettings.Parse(json.Replace("\"flashlight\"", "\"primaryWeapon\": \"shotgun\", \"flashlight\""), out complete);
            Assert.IsTrue(complete, "The file of somebody who chose one before is as good as any.");
        }

        [Test]
        public void BadSettingsFallBackOneByOne()
        {
            GameSettings s = GameSettings.Parse("{ \"mouseSensitivity\": 99, \"masterVolume\": \"loud\", \"speechVolume\": 400, \"teamTalk\": \"never\", \"reduceFlashes\": true, \"flashlight\": \"dim\", \"brightness\": -40, \"playerName\": \"<b>Một cái tên dài hơn mười sáu chữ\", \"lastAddress\": \"nha.lan.vn\" }", out bool complete);
            Assert.IsFalse(complete);
            Assert.AreEqual(GameSettings.MaxSensitivity, s.mouseSensitivity);
            Assert.AreEqual(80, s.masterVolume);
            Assert.AreEqual(100, s.speechVolume);
            Assert.AreEqual(TeamTalk.Full, s.teamTalk);
            Assert.IsTrue(s.subtitles && s.ownTalk, "What an older file does not know is as for a new player.");
            Assert.IsTrue(s.reduceFlashes);
            Assert.IsTrue(s.flashlight);
            Assert.AreEqual(0, s.brightness);
            Assert.AreEqual("Một cái tên dài", s.playerName);
            Assert.AreEqual("", s.lastAddress);
            foreach (string broken in new[] { "", "not json", "{", "[]", null })
                Assert.AreEqual(80, GameSettings.Parse(broken, out _).masterVolume);
        }

        [Test]
        public void AnUnwritableFileKeepsTheSession()
        {
            string path = FreshPath("blocked");
            var store = new SettingsStore(path);
            store.Edit(s => s.masterVolume = 10);
            // A folder with the name of the temporary file makes every write fail.
            Directory.CreateDirectory(path + ".tmp");
            try
            {
                Assert.IsFalse(store.Save());
                Assert.AreEqual(10, store.Current.masterVolume);
            }
            finally
            {
                Directory.Delete(path + ".tmp");
            }
            Assert.IsTrue(store.Save());
        }

        /// <summary>A backup program may hold it just when the game starts.</summary>
        [Test]
        public void AFileThatCannotBeReadIsNotLost()
        {
            string path = FreshPath("held");
            var before = new SettingsStore(path);
            before.Edit(s => (s.keys, s.masterVolume, s.brightness) = ("Reload=<Keyboard>/k", 35, 65));
            Assert.IsTrue(before.Save());
            SettingsStore store;
            using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                store = new SettingsStore(path);
                Assert.AreEqual("", store.Current.keys);
                store.Edit(s => s.masterVolume = 10);
                Assert.IsFalse(store.Save(), "The player is told.");
                Assert.AreEqual(10, store.Current.masterVolume);
            }
            Assert.IsTrue(store.Save());
            GameSettings read = new SettingsStore(path).Current;
            Assert.AreEqual(("Reload=<Keyboard>/k", 10, 65), (read.keys, read.masterVolume, read.brightness));
            Assert.AreEqual(read.keys, store.Current.keys);
        }

        /// <summary>As large as a file may be, and made to keep the reader busy.</summary>
        [TestCase("\"playerName\": \"", "\\\\")]
        [TestCase("\"micDevice\": \"", "\\\\")]
        [TestCase("", "\"micDevice\": \"")]
        [TestCase("", "\"playerName\": \"a\\")]
        [TestCase("\"keys\": \"", "Reload=<Keyboard>/k;")]
        [TestCase("\"playerName\"", " ")]
        [TestCase("\"playerName\": \"", "<")]
        [Timeout(20000)]
        public void NoFileKeepsTheGameBusy(string start, string again)
        {
            string text = "{" + start + new System.Text.StringBuilder().Insert(0, again, 65000 / again.Length) + "\"}";
            var watch = System.Diagnostics.Stopwatch.StartNew();
            GameSettings.Parse(text, out _);
            Assert.Less(watch.Elapsed.TotalSeconds, 10.0);
        }

        [Test]
        public void AFileWithSomethingWrongLeavesACopy()
        {
            string path = FreshPath("typo"), copy = SettingsStore.BackupPath(path);
            const string typo = "{ \"keys\": \"Reload=<Keyboard>/k\" \"masterVolume\": 35 }";
            File.WriteAllText(path, typo);
            var store = new SettingsStore(path);
            store.Edit(s => s.brightness = 65);
            Assert.IsTrue(store.Save());
            Assert.AreEqual(typo, File.ReadAllText(copy));
            store.Edit(s => s.brightness = 70);
            Assert.IsTrue(store.Save());
            Assert.AreEqual(typo, File.ReadAllText(copy), "Only the first time.");
            File.Delete(copy);
        }

        [Test]
        public void ResetKeepsWhoThePlayerIsAndWhichKeysHeUses()
        {
            var store = new SettingsStore(null);
            store.Edit(s =>
            {
                s.keys = "Reload=<Keyboard>/k";
                s.masterVolume = 5;
                s.reduceFlashes = true;
                s.playerName = "Lan";
                s.lastAddress = "10.0.0.5:27016";
                s.roomsOnline = false;
            });
            store.Reset();
            Assert.AreEqual(("Lan", "10.0.0.5:27016", "Reload=<Keyboard>/k"), (store.Current.playerName, store.Current.lastAddress, store.Current.keys));
            Assert.IsFalse(store.Current.roomsOnline, "Who asks nobody on the Internet goes on like that.");
            Assert.AreEqual(80, store.Current.masterVolume);
            Assert.IsFalse(store.Current.reduceFlashes);
        }

        [TestCase("-gz-perf")]
        [TestCase("-gz-view market-wide")]
        [TestCase("-gz-autoplay")]
        [TestCase("-gz-walkthrough")]
        [TestCase("-gz-duration 10")]
        public void AutomatedRunsSkipTheMenuAndTheSettingsFile(string line)
        {
            AutomationOptions options = AutomationOptions.Parse(line.Split(' '));
            Assert.IsTrue(options.SkipsMenu && options.Automated);
        }

        [Test]
        public void APlayerStartsInTheMenuWithTheirSettings()
        {
            AutomationOptions options = AutomationOptions.Parse(new[] { "-gz-seed", "5", "-gz-quality", "low", "-gz-log", "x.jsonl" });
            Assert.IsFalse(options.SkipsMenu || options.Automated);
        }

        [Test]
        public void AStageCanBeEnteredDirectly()
        {
            AutomationOptions byHand = AutomationOptions.Parse(new[] { "-gz-stage", "3" });
            Assert.IsTrue(byHand.Stage == 3 && byHand.SkipsMenu && !byHand.Automated && !byHand.RidesAlong, "a player keeps the settings");
            AutomationOptions film = AutomationOptions.Parse("-gz-walkthrough -gz-stage 4 -gz-film x -gz-weapon rifle".Split(' '));
            Assert.IsTrue(film.Stage == 4 && film.Automated && film.RidesAlong);
            Assert.IsFalse(AutomationOptions.Parse(new[] { "-gz-walkthrough" }).RidesAlong);
            Assert.IsTrue(AutomationOptions.Parse(new[] { "-gz-walkthrough", "-gz-run" }).RidesAlong);
            Assert.AreEqual(4, AutomationOptions.Parse(new[] { "-gz-view", "boss" }).Stage);
            Assert.AreEqual((2, 1), (AutomationOptions.Parse(new[] { "-gz-view", "room", "-gz-stage", "2" }).Stage, AutomationOptions.Parse(new[] { "-gz-view", "room" }).Stage));
            foreach (string wrong in new[] { "-gz-stage 0", "-gz-stage 5", "-gz-stage x", "-gz-stage", "-gz-stage 2 -gz-host", "-gz-stage 2 -gz-join 127.0.0.1" })
                Assert.Throws<ArgumentException>(() => AutomationOptions.Parse(wrong.Split(' ')), wrong);
        }

        [Test]
        public void AKindOfSpecialZombieCanBeAskedFor()
        {
            SpecialKind Asked(string line) => AutomationOptions.Parse(line.Split(' ')).Special;
            Assert.AreEqual(SpecialKind.None, Asked("-gz-stage 2"));
            string[] names = { "helmet", "speaker", "mannequin", "guard", "showman", "cable", "porter" };
            CollectionAssert.AreEquivalent(Enum.GetValues(typeof(SpecialKind)).Cast<SpecialKind>().Skip(1), names.Select(name => Asked("-gz-special " + name)));
            Assert.AreEqual(SpecialKind.Showman, Asked("-gz-stage 4 -gz-special showman"));
            Assert.AreEqual(SpecialKind.Cable, Asked("-gz-special cable -gz-host"));
            foreach (string wrong in new[] { "-gz-special", "-gz-special boss", "-gz-special none", "-gz-special showman -gz-stage 2", "-gz-special cable -gz-join 127.0.0.1" })
                Assert.Throws<ArgumentException>(() => AutomationOptions.Parse(wrong.Split(' ')), wrong);
        }

        [Test]
        public void ARoadCanBeAskedFor()
        {
            (int, RouteMark?) Asked(string line)
            {
                AutomationOptions options = AutomationOptions.Parse(line.Split(' '));
                return (options.Stage, options.Road);
            }
            Assert.AreEqual((3, (RouteMark?)RouteMark.Rain), Asked("-gz-stage 3 -gz-road mua"));
            Assert.AreEqual((2, (RouteMark?)RouteMark.Quiet), Asked("-gz-road imang"), "the first stage has no roads");
            Assert.AreEqual((4, (RouteMark?)RouteMark.Crowded), Asked("-gz-road dong -gz-stage 4"));
            Assert.AreEqual((1, (RouteMark?)RouteMark.Familiar), Asked("-gz-stage 1 -gz-road quen"));
            Assert.AreEqual((3, (RouteMark?)RouteMark.Jam), Asked("-gz-stage 3 -gz-road ketxe"));
            Assert.AreEqual((2, (RouteMark?)RouteMark.Blackout), Asked("-gz-road cupdien"));
            Assert.AreEqual((2, (RouteMark?)null), Asked("-gz-stage 2"));
            foreach (string wrong in new[] { "-gz-road", "-gz-road rain", "-gz-road mua -gz-stage 1", "-gz-road mua -gz-stage 4", "-gz-road ketxe -gz-stage 4", "-gz-road cupdien -gz-stage 4", "-gz-road mua -gz-host" })
                Assert.Throws<ArgumentException>(() => AutomationOptions.Parse(wrong.Split(' ')), wrong);
        }

        [Test]
        public void NetworkOptions()
        {
            AutomationOptions host = AutomationOptions.Parse(new[] { "-gz-host" });
            Assert.IsTrue(host.Host && !host.SkipsMenu, "A room starts in the lobby.");
            Assert.AreEqual((27015, 0), (host.Port, host.Players));
            host = AutomationOptions.Parse(new[] { "-gz-host", "27020", "-gz-name", "<b>Lan", "-gz-players", "6" });
            Assert.AreEqual((27020, "Lan", 6), (host.Port, host.Name, host.Players));
            Assert.Throws<ArgumentException>(() => AutomationOptions.Parse(new[] { "-gz-host", "70000" }));
            host = AutomationOptions.Parse(new[] { "-gz-host", "-gz-net-bench" });
            Assert.IsTrue(host.Automated && !host.SkipsMenu && host.Players == 1);
            host = AutomationOptions.Parse(new[] { "-gz-host" });
            Assert.IsFalse(host.Automated || host.LocalNetwork, "a player hosts with their settings, and only this machine gets in unless asked");
            AutomationOptions join = AutomationOptions.Parse(new[] { "-gz-join", "192.168.1.20:27016", "-gz-net-sim", "75,5" });
            Assert.AreEqual("192.168.1.20:27016", join.Join);
            Assert.AreEqual(0.075f, join.NetDelay, 1e-5f);
            Assert.AreEqual(0.05f, join.NetLoss, 1e-5f);
            Assert.Throws<ArgumentException>(() => AutomationOptions.Parse(new[] { "-gz-host", "-gz-join", "127.0.0.1" }));
            // Nothing that was started for a measurement or a test asks the Internet by itself.
            Assert.IsFalse(host.Online || host.Plain || join.Online);
            host = AutomationOptions.Parse(new[] { "-gz-host", "-gz-online" });
            Assert.AreEqual((true, true, (string)null), (host.Online, host.LocalNetwork, host.OnlineCode));
            host = AutomationOptions.Parse(new[] { "-gz-online", "k7xm 4qpt", "-gz-host", "27020" });
            Assert.AreEqual((true, "K7XM4QPT", 27020), (host.Online, host.OnlineCode, host.Port));
            Assert.AreEqual("K7XM-4QPT", AutomationOptions.Parse(new[] { "-gz-join", "K7XM-4QPT" }).Join);
            Assert.Throws<ArgumentException>(() => AutomationOptions.Parse(new[] { "-gz-host", "-gz-online", "12345678" }));
            foreach (string wrong in new[] { "75", "a,b", "-1,0", "10,101", "NaN,0" })
                Assert.Throws<ArgumentException>(() => AutomationOptions.Parse(new[] { "-gz-net-sim", wrong }), wrong);
        }

        [Test]
        public void EveryObjectiveRow()
        {
            var f = new MatchFixture();
            var tracker = new ObjectiveTracker();
            var real = new HudStage(f.Sim);
            Vector3 switch0 = f.Level.Gates[0].SwitchPosition, switch1 = f.Level.Gates[1].SwitchPosition;
            string At(float distance, Vector3 from)
            {
                real.Place(0, new Vector3(from.x, 0f, from.z - distance));
                return UiText.Objective(tracker.Evaluate(real, 0));
            }
            Assert.AreEqual("Đi theo con hẻm tới cổng chợ", At(12.5f, switch0));
            Assert.AreEqual("Mở cổng chợ", At(11.5f, switch0));
            Assert.AreEqual("Mở cổng chợ", At(15.5f, switch0), "Only a retreat past 16 m brings the walking goal back.");
            Assert.AreEqual("Đi theo con hẻm tới cổng chợ", At(16.5f, switch0));
            Assert.AreEqual("Đi theo con hẻm tới cổng chợ", At(15.5f, switch0));
            real.Gates[0].Mode = GateMode.Opening;
            Assert.AreEqual("Chờ cổng chợ mở", At(2f, switch0));
            real.Gates[0].Mode = GateMode.Open;
            Assert.AreEqual("Băng qua chợ tới bến xe", At(13f, switch1));
            Assert.AreEqual("Mở cổng bến xe", At(5f, switch1));
            real.Gates[1].Mode = GateMode.Opening;
            Assert.AreEqual("Chờ cổng bến xe mở", At(5f, switch1));
            real.Gates[1].Mode = GateMode.Open;
            Assert.AreEqual("Dùng bộ đàm gọi cứu hộ", At(5f, switch1));
            real.Now.Phase = MatchPhase.Holdout;
            Assert.AreEqual("Cầm cự chờ cứu hộ", At(0f, f.Level.RescueZoneCenter));
            real.Now.Phase = MatchPhase.Boarding;
            Assert.AreEqual("Bạn đang ở trong vùng", At(0f, f.Level.RescueZoneCenter));
            Assert.AreEqual("Vào vùng cứu hộ!", At(30f, f.Level.RescueZoneCenter));
            real.Survivors[0].Life = LifeState.Dead;
            Assert.AreEqual("Vào vùng cứu hộ!", At(0f, f.Level.RescueZoneCenter));
            real.Now.Phase = MatchPhase.Ended;
            Assert.AreEqual("", At(0f, f.Level.RescueZoneCenter));
        }

        [Test]
        public void EveryObjectiveOfAStage()
        {
            MatchFixture f = CardKit.Match(new MatchSetup { Seed = 1, Carry = RunCarry.Begin(7) });
            var tracker = new ObjectiveTracker();
            IMatchView view = f.Sim;
            Vector3 room = view.Level.Exit.Room.center;
            void Expect(Goal goal, int id = 0)
            {
                Assert.AreEqual(goal, tracker.Evaluate(view, id));
                Assert.IsNotEmpty(UiText.Objective(goal));
            }
            f.Ticks(1);
            // This level has two gates on the way, and the breaker is behind them.
            Expect(Goal.Gate1Go);
            f.OpenGate(0);
            Expect(Goal.Gate2Go);
            f.OpenGate(1);
            Expect(Goal.Breaker);
            f.Place(0, new Vector3(view.Level.Exit.Breaker.x, 0f, view.Level.Exit.Breaker.z));
            f.HoldInteract(0, InteractKind.HoldBreaker, 0);
            f.Seconds(2.1f);
            f.Release(0);
            Expect(Goal.Stand);
            for (int id = 0; id < 6; id++) f.Place(id, new Vector3(room.x + id % 3, 0f, room.z + id / 3));
            f.Place(5, new Vector3(room.x, 0f, room.z + 30f));
            f.Seconds(60f);
            Expect(Goal.EnterRoom, 5);
            Expect(Goal.WaitForTeam);
            f.Place(5, new Vector3(room.x, 0f, room.z));
            f.Ticks(1);
            Expect(Goal.ShutDoor);
            f.HoldInteract(0, InteractKind.CloseSafeDoor, 0);
            f.Seconds(2.1f);
            f.Release(0);
            Expect(Goal.PickRoad);
            foreach (int road in new[] { 0, 1 })
                StringAssert.Contains(UiText.Way(road == 0 ? view.Run.State.OfferA : view.Run.State.OfferB), UiText.Prompt(InteractKind.TakeRoad, road, view));
            Assert.AreNotEqual(UiText.Prompt(InteractKind.TakeRoad, 0, view), UiText.Prompt(InteractKind.TakeRoad, 1, view));

            // In the safe room the goal says which cards are missing, and with which key.
            f.Place(0, new Vector3(room.x - 1.5f, 0f, room.z + 1.5f));
            f.HoldInteract(0, InteractKind.TakeRoad, 0);
            f.Ticks(2);
            f.Release(0);
            Expect(Goal.PickCards);
            Assert.AreEqual("Tab: chọn thẻ của bạn", UiText.Objective(Goal.PickCards));
            Assert.AreEqual("F1: bầu thẻ của đội", UiText.Objective(Goal.PickTeamCard, "F1"));
            while (f.Hand(0).Turns > 0) f.Press(0, CardAction.Take1);
            Expect(Goal.PickTeamCard);
            var stage = new HudStage(view);
            stage.Vote(0, 1);
            Assert.AreEqual(Goal.WaitForCards, tracker.Evaluate(stage, 0));
            Assert.IsTrue(CardRowPanel.WordsStay(view, 100f));
            stage.Now.Phase = MatchPhase.Advancing;
            Assert.AreEqual((true, false), (CardRowPanel.WordsStay(stage, 29f), CardRowPanel.WordsStay(stage, 31f)));
        }

        [Test]
        public void AGunOnTheGroundSaysWhatItIs()
        {
            var f = new MatchFixture();
            ref PickupState item = ref f.Sim.Context.Pickups[0];
            item.Kind = PickupKind.Gun;
            foreach ((WeaponId gun, string text) in new[] { (WeaponId.Smg, "tiểu liên"), (WeaponId.Machete, "mã tấu"), (WeaponId.Rifle, "súng trường"), (WeaponId.Shotgun, "Shotgun"), (WeaponId.Crossbow, "nỏ") })
            {
                item.Gun = new WeaponState { Id = gun, Magazine = 1 };
                Assert.AreEqual("Lấy " + text, UiText.Prompt(InteractKind.Pickup, 0, f.Sim));
                Assert.AreEqual("Lấy " + text + ", để lại súng trường", UiText.Prompt(InteractKind.Pickup, 0, f.Sim, 0));
            }
            item.Gun = new WeaponState { Id = WeaponId.Revolver };
            Assert.AreEqual("Lấy súng ổ quay, để lại súng lục (hết đạn)", UiText.Prompt(InteractKind.Pickup, 0, f.Sim, 0), "It takes the place of the pistol and not of the rifle.");
        }

        [Test]
        public void GearOnTheGroundSaysWhatItDoes()
        {
            var f = new MatchFixture();
            ref PickupState item = ref f.Sim.Context.Pickups[0];
            item.Kind = PickupKind.Gear;
            foreach ((GearKind gear, string text) in new[]
                     {
                         (GearKind.FireRounds, "Nạp đạn cháy cho súng trường"), (GearKind.Silencer, "Gắn ống giảm thanh cho súng trường"), (GearKind.Grenade, "Nhặt lựu đạn"),
                         (GearKind.Vest, "Mặc áo giáp"), (GearKind.Drink, "Uống nước tăng lực")
                     })
            {
                item.Gear = gear;
                Assert.AreEqual(text, UiText.Prompt(InteractKind.Pickup, 0, f.Sim, 0));
            }
            ref SurvivorState s = ref f.Sim.Context.Survivors[0];
            (s.Throwable, s.Throwables, item.Gear) = (GearKind.Molotov, 1, GearKind.Grenade);
            Assert.AreEqual("Đổi bom xăng lấy lựu đạn", UiText.Prompt(InteractKind.Pickup, 0, f.Sim, 0));
        }

        [Test]
        public void BusyIsOnlyExplainedForARevive()
        {
            Assert.AreEqual("Đã có người cứu", UiText.Reject(RejectReason.Busy, InteractKind.Revive));
            foreach (InteractKind kind in Enum.GetValues(typeof(InteractKind)))
                if (kind != InteractKind.Revive) Assert.IsNull(UiText.Reject(RejectReason.Busy, kind), kind.ToString());
            Assert.AreEqual("Đã mang đủ", UiText.Reject(RejectReason.MedkitFull, InteractKind.Pickup));
            Assert.AreEqual("Đạn đã đầy", UiText.Reject(RejectReason.AmmoFull, InteractKind.Pickup));
            Assert.AreEqual("Không có túi cứu thương", UiText.Reject(RejectReason.NoMedkit, InteractKind.None));
            Assert.AreEqual("Chưa cần băng bó", UiText.Reject(RejectReason.HealthFull, InteractKind.None));
            Assert.IsNull(UiText.Reject(RejectReason.OutOfRange, InteractKind.OpenGate));
        }

        [Test]
        public void AC24_SpectatingStartsInTimeAndSkipsTheDead()
        {
            var stage = new HudStage(new MatchFixture().Sim);
            var spectator = new Spectator(0, false);
            spectator.Update(stage, 1f, 0);
            Assert.IsFalse(spectator.Active);
            stage.Survivors[0].Life = LifeState.Dead;
            stage.Survivors[1].Life = LifeState.Downed;
            float waited = 0f;
            for (; !spectator.Active && waited < 5f; waited += 0.1f) spectator.Update(stage, 0.1f, 1);
            Assert.That(waited, Is.InRange(1.4f, 3f));
            Assert.AreEqual(2, spectator.WatchedId, "The nearest healthy teammate comes before a nearer one on the ground.");
            spectator.Update(stage, 0.1f, 1);
            Assert.AreEqual(2, spectator.WatchedId, "The click that was meant for the gun is ignored.");
            spectator.Update(stage, 0.5f, 0);
            stage.Survivors[3].Life = LifeState.Dead;
            spectator.Update(stage, 0.1f, 1);
            Assert.AreEqual(4, spectator.WatchedId);
            spectator.Update(stage, 0.1f, -1);
            Assert.AreEqual(2, spectator.WatchedId);
            spectator.Update(stage, 0.1f, -1);
            Assert.AreEqual(1, spectator.WatchedId);
            stage.Survivors[1].Life = LifeState.Dead;
            spectator.Update(stage, 0.5f, 0);
            Assert.AreEqual(1, spectator.WatchedId, "Held for a moment.");
            spectator.Update(stage, 0.6f, 0);
            Assert.AreEqual(2, spectator.WatchedId);
        }

        [Test]
        public void DucksTakeTheLowestGainAndLetGo()
        {
            var mix = new AudioMix(2);
            float normal = mix.Gain(AudioBus.Guns);
            mix.Lower(0, AudioBus.Guns, -6f, 0.05f, 0.3f, 0.25f);
            mix.Lower(1, AudioBus.Guns, -4f, 0.05f, 0.3f, 0.25f);
            mix.Update(0.01f);
            Assert.That(mix.Gain(AudioBus.Guns), Is.InRange(normal * 0.8f, normal * 0.99f), "A ramp, not a step.");
            for (int i = 0; i < 10; i++) mix.Update(0.01f);
            Assert.AreEqual(normal * 0.501f, mix.Gain(AudioBus.Guns), 0.01f, "Two reasons do not add up.");
            for (int i = 0; i < 100; i++) mix.Update(0.01f);
            Assert.AreEqual(normal, mix.Gain(AudioBus.Guns), 0.001f);
        }

        [Test]
        public void MusicFollowsThePace()
        {
            var levels = new float[5];
            MusicDirector.Levels(MatchPhase.Advancing, PacingPhase.Rest, 80f, false, false, levels);
            CollectionAssert.AreEqual(new[] { 0.65f, 0f, 0f, 0f, 0f }, levels);
            MusicDirector.Levels(MatchPhase.Advancing, PacingPhase.BuildUp, 100f, false, false, levels);
            CollectionAssert.AreEqual(new[] { 0.57f, 0.8f, 0f, 0f, 0f }, levels);
            MusicDirector.Levels(MatchPhase.Advancing, PacingPhase.Peak, 50f, true, false, levels);
            CollectionAssert.AreEqual(new[] { 0.2f, 0.5f, 1f, 0.8f, 0f }, levels);
            MusicDirector.Levels(MatchPhase.Holdout, PacingPhase.Holdout, 50f, true, true, levels);
            CollectionAssert.AreEqual(new[] { 0f, 0.6f, 1f, 0.9f, 0.8f }, levels);
        }

        [Test]
        public void AClickThatClosedAMenuDoesNotFire()
        {
            var brain = new HumanBrain(0f, 0f) { Blocked = true };
            brain.Blocked = false;
            var f = new MatchFixture();
            var context = new BrainContext(f.Sim, 0, SimTime.TickSeconds);
            brain.Sample(new PlayerInput { Held = CommandButtons.Fire | CommandButtons.Sprint, Pressed = CommandButtons.Fire });
            Assert.AreEqual(CommandButtons.Sprint, brain.Think(context).Buttons);
            brain.Sample(new PlayerInput { Held = CommandButtons.Sprint });
            brain.Sample(new PlayerInput { Held = CommandButtons.Fire, Pressed = CommandButtons.Fire });
            Assert.AreEqual(CommandButtons.Fire, brain.Think(context).Buttons & CommandButtons.Fire);
        }
    }
}
