using System;
using System.Linq;
using System.Text.RegularExpressions;
using GameZombie.Client;
using GameZombie.Sim;
using NUnit.Framework;

namespace GameZombie.Tests
{
    /// <summary>The sentences on the cards (roguelite-run/04-ui-spec.md section 1.7), written with the numbers of the config.</summary>
    public class CardTextTests
    {
        private static string Plain(string text) => text.Replace('\u00A0', ' ');

        [TestCase(CardId.C01, "Ồn", "THƯỜNG", "Giọng Vàng", "Thổi còi (T): zombie thường trong 25 m đuổi theo bạn 4 giây. Hồi 20 giây.", "Bạn thành mục tiêu thật.")]
        [TestCase(CardId.C07, "Kề", "THƯỜNG", "Lưng Tựa Lưng", "Có đồng đội sau lưng trong 2 m: chặn 1 đòn từ sau, mỗi 6 giây.", "Đứng một mình thì vô dụng.")]
        [TestCase(CardId.C08, "Kề", "THƯỜNG", "Chuyền Băng", "Nạp đạn cách đồng đội dưới 3 m: chỉ mất 60% thời gian.", "Người đó mất 5 viên dự trữ.")]
        [TestCase(CardId.C09, "Kề", "HIẾM", "Đỡ Hộ", "Người gần nhất trong 5 m trúng đòn: bạn chịu một nửa, và đẩy lại được ngay.", "Bạn mất máu thay.")]
        [TestCase(CardId.C10, "Liều", "HIẾM", "Máu Nóng", "Dưới 30 máu: súng chính bắn trúng đầu không tốn viên đó.", "Không hồi được quá 60 máu.")]
        [TestCase(CardId.C11, "Liều", "ĐỘC", "Chưa Xong Đâu", "Gục vẫn dùng súng chính. Mỗi mạng thêm 1,5 giây chờ cứu, tối đa 40 giây.", "Cứu bạn mất 6 giây.")]
        [TestCase(CardId.C16, "Khéo", "HIẾM", "Đèn Soi", "Ngắm là bật đèn. Soi zombie đặc biệt 1,5 giây: nó chậm 40% trong 3 giây.", "Đèn sáng: zombie thấy từ 40 m.")]
        [TestCase(CardId.C12, "Liều", "THƯỜNG", "Cứ Để Tôi", "Bạn hạ được zombie đặc biệt thì nó rơi nửa hộp đạn.", "Zombie đặc biệt luôn nhắm bạn.")]
        [TestCase(CardId.C13, "Khéo", "THƯỜNG", "Thợ Khóa", "Công tắc cổng và bộ đàm chỉ cần giữ 0,5 giây.", "Lúc bấm kêu to, vang 20 m.")]
        [TestCase(CardId.C14, "Khéo", "HIẾM", "Năm Viên Cuối", "5 viên cuối băng súng chính: trúng thân như trúng đầu. Shotgun chỉ 2 viên.", "Súng chính chỉ nạp được khi hết băng.")]
        [TestCase(CardId.C15, "Khéo", "THƯỜNG", "Đô-mi-nô", "Zombie bị đẩy sẽ xô khựng mọi con nó chạm phải.", "Đẩy hồi chậm hơn: 1,6 giây.")]
        [TestCase(CardId.D1, "Kề", "THƯỜNG", "Chung Mâm", "Ai dùng túi cứu thương cũng hồi 25 máu cho mọi người trong 4 m.", "Người dùng hồi 40, không phải 60.")]
        [TestCase(CardId.D2, "Kề", "THƯỜNG", "Góp Đạn", "Nhặt hộp đạn: người nhặt được 50%, hai người gần nhất mỗi người 35%.", "Đi lẻ chỉ được một nửa.")]
        [TestCase(CardId.D5, "Liều", "HIẾM", "Không Ai Ở Lại", "Có người gục: cứu chỉ 2,5 giây, cả đội nạp nhanh gấp rưỡi.", "Chỉ còn 25 giây để cứu.")]
        public void EveryCardSaysWhatWasAgreed(CardId id, string group, string rarity, string name, string effect, string price)
        {
            var config = new MatchConfig();
            CardDef card = config.Cards.Find(id);
            Assert.AreEqual(group, UiText.Group(card.group));
            Assert.AreEqual(rarity, UiText.Rarity(card.rarity));
            Assert.AreEqual(name, UiText.Card(id));
            Assert.AreEqual(effect, Plain(UiText.CardEffect(id, config)));
            Assert.AreEqual(price, Plain(UiText.CardPrice(id, config)));
        }

