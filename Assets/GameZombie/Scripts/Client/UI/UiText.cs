using GameZombie.Net;
using GameZombie.Sim;

namespace GameZombie.Client
{
    /// <summary>
    /// Every string the player reads, Vietnamese and English (04-ui-spec.md section 6).
    /// Constant is only what is the same in both languages.
    /// </summary>
    internal static partial class UiText
    {
        // Menu and shared
        public const string Infinite = "∞";
        public static string Play => T("Chơi", "Play");
        /// <summary>Application.productName has the English one: it names files and folders.</summary>
        public static string GameName => T("Mở Đường Máu", "Dead Way Out");
        public static string GameTitle => GameName.ToUpperInvariant();
        public static string OtherTitle => T("DEAD WAY OUT", "MỞ ĐƯỜNG MÁU");
        public static string StartGear => T("Trang bị đầu đêm", "What you start with");
        public static string StartGearNote => T("Súng lục và mã tấu. Súng, đạn, lựu đạn và áo giáp nằm dọc đường, ai nhặt trước thì được.",
            "A pistol and a machete. Guns, ammo, grenades and vests lie along the way: first come, first served.");
        public static string Settings => T("Cài đặt", "Settings");
        public static string Credits => T("Ghi công", "Credits");
        public static string Quit => T("Thoát", "Quit");
        public static string Back => T("Quay lại", "Back");
        public static string Loading => T("Đang tải…", "Loading…");
        public static string LoadFailed => T("Không tải được màn chơi. Hãy thử lại.", "Couldn't load the level. Please try again.");
        public static string On => T("Bật", "On");
        public static string Off => T("Tắt", "Off");
        public static string Cancel => T("Hủy", "Cancel");
        public static string Ok => T("Đồng ý", "OK");
        public static string Version(string version) => T("Phiên bản ", "Version ") + version;
        public static string Count(int count) => "×" + count;

        private static readonly string[] SurvivorNames = { "Tâm", "Hạnh", "Khoa", "Bảy", "Linh", "Vinh" };
        /// <summary>Who plays whom, while this machine is in a room.</summary>
        public static RoomState Room { get; set; }
        /// <summary>The name a player gave; bots and matches without a room use the names of the characters.</summary>
        public static string Name(int id) => Called(Room?.Seats[id].Name) ?? SurvivorNames[id];
        public static string Character(int id) => SurvivorNames[id];
        /// <summary>Only in a room, where it is worth knowing.</summary>
        public static bool IsBot(int id) => Room != null && Room.Seats[id].Holder != SeatHolder.Person;
        public static string Weapon(WeaponId weapon)
        {
            switch (weapon)
            {
                case WeaponId.Pistol: return T("Súng lục", "Pistol");
                case WeaponId.Rifle: return T("Súng trường", "Rifle");
                case WeaponId.Smg: return T("Tiểu liên", "SMG");
                case WeaponId.Machete: return T("Mã tấu", "Machete");
                case WeaponId.Carbine: return T("Carbin", "Carbine");
                case WeaponId.Sniper: return T("Súng bắn tỉa", "Sniper rifle");
                case WeaponId.Lmg: return T("Trung liên", "Machine gun");
                case WeaponId.Sawed: return T("Súng cưa nòng", "Sawed-off");
                case WeaponId.Launcher: return T("Súng phóng lựu", "Launcher");
                case WeaponId.Crossbow: return T("Nỏ", "Crossbow");
                case WeaponId.Axe: return T("Rìu", "Axe");
                case WeaponId.Revolver: return T("Súng ổ quay", "Revolver");
                default: return "Shotgun";
            }
        }
        /// <summary>In the middle of a sentence. Shotgun is a foreign word in Vietnamese and SMG is short for something.</summary>
        private static string Named(WeaponId gun) => gun == WeaponId.Smg && English || gun == WeaponId.Shotgun && !English ? Weapon(gun) : Weapon(gun).ToLowerInvariant();

