using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Sim;
using NUnit.Framework;

namespace GameZombie.Tests
{
    /// <summary>What the player reads about D3, D4, D6, D7 and D8, and that a profile from before them is still a good one.</summary>
    public class TeamCard24TextTests
    {
        private static readonly CardId[] New = { CardId.D3, CardId.D4, CardId.D6, CardId.D7, CardId.D8 };

        [TearDown] public void TearDown() => UiText.English = false;

        private static string Plain(string text) => text.Replace('\u00A0', ' ');

        [TestCase(CardId.D3, "Khéo", "THƯỜNG", "Mở Vội", "Cổng mở nhanh gấp đôi.", "Bầy do cổng gọi tới đông thêm 30%.")]
        [TestCase(CardId.D4, "Im", "HIẾM", "Kẻng Báo", "Báo bầy trước 8 giây, chỉ rõ hướng. Nghe zombie đặc biệt xuyên tường 40 m.", "Quãng nghỉ giữa hai bầy chỉ còn 12 giây.")]
        [TestCase(CardId.D6, "Ồn", "HIẾM", "Loa Mồi", "Mỗi điểm giữ có một loa: bật lên, zombie trong 35 m bỏ theo nó 12 giây.", "Đợt kế tiếp đông thêm 20%.")]
        [TestCase(CardId.D7, "Khéo", "THƯỜNG", "Mối Quen", "Thêm 3 vật phẩm mỗi chặng, có dấu riêng.", "Nhặt một món là gọi 4 tới 6 zombie.")]
        [TestCase(CardId.D8, "Liều", "ĐỘC", "Xả Kho", "20 giây đầu mỗi điểm giữ, nạp đạn không tốn đạn dự trữ.", "Bớt 2 hộp đạn mỗi chặng.")]
        public void EveryCardSaysWhatWasAgreed(CardId id, string group, string rarity, string name, string effect, string price)
        {
            var config = new MatchConfig();
            CardDef card = config.Cards.Find(id);
            Assert.AreEqual((group, rarity, name), (UiText.Group(card.group), UiText.Rarity(card.rarity), UiText.Card(id)));
            Assert.AreEqual((effect, price), (Plain(UiText.CardEffect(id, config)), Plain(UiText.CardPrice(id, config))));
        }

        [Test]
        public void TheFacesHaveRoomForTheWords([Values(false, true)] bool english)
        {
            UiText.English = english;
            var config = new MatchConfig();
            foreach (CardId id in New)
            {
                string effect = Plain(UiText.CardEffect(id, config)), price = Plain(UiText.CardPrice(id, config));
                Assert.LessOrEqual(effect.Split(' ').Length, 18, effect);
                Assert.LessOrEqual(price.Split(' ').Length, 18, price);
                Assert.LessOrEqual(effect.Length, 88, effect);
            }
        }

        [Test]
        public void AnOldProfileIsStillWhole()
        {
            var profile = new PlayerProfile { progress = new ChallengeProgress { Helmets = 4, Gates = 3, Specials = 5, Finds = 21, Stands = 2 } };
            string json = profile.ToJson();
            PlayerProfile read = PlayerProfile.Parse(json, 0u, out bool complete);
            Assert.IsTrue(complete);
            Assert.AreEqual((4, 3, 5, 21, 2), (read.progress.Helmets, read.progress.Gates, read.progress.Specials, read.progress.Finds, read.progress.Stands));

            string old = string.Join("\n", json.Split('\n').Where(line => !new[] { "gatesOpened", "specialsKilled", "itemsFound", "standsHeld" }.Any(line.Contains)));
            read = PlayerProfile.Parse(old, 0u, out complete);
            Assert.IsTrue(complete, old);
            Assert.AreEqual((4, 0, 0, 0, 0), (read.progress.Helmets, read.progress.Gates, read.progress.Specials, read.progress.Finds, read.progress.Stands));
            PlayerProfile.Parse(json.Replace("\"itemsFound\": 21", "\"itemsFound\": many"), 0u, out complete);
            Assert.IsFalse(complete);
        }
    }
}
