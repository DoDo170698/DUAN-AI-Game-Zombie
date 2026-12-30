using GameZombie.Net;

namespace GameZombie.Client
{
    /// <summary>Rooms that are open to friends anywhere, and rooms that go on when their host is gone.</summary>
    internal static partial class UiText
    {
        // Before there is a room -------------------------------------------------------------------
        public static string FriendsAnywhere => T("Bạn ở khác mạng vào bằng mã", "Friends elsewhere join with a code");
        /// <summary>Beside the switch: what leaves the machine, before anything does.</summary>
        public static string FriendsAnywhereNote(bool on) => on
            ? T("Để tìm nhau, máy bạn hỏi Cloudflare và Google địa chỉ Internet của mình, rồi gửi lời mời đã mã hóa qua ntfy.sh.",
                "To find each other, your PC asks Cloudflare and Google for its own Internet address and sends encrypted invitations through ntfy.sh.")
            : T("Chỉ người cùng mạng vào được. Game không liên lạc gì với Internet.", "Only people on your network can join. The game contacts nothing on the Internet.");
        public static string JoinByCode => T("Vào bằng mã phòng", "Join with a room code");
        public static string CodeExample => T("Ví dụ K7XM-4QPT", "e.g. K7XM-4QPT");
        public static string CodeNote => T("Xin mã của chủ phòng. Cùng mạng hay khác mạng đều dùng được.", "Ask the host for it. It works on the same network and from anywhere.");
        public static string Paste => T("Dán", "Paste");
        public static string NothingToPaste => T("Bạn chưa chép mã phòng nào.", "There's no room code to paste.");
        public static string BadCode => T("Mã phòng có 8 ký tự, không có nguyên âm, chữ D, L, W, số 0 và 1.", "A room code has 8 characters and never a vowel, D, L, W, Y, 0 or 1.");
        public static string ByAddressNote => T("Dành cho mạng ảo (VPN), hoặc khi danh sách không hiện phòng.", "For a VPN, or when the list doesn't show the room.");

        // Looking for a room -----------------------------------------------------------------------
        public static string LookingForRoom(string code) => T("Đang tìm phòng ", "Looking for room ") + code + "…";
        public static string RoomFound => T("Thấy phòng rồi. Đang nối hai máy…", "Found it. Connecting your two PCs…");
        public static string NoSuchRoom => T("Không thấy phòng này", "Can't find this room");
        public static string NoSuchRoomNote => T("Kiểm tra lại mã. Chủ phòng phải đang mở phòng và cho bạn ở khác mạng vào.", "Check the code. The host needs to have the room open, and open to friends elsewhere.");
        public static string NoInternet => T("Chưa ra được Internet", "Can't reach the Internet");
        public static string NoInternetNote => T("Kiểm tra mạng rồi thử lại. Nếu ngồi cùng mạng với chủ phòng, bạn chọn phòng trong danh sách.",
            "Check your connection and try again. If you're on the host's network, pick the room from the list.");
        public static string NoWay => T("Không nối được hai máy", "Your PCs can't connect");
        public static string NoWayNote => T("Phòng vẫn mở, nhưng bộ định tuyến hai bên chặn nhau. Hãy để người khác tạo phòng, đổi sang mạng di động, hoặc dùng chung một mạng ảo (VPN).",
            "The room is open, but the two routers block each other. Let somebody else host, switch to a phone hotspot, or share a VPN.");
        public static string NeedsCode => T("Phòng này cần mã", "This room needs a code");
        public static string NeedsCodeNote => T("Bạn không ở cùng mạng với chủ phòng. Hãy xin mã phòng rồi vào bằng mã.", "You're not on the host's network. Ask for the room code and join with it.");

        // In the lobby -----------------------------------------------------------------------------
        public static string RoomCodeTitle => T("Mã phòng", "Room code");
        public static string CopyCode => T("Chép mã", "Copy code");
        public static string CodeToPassOn => T("Gửi mã này để rủ thêm bạn.", "Send it to invite more friends.");
        /// <summary>For the host, below the code.</summary>
        /// <param name="address">Of this machine in its own network, or null.</param>
        public static string Door(DoorState door, string address)
        {
            switch (door)
            {
                case DoorState.Opening: return T("Đang mở phòng cho bạn ở khác mạng…", "Opening the room to friends elsewhere…");
                case DoorState.Open: return T("Gửi mã này cho bạn bè. Ở đâu cũng vào được.", "Send it to your friends. It works from anywhere.");
                default: return T("Chưa ra được Internet. Người cùng mạng vẫn vào được", "Can't reach the Internet. People on your network can still join") + (address == null ? "." : T(" bằng ", " at ") + address + ".");
            }
        }

        // The next host ----------------------------------------------------------------------------
        public static string LostHost(string name) => T("Mất kết nối với ", "Lost connection to ") + Called(name);
        public static string HeirTakesOver(string name) => T("Đang chờ " + Called(name) + " mở lại phòng…", "Waiting for " + Called(name) + " to reopen the room…");
        public static string YouMayTakeOver => T("Đang tìm những người còn lại. Nếu không thấy ai, bạn sẽ làm chủ phòng.", "Looking for the others. If nobody answers, you'll be the host.");
        public static string BackToRoom => T("Đang vào lại phòng…", "Getting back into the room…");
        /// <summary>On the results, for a guest.</summary>
        public static string WaitingForHostNamed(string name) => T("Đang chờ chủ phòng ", "Waiting for the host, ") + Called(name) + "…";
        /// <summary>These three are sentences of one line on the loading screen.</summary>
        public static string NewHost(string name) => Called(name) + T(" là chủ phòng mới. ", " is the new host. ");
        public static string YouAreHost => T("Bạn là chủ phòng mới. ", "You're the new host. ");
        public static string FromTheStart(bool run) => run ? T("Cả đội chơi lại từ đầu chặng.", "The team starts this stage over.") : T("Cả đội chơi lại từ đầu trận.", "The match starts over.");
        public static string YouAreHostTitle => T("Bạn là chủ phòng mới", "You're the new host");
        public static string YouAreHostNote => T("Phòng vẫn như cũ. Những người còn lại đang tự nối lại.", "The room stays as it was. The others are getting back in by themselves.");
        public static string RunCannotGoOn => T("Không chơi tiếp chuyến này được, nên cả đội về phòng chờ.", "This run can't go on, so the team is back in the lobby.");
        /// <summary>For a host who wants to go while others are there.</summary>
        public static string LeaveRoomAsk => T("Rời phòng?", "Leave the room?");
        public static string LeavesRoomTo(string name) => T(Called(name) + " sẽ làm chủ phòng, mọi người ở lại.", Called(name) + " will be the host, and everybody stays.");
        public static string LeavesMatchTo(string name, bool run) => T(Called(name) + " sẽ làm chủ phòng. ", Called(name) + " will be the host. ") + FromTheStart(run);
        /// <summary>For a host who has been away.</summary>
        public static string RoomMoved => T("Phòng đã có chủ mới", "The room has a new host");
        public static string RoomMovedNote => T("Máy bạn mất mạng một lúc, nên mọi người đã chơi tiếp với chủ phòng khác.", "Your connection was gone for a while, so the others went on with another host.");
        public static string GoToNewHost => T("Sang phòng đó", "Join them");
        public static string StayHere => T("Ở lại đây", "Stay here");
    }
}
