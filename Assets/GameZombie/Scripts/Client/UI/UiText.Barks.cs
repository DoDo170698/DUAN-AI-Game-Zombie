using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>Around what the characters say (roguelite-run/06-loi-thoai.md). Their lines are in the voice bank.</summary>
    internal static partial class UiText
    {
        public static string Speech => T("Giọng nói", "Voices");
        public static string SpeechNote => T("Lời thoại của nhân vật và loa. Không liên quan tới micro.", "Characters and loudspeakers, not your mic.");
        public static string Subtitles => T("Phụ đề", "Subtitles");
        public static string TeamTalk => T("Đồng đội nói chuyện", "Team chatter");
        public static string TeamTalkNote => T("Quan trọng: chỉ báo nguy và kêu cứu.", "Important: just warnings and calls for help.");
        public static string OwnTalk => T("Nhân vật của tôi tự nói", "My survivor speaks up");
        public static string OwnTalkNote => T("Báo thay đạn, hết đạn, kêu cứu.", "Calls reloads, empty guns and for help.");
        private static readonly Words TeamTalkWords = new Words(("Đầy đủ", "Full"), ("Quan trọng", "Important"), ("Tắt", "Off"));
        /// <summary>In the order of the setting.</summary>
        public static string[] TeamTalks => TeamTalkWords.Now;

        private static string Name(Speaker speaker) =>
            speaker == Speaker.Ward ? T("Loa khu phố", "Ward Speaker") : speaker == Speaker.Radio ? T("Bộ đàm", "Radio") : speaker == Speaker.Showman ? "Bầu Sô" : Name((int)speaker);

        /// <summary>For a label with rich text: the name in the colour of its owner, then the line. PlayerName leaves no tags in a name.</summary>
        public static string Subtitle(Speaker speaker, string line) =>
            "<color=#" + ColorUtility.ToHtmlStringRGB(Palette.Of(speaker)) + ">" + Name(speaker) + ":</color> " + line;
    }
}
