using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>The team cards D3, D4, D6, D7 and D8: their faces, what the HUD says around them and what opens them.</summary>
    internal static partial class UiText
    {
        /// <summary>Empty for a card without words here.</summary>
        private static string TeamCardName(CardId card)
        {
            switch (card)
            {
                case CardId.D3: return T("Mở Vội", "Rush Job");
                case CardId.D4: return T("Kẻng Báo", "Alarm Bell");
                case CardId.D6: return T("Loa Mồi", "Bait Speaker");
                case CardId.D7: return T("Mối Quen", "Old Contacts");
                case CardId.D8: return T("Xả Kho", "Clearance Sale");
                default: return "";
            }
        }

        private static string TeamCardEffect(CardId card, CardConfig c)
        {
            switch (card)
            {
                case CardId.D3: return T("Cổng mở nhanh " + Faster(c.gateOpenScale) + ".", "Gates open " + Faster(c.gateOpenScale) + " as fast.");
                case CardId.D4:
                    return T("Báo bầy trước " + Seconds(c.bellSeconds) + ", chỉ rõ hướng. Nghe zombie đặc biệt xuyên tường " + Metres(c.bellHearRange) + ".",
                        "Hordes announced " + Seconds(c.bellSeconds) + " early, with direction. Hear specials " + Metres(c.bellHearRange) + " through walls.");
                case CardId.D6:
                    return T("Mỗi điểm giữ có một loa: bật lên, zombie trong " + Metres(c.hornRadius) + " bỏ theo nó " + Seconds(c.hornSeconds) + ".",
                        "Every stand has a speaker: it lures zombies within " + Metres(c.hornRadius) + " for " + Seconds(c.hornSeconds) + ".");
                case CardId.D7: return T("Thêm " + c.stashItems + Nb + "vật phẩm mỗi chặng, có dấu riêng.", Many(c.stashItems, "extra item", "extra items") + " every stage, clearly marked.");
                case CardId.D8:
                    return T(Seconds(c.spreeSeconds) + " đầu mỗi điểm giữ, nạp đạn không tốn đạn dự trữ.", "First " + Seconds(c.spreeSeconds) + " of every stand: reloads use no spare ammo.");
                default: return "";
            }
        }

        private static string TeamCardPrice(CardId card, CardConfig c)
        {
            switch (card)
            {
                case CardId.D3: return T("Bầy do cổng gọi tới đông thêm " + Percent(c.gateHordeScale - 1f) + ".", "Gate hordes are " + Percent(c.gateHordeScale - 1f) + " bigger.");
                case CardId.D4: return T("Quãng nghỉ giữa hai bầy chỉ còn " + Seconds(c.bellRestSeconds) + ".", "Only " + Seconds(c.bellRestSeconds) + " of rest between hordes.");
                case CardId.D6: return T("Đợt kế tiếp đông thêm " + Percent(c.hornWaveScale - 1f) + ".", "The next wave is " + Percent(c.hornWaveScale - 1f) + " bigger.");
                case CardId.D7:
                    return T("Nhặt một món là gọi " + c.stashZombiesMin + Nb + "tới " + c.stashZombiesMax + Nb + "zombie.", "Taking one calls " + c.stashZombiesMin + Nb + "to " + c.stashZombiesMax + Nb + "zombies.");
                case CardId.D8: return T("Bớt " + c.spreeBoxes + Nb + "hộp đạn mỗi chặng.", Many(c.spreeBoxes, "ammo box", "ammo boxes") + " fewer every stage.");
                default: return "";
            }
        }

        private static string TeamChallenge(CardUnlock unlock)
        {
            int count = unlock.count;
            switch (unlock.challenge)
            {
                case ChallengeKind.Gates: return T("Cùng đội mở " + count + Nb + "cánh cổng hoặc cầu dao gọi bầy.", "With your team, set off " + Many(count, "gate or breaker", "gates or breakers") + ".");
                case ChallengeKind.Specials: return T("Hạ " + count + Nb + "zombie đặc biệt.", "Drop " + Many(count, "special zombie", "special zombies") + ".");
                case ChallengeKind.Finds: return T("Nhặt " + count + Nb + "túi cứu thương, hộp đạn hoặc súng.", "Take " + Many(count, "medkit, ammo box or gun", "medkits, ammo boxes or guns") + ".");
                default: return T("Còn đứng vững khi đội giữ xong " + count + Nb + "điểm giữ.", "Be on your feet at the end of " + Many(count, "stand", "stands") + ".");
            }
        }

        // Around them in a match
        public static string StartHorn => T("Bật loa mồi", "Switch on the speaker");
        private static string CallsZombies => T(" (gọi zombie tới)", " (calls zombies)");
        public static string AlertBell(int seconds, int directions) => directions <= 1
            ? T("Kẻng báo! Bầy tới sau " + seconds + Nb + "giây", "The bell! Horde in " + seconds + Nb + "s")
            : T("Kẻng báo! Bầy tới từ " + directions + " hướng sau " + seconds + Nb + "giây", "The bell! Horde from " + Many(directions, "direction", "directions") + " in " + seconds + Nb + "s");
        public static string NoticeHorn(int id, int you) => (id == you ? T("Bạn", "You") : Name(id)) + T(" đã bật loa. Đợt sau đông hơn!", " set off the speaker. The next wave is bigger!");
        public static string NoticeStash(int id, int you, int amount) => (id == you ? T("Bạn", "You") : Name(id)) + T(" lấy đồ mối quen: ", " took the stash: ") + T(amount + Nb + "zombie tới!", Many(amount, "zombie", "zombies") + " coming!");
    }
}