        [Test]
        public void EveryCardOfTheConfigHasWordsAndNoNumberLosesItsUnitAtTheEndOfALine()
        {
            var config = new MatchConfig();
            foreach (CardDef card in config.Cards.cards)
            {
                string effect = UiText.CardEffect(card.id, config), price = UiText.CardPrice(card.id, config);
                Assert.IsNotEmpty(UiText.Card(card.id), card.id.ToString());
                Assert.IsNotEmpty(effect, card.id.ToString());
                Assert.IsNotEmpty(price, card.id.ToString());
                Assert.IsFalse(Regex.IsMatch(effect + price, @"\d \p{L}"), effect + price);
            }
        }

        [Test]
        public void TheNumbersFollowTheConfig()
        {
            var config = new MatchConfig();
            CardConfig c = config.Cards;
            (c.lureRadius, c.lureSeconds, c.lureCooldown) = (12.5f, 3f, 15f);
            (c.blockRange, c.blockCooldown, c.swapRange, c.swapReloadScale, c.swapRounds) = (2.5f, 8f, 4f, 0.75f, 7);
            (c.quickHoldSeconds, c.quickHoldNoiseRadius, c.lastRounds, c.lastRoundsShotgun, c.dominoShoveCooldown) = (0.8f, 30f, 6, 3, 1.75f);
            (c.shareHealUser, c.shareHealOthers, c.shareHealRange) = (45, 20, 5f);
            (c.shareAmmoTaker, c.shareAmmoOthers, c.shareAmmoCount) = (0.6f, 0.4f, 3);
            (c.rescueReviveSeconds, c.rescueReloadScale, c.rescueBleedoutSeconds) = (3f, 0.5f, 20f);
            config.Survivor.medkitHealAmount = 70;
            void Says(CardId card, params string[] parts)
            {
                string text = Plain(UiText.CardEffect(card, config) + UiText.CardPrice(card, config));
                foreach (string part in parts) StringAssert.Contains(part, text);
            }
            Says(CardId.C01, "trong 12,5 m", "bạn 3 giây", "Hồi 15 giây");
            Says(CardId.C07, "trong 2,5 m", "mỗi 8 giây");
            Says(CardId.C08, "dưới 4 m", "75%", "mất 7 viên");
            Says(CardId.C13, "giữ 0,8 giây", "vang 30 m");
            Says(CardId.C14, "6 viên cuối", "Shotgun chỉ 3 viên");
            Says(CardId.C15, "1,75 giây");
            Says(CardId.D1, "hồi 20 máu", "trong 5 m", "hồi 45, không phải 70");
            Says(CardId.D2, "được 60%", "ba người gần nhất mỗi người 40%", "Đi lẻ chỉ được 60%");
            Says(CardId.D5, "chỉ 3 giây", "gấp đôi", "còn 20 giây");
            c.rescueReloadScale = 0.4f;
            Says(CardId.D5, "gấp 2,5 lần");
            (c.shieldRange, c.shieldShare, c.hotBloodHealth, c.hotBloodMostHealth) = (4f, 0.4f, 25, 70);
            (c.notDoneSecondsPerKill, c.notDoneMostSeconds, c.notDoneReviveSeconds) = (2f, 35f, 7f);
            (c.lampSeconds, c.lampSlowScale, c.lampSlowSeconds, c.lampSeenRange) = (2.5f, 0.7f, 5f, 45f);
            Says(CardId.C09, "trong 4 m", "chịu 40%");
            Says(CardId.C10, "Dưới 25 máu", "quá 70 máu");
            Says(CardId.C11, "thêm 2 giây", "tối đa 35 giây", "mất 7 giây");
            Says(CardId.C16, "đặc biệt 2,5 giây", "chậm 30% trong 5 giây", "từ 45 m");
            // Two kinds of shocks, two numbers.
            Says(CardId.C04, "Trùm đau gấp rưỡi", "điện giật gấp đôi");
        }

