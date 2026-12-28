using GameZombie.Sim;

namespace GameZombie.Client
{
    /// <summary>
    /// The sounds that are worth a caption, under the names they have in AudioCue: a sound gets its caption by its name. One that is
    /// here and not there does no harm.
    /// </summary>
    internal enum HeardSound : byte
    {
        None,
        // A blow that is coming.
        MannequinWindup, GuardWhistle, ShowmanWaveWindup, CableCharge, CableDying, PorterWindup,
        // Something that has happened.
        KeoKeoScreech, KeoKeoSpeakerDie, HelmetDrop, MannequinCrack, GuardWhistleCut, ShowmanWave, ShowmanShort, ShowmanSpeakerBreak, ShowmanDeath, HordeHowl,
        CableShock, CableBurst, PorterSweep, BasketBreak, Explosion, FirecrackerLoop,
        // Somebody who is about.
        HelmetBreath, KeoKeoMusic, MannequinStep, GuardStep, ShowmanStep, CableHum, PorterStep
    }

    /// <summary>What people have to do with one another: the wheel of words, the addresses in a room, the moments of a run, and help for those who need more time or do not hear well.</summary>
    internal static partial class UiText
    {
        // The wheel of words ----------------------------------------------------------------------
        /// <summary>On a plate of the wheel.</summary>
        public static string Word(QuickWord word)
        {
            switch (word)
            {
                case QuickWord.Go: return T("Đi thôi", "Let's go");
                case QuickWord.Wait: return T("Đợi đã", "Wait");
                case QuickWord.Follow: return T("Theo tôi", "Follow me");
                case QuickWord.Careful: return T("Cẩn thận", "Careful");
                case QuickWord.Medkit: return T("Cần băng gạc", "Need a medkit");
                case QuickWord.Thanks: return T("Cảm ơn", "Thanks");
                case QuickWord.Sorry: return T("Xin lỗi", "Sorry");
                case QuickWord.Quiet: return T("Im nào", "Quiet");
                default: return "";
            }
        }

        /// <summary>For a word nobody has recorded yet.</summary>
        public static string WordSaid(QuickWord word) => Word(word) is string said && said.Length > 0 ? said + "!" : "";

        /// <summary>In the middle of the wheel, before anything is chosen.</summary>
        public static string WordsPoint => ForPad ? T("Đẩy cần phải để chọn", "Push the right stick") : T("Đưa chuột để chọn", "Move the mouse");
        /// <summary>The same with a word chosen.</summary>
        public static string WordsLetGo => T("Thả ", "Let go of ") + KeyInText(KeyAction.Words) + T(" để nói", " to say it");
        public static string WordsRest => T("Chờ một chút", "Wait a moment");

        // Addresses -------------------------------------------------------------------------------
        /// <summary>The machine of the host speaks to every other one directly. The others know nothing of each other.</summary>
        public static string AddressNote => T("Chủ phòng và người vào phòng thấy được địa chỉ IP của nhau.", "The host and whoever joins can see each other's IP address.");

        // Help for those who need more time or do not hear well ------------------------------------
        public static string LongWarnings => T("Báo trước lâu hơn", "Longer warnings");
        public static string LongWarningsNote => T("Zombie đặc biệt và trùm lấy đà lâu thêm một nửa. Không trừ điểm. Có từ chặng sau; trong phòng thì theo chủ phòng.",
            "Special zombies and the boss wind up half as long again. Costs no points. From the next stage on; in a room, the host decides.");
        /// <summary>In the lobby, for everybody.</summary>
        public static string LongWarningsOn => T("Báo trước lâu hơn: chủ phòng đang bật.", "Longer warnings: turned on by the host.");
        public static string SoundCaptions => T("Chú thích tiếng động", "Sound captions");
        public static string SoundCaptionsNote => T("Tiếng của zombie đặc biệt và trùm thành chữ, có mũi tên chỉ hướng.", "The sounds of special zombies and the boss in words, with an arrow to where they are.");

