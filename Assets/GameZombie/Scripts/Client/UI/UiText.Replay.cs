using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>Kinds of night, the run of the day, the collection and the picture of a trip (roguelite-run/04-ui-spec.md section 7).</summary>
    internal static partial class UiText
    {
        // How hard the night is
        public static string PickNight => T("ĐÊM NAY ĐI KIỂU NÀO?", "WHAT KIND OF NIGHT?");
        public static string Difficulty => T("Mức khó", "Difficulty");
        public static string HardLocked => T("Thắng một chuyến Đêm Thường để mở.", "Win a run on Regular Night to unlock.");
        public static string CardsOfHost => T("Dùng bộ thẻ của chủ phòng", "Using the host's cards");
        public static string GoodForFirst => T("Hợp cho lần đầu.", "Good for your first time.");
        private static readonly Words NightWords = new Words(("Dạo Đêm", "Night Stroll"), ("Đêm Thường", "Regular Night"), ("Thức Trắng", "All-Nighter"));
        /// <summary>By difficulty.</summary>
        public static string[] Nights => NightWords.Now;
        public static string NightIs(int difficulty) => Difficulty + ": " + Nights[difficulty];
        /// <summary>For whoever comes into a run that is on.</summary>
        public static string NightOfHost(int difficulty) => NightIs(difficulty) + " · " + CardsOfHost;
        public static string HostChose(int difficulty) => T("Chủ phòng chọn ", "The host picked ") + Nights[difficulty];

        /// <summary>What is different on such a night.</summary>
        public static string NightNote(int difficulty, RunConfig config)
        {
            DifficultyNumbers night = config.difficulties[difficulty];
            float ammo = night.safeAmmoShare > 0f ? night.safeAmmoShare : config.safeAmmoShare;
            switch (difficulty)
            {
                case RunVariant.Easy:
                    return T("Bầy thưa hơn " + Percent(1f - night.hordeScale) + ", đòn lớn báo trước lâu hơn, phòng an toàn cho " + (ammo >= 1f ? "đầy đạn" : "đạn tới " + Percent(ammo)) + ".",
                        Percent(1f - night.hordeScale) + " smaller hordes, more time to dodge big hits, " + (ammo >= 1f ? "full ammo in safe rooms" : "safe rooms refill ammo to " + Percent(ammo)) + ".");
                case RunVariant.Hard:
                    return T("Bầy đông hơn " + Percent(night.hordeScale - 1f) + ", nhiều zombie đặc biệt hơn, phòng an toàn chỉ cho đạn tới " + Percent(ammo) + ".",
                        Percent(night.hordeScale - 1f) + " bigger hordes, more special zombies, safe rooms refill ammo only to " + Percent(ammo) + ".");
                default: return T("Đúng nhịp của trò chơi. Phòng an toàn cho đạn tới " + Percent(ammo) + ".", "The way it's meant to be played. Safe rooms refill ammo to " + Percent(ammo) + ".");
            }
        }

        // The run of the day
        public static string Daily => T("Chuyến Hôm Nay", "Daily Run");
        public static string DailyPlate => T("CHUYẾN HÔM NAY", "DAILY RUN");
        public static string DailyWaiting => T("Đang đi dở", "In progress");
        public static string DailyShared => T("Mỗi ngày một chuyến, ai cũng như nhau.", "One run a day, the same for everyone.");
        public static string DailyFresh => T("Bạn có một lượt tính điểm. Bấm đi là dùng lượt này, kể cả khi thoát giữa chừng.", "You get one try that counts. Starting uses it up, even if you quit halfway.");
        public static string DailyGo => T("Đi chuyến hôm nay", "Start today's run");
        public static string DailyGoOn => T("Chơi tiếp", "Continue");
        public static string DailyGiveUp => T("Bỏ, sang hôm nay", "Drop it, play today's");
        public static string DailyAgain => T("Tập lại chuyến này", "Practice this run");
        public static string DailyPractice => T("Tập bao nhiêu lần cũng được, không vào bảng.", "Practice as often as you like. It won't be scored.");
        public static string Practice => T("Tập", "Practice");
        public static string PracticePlate => T("TẬP", "PRACTICE");
        public static string Scores => T("Bảng điểm trên máy này", "Scores on this PC");
        public static string NoScores => T("Chưa có điểm nào. Chuyến đầu tiên sẽ nằm ở đây.", "No scores yet. Your first run will go here.");
        public static string ScoresFailed => T("Không lưu được điểm vào máy. Điểm chỉ còn tới khi tắt trò chơi.", "Couldn't save the score to this PC. It lasts only until you quit the game.");
        public static string ColDay => T("Ngày", "Day");
        public static string ColScore => T("Điểm", "Score");
        public static string ColStages => T("Đã qua", "Stages");
        public static string ColResult => T("Kết quả", "Result");
        public static string ColTime => T("Thời gian", "Time");
        public static string ColDownsShort => T("Gục", "KO");
        public static string ScoreToday => T("(hôm nay)", "(today)");
        public static string ScoreBest => T("Cao nhất", "Best");
        public static string ScoreOpen => T("Đang đi", "Ongoing");
        public static string ScoreWon => T("Tới bến", "Made it");
        public static string ScoreLost => T("Thua", "Lost");
        public static string ScoreLeft => T("Bỏ dở", "Gave up");
        public static string LeaveDailyNote => T("Điểm chốt ở mức đang có. Hôm nay chỉ còn chơi tập.", "Your score stays where it is. Today only practice is left.");
        public static string LeavePracticeNote => T("Lượt tập không được lưu.", "Practice runs aren't saved.");
        private static readonly Words Weekdays = new Words(("Chủ nhật", "Sunday"), ("Thứ hai", "Monday"), ("Thứ ba", "Tuesday"), ("Thứ tư", "Wednesday"), ("Thứ năm", "Thursday"),
            ("Thứ sáu", "Friday"), ("Thứ bảy", "Saturday"));
        /// <summary>English writes the month as a word, because 5/6 is a different day in London and in New York.</summary>
        private static readonly string[] Months = { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };

        public static string Points(int score) => Thousands(score) + T(" điểm", " pts");
        /// <param name="day">As in <see cref="DailyRun.DayOf"/>.</param>
        public static string LongDay(int day) => DailyRun.TryDate(day, out DateTime date) ? Weekdays.Now[(int)date.DayOfWeek] + ", " + ShortDay(day) : ShortDay(day);
        public static string ShortDay(int day)
        {
            int month = day / 100 % 100;
            return English && month >= 1 && month <= Months.Length ? day % 100 + " " + Months[month - 1] : day % 100 + "/" + month;
        }
        /// <summary>With the year when it is not the one of today.</summary>
        public static string ShortDay(int day, int today) => day / 10000 == today / 10000 ? ShortDay(day) : WithYear(ShortDay(day), day);
        /// <summary>For a picture that is still looked at in years.</summary>
        public static string FullDay(int day) => WithYear(LongDay(day), day);
        private static string WithYear(string text, int day) => text + T("/", " ") + day / 10000;

        private static string HoursAndMinutes(TimeSpan left)
        {
            // Nobody has zero minutes left.
            int minutes = (int)Math.Ceiling(left.TotalMinutes);
            return minutes / 60 + Nb + T("giờ ", "h ") + minutes % 60 + Nb + T("phút", "min");
        }

        /// <summary>On the sheet in the menu.</summary>
        public static string DailySheet(DailyRuns daily) =>
            daily.State == DailyState.Waiting ? DailyWaiting : daily.State == DailyState.Done ? T("Đã đi · ", "Done · ") + Points(daily.OfToday.score)
                : T("Chưa đi · còn " + HoursAndMinutes(daily.LeftToday), "Not played yet · " + HoursAndMinutes(daily.LeftToday) + " left");
        public static string DailyRules(MatchConfig config)
        {
            int cards = config.Cards.cards.Count(card => card.enabled);
            return T("Một mình cùng 5 BOT · ", "Solo with 5 BOTs · ") + Nights[DailyRun.Variant.Difficulty] + T(" · đủ " + cards + " thẻ", " · all " + cards + " cards");
        }
        public static string DailyNext(TimeSpan left) => T("Chuyến mới sau ", "Next run in ") + HoursAndMinutes(left);
        /// <param name="stage">The one it goes on with, 0 for the first.</param>
        public static string DailyWaits(DailyRow row, int stage, int stages, int today) => row.day == today
            ? T("Bạn đang ở chặng ", "You're on stage ") + (stage + 1) + "/" + stages + "."
            : T("Chuyến ngày " + ShortDay(row.day) + " đang dở, chặng ", "Your run of " + ShortDay(row.day) + " is unfinished, stage ") + (stage + 1) + "/" + stages + ".";
        public static string DailyDone(DailyRow row, int stages) =>
            T("Điểm của bạn: " + Thousands(row.score) + " · Qua " + row.stages + "/" + stages + " chặng", "Your score: " + Thousands(row.score) + " · " + row.stages + "/" + stages + " stages cleared");
        public static string DailyGiveUpAsk(DailyRow row) => T("Bỏ chuyến ngày ", "Drop the run of ") + ShortDay(row.day) + "?";
        public static string DailyGiveUpNote(DailyRow row) =>
            T("Điểm chốt ở " + Points(row.score) + ", không đi tiếp được nữa. Lượt của hôm nay vẫn còn.", "Its score stays at " + Points(row.score) + " and you can't go on with it. You still have today's try.");
        public static string DailyLost(DailyRow row) =>
            T("Không mở lại được chuyến dở. Đã chốt ở " + Points(row.score) + ".", "Your unfinished run couldn't be opened again. Its score stays at " + Points(row.score) + ".");
        public static string DailyResult(DailyRow row) => !row.closed ? ScoreOpen : row.won ? ScoreWon : row.left ? ScoreLeft : ScoreLost;

        /// <summary>What there are points for, in the order of <see cref="ScoreParts"/>.</summary>
        public static string Scoring =>
            T("Qua một chặng +", "Stage cleared +") + Thousands(RunScore.PerStage) + T(" · mỗi người lên xe +", " · each survivor on the bus +") + Thousands(RunScore.PerEscaped) +
            T(" · mỗi zombie đặc biệt hạ đúng cách +", " · each special zombie countered +") + RunScore.PerCountered +
            T(" · mỗi giây sớm hơn ", " · each second under ") + (int)(RunScore.ParSeconds / 60.0) + Nb + T("phút +", "min +") + RunScore.PerSecond + T(" · mỗi lần gục −", " · each down −") + RunScore.PerDown;

        /// <summary>How the points of a run come together. Every part is there, also when it is nothing.</summary>
        public static string ScoreParts(in RunScore score, bool practice) =>
            T("Chặng +", "Stages +") + Thousands(score.Stages) + T(" · Lên xe +", " · On the bus +") + Thousands(score.Escaped) + T(" · Hạ đúng cách +", " · Countered +") + Thousands(score.Countered) +
            T(" · Giây dư +", " · Time left +") + Thousands(score.Seconds) + T(" · Gục −", " · Downs −") + Thousands(score.Downs) + " = " + Points(score.Total) + (practice ? " (" + Practice + ")" : "");

        // The collection
        public static string Collection => T("Bộ thẻ", "Collection");
        public static string CollectionPlate => T("BỘ THẺ", "COLLECTION");
        public static string PersonalCards => T("Thẻ cá nhân", "Personal cards");
        public static string CardsOfTeam => T("Thẻ đội", "Team cards");
        public static string NewStamp => T("MỚI", "NEW");
        public static string CardOpen => T("Đã mở.", "Unlocked.");
        public static string CardNew => T("Vừa mở. Có từ chuyến sau.", "Just unlocked. In the deck from your next run.");
        public static string ChallengeNote => T("Cộng dồn qua mọi lượt, kể cả trận nhanh và chơi cùng bạn. BOT không tính.", "Counts across everything you play, Quick Match and co-op included. BOTs don't count.");
        public static string ProfileBroken => T("Không đọc được hồ sơ cũ. Đã giữ lại bản hỏng và tạo hồ sơ mới.", "Couldn't read your old profile. The broken file was kept and a new one made.");
        public static string CardsOpen(int open, int all) => T("Đã mở " + open + "/" + all, open + "/" + all + " unlocked");

        /// <summary>What has to be done for a card.</summary>
        public static string Challenge(CardUnlock unlock, CardConfig config)
        {
            int count = unlock.count;
            switch (unlock.challenge)
            {
                case ChallengeKind.Helmets:
                    return T("Bấm " + KeyInText(KeyAction.Shove) + " đẩy rơi " + count + Nb + "cái mũ của zombie " + Special(SpecialKind.Helmet) + ".", "Press " + KeyInText(KeyAction.Shove) + " to knock off " + Many(count, "helmet", "helmets") + " (" + Special(SpecialKind.Helmet) + ").");
                case ChallengeKind.Speakers:
                    return T("Bắn vỡ " + count + Nb + "cục loa của zombie " + Special(SpecialKind.Speaker) + ".", "Shoot out " + Many(count, "speaker", "speakers") + " (" + Special(SpecialKind.Speaker) + ").");
                case ChallengeKind.Revives:
                case ChallengeKind.HurtKills:
                case ChallengeKind.DownedKills:
                case ChallengeKind.WatchSeconds: return LateChallenge(unlock, config);
                case ChallengeKind.Headshots: return T("Hạ " + count + Nb + "zombie bằng phát trúng đầu.", "Drop " + Many(count, "zombie", "zombies") + " with " + (count == 1 ? "a headshot" : "headshots") + ".");
                case ChallengeKind.Gates:
                case ChallengeKind.Specials:
                case ChallengeKind.Finds:
                case ChallengeKind.Stands: return TeamChallenge(unlock);
                default: return T("Hạ " + count + Nb + "zombie ở gần hơn " + Metres(config.closeKillRange) + ".", "Drop " + Many(count, "zombie", "zombies") + " from closer than " + Metres(config.closeKillRange) + ".");
            }
        }

        /// <summary>Nobody reads that he has done more than he had to.</summary>
        public static string ChallengeCount(CardUnlock unlock, in ChallengeProgress done) => Mathf.Min(unlock.count, done.Of(unlock.challenge)) + "/" + unlock.count;

        // On the results
        public static string FromNextRun => T("Dùng được từ chuyến sau", "Yours from the next run");
        public static string Look => T("Xem", "View");
        public static string UnlockedNotSaved => T("Mở khóa rồi nhưng không lưu được vào máy.", "Unlocked, but it couldn't be saved to this PC.");
        /// <summary>One line at 720p has room for so many letters, next to the pictures and the button.</summary>
        private const int MostNamed = 3, MostLetters = 53;
        /// <param name="names">Cards and kinds of night.</param>
        public static string Unlocked(IReadOnlyList<string> names)
        {
            for (int named = Mathf.Min(MostNamed, names.Count); ; named--)
            {
                int more = names.Count - named;
                string line = T("Mở khóa: ", "Unlocked: ") + string.Join(" · ", names.Take(named)) + (more > 0 ? T(" và " + more + " món nữa", " and " + more + " more") : "");
                if (named <= 1 || line.Length <= MostLetters) return line;
            }
        }

        // The picture of a trip
        public static string TripPicture => T("Ảnh chuyến đi", "Souvenir photo");
        public static string SavePicture => T("Lưu ảnh", "Save photo");
        public static string SavingPicture => T("Đang lưu…", "Saving…");
        public static string PictureSaved => T("Đã lưu", "Saved");
        public static string OpenFolder => T("Mở thư mục", "Open folder");
        public static string PictureStays => T("Ảnh chỉ lưu trên máy này, không gửi đi đâu.", "The photo stays on this PC. It isn't sent anywhere.");
        public static string ArrivedAt => T("Tới bến lúc", "Made it at");
        public static string StoppedAt => T("Dừng lúc", "Stopped at");
        public static string PictureFailed => T("Không lưu được ảnh. Kiểm tra dung lượng và quyền ghi của thư mục trò chơi.", "Couldn't save the photo. Check free space and write access in the game folder.");
        public static string PictureSavedAs(string path) => T("Đã lưu vào ", "Saved to ") + path;
        public static string FellAt(string place) => T("NGÃ Ở ", "FELL AT ") + place.ToUpperInvariant();
        public static string TripCode(ulong seed) => T("Mã chuyến ", "Run code ") + seed;
        /// <summary>The name on the map for where a stage leads.</summary>
        public static string Place(RunStage stage, RunConfig config)
        {
            StagePlan plan = stage.Plan(config);
            return RunMapLayout.Fits(stage, config) ? Piece(RunMapLayout.PlaceOf(stage, config)) : Way(plan);
        }
        public static string StageLine(RunStage stage, int index, RunConfig config) =>
            Stage(index, config.stages.Count) + ": " + Way(RunPlanner.Stage(stage.Seed, index, stage.Choices, config));
    }
}
