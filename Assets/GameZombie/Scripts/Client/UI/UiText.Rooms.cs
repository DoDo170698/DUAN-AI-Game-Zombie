namespace GameZombie.Client
{
    /// <summary>Players who leave the keyboard for a while, and players the host sends away.</summary>
    internal static partial class UiText
    {
        public static string StillThere => T("Bạn còn đó không?", "Still there?");
        public static string BotPlaysForYou => T("BOT đang chơi thay bạn", "A BOT is playing for you");
        public static string AnyKeyToReturn => T("Bấm phím bất kỳ để chơi tiếp", "Press any key to play on");
        public static string LeavingTag => T("Đang rời tay", "Away");
        public static string BotSoonBehindMenu => T("Trận vẫn đang chạy. BOT sắp chơi thay bạn.", "The match goes on. A BOT is about to fill in.");
        public static string BotBehindMenu => T("Trận vẫn đang chạy. BOT đang chơi thay bạn.", "The match goes on. A BOT is playing for you.");
        public static string BotPlaysIn(int seconds) => T("BOT sẽ chơi thay sau " + seconds + " giây. ", "A BOT takes over in " + seconds + " s. ") + AnyKeyToReturn + ".";
        public static string WentIdle(string name) => name + T(" đã rời tay, BOT chơi thay", " is away, a BOT fills in");
        public static string Returned(string name) => name + T(" đã trở lại", " is back");

        /// <summary>A bot is about to take over from this player.</summary>
        public static bool IsLeaving(int id) => Room != null && Room.Seats[id].Leaving;

        public static string Players => T("Người chơi", "Players");
        public static string SendAway => T("Mời ra", "Kick");
        public static string BackAfterwards => T("Họ chỉ vào lại được sau khi phòng chơi xong.", "They can only come back once the room is done playing.");
        public static string BotTakesOver => T("BOT sẽ thay người này. ", "A BOT will fill in. ");
        public static string SentAway => T("Chủ phòng đã mời bạn ra", "The host kicked you out");
        public static string SentAwayNote => T("Bạn chỉ vào lại được sau khi phòng chơi xong.", "You can only come back once the room is done playing.");
        public static string SendAwayAsk(string name) => T("Mời " + Called(name) + " ra khỏi phòng?", "Kick " + Called(name) + "?");
    }
}