        /// <summary>The own one stays behind, and the sentence says which.</summary>
        /// <param name="own">What it takes the place of. Null when nobody knows.</param>
        private static string Take(in WeaponState gun, WeaponId? own) =>
            (own.HasValue ? T("Lấy " + Named(gun.Id) + ", để lại " + Named(own.Value), "Take the " + Named(gun.Id) + ", leave the " + Named(own.Value))
                : T("Lấy " + Named(gun.Id), "Take the " + Named(gun.Id))) + (gun.Magazine == 0 && gun.Reserve == 0 ? T(" (hết đạn)", " (empty)") : "");

        public static string Gear(GearKind gear)
        {
            switch (gear)
            {
                case GearKind.FireRounds: return T("Đạn cháy", "Incendiary rounds");
                case GearKind.BlastRounds: return T("Đạn nổ", "Explosive rounds");
                case GearKind.PierceRounds: return T("Đạn xuyên", "Piercing rounds");
                case GearKind.Grenade: return T("Lựu đạn", "Grenade");
                case GearKind.Molotov: return T("Bom xăng", "Molotov");
                case GearKind.Firecracker: return T("Dây pháo", "Firecrackers");
                case GearKind.Vest: return T("Áo giáp", "Armor vest");
                case GearKind.Drink: return T("Nước tăng lực", "Energy drink");
                case GearKind.Silencer: return T("Ống giảm thanh", "Silencer");
                default: return "";
            }
        }

        private static string Take(GearKind gear, IMatchView view, int playerId)
        {
            string name = Gear(gear).ToLowerInvariant();
            if (gear == GearKind.Vest) return T("Mặc áo giáp", "Put on the vest");
            if (gear == GearKind.Drink) return T("Uống ", "Have the ") + name;
            if (GearRules.IsThrown(gear))
                return playerId >= 0 && view.Survivor(playerId).Throwables > 0 && view.Survivor(playerId).Throwable != gear
                    ? T("Đổi ", "Swap ") + Gear(view.Survivor(playerId).Throwable).ToLowerInvariant() + T(" lấy ", " for ") + name : T("Nhặt ", "Take the ") + name;
            WeaponSlot slot = playerId < 0 ? WeaponSlot.None : GearRules.GunFor(view.Config, view.Survivor(playerId), gear);
            string gun = slot == WeaponSlot.None ? "" : T(" cho ", gear == GearKind.Silencer ? " to the " : " into the ") + Named(slot == WeaponSlot.Pistol ? view.Survivor(playerId).Pistol.Id : view.Survivor(playerId).Primary.Id);
            return (gear == GearKind.Silencer ? T("Gắn ", "Fit the ") : T("Nạp ", "Load the ")) + name + gun;
        }

        /// <summary>Why it stays where it lies.</summary>
        public static string GearFull(GearKind gear) => GearRules.IsThrown(gear) ? RejectMedkitFull : gear == GearKind.Vest ? T("Áo giáp còn nguyên", "Your vest is still good")
            : gear == GearKind.Drink ? T("Bạn đang khỏe", "You're fine already") : T("Súng đang cầm không dùng được", "No use for your guns");
        public static string NeedsNoAmmo => T("Bạn chưa có súng cần đạn này", "You have no gun for this ammo");
        public static string Blade => T("Cận chiến", "Melee");

        // HUD
        public static string Reloading => T("Đang nạp…", "Reloading…");
        public static string OutOfAmmo => T("Hết đạn", "No ammo");
        public static string SelfDownedShort => T("GỤC", "KO");
        public static string MateLowHealth => T("Máu thấp", "Low health");
        public static string MateReviving => T("Đang được cứu", "Being revived");
        public static string MateDead => T("Đã chết", "Dead");
        public static string Hold => T("Giữ", "Hold");
        public static string SelfDownedTip => T("Dùng súng lục để cầm cự", "Hold them off with your pistol");
        public static string BleedoutStopped => T("Thời gian chờ đã dừng", "The clock has stopped");
        public static string SelfDead => T("BẠN ĐÃ CHẾT", "YOU'RE DEAD");
        public static string SelfDeadTip => T("Đồng đội vẫn đang chiến đấu", "Your team is still fighting");
        public static string MateDowned(int seconds, int metres) => T("GỤC ", "DOWN ") + seconds + "s · " + metres + " m";
        public static string Distance(int metres) => metres + " m";
        public static string DownedMarker(int id, int metres) => Name(id) + " · " + metres + " m";
        public static string RescueIn(int seconds) => T("Cứu hộ đến sau ", "Rescue in ") + Clock(seconds);
        public static string LeavesIn(int seconds) => T("Xe rời đi sau " + seconds + " giây", "Bus leaves in " + seconds + " s");
        public static string GateOpensIn(int seconds) => T("Cổng mở sau " + seconds + " giây", "Gate opens in " + seconds + " s");
        public static string ZoneCount(int inside, int alive) => inside + "/" + alive + T(" người trong vùng", " in the zone");
        public static string SelfDowned(int seconds) => T("BẠN ĐÃ GỤC · còn " + seconds + " giây", "YOU'RE DOWN · " + seconds + " s left");
        public static string SelfReviving(int reviverId) => Name(reviverId) + T(" đang cứu bạn", " is reviving you");
        public static string Spectating(int id) => T("Đang theo dõi ", "Watching ") + Name(id);
        public static string Clock(int seconds) => seconds / 60 + ":" + (seconds % 60).ToString("00");

