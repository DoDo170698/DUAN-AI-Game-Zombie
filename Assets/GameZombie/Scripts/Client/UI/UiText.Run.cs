using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>A run through several stages (roguelite-run/04-game-design.md, section 1).</summary>
    internal static partial class UiText
    {
        public static string NewRunAsk => T("Bỏ chuyến đang dở?", "Drop your unfinished run?");
        public static string NewRunNote => T("Chỉ giữ được một chuyến. Chuyến cũ sẽ mất.", "Only one run can be kept. The old one will be lost.");
        public static string NewRun => T("Bắt đầu chuyến mới", "Start a new run");
        public static string RunBroken => T("Bản lưu chuyến trước không dùng được nữa.", "The saved run can't be used any more.");
        public static string LeaveRun => T("Về menu", "Main menu");
        public static string LeaveRunAsk => T("Dừng chuyến này?", "Stop this run?");
        public static string LeaveRunKept => T("Bạn chơi tiếp được từ đầu chặng này.", "You can continue from the start of this stage.");
        public static string LeaveRunLost => T("Chuyến này chưa được lưu nên sẽ mất.", "This run isn't saved yet and will be lost.");
        public static string AlertStand => T("Còi đã hú. Giữ tới khi cửa mở!", "The siren's on. Hold until the door opens!");
        public static string AlertSafeDoor => T("Cửa phòng an toàn đã mở!", "The safe room is open!");
        public static string AlertRest => T("An toàn rồi! Cả đội được bù máu, đạn và túi cứu thương.", "Safe! The team gets health, ammo and medkits.");
        public static string GateIsOpen => T("Cổng đã mở", "The gate is open");

        public static string WaitingForTeam => T("Đang chờ đồng đội tải xong…", "Waiting for your team to load…");

        public static string Stage(int index, int count) => T("Chặng ", "Stage ") + (index + 1) + "/" + count;
        public static string ContinueRun(int difficulty, int index, int count) => T("Chơi tiếp", "Continue") + " · " + Nights[difficulty] + " · " + Stage(index, count);
        public static string RunSeed(in RunViewState run) => Stage(run.Stage, run.StageCount) + " · " + TripCode(run.Seed);
        public static string TakeBodyIn(int seconds) => T("Được chơi tiếp bằng một BOT sau " + seconds + " giây", "You can play on as a BOT in " + seconds + " s");

        // The menu
        public static string RunMode => T("Chuyến đi", "Full Run");
        public static string SingleMode => T("Trận nhanh", "Quick Match");
        public static string LobbyMode => T("Chơi gì", "Game mode");
        public static string Single => SingleMode + T(" · Bến xe, 8 phút", " · Bus Station, 8 min");
        public static string Run(int stages) => RunMode + " · " + stages + T(" chặng, 20–30 phút", " stages, 20–30 min");

        private static string Piece(RoutePiece piece)
        {
            switch (piece)
            {
                case RoutePiece.P01: return T("Hẻm Gấp", "Crooked Alley");
                case RoutePiece.P02: return T("Sân Chợ", "Market Yard");
                case RoutePiece.P03: return T("Bến Xe", "Bus Station");
                case RoutePiece.P04: return T("Xóm Trọ", "Boarding Row");
                case RoutePiece.P05: return T("Phố Quán", "Food Street");
                case RoutePiece.P06: return ParkingLot;
                case RoutePiece.P07: return KaraokeHouse;
                default: return "";
            }
        }

        public static string Mark(RouteMark mark) =>
            mark == RouteMark.Crowded ? T("Đông Người", "Crowded") : mark == RouteMark.Quiet ? T("Im Ắng", "Dead Quiet") : mark == RouteMark.Rain ? T("Mưa Lớn", "Heavy Rain") : mark == RouteMark.Jam ? Jam : mark == RouteMark.Blackout ? Blackout : T("Đường Quen", "Familiar Road");

        /// <summary>Where a road leads and what kind it is.</summary>
        public static string Road(in StagePlan plan) =>
            Mark(plan.Mark) + ": " + Way(plan);

        public static string Way(in StagePlan plan) => Piece(plan.First) + (plan.Second == RoutePiece.None ? "" : " → " + Piece(plan.Second));

        /// <summary>What a road asks for.</summary>
        public static string RoadRisk(RouteMark mark, RunConfig config)
        {
            switch (mark)
            {
                case RouteMark.Crowded: return T("Bầy lớn đông hơn " + Percent(config.crowdedHordeScale - 1f), Percent(config.crowdedHordeScale - 1f) + " bigger hordes");
                case RouteMark.Quiet:
                    return T("Bầy lớn ít hơn " + Percent(1f - config.quietHordeScale) + ", nhưng hay có " + Special(SpecialKind.Guard) + " và tiếng ồn vang xa hơn " + Percent(config.quietNoiseScale - 1f),
                        Percent(1f - config.quietHordeScale) + " smaller hordes, but expect the " + Special(SpecialKind.Guard) + ", and noise carries " + Percent(config.quietNoiseScale - 1f) + " farther");
                case RouteMark.Rain: return T("Khó nghe thấy zombie đang tới gần", "Hard to hear zombies coming");
                case RouteMark.Jam: return JamRisk;
                case RouteMark.Blackout: return BlackoutRisk(config);
                default: return T("Không có gì lạ", "Nothing unusual");
            }
        }

        /// <summary>What a road gives.</summary>
        public static string RoadGain(RouteMark mark, RunConfig config)
        {
            switch (mark)
            {
                case RouteMark.Crowded: return T("Thêm " + config.crowdedRerolls + Nb + "lần đổi thẻ", Many(config.crowdedRerolls, "extra redraw", "extra redraws"));
                case RouteMark.Quiet: return T("Thêm " + config.quietMedkits + Nb + "túi cứu thương", Many(config.quietMedkits, "extra medkit", "extra medkits"));
                case RouteMark.Rain: return T("Mọi tiếng động chỉ vang xa " + Percent(config.rainNoiseScale) + " bình thường", "Noise carries only " + Percent(config.rainNoiseScale) + " as far");
                case RouteMark.Jam: return JamGain(config.jamAmmoBoxes);
                case RouteMark.Blackout: return BlackoutGain;
                default: return T("Thêm " + config.familiarAmmoBoxes + Nb + "hộp đạn", Many(config.familiarAmmoBoxes, "extra ammo box", "extra ammo boxes"));
            }
        }

        public static string RoadVotes(int others, bool own) =>
            !own ? T(others + " người chọn", Many(others, "vote", "votes")) : others == 0 ? T("Bạn đã chọn", "Your pick") : T("Bạn và " + others + " người chọn", "You and " + Many(others, "other", "others"));

        private static string RunObjective(Goal goal, string boardKey)
        {
            switch (goal)
            {
                case Goal.GateGo: return T("Tìm cổng sang khu kế tiếp", "Find the gate to the next area");
                case Goal.GateOpen: return T("Mở cổng", "Open the gate");
                case Goal.GateWait: return T("Chờ cổng mở", "Wait for the gate to open");
                case Goal.Breaker: return T("Tới cầu dao và bật điện", "Get to the breaker and throw it");
                case Goal.Stand: return T("Giữ tới khi cửa phòng an toàn mở", "Hold until the safe room opens");
                case Goal.EnterRoom: return T("Vào phòng an toàn!", "Get into the safe room!");
                case Goal.WaitForTeam: return T("Chờ đồng đội vào phòng", "Wait for your team to get in");
                case Goal.ShutDoor: return T("Đóng cửa phòng an toàn", "Close the safe room door");
                case Goal.PickRoad: return T("Chọn đường đi tiếp trên quầy", "Pick the next road at the counter");
                case Goal.PickCards: return boardKey + T(": chọn thẻ của bạn", ": pick your card");
                case Goal.PickTeamCard: return boardKey + T(": bầu thẻ của đội", ": vote on the team card");
                case Goal.WaitForCards: return T("Chờ cả đội chọn thẻ", "Wait for the team to pick");
                default: return "";
            }
        }

        public static string AlertStandLeftBehind => T("Bầy bị bỏ lại kéo tới trước. Giữ tới khi cửa mở!", "First, the horde you skipped. Hold until the door opens!");

        /// <summary>Whoever calls a stand before the way is clear is told what it costs.</summary>
        private static string LongerStand(IMatchView view)
        {
            float longer = LeftBehind.Seconds(LeftBehind.Waves(view), view.Config.Director);
            if (longer <= 0f) return "";
            string clock = Clock(Mathf.CeilToInt(longer));
            return T(", thủ thêm " + clock + " vì bầy bị bỏ lại", ", " + clock + " longer for the horde you skipped");
        }

        public static string DoorOpensIn(int seconds) => T("Cửa mở sau ", "Door opens in ") + Clock(seconds);
        public static string StillOutside(int count) => T("Còn " + count + " người ở ngoài", count + " still outside");
        public static string RoadClosesIn(int seconds) => T("Chốt đường sau " + seconds + " giây", "Road is set in " + seconds + " s");
        public static string TeamCardClosesIn(int seconds) => T("Chốt thẻ đội sau " + seconds + " giây", "Team card is set in " + seconds + " s");
        public static string GoesOnIn(int seconds) => T("Đi tiếp sau ", "Moving on in ") + Clock(seconds);
        public static string NoticeRoad(in StagePlan plan) => T("Đi đường ", "") + Road(plan);
        public static string NoticeReturned(int id, CardId lost) =>
            Name(id) + T(" đã trở lại", " is back") + (lost == CardId.None ? "" : T(", mất thẻ ", " but lost ") + Card(lost));
    }
}
