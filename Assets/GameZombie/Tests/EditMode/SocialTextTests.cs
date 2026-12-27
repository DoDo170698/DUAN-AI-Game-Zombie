using System;
using System.Linq;
using GameZombie.Client;
using GameZombie.Net;
using GameZombie.Sim;
using NUnit.Framework;

namespace GameZombie.Tests
{
    /// <summary>What the screens say about the moments of a run, the addresses in a room and the help one can ask for.</summary>
    public class SocialTextTests
    {
        [SetUp, TearDown]
        public void InVietnamese()
        {
            UiText.English = false;
            UiText.Room = null;
        }

        private static string Plain(string text) => text.Replace('\u00A0', ' ');

        private static Moment Of(MomentKind kind, int who, int whom = -1, int count = 1, int seconds = 0) => new Moment(kind, who, whom, count, seconds, 65, 0, 1f);

        [Test]
        public void AMomentSaysWhatHappenedAndWhoDidIt()
        {
            (Moment Moment, string Vietnamese, string English)[] lines =
            {
                (Of(MomentKind.BossDown, 2), "Khoa hạ Bầu Sô", "Khoa brought down Bầu Sô"),
                (Of(MomentKind.Revives, 0, 2, 3, 12), "Bạn cứu 3 người trong 12 giây", "You revived 3 teammates in 12 s"),
                (Of(MomentKind.HordeFrozen, 1, count: 21), "Hạnh bắn vỡ loa Kẹo Kéo, 21 con khựng lại", "Hạnh broke Taffy Man's speaker and froze 21 zombies"),
                (Of(MomentKind.KillsWhileDown, 0, count: 4), "Bạn gục vẫn hạ 4 con", "You killed 4 zombies while down"),
                (Of(MomentKind.DrawnOff, 3, 0, 9), "Bảy gọi 9 con rời khỏi bạn đang gục", "Bảy drew 9 zombies away from you on the ground"),
                (Of(MomentKind.DrawnOff, 0, 3, 9), "Bạn gọi 9 con rời khỏi Bảy đang gục", "You drew 9 zombies away from Bảy on the ground"),
                (Of(MomentKind.LastThroughDoor, 4, seconds: 2), "Linh vào phòng an toàn sau cùng, 2 giây trước khi cửa đóng", "Linh got into the safe room last, 2 s before the door shut"),
                (Of(MomentKind.LastOnBus, 0, seconds: 3), "Bạn lên xe sau cùng, 3 giây trước khi xe chạy", "You got on the bus last, 3 s before it left"),
                (Of(MomentKind.Swept, -1, count: 4), "Gánh quét ngã 4 người một lượt", "The Shoulder Pole swept 4 people off their feet at once")
            };
            CollectionAssert.AreEquivalent(Enum.GetValues(typeof(MomentKind)), lines.Select(l => l.Moment.Kind).Distinct());
            foreach ((Moment moment, string vietnamese, string english) in lines)
            {
                UiText.English = false;
                Assert.AreEqual(vietnamese, Plain(UiText.MomentLine(moment, 0)));
                UiText.English = true;
                Assert.AreEqual(english, Plain(UiText.MomentLine(moment, 0)));
            }
        }

        /// <summary>A picture goes to others, for whom nobody in it is "you".</summary>
        [Test]
        public void ThePictureCallsEverybodyByHisName()
        {
            Assert.AreEqual("Sơn cứu 2 người trong 9 giây", Plain(UiText.MomentLine(Of(MomentKind.Revives, 0, 2, 2, 9), "Sơn", "Mai")));
            Assert.AreEqual("Sơn gọi 6 con rời khỏi Mai đang gục", Plain(UiText.MomentLine(Of(MomentKind.DrawnOff, 0, 2, 6), "Sơn", "Mai")));
        }

        /// <summary>One sentence before anybody opens or enters a room. It is true for the room as it is: only the host has a line to everybody.</summary>
        [Test]
        public void WhoeverPlaysWithOthersIsToldAboutTheAddresses()
        {
            Assert.AreEqual("Chủ phòng và người vào phòng thấy được địa chỉ IP của nhau.", UiText.AddressNote);
            UiText.English = true;
            Assert.AreEqual("The host and whoever joins can see each other's IP address.", UiText.AddressNote);
        }

        [Test]
        public void LongerWarningsCanBeAskedForOnTheCommandLine()
        {
            Assert.IsFalse(AutomationOptions.Parse(new[] { "-gz-run" }).Variant.LongWarnings);
            Assert.AreEqual(RunVariant.Usual.With(true), AutomationOptions.Parse(new[] { "-gz-long-warnings" }).Variant);
            foreach (string line in new[] { "-gz-long-warnings -gz-difficulty 0", "-gz-difficulty 0 -gz-long-warnings" })
                Assert.AreEqual(new RunVariant(RunVariant.Easy, RunVariant.EveryCard, true), AutomationOptions.Parse(line.Split(' ')).Variant, line);
        }
    }
}