        public static string Objective(Goal goal) => Objective(goal, KeyFirst(KeyAction.Cards));

        /// <param name="boardKey">The name of the key that opens the cards.</param>
        public static string Objective(Goal goal, string boardKey)
        {
            switch (goal)
            {
                case Goal.Gate1Go: return T("Đi theo con hẻm tới cổng chợ", "Follow the alley to the market gate");
                case Goal.Gate1Open: return T("Mở cổng chợ", "Open the market gate");
                case Goal.Gate1Wait: return T("Chờ cổng chợ mở", "Wait for the market gate");
                case Goal.Gate2Go: return T("Băng qua chợ tới bến xe", "Cross the market to the station");
                case Goal.Gate2Open: return T("Mở cổng bến xe", "Open the station gate");
                case Goal.Gate2Wait: return T("Chờ cổng bến xe mở", "Wait for the station gate");
                case Goal.Radio: return T("Dùng bộ đàm gọi cứu hộ", "Call for rescue on the radio");
                case Goal.Holdout: return T("Cầm cự chờ cứu hộ", "Hold out until rescue arrives");
                case Goal.Board: return T("Vào vùng cứu hộ!", "Get to the rescue zone!");
                case Goal.InZone: return T("Bạn đang ở trong vùng", "You're in the zone");
                default: return goal < Goal.GateGo ? BossObjective(goal) : RunObjective(goal, boardKey);
            }
        }

        private static string Take(in PickupState item, IMatchView view, int playerId)
        {
            switch (item.Kind)
            {
                case PickupKind.Medkit: return T("Nhặt túi cứu thương", "Take the medkit");
                case PickupKind.Gear: return Take(item.Gear, view, playerId);
                case PickupKind.Gun:
                    return Take(item.Gun, playerId < 0 ? (WeaponId?)null : item.Gun.Id.IsSidearm() ? view.Survivor(playerId).Pistol.Id : view.Survivor(playerId).Primary.Id);
                default: return T("Nhặt hộp đạn", "Take the ammo box");
            }
        }

        /// <summary>The sentence only; the key and "Giữ" are drawn around it.</summary>
        /// <param name="playerId">Who reads it, below zero for nobody in particular.</param>
        public static string Prompt(InteractKind kind, int targetId, IMatchView view, int playerId = -1)
        {
            switch (kind)
            {
                case InteractKind.Revive: return T("Cứu ", "Revive ") + Name(targetId);
                case InteractKind.HealOther: return T("Băng bó cho ", "Heal ") + Name(targetId);
                case InteractKind.Pickup: return Take(view.Pickup(targetId), view, playerId) + (TeamCardRules.CallsZombies(view, targetId) ? CallsZombies : "");
                case InteractKind.StartHorn: return StartHorn;
                case InteractKind.OpenGate: return T("Mở cổng", "Open the gate");
                case InteractKind.CallRescue: return T("Gọi cứu hộ", "Call for rescue") + LongerStand(view);
                case InteractKind.OpenCabinet: return OpenCabinet;
                case InteractKind.HoldBreaker: return ThrowSwitch + LongerStand(view);
                case InteractKind.ThrowSwitch: return ThrowSwitch;
                case InteractKind.CloseSafeDoor: return view.Run.State.Outside == 0 ? T("Đóng cửa", "Close the door") : T("Chưa đóng được, còn người ở ngoài", "Not yet, someone is still outside");
                case InteractKind.TakeRoad:
                    StagePlan road = targetId == 0 ? view.Run.State.OfferA : view.Run.State.OfferB;
                    return T("Chọn ", "Pick ") + Road(road);
                default: return "";
            }
        }

