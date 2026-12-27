using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Net;
using GameZombie.Sim;
using NUnit.Framework;

namespace GameZombie.Tests
{
    /// <summary>
    /// What the screens about the nights, the run of the day, the collection and the picture say (roguelite-run/04-ui-spec.md
    /// section 7), as far as it needs no picture.
    /// </summary>
    public class ReplayTextTests
    {
        private static readonly DateTime Noon = new DateTime(2026, 12, 27, 5, 0, 0, DateTimeKind.Utc);
        private readonly MatchConfig _config = RunVariantTests.AllCards(new MatchConfig());
        private readonly List<string> _folders = new List<string>();

        [TearDown]
        public void TearDown()
        {
            UiText.Room = null;
            foreach (string folder in _folders) if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        private static string Plain(string text) => text.Replace('\u00A0', ' ');

        private string NewFolder()
        {
            string folder = Path.Combine(Directory.GetCurrentDirectory(), ".tmp", "replay-test-" + Guid.NewGuid().ToString("N"));
            _folders.Add(folder);
            return folder;
        }

        // The nights ----------------------------------------------------------------------------------

        [Test]
        public void EveryNightSaysWhatIsDifferentWithTheNumbersOfTheConfig()
        {
            var config = new RunConfig
            {
                safeAmmoShare = 0.7f, difficulties = new[]
                {
                    new DifficultyNumbers { hordeScale = 0.8f, specialScale = 0.6f, warningScale = 1.3f, safeAmmoShare = 1f }, new DifficultyNumbers(),
                    new DifficultyNumbers { hordeScale = 1.2f, specialScale = 1.4f, aliveScale = 1.15f, safeAmmoShare = 0.5f }
                }
            };
            Assert.AreEqual("Bầy thưa hơn 20%, đòn lớn báo trước lâu hơn, phòng an toàn cho đầy đạn.", Plain(UiText.NightNote(RunVariant.Easy, config)));
            Assert.AreEqual("Đúng nhịp của trò chơi. Phòng an toàn cho đạn tới 70%.", Plain(UiText.NightNote(RunVariant.Normal, config)));
            Assert.AreEqual("Bầy đông hơn 20%, nhiều zombie đặc biệt hơn, phòng an toàn chỉ cho đạn tới 50%.", Plain(UiText.NightNote(RunVariant.Hard, config)));
            config.safeAmmoShare = 0.85f;
            config.difficulties[RunVariant.Easy].safeAmmoShare = 0.95f;
            config.difficulties[RunVariant.Hard].hordeScale = 1.25f;
            StringAssert.Contains("phòng an toàn cho đạn tới 95%", UiText.NightNote(RunVariant.Easy, config));
            StringAssert.Contains("85%", UiText.NightNote(RunVariant.Normal, config));
            StringAssert.Contains("đông hơn 25%", UiText.NightNote(RunVariant.Hard, config));
        }

        [Test]
        public void ARoomHearsWhatItsHostHasChosen()
        {
            Assert.AreEqual(RunVariant.Difficulties, UiText.Nights.Length);
            Assert.AreEqual("Mức khó: Dạo Đêm", UiText.NightIs(RunVariant.Easy));
            Assert.AreEqual("Mức khó: Thức Trắng · Dùng bộ thẻ của chủ phòng", UiText.NightOfHost(RunVariant.Hard));
            Assert.AreEqual("Chủ phòng chọn Đêm Thường", UiText.HostChose(RunVariant.Normal));
        }

        [Test]
        public void TheRunThatWaitsSaysWhichNightItIs()
        {
            Assert.AreEqual("Chơi tiếp · Dạo Đêm · Chặng 2/4", Plain(UiText.ContinueRun(RunVariant.Easy, 1, 4)));
            Assert.AreEqual("Chơi tiếp · Thức Trắng · Chặng 4/4", Plain(UiText.ContinueRun(RunVariant.Hard, 3, 4)));
        }

        // The run of the day ----------------------------------------------------------------------------

        private DailyRuns Daily(Func<DateTime> now, out ProfileStore profile, string folder = null)
        {
            profile = new ProfileStore(null, RunVariantTests.NewPool);
            return new DailyRuns(profile, new RunDirector(_config, folder == null ? null : new RunSaveStore(Path.Combine(folder, "run-daily.json"), 1ul, _config)), now);
        }

        [Test]
        public void TheSheetInTheMenuSaysWhatIsLeftToDo()
        {
            DateTime now = Noon;
            DailyRuns daily = Daily(() => now, out _, NewFolder());
            Assert.AreEqual("Chưa đi · còn 12 giờ 0 phút", Plain(UiText.DailySheet(daily)));
            now = Noon.AddHours(11).AddMinutes(59).AddSeconds(30);
            Assert.AreEqual("Chưa đi · còn 0 giờ 1 phút", Plain(UiText.DailySheet(daily)), "Never none at all.");
            Assert.AreEqual("Chuyến mới sau 0 giờ 1 phút", Plain(UiText.DailyNext(daily.LeftToday)));

            now = Noon;
            daily.Choose();
            daily.Begin();
            var m = new MatchFixture(new MatchSetup { Seed = 1, Carry = daily.Run.Carry });
            (m.Sim.Context.Match.Phase, m.Sim.Context.Match.Result, m.Sim.Context.Match.Elapsed) = (MatchPhase.Ended, MatchResult.StageCleared, 380f);
            daily.StageEnded(m.Sim, 2);
            Assert.IsTrue(daily.Run.StageEnded(MatchResult.StageCleared, new RunCarry
            {
                RunSeed = daily.Seed, Stage = 1, Difficulty = RunVariant.Normal, CardPool = RunVariant.EveryCard, Elapsed = 380f, Team = RunCarryTests.Fresh()
            }));
            daily.Check();
            Assert.AreEqual("Đang đi dở", UiText.DailySheet(daily));
            Assert.AreEqual("Bạn đang ở chặng 2/4.", UiText.DailyWaits(daily.Waiting, daily.WaitingStage, 4, daily.Today));
            now = Noon.AddDays(1);
            Assert.AreEqual("Chuyến ngày 27/12 đang dở, chặng 2/4.", UiText.DailyWaits(daily.Waiting, daily.WaitingStage, 4, daily.Today));
            Assert.AreEqual(("Bỏ chuyến ngày 27/12?", "Điểm chốt ở 1.100 điểm, không đi tiếp được nữa. Lượt của hôm nay vẫn còn."),
                (UiText.DailyGiveUpAsk(daily.Waiting), UiText.DailyGiveUpNote(daily.Waiting)));
            daily.GiveUp();
            now = Noon;
            Assert.AreEqual("Đã đi · 1.100 điểm", UiText.DailySheet(daily));
            Assert.AreEqual("Điểm của bạn: 1.100 · Qua 1/4 chặng", UiText.DailyDone(daily.OfToday, 4));
            Assert.AreEqual("Không mở lại được chuyến dở. Đã chốt ở 1.100 điểm.", UiText.DailyLost(daily.OfToday));
        }

        [Test]
        public void DaysAreWrittenTheWayTheyAreHere()
        {
            Assert.AreEqual("Chủ nhật, 27/12", UiText.LongDay(20261227));
            Assert.AreEqual("Thứ sáu, 1/1", UiText.LongDay(20270101));
            Assert.AreEqual("9/3", UiText.ShortDay(20270309, 20271227));
            Assert.AreEqual("27/12/2026", UiText.ShortDay(20261227, 20270101), "Another year has to say so.");
            Assert.DoesNotThrow(() => UiText.LongDay(20261332), "A file may hold anything.");
            Assert.AreEqual(("0", "950", "1.234", "12.345.678"), (UiText.Thousands(0), UiText.Thousands(950), UiText.Thousands(1234), UiText.Thousands(12345678)));
            Assert.AreEqual("Một mình cùng 5 BOT · Đêm Thường · đủ " + _config.Cards.cards.Count + " thẻ", UiText.DailyRules(_config));
        }

        [Test]
        public void EveryRowHasAResult()
        {
            Assert.AreEqual("Đang đi", UiText.DailyResult(new DailyRow()));
            Assert.AreEqual("Tới bến", UiText.DailyResult(new DailyRow { closed = true, won = true }));
            Assert.AreEqual("Thua", UiText.DailyResult(new DailyRow { closed = true }));
            Assert.AreEqual("Bỏ dở", UiText.DailyResult(new DailyRow { closed = true, left = true }));
        }

        [Test]
        public void RP10_TheResultsShowHowThePointsComeTogether()
        {
            Assert.AreEqual("Chặng +4.000 · Lên xe +1.000 · Hạ đúng cách +300 · Giây dư +418 · Gục −400 = 5.318 điểm", UiText.ScoreParts(new RunScore(4, true, 5, 6, 1590.4, 8), practice: false));
            Assert.AreEqual("Chặng +1.000 · Lên xe +0 · Hạ đúng cách +0 · Giây dư +0 · Gục −150 = 850 điểm (Tập)", UiText.ScoreParts(new RunScore(1, false, 4, 0, 700, 3), practice: true), "A part that is nothing stays there.");
        }

        [Test]
        public void ThePointsAreExplainedBeforeAnybodyPlaysForThem()
        {
            Assert.AreEqual("Qua một chặng +1.000 · mỗi người lên xe +200 · mỗi zombie đặc biệt hạ đúng cách +50 · mỗi giây sớm hơn 30 phút +2 · mỗi lần gục −50", Plain(UiText.Scoring));
            RunScore Of(int stages = 0, bool won = false, int escaped = 0, int countered = 0, double seconds = 1800, int downs = 0) => new RunScore(stages, won, escaped, countered, seconds, downs);
            Assert.AreEqual((1000, 200, 50, 2, 50), (Of(stages: 1).Total, Of(won: true, escaped: 1).Total, Of(countered: 1).Total, Of(won: true, seconds: 1799).Total, Of(downs: 1).Downs), "The words and the sum are two things.");
        }

        // The collection ----------------------------------------------------------------------------------

        [Test]
        public void EveryLockedCardSaysWhatToDoForIt()
        {
            var expected = new Dictionary<CardId, string>
            {
                [CardId.C09] = "Cứu đồng đội gục dậy 10 lần.", [CardId.C10] = "Hạ 40 zombie khi bạn còn dưới 30 máu.", [CardId.C11] = "Hạ 10 zombie trong lúc bạn đang gục.",
                [CardId.C16] = "Canh zombie Ma-nơ-canh tổng cộng 60 giây.",
                [CardId.C02] = "Bắn vỡ 3 cục loa của zombie Kẹo Kéo.", [CardId.C03] = "Bấm F đẩy rơi 5 cái mũ của zombie Nón Bảo Hiểm.", [CardId.C05] = "Hạ 150 zombie ở gần hơn 8 m.",
                [CardId.C14] = "Hạ 120 zombie bằng phát trúng đầu.", [CardId.D3] = "Cùng đội mở 8 cánh cổng hoặc cầu dao gọi bầy.", [CardId.D4] = "Hạ 12 zombie đặc biệt.",
                [CardId.D6] = "Bắn vỡ 5 cục loa của zombie Kẹo Kéo.", [CardId.D7] = "Nhặt 30 túi cứu thương, hộp đạn hoặc súng.", [CardId.D8] = "Còn đứng vững khi đội giữ xong 6 điểm giữ."
            };
            foreach (KeyValuePair<CardId, string> card in expected) Assert.AreEqual(card.Value, Plain(UiText.Challenge(CardUnlocks.Of(card.Key, _config.Cards), _config.Cards)));
            CardUnlock helmets = CardUnlocks.Of(CardId.C03, _config.Cards);
            Assert.AreEqual("0/5", UiText.ChallengeCount(helmets, default));
            Assert.AreEqual("4/5", UiText.ChallengeCount(helmets, new ChallengeProgress { Helmets = 4, Headshots = 100 }));
            Assert.AreEqual("5/5", UiText.ChallengeCount(helmets, new ChallengeProgress { Helmets = 23 }), "Nobody reads that he has done more than he had to.");
            Assert.AreEqual("Đã mở 11/15", UiText.CardsOpen(11, 15));
        }

        [Test]
        public void TheStripNamesThreeAndCountsTheRest()
        {
            Assert.AreEqual("Mở khóa: Ném Vung", UiText.Unlocked(new[] { "Ném Vung" }));
            Assert.AreEqual("Mở khóa: a · b · c", UiText.Unlocked(new[] { "a", "b", "c" }));
            Assert.AreEqual("Mở khóa: a · b · c và 2 món nữa", UiText.Unlocked(new[] { "a", "b", "c", "d", "e" }));
            Assert.AreEqual("Mở khóa: Bắt Nhịp · Bịt Nòng và 2 món nữa", UiText.Unlocked(new[] { "Bắt Nhịp", "Bịt Nòng", "Năm Viên Cuối", "Thức Trắng" }), "Three names would not fit into the line.");
        }

        // The picture --------------------------------------------------------------------------------------

        [TestCase(0, 0f, "22:00")]
        [TestCase(0, 180f, "22:45")]
        [TestCase(0, 359.9f, "23:29")]
        [TestCase(0, 360f, "23:30")]
        [TestCase(0, 9999f, "23:30")]
        [TestCase(1, 0f, "23:45")]
        [TestCase(1, 187.5f, "00:37")]
        [TestCase(1, 375f, "01:30")]
        [TestCase(2, 0f, "01:45")]
        [TestCase(2, 390f, "03:45")]
        [TestCase(3, 0f, "04:00")]
        [TestCase(3, 250f, "04:30")]
        [TestCase(3, 500f, "05:00")]
        public void TheClockOfTheTownFollowsTheStage(int stage, float elapsed, string clock) => Assert.AreEqual(clock, NightClock.At(stage, elapsed));

        private static HudStage End(MatchResult result, float elapsed)
        {
            var stage = new HudStage(CardKit.Calm().Sim);
            (stage.Now.Phase, stage.Now.Result, stage.Now.Elapsed) = (MatchPhase.Ended, result, elapsed);
            for (int id = 0; id < stage.Survivors.Length; id++) stage.Survivors[id].Stats.Outcome = result == MatchResult.Won && id != 4 ? SurvivorOutcome.Escaped : SurvivorOutcome.Dead;
            return stage;
        }

        private static readonly RunTitle[] NoTitles = new RunTitle[6];

        [Test]
        public void APlayerAloneIsTheOnlyPersonInHisPicture()
        {
            HudStage end = End(MatchResult.Won, 250.7f);
            end.Give(2, CardId.C03, CardId.C08);
            end.Give(0, CardId.D1);
            TripSummary trip = TripSummary.Of(end, new RunStage(77, 3, 0), 2, NoTitles, "Thành Đô", 1100d, null, 20261227);
            Assert.AreEqual((true, 1350, "04:30", false, false), (trip.Won, trip.Seconds, trip.Clock, trip.IsDaily, trip.IsPractice));
            CollectionAssert.AreEqual(new[] { "Tâm", "Hạnh", "Thành Đô", "Bảy", "Linh", "Vinh" }, trip.People.Select(p => p.Name));
            CollectionAssert.AreEqual(new[] { 2 }, trip.People.Where(p => !p.IsBot).Select(p => p.Id));
            Assert.AreEqual(1u << (int)CardId.C03 | 1u << (int)CardId.C08, trip.People[2].Cards);
            Assert.AreEqual(1u << (int)CardId.D1, trip.TeamCards);
            Assert.AreEqual(SurvivorOutcome.Dead, trip.People[4].Outcome);
            Assert.AreEqual("Khoa", TripSummary.Of(end, new RunStage(77, 3, 0), 2, NoTitles, null, 0d, null, 20261227).People[2].Name, "He goes by the name of his character.");
        }

        [Test]
        public void InARoomEverybodyHasHisOwnName()
        {
            var room = new RoomState();
            for (int i = 0; i < room.Seats.Length; i++) room.Seats[i] = i % 2 == 0 ? new RoomSeat { Holder = SeatHolder.Person, Name = "Người chơi số " + i } : default;
            room.Seats[4].Holder = SeatHolder.Away;
            UiText.Room = room;
            TripSummary trip = TripSummary.Of(End(MatchResult.Lost, 30f), new RunStage(77, 1, 0), 2, NoTitles, "Not this one", -1d, null, 20261227);
            CollectionAssert.AreEqual(new[] { "Người chơi số 0", "Hạnh", "Người chơi số 2", "Bảy", "Người chơi số 4", "Vinh" }, trip.People.Select(p => p.Name));
            CollectionAssert.AreEqual(new[] { false, true, false, true, true, true }, trip.People.Select(p => p.IsBot));
            Assert.AreEqual(-1, trip.Seconds, "A guest who came later does not know how long it took.");
        }

        [Test]
        public void ThePictureOfTheRunOfTheDayHasItsDayAndItsPoints()
        {
            DateTime now = Noon;
            DailyRuns daily = Daily(() => now, out _);
            for (int turn = 0; turn < 2; turn++)
            {
                daily.Choose();
                now = Noon.AddDays(1);
                daily.Begin();
                HudStage end = End(MatchResult.Lost, 100f);
                daily.StageEnded(end, 3);
                TripSummary trip = TripSummary.Of(end, daily.Run.Stage, 0, NoTitles, null, 0d, daily, daily.Today);
                Assert.AreEqual((true, turn == 1, 150, 20261227), (trip.IsDaily, trip.IsPractice, trip.Score, trip.Day), "The day it was chosen on.");
                Assert.AreEqual("Chuyen-2026-12-27-" + DailyRun.SeedOf(20261227, RunContent.Version), trip.FileName);
                now = Noon;
            }
        }

        [Test]
        public void APictureIsSavedOnceAndNeverOverAnother()
        {
            string folder = Path.Combine(NewFolder(), "Anh");
            byte[] png = { 1, 2, 3 };
            TripSummary Trip() => TripSummary.Of(End(MatchResult.Won, 100f), new RunStage(77, 3, 0), 0, NoTitles, null, 0d, null, 20261227);
            TripSummary first = Trip(), second = Trip();
            Assert.IsNull(first.SavedAs);
            Assert.IsTrue(first.Save(folder, png));
            Assert.AreEqual(Path.Combine(folder, "Chuyen-2026-12-27-77.png"), first.SavedAs);
            Assert.IsTrue(first.Save(folder, new byte[] { 9 }));
            Assert.IsTrue(second.Save(folder, png));
            Assert.AreEqual(Path.Combine(folder, "Chuyen-2026-12-27-77-2.png"), second.SavedAs);
            CollectionAssert.AreEquivalent(new[] { first.SavedAs, second.SavedAs }, Directory.GetFiles(folder), "Nothing else stays there.");
            CollectionAssert.AreEqual(png, File.ReadAllBytes(first.SavedAs));

            TripSummary third = Trip();
            Assert.IsFalse(third.Save(first.SavedAs, png), "A file is no folder.");
            Assert.IsNull(third.SavedAs);
            Assert.IsTrue(third.Save(folder, png), "He can try again.");
        }

        [Test]
        public void TheSignOfALostRunNamesThePlace()
        {
            RunConfig run = _config.Run;
            for (ulong seed = 1; seed <= 20; seed++)
                for (byte stage = 0; stage < 4; stage++)
                {
                    var at = new RunStage(seed, stage, (byte)(seed % 8));
                    string place = UiText.Place(at, run);
                    Assert.IsNotEmpty(place);
                    StringAssert.Contains(place, UiText.StageLine(at, stage, run), "The name the map has for that road.");
                    StringAssert.StartsWith("Chặng " + (stage + 1) + "/4: ", UiText.StageLine(at, stage, run));
                }
            Assert.AreEqual("NGÃ Ở SÂN CHỢ", UiText.FellAt("Sân Chợ"));
            Assert.AreEqual("Mã chuyến 77", UiText.TripCode(77));
        }

        // The command line -----------------------------------------------------------------------------------

        [Test]
        public void RP15_OnlyAGameWithoutAnyOptionKeepsAProfile()
        {
            Assert.IsTrue(AutomationOptions.Parse(new string[0]).Plain);
            Assert.IsTrue(AutomationOptions.Parse(new[] { "Game-Zombie.exe", "-screen-fullscreen", "0", "-logFile", "x.log" }).Plain);
            foreach (string line in new[] { "-gz-seed 5", "-gz-quality low", "-gz-log x", "-gz-host", "-gz-join 127.0.0.1", "-gz-uitour", "-gz-autoplay", "-gz-stage 2", "-gz-something-new" })
                Assert.IsFalse(AutomationOptions.Parse(line.Split(' ')).Plain, line);
        }

        [Test]
        public void TheKindOfNightCanBeGiven()
        {
            Assert.AreEqual(RunVariant.Usual, AutomationOptions.Parse(new[] { "-gz-run" }).Variant);
            Assert.AreEqual(new RunVariant(RunVariant.Hard, RunVariant.EveryCard), AutomationOptions.Parse(new[] { "-gz-run", "-gz-difficulty", "2" }).Variant);
            foreach (string wrong in new[] { "-gz-difficulty 3", "-gz-difficulty x", "-gz-difficulty -1", "-gz-difficulty" })
                Assert.Throws<ArgumentException>(() => AutomationOptions.Parse(wrong.Split(' ')), wrong);
        }
    }
}