        [Test]
        public void TheOddsNameOnlyRaritiesThatCanCome()
        {
            var config = new CardConfig();
            Assert.AreEqual("Tỉ lệ ra: Thường 67% · Hiếm 33%", UiText.Odds(config), "No unique card yet, so its share goes to the others.");
            (config.commonWeight, config.rareWeight) = (75f, 25f);
            Assert.AreEqual("Tỉ lệ ra: Thường 75% · Hiếm 25%", UiText.Odds(config));
            config.cards = config.cards.Where(c => c.id != CardId.C14).ToArray();
            Assert.AreEqual("Tỉ lệ ra: Thường 100%", UiText.Odds(config), "The rare card of the team is no answer to one survivor's luck.");
        }

        [Test]
        public void TheOddsMatchWhatIsDealt()
        {
            var config = new CardConfig();
            int rare = 0;
            const int Deals = 6000;
            // The first place is drawn with the plain weights.
            for (ulong seed = 1; seed <= Deals; seed++) rare += config.Find(CardOffers.Personal(seed, 0, 0, 0, 0u, config).A).rarity == CardRarity.Rare ? 1 : 0;
            Assert.AreEqual(1f / 3f, (float)rare / Deals, 0.03f);
        }

        [Test]
        public void ListsOfCards()
        {
            var config = new CardConfig();
            Assert.AreEqual("–", UiText.CardList(0u, config));
            Assert.AreEqual("Giọng Vàng · Năm Viên Cuối · Chung Mâm", UiText.CardList(CardKit.Bit(CardId.D1) | CardKit.Bit(CardId.C14) | CardKit.Bit(CardId.C01), config));
            Assert.AreEqual("", UiText.TurnsLeft(1));
            Assert.AreEqual(" (còn 2 lượt)", UiText.TurnsLeft(2));
            Assert.AreEqual("Đổi 3 lá (còn 1)", UiText.ChangeCardsLeft(1));
        }

        [Test]
        public void EveryHandFitsWhereItStands()
        {
            var config = new CardConfig();
            CardId[] own = config.cards.Where(c => !c.team).Select(c => c.id).ToArray();
            // In the results and in the picture of the trip.
            foreach (float width in new[] { 304f, 264f })
                for (int most = 1; most <= own.Length; most++)
                {
                    uint hand = 0u;
                    for (int i = 0; i < most; i++) hand |= CardKit.Bit(own[i]);
                    float size = CardCell.SizeFor(new[] { 0u, hand, CardKit.Bit(own[0]) }, config, width);
                    Assert.LessOrEqual(most * (size + 4f) - 4f, width);
                    if (most <= 5) Assert.AreEqual(44f, size);
                    if (most == 7) Assert.GreaterOrEqual(size, 34f, "A whole run gives that many.");
                }
        }

        [Test]
        public void WhoBroughtASpecialZombieDown()
        {
            Assert.AreEqual("Bạn đã hạ Kẹo Kéo", UiText.NoticeSpecialKilled(0, SpecialKind.Speaker, 0));
            Assert.AreEqual(UiText.Name(3) + " đã hạ Nón Bảo Hiểm", UiText.NoticeSpecialKilled(3, SpecialKind.Helmet, 0));
            Assert.AreEqual("Bạn đã hạ Câu Điện", UiText.NoticeSpecialKilled(2, SpecialKind.Cable, 2));
            Assert.AreEqual(UiText.Name(1) + " đã hạ Gánh", UiText.NoticeSpecialKilled(1, SpecialKind.Porter, 2));
            foreach (SpecialKind kind in Enum.GetValues(typeof(SpecialKind)))
                if (kind != SpecialKind.None) StringAssert.StartsWith(UiText.Special(kind) + ":", UiText.SpecialHints[(int)kind]);
        }
    }
}