        public static string Doing(HoldAction action, int targetId)
        {
            switch (action)
            {
                case HoldAction.Revive: return T("Đang cứu ", "Reviving ") + Name(targetId);
                case HoldAction.HealOther: return T("Đang băng bó cho ", "Healing ") + Name(targetId);
                case HoldAction.HealSelf: return T("Đang băng bó", "Healing yourself");
                case HoldAction.OpenGate: return T("Đang mở cổng", "Opening the gate");
                case HoldAction.CallRescue: return T("Đang gọi cứu hộ", "Calling for rescue");
                case HoldAction.HoldBreaker:
                case HoldAction.ThrowSwitch: return ThrowingSwitch;
                case HoldAction.CloseSafeDoor: return T("Đang đóng cửa", "Closing the door");
                default: return "";
            }
        }

        public static string RejectMedkitFull => T("Đã mang đủ", "Can't carry more");
        public static string RejectAmmoFull => T("Đạn đã đầy", "Ammo is full");

        /// <summary>
        /// Null when the player needs no answer. Busy is also raised by a shove or a weapon that is still cooling down, so
        /// it only means "someone else is reviving" for a revive.
        /// </summary>
        public static string Reject(RejectReason reason, InteractKind kind)
        {
            switch (reason)
            {
                case RejectReason.NoMedkit: return T("Không có túi cứu thương", "No medkit");
                case RejectReason.HealthFull: return T("Chưa cần băng bó", "No need to heal");
                case RejectReason.Busy: return kind == InteractKind.Revive ? T("Đã có người cứu", "Someone is on it") : null;
                case RejectReason.MedkitFull: return RejectMedkitFull;
                case RejectReason.AmmoFull: return RejectAmmoFull;
                case RejectReason.GearFull: return T("Bạn chưa cần món này", "You don't need this now");
                case RejectReason.HoldsBreath: return T("Thẻ " + Card(CardId.C06) + ": không thổi còi được", Card(CardId.C06) + ": you can't whistle");
                default: return null;
            }
        }

        // Notices, alerts, hints
        public static string NoticeDowned(int id) => Name(id) + T(" đã gục!", " is down!");
        public static string NoticeDied(int id) => Name(id) + T(" đã chết", " is dead");
        public static string NoticeHealingYou(int id) => Name(id) + T(" đang băng bó cho bạn", " is healing you");
        public static string NoticeRevived(int by, int who, int you) =>
            who == you ? Name(by) + T(" đã cứu bạn", " revived you") : (by == you ? T("Bạn", "You") : Name(by)) + T(" đã cứu ", " revived ") + Name(who);
        public static string GateOpened(int gate) => gate == 0 ? T("Cổng chợ đã mở", "The market gate is open") : T("Cổng bến xe đã mở", "The station gate is open");
        public static string AlertHorde => T("Bầy lớn đang kéo tới!", "Horde incoming!");
        public static string AlertRescueCalled => T("Còi đã hú. Zombie sẽ kéo tới!", "The siren's on. They're coming!");
        public static string AlertRescueArrived => T("Xe cứu hộ đã tới!", "The rescue bus is here!");