        /// <summary>Short: there is an arrow beside it, and somebody is shooting.</summary>
        public static string Heard(HeardSound sound)
        {
            switch (sound)
            {
                case HeardSound.MannequinWindup: return Special(SpecialKind.Mannequin) + T(" vung tay", " raises its arm");
                case HeardSound.GuardWhistle: return Special(SpecialKind.Guard) + T(" thổi còi", " blows his whistle");
                case HeardSound.ShowmanWaveWindup: return T("Loa Bầu Sô hú lên", "Bầu Sô's speakers wind up");
                case HeardSound.CableCharge: return T("Câu Điện nạp điện", "Live Wire charges up");
                case HeardSound.CableDying: return T("Câu Điện sắp nổ điện", "Live Wire is about to burst");
                case HeardSound.PorterWindup: return T("Gánh gồng lên", "Shoulder Pole winds up");
                case HeardSound.KeoKeoScreech: return T("Loa rít chói tai", "A speaker screeches");
                case HeardSound.KeoKeoSpeakerDie: return T("Loa tắt lịm", "A speaker dies");
                case HeardSound.HelmetDrop: return T("Mũ bảo hiểm rơi", "A helmet hits the ground");
                case HeardSound.MannequinCrack: return T("Vỏ nhựa nứt", "Plastic cracks");
                case HeardSound.GuardWhistleCut: return T("Tiếng còi tắt ngang", "The whistle is cut short");
                case HeardSound.ShowmanWave: return T("Bầu Sô dậm sóng", "Bầu Sô stomps");
                case HeardSound.ShowmanShort: return T("Loa Bầu Sô chập điện", "Bầu Sô's speakers short out");
                case HeardSound.ShowmanSpeakerBreak: return T("Loa Bầu Sô vỡ", "Bầu Sô's speaker breaks");
                case HeardSound.ShowmanDeath: return T("Bầu Sô đổ gục", "Bầu Sô falls");
                case HeardSound.HordeHowl: return T("Cả bầy gào lên", "The horde howls");
                case HeardSound.CableShock: return T("Điện giật", "An electric shock");
                case HeardSound.CableBurst: return T("Điện nổ tung", "An electric burst");
                case HeardSound.PorterSweep: return T("Đòn gánh quét qua", "The pole sweeps round");
                case HeardSound.BasketBreak: return T("Thúng vỡ", "A basket breaks");
                case HeardSound.Explosion: return T("Tiếng nổ lớn", "An explosion");
                case HeardSound.FirecrackerLoop: return T("Pháo nổ lách tách", "Firecrackers crackle");
                case HeardSound.HelmetBreath: return Special(SpecialKind.Helmet) + T(" thở phì phò", " breathes");
                case HeardSound.KeoKeoMusic: return T("Nhạc của ", "The tune of ") + Special(SpecialKind.Speaker);
                case HeardSound.MannequinStep: return Special(SpecialKind.Mannequin) + T(" bước lách cách", " clatters");
                case HeardSound.GuardStep: return T("Dép và chìa khóa của ", "Sandals and keys of the ") + Special(SpecialKind.Guard);
                case HeardSound.ShowmanStep: return T("Bầu Sô kéo xe loa", "Bầu Sô drags his cart");
                case HeardSound.CableHum: return T("Câu Điện kêu rè rè", "Live Wire hums");
                case HeardSound.PorterStep: return T("Gánh kẽo kẹt", "Shoulder Pole creaks");
                default: return "";
            }
        }

        // Moments ---------------------------------------------------------------------------------
        public static string WholeTeam => T("Cả đội", "The team");
        /// <summary>On the screen of the player, who is "you" there.</summary>
        public static string MomentLine(Moment moment, int you) => MomentLine(moment, moment.Who < 0 ? WholeTeam : moment.Who == you ? T("Bạn", "You") : Name(moment.Who),
            moment.Whom < 0 ? "" : moment.Whom == you ? T("bạn", "you") : Name(moment.Whom));

        /// <param name="who">The name of whoever did it, for a picture that others will see.</param>
        /// <param name="whom">The one it happened to.</param>
        public static string MomentLine(Moment moment, string who, string whom)
        {
            int count = moment.Count;
            string zombies = Many(count, "zombie", "zombies"), seconds = moment.Seconds + Nb;
            switch (moment.Kind)
            {
                case MomentKind.BossDown: return who + T(" hạ Bầu Sô", " brought down Bầu Sô");
                case MomentKind.Revives: return who + T(" cứu " + count + " người trong " + seconds + "giây", " revived " + Many(count, "teammate", "teammates") + " in " + seconds + "s");
                case MomentKind.HordeFrozen:
                    return who + T(" bắn vỡ loa " + Special(SpecialKind.Speaker) + ", " + count + " con khựng lại", " broke " + Special(SpecialKind.Speaker) + "'s speaker and froze " + zombies);
                case MomentKind.KillsWhileDown: return who + T(" gục vẫn hạ " + count + " con", " killed " + zombies + " while down");
                case MomentKind.DrawnOff: return who + T(" gọi " + count + " con rời khỏi " + whom + " đang gục", " drew " + zombies + " away from " + whom + " on the ground");
                case MomentKind.LastThroughDoor:
                    return who + T(" vào phòng an toàn sau cùng, " + seconds + "giây trước khi cửa đóng", " got into the safe room last, " + seconds + "s before the door shut");
                case MomentKind.LastOnBus: return who + T(" lên xe sau cùng, " + seconds + "giây trước khi xe chạy", " got on the bus last, " + seconds + "s before it left");
                case MomentKind.Swept: return T("Gánh quét ngã " + count + " người một lượt", "The Shoulder Pole swept " + Many(count, "person", "people") + " off their feet at once");
                default: return "";
            }
        }
    }
}
