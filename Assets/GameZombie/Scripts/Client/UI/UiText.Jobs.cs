using GameZombie.Sim;

namespace GameZombie.Client
{
    /// <summary>The six jobs and the card each of them starts with.</summary>
    internal static partial class UiText
    {
        /// <summary>In the order of the survivors.</summary>
        private static readonly Words JobNames = new Words(
            ("Công nhân", "Worker"), ("Y tá", "Nurse"), ("Bác sĩ", "Doctor"), ("Bảo vệ", "Guard"), ("Tiểu thương", "Vendor"), ("Thợ máy", "Mechanic"));

        public static string JobName(int id) => JobNames.Now[id];
        public static string PickJob => T("CHỌN NGHỀ", "PICK A JOB");
        /// <summary>Over the name of the person, and over the cards.</summary>
        public static string YouWillBe => T("Bạn sẽ là", "You will be");
        public static string TodayAllAre => T("Hôm nay ai cũng là", "Today everybody is");
        public static string PickJobCardAndGo => T("Chọn thẻ đầu tiên để lên đường", "Pick your first card and set out");
        public static string PickJobCard => T("Chọn thẻ đầu tiên của bạn", "Pick your first card");
        public static string NewJobCard => T("MỚI MỞ", "NEW");
        public static string ChangeJob => T("Đổi nghề hoặc thẻ", "Change job or card");
        public static string JobHeldBy(string player) => Called(player) + T(" đã chọn", " has it");
        public static string JobCardStays => T("Thẻ nghề theo bạn cả chuyến. Chết cũng không mất.", "You keep your job card all run, even if you die.");
        /// <summary>In two lines of its own: broken by its width, it needed a third one in a window of 1280 x 800.</summary>
        public static string JobCardLocked(int id) => T("Thắng một chuyến\nlàm " + LowJob(id) + " để" + Nb + "mở", "Win a run as the\n" + LowJob(id) + " to" + Nb + "unlock" + Nb + "it");
        public static string JobIsTaken => T("Nghề này có người rồi. Chọn nghề khác nhé.", "Somebody has this job. Pick another one.");
        public static string JobAndCard(int id, CardId card) => JobName(id) + " · " + Card(card);
        /// <summary>In the list of what a run has opened.</summary>
        public static string JobCardOpened(int id, CardId card) => Card(card) + T(" (thẻ của ", " (card of the ") + LowJob(id) + ")";
        public static string YouAre(int id) => YouControl(id) + T(", ", ", the ") + LowJob(id);
        public static string NowIs(string name, int id) => name + T(" giờ là ", " is now ") + Character(id);

        /// <summary>In a sentence, where no line may end in the middle of it.</summary>
        private static string LowJob(int id) => JobName(id).ToLowerInvariant().Replace(" ", Nb);
    }
}