        // Microphone (coop-network/04-ui-spec.md section 1)
        public static string VoiceHeard => T("Zombie nghe thấy!", "They heard you!");
        public static string NoMicrophone => T("Không có micro", "No microphone");
        public static string Microphone => T("Micro", "Microphone");
        public static string HearsMic => T("Zombie nghe micro", "Zombies hear you");
        public static string HearsMicNote => T("Nói to thì zombie ở xa cũng nghe thấy.", "The louder you are, the farther it carries.");
        public static string MicDevice => T("Thiết bị", "Device");
#if UNITY_STANDALONE_OSX
        public static string MicDefaultDevice => T("Mặc định của máy Mac", "System default");
#else
        public static string MicDefaultDevice => T("Mặc định của Windows", "Windows default");
#endif
        public static string MicThreshold => T("Ngưỡng", "Threshold");
        public static string MicThresholdNote => T("Kéo vạch cao hơn tiếng ồn trong phòng.", "Set the line above the noise in your room.");
        public static string MicPrivacy => T("Âm thanh chỉ nằm trong bộ nhớ để đo độ to, không ghi tệp, không gửi đi đâu.", "Sound stays in memory, only to measure how loud you are. Never saved, never sent.");
        public static string MicPrivacyCoop => T("Khi chơi cùng bạn, chỉ mức to nhỏ được gửi tới chủ phòng. Đồng đội không nghe được giọng bạn trong game.",
            "In co-op, only how loud you are goes to the host. Teammates can't hear your voice in the game.");
        public static string MicFellBack => T("Micro đã bị rút. Đang dùng thiết bị mặc định.", "Microphone unplugged. Using the default device.");
        public static string MicRetry => T("Thử lại", "Retry");
        private static readonly Words LoudnessWords = new Words(("Im lặng", "Silent"), ("Thì thầm", "Whisper"), ("Nói", "Talking"), ("Hét", "Shouting"));
        /// <summary>In the order of VoiceLoudness.</summary>
        public static string[] Loudness => LoudnessWords.Now;

        /// <summary>Why the level cannot be shown. Null while the microphone works.</summary>
        public static string MicTrouble(MicState state)
        {
            switch (state)
            {
                case MicState.Listening: return null;
                case MicState.NoDevice: return T("Không tìm thấy micro. Cắm micro rồi bấm Thử lại.", "No microphone found. Plug one in and press Retry.");
                case MicState.NoSignal:
#if UNITY_STANDALONE_OSX
                    return T("Micro không có tín hiệu. Mở Cài đặt hệ thống > Quyền riêng tư & Bảo mật > Micrô, cho phép game rồi bấm Thử lại.",
                        "No signal from the microphone. Open System Settings > Privacy & Security > Microphone, allow the game and press Retry.");
#else
                    return T("Micro không có tín hiệu. Kiểm tra nút tắt tiếng, hoặc mở Cài đặt Windows > Quyền riêng tư > Micro và cho phép ứng dụng.",
                        "No signal from the microphone. Check its mute switch, or open Windows Settings > Privacy > Microphone and allow apps to use it.");
#endif
                case MicState.Failed: return T("Không mở được micro. Có thể ứng dụng khác đang dùng.", "Couldn't open the microphone. Another app may be using it.");
                default: return T("Đang mở micro…", "Opening the microphone…");
            }
        }

        // Settings
        public static string Sensitivity => T("Độ nhạy chuột", "Mouse sensitivity");
        public static string Volume => T("Âm lượng", "Volume");
        public static string ReduceFlashes => T("Giảm chớp sáng", "Reduce flashes");
        public static string ReduceFlashesNote => T("Dịu lửa nòng và viền đỏ, HUD không nháy.", "Softer muzzle flash and red edges, no blinking HUD.");
        public static string ReduceShake => T("Giảm rung màn hình", "Reduce screen shake");
        public static string ReduceShakeNote => T("Bớt rung khi bắn và bị đánh. Độ giật súng giữ nguyên.", "Less shake when you shoot or get hit. Recoil stays the same.");
        public static string ResetDefaults => T("Đặt lại mặc định", "Reset to defaults");
        public static string ResetAsk => T("Đặt lại mọi cài đặt về mặc định?", "Reset every setting to its default?");
        public static string ResetYes => T("Đặt lại", "Reset");
        public static string SaveFailed => T("Không lưu được cài đặt.", "Couldn't save your settings.");
        public static string GraphicsQuality => T("Mức đồ họa", "Graphics");
        public static string Brightness => T("Độ sáng", "Brightness");
        public static string Flashlight => T("Đèn pin", "Flashlight");
        public static string ReduceGore => T("Giảm máu", "Reduce gore");
        public static string ReduceGoreNote => T("Bớt máu và vết thương. Không đổi luật chơi.", "Less blood, fewer wounds. The rules stay the same.");
        public static string MotionBlur => T("Nhòe chuyển động", "Motion blur");
        public static string MotionBlurNote => T("Có từ mức Cao. Tắt khi bật Giảm rung màn hình.", "Needs High or better. Off while Reduce screen shake is on.");
        private static readonly Words TierWords = new Words(("Thấp", "Low"), ("Vừa", "Medium"), ("Cao", "High"), ("Rất cao", "Very high"));
        /// <summary>In the order of GraphicsTier.</summary>
        public static string[] Tiers => TierWords.Now;

