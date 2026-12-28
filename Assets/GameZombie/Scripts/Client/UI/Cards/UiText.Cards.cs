using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>Cards and special zombies (roguelite-run/04-ui-spec.md). Every number comes from the config of the match.</summary>
    internal static partial class UiText
    {
        /// <summary>A space that never breaks a line, between a number and its unit.</summary>
        private const string Nb = "\u00A0";

        /// <summary>The last word never stands on a line of its own. No sentence gets longer by it: the word before it comes down as well.</summary>
        public static string NoLoneWord(string sentence)
        {
            int at = sentence.LastIndexOf(' ');
            return at < 0 ? sentence : sentence.Substring(0, at) + Nb + sentence.Substring(at + 1);
        }

        // Cards
        public const string None = "–";
        public static string Price => T("GIÁ", "BUT");
        public static string TeamStamp => T("CẢ ĐỘI", "TEAM");
        /// <summary>In the order of CardId.</summary>
        private static readonly Words CardNames = new Words(
            ("", ""),
            ("Giọng Vàng", "Golden Voice"),
            ("Lưng Tựa Lưng", "Back to Back"),
            ("Chuyền Băng", "Pass the Mag"),
            ("Cứ Để Tôi", "Leave It to Me"),
            ("Thợ Khóa", "Locksmith"),
            ("Năm Viên Cuối", "Last Five"),
            ("Đô-mi-nô", "Domino"),
            ("Chung Mâm", "Shared Table"),
            ("Góp Đạn", "Ammo Pool"),
            ("Không Ai Ở Lại", "All for One"),
            ("Bắt Nhịp", "On the Beat"),
            ("Ném Vung", "Pot Lid Toss"),
            ("Chân Đất", "Barefoot"),
            ("Bịt Nòng", "Muffled"),
            ("Nín Thở", "Not a Breath"),
            ("Đỡ Hộ", "Take the Hit"),
            ("Máu Nóng", "Hot Blood"),
            ("Chưa Xong Đâu", "Not Done Yet"),
            ("Đèn Soi", "Searchlight"));
        private static readonly Words Groups = new Words(("Ồn", "Loud"), ("Im", "Quiet"), ("Kề", "Close"), ("Liều", "Risky"), ("Khéo", "Crafty"));
        private static readonly Words Rarities = new Words(("THƯỜNG", "COMMON"), ("HIẾM", "RARE"), ("ĐỘC", "UNIQUE"));
        private static readonly Words RaritiesInText = new Words(("Thường", "Common"), ("Hiếm", "Rare"), ("Độc", "Unique"));
        private static readonly Words CountWords = new Words(("không", "zero"), ("một", "one"), ("hai", "two"), ("ba", "three"), ("bốn", "four"), ("năm", "five"));

        public static string Card(CardId card) => (int)card < CardNames.Now.Length ? CardNames.Now[(int)card] : TeamCardName(card);
        public static string Group(CardGroup group) => Groups.Now[(int)group];
        public static string Rarity(CardRarity rarity) => Rarities.Now[(int)rarity];

        public static string CardEffect(CardId card, MatchConfig config)
        {
            CardConfig c = config.Cards;
            switch (card)
            {
                case CardId.C01:
                    return T("Thổi còi" + WhistleInBrackets + ": zombie thường trong " + Metres(c.lureRadius) + " đuổi theo bạn " + Seconds(c.lureSeconds) + ". Hồi " + Seconds(c.lureCooldown) + ".",
                        "Whistle" + WhistleInBrackets + ": common zombies within " + Metres(c.lureRadius) + " chase you for " + Seconds(c.lureSeconds) + ". Cooldown " + Seconds(c.lureCooldown) + ".");
                case CardId.C02:
                    return T("Bạn nói hoặc thổi còi: đồng đội trong " + Metres(c.beatRange) + " bắn không nở tâm " + Seconds(c.beatSeconds) + ".",
                        "Talk or whistle: teammates within " + Metres(c.beatRange) + " shoot with no spread for " + Seconds(c.beatSeconds) + ".");
                case CardId.C03:
                    return T("Giữ " + KeyInText(KeyAction.Shove) + ": ném vung xa " + Metres(c.lidRange) + ", kêu " + Seconds(c.lidRingSeconds) + ", dụ zombie trong " + Metres(c.lidNoiseRadius) + ". Hồi " + Seconds(c.lidCooldown) + ".",
                        "Hold " + KeyInText(KeyAction.Shove) + ": toss a pot lid " + Metres(c.lidRange) + ". It rings for " + Seconds(c.lidRingSeconds) + ", luring zombies within " + Metres(c.lidNoiseRadius) + ". Cooldown " + Seconds(c.lidCooldown) + ".");
                case CardId.C04:
                    return T("Đi và chạy không gây ồn. Phát đầu vào zombie chưa thấy ai mạnh " + Times(c.surpriseScale) + ".",
                        "Silent footsteps. First shot at an unaware zombie: " + Times(c.surpriseScale) + " damage.");
                case CardId.C05: return T("Tiếng súng của bạn chỉ còn vang " + Metres(c.muffledNoiseRadius) + ".", "Your gunshots carry only " + Metres(c.muffledNoiseRadius) + ".");
                case CardId.C06:
                    return T("Ngồi yên " + Seconds(c.hideSeconds) + ": zombie xa hơn " + Metres(c.hideRange) + " không thấy bạn.",
                        "Crouch still for " + Seconds(c.hideSeconds) + ": zombies more than " + Metres(c.hideRange) + " away can't see you.");
                case CardId.C07:
                    return T("Có đồng đội sau lưng trong " + Metres(c.blockRange) + ": chặn 1" + Nb + "đòn từ sau, mỗi " + Seconds(c.blockCooldown) + ".",
                        "A teammate behind you within " + Metres(c.blockRange) + " blocks 1" + Nb + "hit from the rear every " + Seconds(c.blockCooldown) + ".");
                case CardId.C08:
                    return T("Nạp đạn cách đồng đội dưới " + Metres(c.swapRange) + ": chỉ mất " + Percent(c.swapReloadScale) + " thời gian.",
                        "Reload within " + Metres(c.swapRange) + " of a teammate: it takes only " + Percent(c.swapReloadScale) + " of the time.");
                case CardId.C09:
                case CardId.C10:
                case CardId.C11:
                case CardId.C16: return LateCardEffect(card, c);
                case CardId.C12: return T("Bạn hạ được zombie đặc biệt thì nó rơi nửa hộp đạn.", "Special zombies you kill drop half an ammo box.");
                case CardId.C13:
                    return T("Công tắc cổng và bộ đàm chỉ cần giữ " + Seconds(c.quickHoldSeconds) + ".", "Gate switches and the radio take only a " + Seconds(c.quickHoldSeconds) + " hold.");
                case CardId.C14:
                    return T(c.lastRounds + Nb + "viên cuối băng súng chính: trúng thân như trúng đầu. Shotgun chỉ " + c.lastRoundsShotgun + Nb + "viên.",
                        "Primary's last " + Many(c.lastRounds, "round", "rounds") + ": body hits count as headshots. Shotgun: last " + c.lastRoundsShotgun + ".");
                case CardId.C15: return T("Zombie bị đẩy sẽ xô khựng mọi con nó chạm phải.", "A zombie you shove staggers every other one it bumps into.");
                case CardId.D1:
                    return T("Ai dùng túi cứu thương cũng hồi " + c.shareHealOthers + Nb + "máu cho mọi người trong " + Metres(c.shareHealRange) + ".",
                        "Every medkit used also heals everyone within " + Metres(c.shareHealRange) + " for " + c.shareHealOthers + Nb + "health.");
                case CardId.D2:
                    return T("Nhặt hộp đạn: người nhặt được " + Percent(c.shareAmmoTaker) + ", " + CountWord(c.shareAmmoCount) + " người gần nhất mỗi người " + Percent(c.shareAmmoOthers) + ".",
                        "Ammo boxes: " + Percent(c.shareAmmoTaker) + " for whoever takes it, " + Percent(c.shareAmmoOthers) + " for each of the nearest " + CountWord(c.shareAmmoCount) + ".");
                case CardId.D5:
                    return T("Có người gục: cứu chỉ " + Seconds(c.rescueReviveSeconds) + ", cả đội nạp nhanh " + Faster(c.rescueReloadScale) + ".",
                        "Someone is down: reviving takes only " + Seconds(c.rescueReviveSeconds) + " and the team reloads " + Faster(c.rescueReloadScale) + " as fast.");
                default: return TeamCardEffect(card, c);
            }
        }

        public static string CardPrice(CardId card, MatchConfig config)
        {
            CardConfig c = config.Cards;
            switch (card)
            {
                case CardId.C01: return T("Bạn thành mục tiêu thật.", "They really do come for you.");
                case CardId.C02: return T("Tiếng bạn vang " + Times(c.beatVoiceScale) + ".", "Your voice carries " + Times(c.beatVoiceScale) + " as far.");
                case CardId.C03: return T("Ném xong " + Seconds(c.lidHandsSeconds) + " chưa bắn được.", "No shooting for " + Seconds(c.lidHandsSeconds) + " after the toss.");
                case CardId.C04:
                    return T("Trùm đau " + Times(config.Boss.waveBarefootScale) + ", điện giật " + Times(config.Specials.shockBarefootScale) + ".",
                        "Boss waves hurt " + Times(config.Boss.waveBarefootScale) + ", shocks " + Times(config.Specials.shockBarefootScale) + ".");
                case CardId.C05: return T("Đạn yếu đi sớm " + Times(1f / c.muffledFalloffScale) + " khi bắn xa.", "Damage falls off " + Times(1f / c.muffledFalloffScale) + " sooner.");
                case CardId.C06: return T("Không thổi còi được.", "You can't whistle.");
                case CardId.C07: return T("Đứng một mình thì vô dụng.", "Useless on your own.");
                case CardId.C08: return T("Người đó mất " + c.swapRounds + Nb + "viên dự trữ.", "They lose " + Many(c.swapRounds, "spare round", "spare rounds") + ".");
                case CardId.C09:
                case CardId.C10:
                case CardId.C11:
                case CardId.C16: return LateCardPrice(card, config);
                case CardId.C12: return T("Zombie đặc biệt luôn nhắm bạn.", "Special zombies always go for you.");
                case CardId.C13: return T("Lúc bấm kêu to, vang " + Metres(c.quickHoldNoiseRadius) + ".", "It's loud: heard " + Metres(c.quickHoldNoiseRadius) + " away.");
                case CardId.C14: return T("Súng chính chỉ nạp được khi hết băng.", "Primary reloads only when empty.");
                case CardId.C15: return T("Đẩy hồi chậm hơn: " + Seconds(c.dominoShoveCooldown) + ".", "Slower shove cooldown: " + Seconds(c.dominoShoveCooldown) + ".");
                case CardId.D1: return T("Người dùng hồi " + c.shareHealUser + ", không phải " + config.Survivor.medkitHealAmount + ".", "The user heals " + c.shareHealUser + ", not " + config.Survivor.medkitHealAmount + ".");
                case CardId.D2: return T("Đi lẻ chỉ được ", "Alone you get only ") + (Mathf.Approximately(c.shareAmmoTaker, 0.5f) ? T("một nửa", "half") : Percent(c.shareAmmoTaker)) + ".";
                case CardId.D5: return T("Chỉ còn " + Seconds(c.rescueBleedoutSeconds) + " để cứu.", "You have only " + Seconds(c.rescueBleedoutSeconds) + " to save them.");
                default: return TeamCardPrice(card, c);
            }
        }

        private static string Metres(float value) => Number(value) + Nb + "m";
        private static string Seconds(float value) => Number(value) + Nb + T("giây", "s");
        private static string Percent(float share) => Mathf.RoundToInt(share * 100f) + "%";
        private static string CountWord(int count) => count >= 0 && count < CountWords.Now.Length ? CountWords.Now[count] : count.ToString();
        private static string Faster(float scale) => Times(1f / scale);
        private static string Times(float factor) => English ? Number(factor) + "x"
            : Mathf.Abs(factor - 1.5f) < 0.005f ? "gấp rưỡi" : Mathf.Abs(factor - 2f) < 0.005f ? "gấp đôi" : "gấp " + Number(factor) + Nb + "lần";

        // Before the match
        public static string PickOpening => T("CHỌN MỘT THẺ MỞ MÀN", "PICK AN OPENING CARD");
        public static string ChangeCards => T("Đổi 3 lá", "Redraw 3");
        public static string CardsChanged => T("Đã đổi", "Redrawn");
        /// <summary>Only the rarities that have a card for one survivor.</summary>
        public static string Odds(CardConfig config)
        {
            float total = 0f;
            string text = T("Tỉ lệ ra: ", "Odds: ");
            for (CardRarity rarity = CardRarity.Common; rarity <= CardRarity.Unique; rarity++) if (IsOffered(config, rarity)) total += config.WeightOf(rarity);
            bool first = true;
            for (CardRarity rarity = CardRarity.Common; rarity <= CardRarity.Unique; rarity++)
            {
                if (!IsOffered(config, rarity)) continue;
                text += (first ? "" : " · ") + RaritiesInText.Now[(int)rarity] + " " + Mathf.RoundToInt(100f * config.WeightOf(rarity) / total) + "%";
                first = false;
            }
            return text;
        }

        private static bool IsOffered(CardConfig config, CardRarity rarity)
        {
            if (config.WeightOf(rarity) <= 0f) return false;
            foreach (CardDef card in config.cards) if (card.enabled && !card.team && card.rarity == rarity) return true;
            return false;
        }

        // The board of a match
        public static string YourCards => T("Thẻ của bạn", "Your cards");
        public static string TeamCards => T("Thẻ của cả đội", "Team cards");
        public static string Taking => T("Đang lấy…", "Taking…");
        public static string BotsFollow => T("BOT theo ý các bạn.", "BOTs go with your pick.");
        public static string NoCards => T("Chưa có thẻ", "No cards yet");
        public static string Choosing => T("Đang chọn…", "Picking…");
        public static string ChooseCard => T("Chọn thẻ", "Pick a card");
        public static string TurnsLeft(int turns) => turns > 1 ? T(" (còn " + turns + " lượt)", " (" + turns + " picks left)") : "";
        public static string ChangeCardsLeft(int rerolls) => ChangeCards + T(" (còn " + rerolls + ")", " (" + rerolls + " left)");
        public static string VoteLeft(int seconds) => T("Còn " + seconds + " giây", seconds + " s left");
        public static string TeamHas(string cards) => T("Cả đội: ", "Team: ") + cards;

        // What happens around the cards
        public static string OpenCabinet => T("Mở tủ đồ", "Open the locker");
        public static string CabinetLocked => T("Tủ mở khi cổng lên đủ cao", "Unlocks once the gate is high enough");
        public static string NoticeBlocked => T("Lưng Tựa Lưng đã chặn một đòn", "Back to Back blocked a hit");
        public static string OnlyWhenEmpty => T("Chỉ nạp được khi hết băng", "Reloads only when empty");
        public static string NoticeTeamCard(CardId card) => T("Cả đội lấy ", "The team takes ") + Card(card);

        // Special zombies
        /// <summary>In the order of SpecialKind.</summary>
        private static readonly Words SpecialNames = new Words(
            ("", ""),
            ("Nón Bảo Hiểm", "Helmethead"),
            ("Kẹo Kéo", "Taffy Man"),
            ("Ma-nơ-canh", "Mannequin"),
            ("Ông Gác", "Watchman"),
            ("Bầu Sô", "Bầu Sô"),
            ("Câu Điện", "Live Wire"),
            ("Gánh", "Shoulder Pole"));
        public static string AlertSpeaker => T("Loa vỡ! Bầy đang choáng.", "Speaker down! The horde is stunned.");
        public static string HelmetStops => T("Mũ chặn đạn", "Helmet blocks it");
        public static string HelmetOff => T("Rơi mũ!", "Helmet off!");
        public static string YouWatch => T("Bạn đang canh", "You're watching");
        public static string OnlyYouWatch => T("Chỉ có bạn canh. Đừng rời mắt!", "Only you. Don't look away!");
        public static string NobodyWatches => T("Không ai canh!", "Nobody's watching!");
        public static string ShellCracked => T("Nứt vỏ! Bắn!", "Shell's cracked! Shoot!");
        public static string Special(SpecialKind kind) => SpecialNames.Now[(int)kind];
        public static string Watches(int id) => Name(id) + T(" đang canh", " is watching");
        public static string WatchCount(int count) => count + T(" người canh", " watching");
        public static string NoticeSpecialKilled(int by, SpecialKind kind, int you) => (by == you ? T("Bạn", "You") : Name(by)) + T(" đã hạ ", " dropped the ") + Special(kind);

        // Results
        public static string ColCards => T("Thẻ", "Cards");
        public static string TeamCardList(string cards) => T("Thẻ của cả đội: ", "Team cards: ") + cards;
        public static string CardList(string name, string cards) => name + ": " + cards;
        /// <summary>In the order of RunTitle.</summary>
        private static readonly Words Titles = new Words(
            ("Đi Tới Cùng", "Went the Distance"),
            ("Giọng Vàng", "Golden Voice"),
            ("Nói Nhỏ Thôi", "Inside Voice"),
            ("Người Gác Cửa", "Doorkeeper"),
            ("Chưa Xong Đâu", "Not Done Yet"),
            ("Bác Sĩ Hẻm", "Alley Doctor"),
            ("Bách Phát Bách Trúng", "Dead Shot"),
            ("Quét Sạch Hẻm", "Alley Sweeper"),
            ("Tháo Mũ Ra Nào", "Hats Off"),
            ("Không Chớp Mắt", "Never Blinked"),
            ("Tắt Nhạc Đi", "Music Off"));
        public static string Title(RunTitle title) => Titles.Now[(int)title];

        /// <summary>The names of the cards in a hand, in the order of the config.</summary>
        public static string CardList(uint owned, CardConfig config)
        {
            string text = "";
            foreach (CardDef card in config.cards)
                if ((owned & (1u << (int)card.id)) != 0u) text += (text.Length > 0 ? " · " : "") + Card(card.id);
            return text.Length > 0 ? text : None;
        }
    }
}
