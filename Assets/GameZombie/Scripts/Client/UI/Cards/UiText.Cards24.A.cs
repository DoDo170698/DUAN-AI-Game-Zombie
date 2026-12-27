using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>The cards C09, C10, C11 and C16: what their faces say, what the HUD says around them and what opens them.</summary>
    internal static partial class UiText
    {
        private static string LateCardEffect(CardId card, CardConfig c)
        {
            switch (card)
            {
                case CardId.C09:
                    return T("Người gần nhất trong " + Metres(c.shieldRange) + " trúng đòn: bạn chịu " + Half(c.shieldShare) + ", và đẩy lại được ngay.",
                        "Teammate within " + Metres(c.shieldRange) + " is hit: you take " + Half(c.shieldShare) + " and can shove again at once.");
                case CardId.C10:
                    return T("Dưới " + c.hotBloodHealth + Nb + "máu: súng chính bắn trúng đầu không tốn viên đó.", "Below " + c.hotBloodHealth + Nb + "health: primary headshots cost no ammo.");
                case CardId.C11:
                    return T("Gục vẫn dùng súng chính. Mỗi mạng thêm " + Seconds(c.notDoneSecondsPerKill) + " chờ cứu, tối đa " + Seconds(c.notDoneMostSeconds) + ".",
                        "Keep your primary while down. Every kill buys " + Seconds(c.notDoneSecondsPerKill) + " more, up to " + Seconds(c.notDoneMostSeconds) + ".");
                default:
                    return T("Ngắm là bật đèn. Soi zombie đặc biệt " + Seconds(c.lampSeconds) + ": nó chậm " + Percent(1f - c.lampSlowScale) + " trong " + Seconds(c.lampSlowSeconds) + ".",
                        "Aim to light the lamp. " + Seconds(c.lampSeconds) + " on a special zombie slows it " + Percent(1f - c.lampSlowScale) + " for " + Seconds(c.lampSlowSeconds) + ".");
            }
        }

        private static string LateCardPrice(CardId card, MatchConfig config)
        {
            CardConfig c = config.Cards;
            switch (card)
            {
                case CardId.C09: return T("Bạn mất máu thay.", "It's your health that goes.");
                case CardId.C10: return T("Không hồi được quá " + c.hotBloodMostHealth + Nb + "máu.", "You can't heal above " + c.hotBloodMostHealth + Nb + "health.");
                case CardId.C11: return T("Cứu bạn mất " + Seconds(c.notDoneReviveSeconds) + ".", "Reviving you takes " + Seconds(c.notDoneReviveSeconds) + ".");
                default: return T("Đèn sáng: zombie thấy từ " + Metres(c.lampSeenRange) + ".", "When lit, seen from " + Metres(c.lampSeenRange) + " away.");
            }
        }

        private static string LateChallenge(CardUnlock unlock, CardConfig config)
        {
            int count = unlock.count;
            switch (unlock.challenge)
            {
                case ChallengeKind.Revives: return T("Cứu đồng đội gục dậy " + count + Nb + "lần.", "Revive teammates " + Many(count, "time", "times") + ".");
                case ChallengeKind.HurtKills:
                    return T("Hạ " + count + Nb + "zombie khi bạn còn dưới " + config.hotBloodHealth + Nb + "máu.", "Drop " + Many(count, "zombie", "zombies") + " while below " + config.hotBloodHealth + Nb + "health.");
                case ChallengeKind.DownedKills: return T("Hạ " + count + Nb + "zombie trong lúc bạn đang gục.", "Drop " + Many(count, "zombie", "zombies") + " while you're down.");
                default:
                    return T("Canh zombie " + Special(SpecialKind.Mannequin) + " tổng cộng " + Seconds(count) + ".", "Keep your eyes on a " + Special(SpecialKind.Mannequin) + " for " + Seconds(count) + " in all.");
            }
        }

        private static string Half(float share) => Mathf.Approximately(share, 0.5f) ? T("một nửa", "half") : Percent(share);

        // Around them in a match
        public static string NoticeCovered(int by) => Name(by) + T(" chịu hộ bạn một phần đòn", " took part of that hit for you");
        public static string NoticeCovering(int id) => T("Bạn vừa chịu hộ ", "You took part of a hit for ") + Name(id) + T(". Đẩy được ngay!", ". Shove is ready!");
        public static string SelfDownedGunTip => T("Cứ bắn: mỗi mạng thêm giờ chờ cứu", "Keep shooting: every kill buys time");
    }
}