        // Credits. The list itself is the register of licences and stays as it was written.
        public static string CreditsIntro => T("Trò chơi có dùng tác phẩm của các tác giả sau.", "This game uses the work of the following authors.");
        public static string CreditsOutro => T("Toàn văn giấy phép nằm trong thư mục Licenses cạnh tệp trò chơi.", "The full licenses are in the Licenses folder next to the game.");
        public static string CreditsFailed => T("Không đọc được danh sách ghi công.", "Couldn't read the list of credits.");

        // Rooms (coop-network/04-ui-spec.md)
        public const string Bot = "BOT";
        public static string Coop => T("Chơi cùng bạn", "Play with friends");
        public static string CoopTitle => T("CHƠI CÙNG BẠN", "PLAY WITH FRIENDS");
        public static string YourName => T("Tên của bạn", "Your name");
        public static string CreateRoom => T("Tạo phòng", "Create a room");
#if UNITY_STANDALONE_OSX
        public static string FirewallNote => T("Lần đầu tạo phòng, máy Mac có thể hỏi quyền nhận kết nối và tìm thiết bị trong mạng. Hãy chọn Cho phép để bạn bè vào được.",
            "The first time, your Mac may ask about incoming connections and devices on your network. Allow both so your friends can get in.");
#else
        public static string FirewallNote => T("Lần đầu tạo phòng, Windows có thể hỏi quyền tường lửa. Hãy chọn Cho phép ở mạng riêng để bạn bè vào được.",
            "The first time, Windows may ask about the firewall. Allow access on private networks so your friends can get in.");
#endif
        public static string JoinByAddress => T("Vào bằng địa chỉ", "Join by address");
        public static string AddressExample => T("Ví dụ 192.168.1.20", "e.g. 192.168.1.20");
        public static string Join => T("Vào", "Join");
        public static string RoomsHere => T("Phòng trong mạng nội bộ", "Rooms on your network");
        public static string Searching => T("Đang tìm…", "Searching…");
        public static string HowToJoin => T("Bấm đúp vào phòng để vào", "Double-click a room to join");
        public static string NoRooms => T("Chưa thấy phòng nào.", "No rooms yet.");
        public static string NoRoomsNote => T("Hai máy phải chung Wi-Fi hoặc mạng dây. Bạn ở mạng khác thì nhập địa chỉ ở bên trái.",
            "Both PCs have to be on the same Wi-Fi or wired network. For a friend elsewhere, use the address on the left.");
        public static string NoNetwork => T("Máy chưa nối mạng. Kiểm tra Wi-Fi hoặc dây mạng.", "You're offline. Check your Wi-Fi or network cable.");
        public static string RoomWaiting => T("Đang chờ", "Waiting");
        public static string RoomFighting => T("Đang đánh", "In a match");
        public static string RoomFull => T("Hết chỗ", "Room full");
        public static string OtherVersion => T("Khác phiên bản", "Wrong version");
        public static string BadAddress => T("Địa chỉ chưa đúng. Ví dụ: 192.168.1.20", "That's not an address. Example: 192.168.1.20");
        public static string CannotCreateTitle => T("Không tạo được phòng", "Couldn't create the room");
        public static string CannotCreate => T("Không tạo được phòng. Có thể một phòng khác đang mở trên máy này.", "Couldn't create the room. Another one may be open on this PC.");
        public static string Close => T("Đóng", "Close");
        public static string TryAgain => T("Thử lại", "Try again");
        public static string RoomFullNote => T("Phòng không còn nhân vật trống.", "Every survivor in this room is taken.");
        public static string OtherVersionNote => T("Bạn và chủ phòng đang dùng hai bản game khác nhau. Hãy cập nhật cho giống nhau.", "You and the host have different versions of the game. Update both to the latest one.");
        public static string OtherConfig => T("Khác cấu hình", "Different game data");
        public static string OtherConfigNote => T("Dữ liệu trận trên hai máy không giống nhau. Cả hai hãy dùng cùng một bản cài đặt gốc.", "The match data on your two PCs doesn't match. Both of you should use the same clean install.");
        public static string MatchOver => T("Trận đã kết thúc", "The match is over");
        public static string MatchOverNote => T("Chờ chủ phòng về phòng chờ rồi vào lại.", "Wait until the host is back in the lobby, then join again.");
        public static string CannotConnect => T("Không kết nối được", "Couldn't connect");
        public static string CannotConnectNote => T("Kiểm tra lại địa chỉ. Chủ phòng cần mở phòng và cho phép game qua tường lửa.",
            "Check the address. The host has to open a room and let the game through the firewall.");
        public static string RoomClosed => T("Chủ phòng đã đóng phòng", "The host closed the room");
        public static string OtherNetworkNote(int port) => T("Khác mạng: hai máy cần chung một mạng ảo (VPN), hoặc chủ phòng mở cổng UDP " + port + " trên bộ định tuyến rồi gửi địa chỉ Internet cho bạn.",
            "Different networks: share a virtual one (VPN), or have the host forward UDP port " + port + " on the router and send you the public address.");
        public static string RoomName(string host) => T("Phòng của " + Called(host), Called(host) + "'s room");
        public static string PeopleCount(int people) => people + "/6";
        public static string Entering(string room) => T("Đang vào ", "Joining ") + room + "…";

