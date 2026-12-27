REPLAY SẴN SÀNG GỘP

Lớp "lý do quay lại" của bản 5.1: ba mức đêm, Chuyến Hôm Nay, mở khóa 4 lá, ảnh chuyến. Xưởng `.tmp/ws/replay`, gốc để gộp ba chiều `.tmp/ws/replay-base` (chụp từ `run` lúc 00:44, đừng sửa). Đường dẫn dưới `Assets/GameZombie/Scripts/` nếu không ghi khác. **Chưa mở lần nào trong Unity**; mọi số dưới đây đo ngoài Unity.

## Gộp
- **Đã vào `next`** (C gộp 04:06, phần sửa sau ở mục dưới gộp thêm khoảng 05:36). `NetProtocol.Version` nay là 9, `RunSaveStore.Format` = 2. Gốc `.tmp/ws/replay-base` giữ nguyên, không cần tới nữa.
- 27 tệp mới (đủ `.meta`), 42 tệp sửa, không xóa tệp nào.
- `CFG_Run.asset` nào đã tạo từ lớp này trước 05:36 ngày 27/12 thì xóa và tạo lại: nó giữ số cũ của `difficulties` (thiếu `chorusScale`).

## Có gì
| Phần | Tệp chính |
|---|---|
| Mức đêm | `Sim/Run/RunVariant` (chỗ áp duy nhất), `Sim/Config/RunConfig.difficulties` (số của Dạo Đêm và Thức Trắng) |
| Chuyến Hôm Nay | `Sim/Run/{DailyRun,RunScore,RunContent}`, `Client/Profile/DailyRuns` (dòng điểm, `run-daily.json`) |
| Mở khóa | `Sim/Cards/CardUnlocks` (thử thách, bộ đếm chỉ tính khi chính mình cầm nhân vật), `Client/Profile/{PlayerProfile,ProfileStore,MatchTally}` |
| Mạng | `RoomState.Next/NextIsRun`, `RoomHost.SetNext`, `RoomNewsKind.Difficulty`; khách nhận mức + bộ thẻ trước khi tải màn |
| Màn hình | `Client/UI/Screens/{DifficultyScreen,DailyScreen,PictureScreen}`, `Client/UI/Cards/CollectionScreen`, `Client/UI/Run/{TripPicture,TripSummary,NightClock}`, chữ ở `UiText.Replay`, kiểu ở cuối `UI/Uss/GameZombie.uss` |
| Chụp ảnh | `Client/Automation/UiTour.Replay` (ảnh tên `Q-…`) |

## Cách chạy cần biết
- Có `-gz-*` thì hồ sơ chỉ nằm trong bộ nhớ, không tạo và không sửa `profile.json` (RP-15). `-gz-difficulty 0|1|2` chọn mức cho lượt tự chơi.
- Dòng điểm của ngày ghi lúc chọn xong thẻ mở màn. Thoát giữa chặng thì chốt. Máy sập giữa hai chặng thì còn chơi tiếp được; sập trước khi qua chặng 1 thì lần mở sau dòng đó chốt là "Bỏ dở".
- Bộ đếm thử thách theo `BodyTaken` và `BrainChanged`: bot đứng thay lúc rớt mạng hay bỏ máy thì công đó không tính cho mình.
- Khách vào muộn không có tổng thời gian chuyến nên ảnh của họ không ghi thời gian.
- `RunContent.Version = 1` cho bản phát hành đầu. Từ đó về sau, đổi mảnh màn, thẻ hay cấu hình thì phải tăng tay, nếu không Chuyến Hôm Nay của hai bản khác nhau sẽ trùng tên mà khác nội dung.
- Thêm ngoài bản vẽ: hai câu nhắc khi rời Chuyến Hôm Nay (`LeaveDailyNote`, `LeavePracticeNote`), nút "Chuyến Hôm Nay" ở màn kết quả khi đã qua nửa đêm, ảnh lưu trùng tên thì thêm "-2".

## Phải chạy trong Unity
- EditMode: `ReplayTextTests`, `ProfileTests`, `DailyRunsTests`, `RunVariantTests`, `CardUnlockTests`, `RunNetTests` (18 test ở đây cần engine nên chưa chạy lần nào).
- PlayMode: `InterfaceFlowTests` (phần `.Replay`), `RunFlowTests` (hai test mới), `CoopFlowTests`. Ảnh ra `.tmp/test-results/pictures/`.
- `UiTour`: ảnh `Q-…` ở 1080p, 720p và 4:3. Bố cục mới chưa ai nhìn thấy trên màn hình thật.

## Sửa sau lần gộp đầu (đã vào `next`)
- **Dàn đồng ca có hệ số riêng** `DifficultyNumbers.chorusScale`: Dạo Đêm 0,95, Thức Trắng 1,2, mặc định 1. Bảng `07` mục 1 ghi ×0,8, nhưng đo ra 88 % thắng: chỉ dàn đồng ca quyết định thắng thua, còn `spawnMultiplier` ×0,8 hay ×0,9 gần như không đổi gì. Hàng `Boss.chorusSize` của bảng nên sửa theo số nền hiện tại 36, 45, 54: Dạo Đêm 34, 43, 51; Thức Trắng 43, 54, 65.
- **Cửa sổ không phải 16:9**: `UiKit.KeepWidth(màn, hasNarrow)` thu cả màn lại cho vừa thay vì cắt mép (16:10, 5:4). Dùng ở phòng chờ, chơi mạng, bộ bài, Chuyến Hôm Nay. Trước đó 1280×800 mất nút bên phải. Test `TheRoomFitsEveryWindow`.
- Dải mở khóa vừa màn 720p; viền ô đang chọn là màu vàng của game thay cho viền xanh mặc định của engine.
- Bảng Thức Trắng lúc còn khóa mờ 80 %, không phải 55 % như bản vẽ: ở 55 % không đọc được điều kiện mở.
- Xem nhanh các màn ngoài Unity: `GPU=1 bash .tmp/replay-g/look/look.sh <rộng> <cao>` (vẽ lại bằng trình duyệt từ chính mã và USS, nên chỉ để soát bố cục).

## Tỉ lệ thắng theo mức (RP-03)
6 bot, 4 chặng, mã và số của `run` bản 5 cộng lớp này, chưa có mưa, vũ khí mới, `corner`:

| Mức | Thắng | Khung |
|---|---|---|
| Dạo Đêm | 199/320 = 62 % | 50–70 % |
| Đêm Thường | 146/400 = 37 % (đo của T và QA, `boss.md`, `qa.md`) | 20–40 % |
| Thức Trắng | 5/120 = 4 % | 0–15 % |
| Đêm Thường, 11 lá của người mới | 66/320 = 21 % | sát đáy khung |

- Trên cùng 320 seed (1–120 và 301–500), 11 lá thắng 66 chuyến, đủ 15 lá thắng 115. Mức mặc định của người mới vẫn trong khung, nhưng họ sẽ thấy khó hơn con số chung.
- Số thô: `.tmp/merge-g/trips/*.jsonl`; chạy lại: `.tmp/merge-g/trips/run.sh`, tóm tắt `sum.py`. **Phải đo lại trên `next`** sau khi `corner` vào.
