using GameZombie.Sim;

namespace GameZombie.Client
{
    /// <summary>Bầu Sô and his circles, the whistle of Ông Gác, and marks (roguelite-run/04-game-design.md sections 5.3 and 6).</summary>
    internal static partial class UiText
    {
        public static string AlertBossCalled => T("Đã gọi xe. Có tiếng nhạc đang kéo tới…", "The bus is on its way. So is that music…");
        public static string AlertBossCalledLeftBehind => T("Đã gọi xe. Bầy bị bỏ lại kéo tới trước Bầu Sô!", "Bus called. First the horde you skipped, then Bầu Sô!");
        public static string AlertBossHere => T("Bầu Sô tới! Hắn mù, chỉ đi theo tiếng ồn.", "Bầu Sô is here! He's blind and follows the noise.");
        public static string AlertBossShorted => T("Loa chập điện! Bắn vào loa đang hở!", "He's shorted out! Shoot the open speaker!");
        public static string AlertBossChorus => T("Bầu Sô gọi bầy tới!", "Bầu Sô is calling the horde!");
        public static string AlertBossDead => T("Bầu Sô đã gục! Xe đang vào bến.", "Bầu Sô is down! The bus is pulling in.");
        public static string AlertWhistle => T("Ông Gác thổi còi! Đẩy hoặc hạ hắn ngay!", "The Watchman is whistling! Shove him or drop him!");
        public static string AlertWhistleCut => T("Đã ngắt còi!", "Whistle cut off!");
        public static string ShortFirst => T("Phải chập điện đã!", "Short him out first!");
        public static string SpeakerClosed => T("Loa này đang đóng", "This speaker is closed");
        public static string Listens => T("Đang nghe…", "Listening…");
        public static string HintMark => T("Vừa chỉ vừa nói hoặc thổi còi thì BOT bắn theo.", "Mark a target while you talk or whistle, and the BOTs shoot it.");
        public static string BossIn(int seconds) => T("Bầu Sô tới sau ", "Bầu Sô in ") + Clock(seconds);
        public static string AlertSpeakerBroken(int left) => T("Vỡ một loa, còn " + left + "!", "One speaker down, " + left + " to go!");
        public static string AlertWhistled(int directions) =>
            T("Còi đã vang! Zombie kéo tới từ " + directions + " hướng!", "The whistle's out! Zombies from " + Many(directions, "direction", "directions") + "!");
        public static string NoticeSwitch(int id, int you) => (id == you ? T("Bạn", "You") : Name(id)) + T(" đã bật cầu dao", " threw the breaker");
        public static string NoticeSwitchBurnt(int left) => T("Cháy một cầu dao, còn " + left, "A breaker burned out, " + left + " left");
        /// <param name="id">Below zero when he only heard something.</param>
        public static string NoticeGuard(int id, int you) =>
            id < 0 ? T("Ông Gác nghe thấy tiếng động!", "The Watchman heard something!") : T("Ông Gác phát hiện ", "The Watchman spotted ") + (id == you ? T("bạn", "you") : Name(id)) + "!";
        /// <summary>Whom the boss goes after.</summary>
        public static string Follows(int id, int you) => id < 0 ? Listens : T("Theo ", "After ") + (id == you ? T("bạn", "you") : Name(id));
        public static string TimeAndDistance(int seconds, int metres) => seconds + "s · " + metres + " m";

        /// <param name="seconds">Until it changes.</param>
        public static string SwitchOf(CircleMode mode, int seconds)
        {
            switch (mode)
            {
                case CircleMode.Powered: return T("Vòng này đang có điện, còn " + seconds + " giây", "This ring is live, " + seconds + " s left");
                case CircleMode.Cooling: return T("Cầu dao đang nguội, còn " + seconds + " giây", "Breaker cooling down, " + seconds + " s left");
                case CircleMode.Burnt: return T("Cầu dao này cháy rồi", "This breaker is burned out");
                default: return ThrowSwitch;
            }
        }

        private static string ThrowSwitch => T("Bật cầu dao", "Throw the breaker");
        private static string ThrowingSwitch => T("Đang bật cầu dao", "Throwing the breaker");

        private static string BossObjective(Goal goal)
        {
            switch (goal)
            {
                case Goal.BossComes: return T("Bầu Sô đang tới", "Bầu Sô is coming");
                case Goal.BossLure: return T("Gây ồn, dụ Bầu Sô vào vòng đèn", "Make noise, lure him into a light ring");
                case Goal.BossKeep: return T("Kéo hắn vào giữa vòng, chờ bật điện!", "Keep him in the middle till it's lit!");
                case Goal.BossSwitch: return T("Hắn tới vòng đèn rồi, bật cầu dao!", "He's in the ring, throw the breaker!");
                case Goal.BossLit: return T("Vòng đèn sáng rồi, dụ hắn vào!", "The ring is lit, lure him in!");
                case Goal.BossHold: return T("Cầm cự chờ có điện lại", "Hold out until the power is back");
                case Goal.BossShoot: return T("Bắn vào loa đang hở!", "Shoot the open speaker!");
                case Goal.BossDown: return T("Chờ xe cứu hộ tới", "Wait for the rescue bus");
                default: return "";
            }
        }
    }
}