        public static string RoomHost => T("Chủ phòng", "Host");
        public static string Ready => T("Sẵn sàng", "Ready");
        public static string NotReady => T("Bỏ sẵn sàng", "Not ready");
        public static string IsReady => T("Sẵn sàng", "Ready");
        public static string NotReadyYet => T("Chưa xong", "Not ready");
        public static string Start => T("Bắt đầu", "Start");
        public static string LeaveRoom => T("Rời phòng", "Leave room");
        public static string AddressToSend => T("Địa chỉ để gửi bạn", "Address for your friends");
        public static string CopyAddress => T("Chép địa chỉ", "Copy address");
        public static string Copied => T("Đã chép", "Copied");
        public static string SameNetworkOnly => T("Dùng được khi bạn bè ở cùng mạng.", "Works for friends on the same network.");
        public static string BotsFill => T("Chỗ trống sẽ do BOT chơi.", "BOTs fill the empty spots.");
        public static string WaitMore => T("Chờ thêm", "Wait");
        public static string WaitingForStart => T("Đang chờ chủ phòng bắt đầu…", "Waiting for the host to start…");
        public static string CloseRoomAsk => T("Đóng phòng?", "Close the room?");
        public static string CloseRoomNote => T("Mọi người sẽ bị đưa ra ngoài.", "Everyone will be sent out.");
        public static string CloseRoom => T("Đóng phòng", "Close room");
        public static string WaitingForHost => T("Đang chờ chủ phòng…", "Waiting for the host…");
        public static string EnteringMatch => T("Đang vào trận…", "Joining the match…");
        public static string EnteringMatchNote => T("Bạn sẽ thay một BOT, dùng máu, súng và đạn của nó.", "You'll take over from a BOT, with its health, guns and ammo.");
        public static string BackToLobby => T("Về phòng chờ", "Back to the lobby");
        public static string StartAnyway(int people) => T("Còn " + people + " người chưa sẵn sàng. Bắt đầu luôn?", Many(people, "player isn't", "players aren't") + " ready. Start anyway?");
        public static string Entered(string name) => Called(name) + T(" đã vào phòng", " joined the room");
        public static string LeftRoom(string name) => Called(name) + T(" đã rời phòng", " left the room");
        public static string YouControl(int id) => T("Bạn điều khiển ", "You're playing ") + Character(id);

