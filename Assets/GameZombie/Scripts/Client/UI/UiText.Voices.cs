namespace GameZombie.Client
{
    /// <summary>People in a room who hear each other. What the characters say by themselves is in UiText.Barks.</summary>
    internal static partial class UiText
    {
        public static string MateVoices => T("Âm lượng đồng đội nói", "Teammate volume");
        public static string MateVoicesNote => T("Tiếng thật của người chơi trong phòng, không phải lời thoại.", "Real players in your room, not the characters.");
        public static string TeamHears => T("Đồng đội nghe được tiếng mình", "Teammates hear your voice");
        public static string TeamHearsNote => T("Nghe theo khoảng cách, như zombie. Nên đeo tai nghe.", "Fades with distance, like for zombies. Headphones recommended.");
        public static string MicPrivacyTeam => T("Khi bạn ở trong phòng, tiếng bạn được gửi qua máy của chủ phòng tới những người nghe được bạn. Game không ghi âm.",
            "In a room, your voice goes through the host's PC to whoever can hear you. The game never records it.");
        public static string MicPrivacyTeamLine => T("Đường truyền chưa mã hóa. Tắt micro, tắt công tắc này hoặc rời phòng là ngừng gửi ngay. Chơi một mình thì không gửi gì.",
            "The line isn't encrypted. Turn off the mic or this switch, or leave the room, and it stops at once. Playing alone sends nothing.");

        // Signs
        public static string TeamHearsTag => T("Đội nghe", "Team");
        public static string ByRadio => T("Bộ đàm", "Radio");
        public static string OnRadio => T("Đang nói qua bộ đàm", "Talking on the radio");
        public static string OnAir => T("Đồng đội đang nghe bạn", "Your team can hear you");
        public static string MuteNote => T("Nút micro: tắt tiếng một người, chỉ trên máy bạn.", "Mic button: mute someone, only on your PC.");
    }
}
