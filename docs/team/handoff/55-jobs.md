# 5.5 phần B: sáu nghề và thẻ nghề (cây `.tmp/ws/jobs`, gốc `base-54a`)

## Hợp đồng tên (viết 14:15, code đi theo đây)
- Nghề gắn với nhân vật, theo số survivor: 0 Tâm Công nhân, 1 Hạnh Y tá, 2 Khoa Bác sĩ, 3 Bảy Bảo vệ, 4 Linh Tiểu thương, 5 Vinh Thợ máy. Chọn nghề = chọn nhân vật (tên, giọng, thân đi theo).
- Sim: `enum Job { None, Worker, Nurse, Doctor, Guard, Vendor, Mechanic }`; `JobCards.Of(int survivorId)`, `JobCards.SurvivorOf(Job)`, `JobCards.Card(config, survivorId, second)`, `JobCards.AreOn(MatchConfig)`; `RogueliteConfig.jobs` (bool, tắt trong C#, bật trong `CFG_Roguelite.asset`), `RogueliteConfig.jobCards` (danh sách `JobDef { job, first, second }`).
- Người chơi một mình không còn luôn là survivor 0: dùng `CombatHud.PlayerId` / `RoomSession.Seat`, ĐỪNG dùng `MatchSession.PlayerId` (hằng 0, chỉ còn cho máy tự chơi). `RunCarry.Player` = nhân vật của người chơi.
- Phòng: `RoomState.HostSeat` là thuộc tính (ghế chủ phòng đổi được ở sảnh), KHÔNG còn là hằng số; ghế có thêm `RoomSeat.SecondCard`.
- Hồ sơ: `PlayerProfile.jobWins[6]`, `lastJob`, `lastSecond` (khóa đọc khoan dung, `Format` giữ 1).
- Chữ: `UiText.JobName(int survivorId)`, `UiText.Jobs.cs`. Màn: `JobScreen` (thay `OpeningScreen` khi `jobs` bật).

## Trạng thái (15:32): xong, chưa thấy trong Unity
- `NetProtocol.Version = 12`, `RunContent.Version = 3`, `RunSaveStore.Format = 3` (chuyến đang lưu của bản cũ bị bỏ, hồ sơ cũ vẫn đọc được).
- Danh sách `jobCards` nằm ở mặc định C# (`RogueliteConfig.cs`), `CFG_Roguelite.asset` chỉ thêm dòng `jobs = 1`. Tắt nghề: đặt dòng đó về 0, sảnh quay lại `OpeningScreen`.

## Gộp: đọc trước
1. `RoomState.HostSeat` không còn là hằng số. Chỗ nào viết `RoomState.HostSeat` như hằng phải đổi thành `state.HostSeat`.
2. `RoomHost` có thêm hai tham số cuối `seat, secondCard`. Gói `Enter` và ghế trong `RoomState` dài thêm: `social` cũng thêm bit vào `RoomState.cs`, nên gộp tay, đọc và ghi phải cùng thứ tự.
3. `MatchSession.PlayerId` là hằng 0, chỉ cho máy tự chơi. Mã mới (câu nhanh, khoảnh khắc) phải dùng `CombatHud.PlayerId`, nếu không người chơi Hạnh sẽ nói bằng thân Tâm.
4. Bộ test chữ dùng chung `.tmp/replay-g/text-keys` cần thêm vào `GameShell` giả: `public int UnlockedJob { get; set; } = -1;`. Tôi không sửa tệp chung; bản chạy được: `.tmp/run-c/text-jobs.sh`.
5. `ReplayTextTests` tính seed bằng `DailyRun.SeedOf(20261227, RunContent.Version)`, giống bản của `social`.

## Tệp
- Mới (đều có `.meta`): `Sim/Cards/JobCards.cs`, `Client/UI/UiText.Jobs.cs`, `Client/UI/Cards/JobScreen.cs`, `Tests/EditMode/{Cards/JobCardTests, Net/RoomTests.Jobs, Profile/JobProfileTests}.cs`.
- Sửa: `diff -rq .tmp/ws/base-54a/Assets/GameZombie .tmp/ws/jobs/Assets/GameZombie` (Scripts, Tests, UI, Config). Tệp chung dễ đụng: `ResultsScreen.cs` (2 chỗ chèn nhỏ), `RoomState.cs`, `RoomHost.cs`, `GameShell.cs`, `MatchSession.cs`, `UiText.cs`, `GameZombie.uss`. Không chạm `RunPlanner`, `RoutePiece`, `SettingsScreen`.

## Kiểm
- csc 7/7, 0 lỗi. Băm khi tắt nghề trùng `base-54a`: 20 trận bật roguelite, 20 trận tắt.
- Test ngoài Unity: 959 qua, 7 hỏng; cả 7 hỏng y hệt trên `base-54a`: `NetTests.ABadLine…` x4, `BotDodgeTests.TheyLeaveEachOther…(True)`, `RunVariantTests.RP01_NothingElseChanges`, `GateAndRescueTests.RunnerSteps…` (cái cuối do bộ chạy không có `GameObject`).
- Chữ: Keys 74, ReplayText 30, CardText 21, CardBoard 21, Interface 28, Language 33, không hỏng cái nào.
- Cân bằng, 6 bot, Đêm Thường, số chuyến thắng có nghề / không nghề:

| Seed | Có | Không | Lệch |
|---|---|---|---|
| 1-60 | 20/60 (33%) | 28/60 (47%) | -13 điểm, **vượt ngưỡng 10** |
| 61-240 | 78/180 (43%) | 70/180 (39%) | +4 |
| 1-240 | 98/240 (41%) | 98/240 (41%) | 0 |

  60 chuyến là quá ít: sai số chuẩn của hiệu đã khoảng 9 điểm (240 chuyến: khoảng 4,5). Không chỉnh số nào để ra kết quả này. Chỉ đo thẻ nghề thứ nhất, vì bot luôn dùng lá đó; thẻ thứ hai chưa đo.
- **Chưa kiểm trong Unity**: test PlayMode và `UiTour` mới biên dịch; chưa thử tay cầm thật và phòng hai máy. Hình `JobScreen`, sảnh, bảng Tab, tổng kết đã xem ngoài Unity, xem phần dưới.

## Màn chọn nghề và sảnh, làm lại phần nhìn (17:31, đã nằm trong `next55`)
- `JobScreen.cs`: người đang chọn đứng giữa danh sách và hai thẻ (ảnh nửa người, cao 540, đổi người thì bước vào 140 ms), dưới chân là bảng "Bạn sẽ là / LINH Tiểu thương". Mỗi hàng có chân dung nhỏ. Dấu phím `1`, `2` (tay cầm: `A` ở thẻ đang chọn) chỉ hiện dưới thẻ chọn được. Người đã có chủ trong phòng thì tối đi. Nền tối hơn (0,9).
- Ảnh mới: `UI/Portraits/T_Portrait_{Tam,Hanh,Khoa,Bay,Linh,Vinh}_Half.png` (576x768, nền trong suốt, có `.meta`). `sync_main55.py` không chở `UI/Portraits`, nên đã thêm dòng `.tmp/jobs/half/` vào `.tmp/next55/files.txt`. `GameZombie.uss` gọi tên sáu ảnh này: thiếu ảnh là khung giữa trống.
- Dựng lại ảnh: `tools\blender.cmd -b --factory-startup --python tools\art\portrait_render.py -- half Tam Hanh Khoa Bay Linh Vinh`, rồi `python -X utf8 -I tools/art/portraits.py half`. Hai script này tôi đã thêm chế độ `half` ngay ở dự án chính; bản cũ ở `.tmp/jobs/orig/`.
- Chữ rớt dòng: `UiText.NoLoneWord` (dính hai chữ cuối bằng khoảng trắng cứng) dùng cho phần tác dụng và giá của mọi thẻ (`CardFace.cs`); câu ở thẻ khóa và câu mức khó ngắt theo ý. Câu "Thẻ nghề theo bạn cả chuyến. Chết cũng không mất." nằm một dòng ở cả hai tiếng.
- `LobbyScreen.cs`: ba dòng ghi chú (nút micro, bộ thẻ của chủ phòng, báo trước lâu hơn) thành một cột bắt đầu ở 716; dòng nào ẩn thì không để lỗ, cột đầy đủ vẫn dừng trước dòng tin ở 860. Khác đề nghị `top: 766` của QA, cùng kết quả. Bảng ghế đặc hơn vì biển "NHÀ TRỌ" sáng xuyên qua chữ. Ở cửa sổ 720p các cột từng dính nhau ("Chủ phòng" với "Súng trường", "Súng trường" với "Chưa xong"): bảng rộng 1130, cột chia lại. Khối "Súng chính" hạ 12 để tách khỏi dòng ghi chú phía trên.
- `GameZombie.uss`: chỉ đổi khối `.gz-job__*`, thêm `.gz-figure-0..5`. Dòng `.gz-setting` của lead (L-42) còn nguyên.

| Đường dẫn | Script hoặc người tạo | Ngày | AI |
|---|---|---|---|
| Assets/GameZombie/UI/Portraits/T_Portrait_*_Half.png | tools/art/portrait_render.py (chế độ half), portraits.py; render từ mô hình TPA-086, TPA-087, TPA-088, TPA-089 | 2026-12-27 | Không có ảnh do AI sinh; script do Claude viết |

- Kiểm trên `next55` lúc 17:31, sau lần chép cuối: `csc.sh next55` 7/7, 0 lỗi; `text55.sh` 256 qua, 0 hỏng; `run.sh Job` 18 qua, 0 hỏng.
- Ảnh vẽ ngoài Unity từ chính mã và USS của `next55` (`.tmp/jobs/look/shots/`): 1920x1080, 1280x720 tiếng Việt và Anh; 2560x1080 tiếng Việt. Ảnh ghép hai thứ tiếng: `.tmp/jobs/look/shots/vi-en.png`. Dụng cụ vẽ: `T=next55 bash .tmp/jobs/serve.sh` rồi `bash .tmp/jobs/ask.sh <vi|en> <rộng> <cao> "<trang|trang>"`.
- Đường đi phím mũi tên và tay cầm được mô phỏng ở chuyến riêng, thử thách ngày và phòng: hàng nào cũng tới được thẻ và Quay lại.
- Chữ to 1,3 lần: trò chơi không có cài đặt này. Ép thử thì hàng, bảng tên, ghi chú và khung khóa giữ được; mặt thẻ (cỡ cố định) và cột ở sảnh thì tràn.
- **Unity phải cho thấy**: ngắt dòng thật của UI Toolkit, sáu ảnh nhập đúng (nền trong suốt, không viền), bước vào 140 ms, tay cầm thật.