        public static string LineWeak => T("Mạng yếu", "Weak connection");
        public static string LineBad => T("Mạng rất yếu", "Bad connection");
        public static string LineLost => T("Mất kết nối", "Connection lost");
        public static string LineLostNote => T("BOT đang giữ nhân vật của bạn.", "A BOT is filling in for you.");
        public static string Rejoin => T("Vào lại", "Rejoin");
        public static string HostLeft => T("Chủ phòng đã rời", "The host has left");
        public static string HostLeftNote => T("Trận kết thúc, không có kết quả.", "The match is over, without results.");
        public static string Reconnecting(int seconds) => T("Đang nối lại… ", "Reconnecting… ") + seconds;
        public static string News(RoomNews news)
        {
            string name = Called(news.Name);
            switch (news.Kind)
            {
                case RoomNewsKind.WentIdle: return WentIdle(name);
                case RoomNewsKind.Returned: return Returned(name);
                case RoomNewsKind.Joined: return name + T(" đã vào, thay ", " is in, playing ") + Character(news.Seat);
                case RoomNewsKind.Left: return name + T(" đã rời, BOT thay", " left, a BOT fills in");
                case RoomNewsKind.LostLine: return name + T(" mất kết nối, BOT đang giữ", " lost connection, a BOT fills in");
                case RoomNewsKind.Moved: return NowIs(name, news.Seat);
                case RoomNewsKind.Difficulty: return HostChose(news.Difficulty);
                default: return name + T(" đã nối lại", " reconnected");
            }
        }

        public const string SharedMenu = "MENU";
        public static string MatchGoesOn => T("Trận vẫn đang chạy. Nhân vật của bạn đang đứng yên.", "The match goes on. You're standing still.");
        public static string LeaveMatch => T("Rời trận", "Leave match");
        public static string LeaveMatchAsk => T("Rời trận này?", "Leave this match?");
        public static string LeaveMatchNote => T("BOT sẽ thay bạn. Bạn vào lại được khi trận còn chạy.", "A BOT will fill in. You can rejoin while the match is on.");
        public static string EndMatchAsk => T("Kết thúc trận?", "End the match?");
        public static string EndMatchNote => T("Trận sẽ dừng cho tất cả mọi người.", "It will be over for everyone.");
        public static string EndMatch => T("Kết thúc trận", "End match");

        // Pause
        public static string Paused => T("TẠM DỪNG", "PAUSED");
        public static string Resume => T("Tiếp tục", "Resume");
        public static string Abandon => T("Bỏ trận", "Quit match");
        public static string AbandonAsk => T("Bỏ trận này?", "Quit this match?");
        public static string AbandonNote => T("Trận sẽ kết thúc và không có kết quả.", "The match will end without results.");
        public static string Stay => T("Ở lại", "Go back");

        // Results
        public static string Won => T("ĐÃ THOÁT!", "YOU MADE IT!");
        public static string TeamDown => T("CẢ ĐỘI ĐÃ NGÃ XUỐNG", "NOBODY LEFT STANDING");
        public static string ZoneEmpty => T("XE ĐÃ ĐI MÀ KHÔNG CÓ AI", "THE BUS LEFT EMPTY");
        public static string ColName => T("Tên", "Name");
        public static string ColKills => T("Zombie hạ", "Kills");
        public static string ColDowns => T("Lần gục", "Downs");
        public static string ColRevives => T("Lần cứu", "Revives");
        public static string ColOutcome => T("Kết cục", "Fate");
        public static string You => T(" (bạn)", " (you)");
        public static string PlayAgain => T("Chơi lại", "Play again");
        public static string ToMenu => T("Về menu", "Main menu");
        public static string EscapedCount(int count) => count + T("/6 người lên xe", "/6 made the bus");
        public static string TotalKills(int count) => T("Zombie đã hạ: ", "Zombies killed: ") + count;
        public static string MatchTime(int seconds) => T("Thời gian ", "Time ") + Clock(seconds);
        public static string MatchSeed(ulong seed) => T("Mã trận ", "Match code ") + seed;
        public static string Outcome(SurvivorOutcome outcome) =>
            outcome == SurvivorOutcome.Escaped ? T("Thoát", "Escaped") : outcome == SurvivorOutcome.LeftBehind ? T("Bị bỏ lại", "Stranded") : T("Đã chết", "Dead");
    }
}
