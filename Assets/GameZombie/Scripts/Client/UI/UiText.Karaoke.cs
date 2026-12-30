namespace GameZombie.Client
{
    /// <summary>The loudspeakers of the karaoke.</summary>
    internal static partial class UiText
    {
        public static string StartKaraoke => T("Bật dàn karaoke", "Switch on the karaoke");
        public static string NoticeKaraoke(int id, int you) => (id == you ? T("Bạn", "You") : Name(id)) +
            T(" đã bật dàn karaoke. Zombie đang kéo vào phòng đó!", " switched on the karaoke. The zombies are heading for that room!");
    }
}
