# 5.5, mục C: câu nhanh, lời báo IP, ba khoảnh khắc, trợ năng, chỗ lưu (ghế `social`)

Cây: `.tmp/ws/social`, gốc gộp `.tmp/ws/base-53`. `NetProtocol.Version = 12`, `RunContent.Version = 3`.
18 tệp mới (đều có `.meta`, không trùng guid), 63 tệp sửa. Danh sách đủ: `.tmp/social/changed.txt`.

## Trạng thái

| Việc | Mã | Test ngoài Unity | Đã thấy trong Unity |
|---|---|---|---|
| 1 Câu nhanh | xong | qua | **chưa**; tiếng nói cũng chưa có |
| 2 Ba khoảnh khắc | xong | qua | chưa |
| 3 Báo trước lâu hơn | xong | qua, đã đo mức thắng | chưa |
| 3 Chú thích tiếng động | xong | phần chữ và hàng đợi qua; chỗ nối với `AudioPool` mới biên dịch được | chưa |
| 4 Lời báo IP | xong | qua | chưa |
| 5 Chỗ lưu | xong | qua | chưa |

Biên dịch đủ 7 assembly lúc 14:48: 0 lỗi. Từ đó không sửa mã nữa.

Lỗi tự bắt được lúc soát lại (14:46, đã sửa, có test): trên 60 khung hình/giây, câu vừa chọn bị khung hình kế tiếp xóa trước khi trận kịp lấy, nên bấm mà không nói.
Nếu ai đã chép `HumanBrain.cs` hoặc `UiTour.Social.cs` trước 14:48 thì chép lại.

## Gộp vào cây chung: đọc trước

1. `Sim/Core/GameplayEvent.cs`: lấy bản này. Đã chép sẵn 4 sự kiện 5.4 (`ShockArc, ShockBurst, PorterSweep, SurvivorThrown`)
   đứng trước `QuickWordSaid`; phải đúng thứ tự đó thì số mới khớp.
2. `Net/EventStream.cs`: `TypeCount` tính tới `QuickWordSaid`. Phần `IsUrgent` của Câu Điện và Gánh lấy từ cây `spec`.
3. `Audio/Barks/BarkIds.cs`, `BarkConfig.cs`: bản `spec` (45–54) cộng `QuickGo` = 55 tới `QuickQuiet` = 62, đúng như
   `.tmp/handoff/55-barks.md` mục 1.
4. `Net/RoomState.cs`: thêm 1 bit "Báo trước lâu hơn" (cả khi trận không thuộc chuyến nào). `Net/InputPacket.cs`: 1 bit mỗi gói
   khi im lặng, thêm 4 bit mỗi lệnh khi có câu.
5. `BotBrain.BotGoal` thêm `Gather, Wait` ở cuối.
6. Màn Cài đặt thêm **hai hàng**: "Chú thích tiếng động" ngay sau "Phụ đề", "Báo trước lâu hơn" ngay trước "Giảm chớp sáng".
   `UiTour.cs` (hàm `Pause`: 3 → 5 lần mũi tên xuống) và `Tests/PlayMode/InterfaceFlowTests.cs` (15 → 17, 18 → 20 hàng)
   đếm hàng bằng số: ghế khác cũng thêm hàng thì đếm lại cả hai chỗ.
7. Bộ test ngoài Unity dùng chung cần thêm dòng (bản đã sửa sẵn nằm ở `.tmp/social/rig` và `.tmp/social/words`):
   - `.tmp/replay-g/Tests/Tests.csproj`: `Scripts/Client/Input/QuickWheelLogic.cs`, `Tests/EditMode/QuickWheelTests.cs`.
   - `.tmp/replay-g/text-keys/Text.csproj`: hai tệp trên, `Scripts/Client/UI/Hud/SoundCaptions.cs`,
     `Tests/EditMode/{SoundCaptionTests, SocialTextTests, Profile/SaveFolderTests}.cs`, và một dòng `GameShell` giả có
     `Moments`, `LongWarnings` (chép `.tmp/social/words/Social.cs`).
8. `VoiceBankTests.ThereIsSomebodyForEveryOccasion` chỉ qua khi `lines.json` đã có câu 5.4 và câu nhanh.

## 1. Câu nhanh

**Chơi:** giữ `Q` (đổi được ở Cài đặt > Điều khiển), tay cầm giữ chữ thập **xuống**. Tám biển tráng men quanh tâm ngắm: Đi thôi,
Đợi đã, Theo tôi, Cẩn thận, Cần băng gạc, Cảm ơn, Xin lỗi, Im nào. Vẩy chuột hoặc cần phải về câu cần nói rồi buông. Buông ở giữa
thì không nói gì. Trong lúc mở vẫn đi, chạy, bắn, thay đạn được; chỉ góc nhìn đứng yên. Cần phải bật về giữa rồi mới buông nút thì câu vẫn
còn trong 0,35 s, và góc nhìn không giật cho tới khi cần về giữa.

**Đóng gọn khi:** Esc (lần đầu chỉ đóng vòng), gục, chết, mở bảng thẻ, tạm dừng, đổi thân. Phải nhấn lại từ đầu mới mở nữa.

**Chủ phòng quyết:** câu đi trong gói input như còi. Chủ phòng tự đếm 2 s nghỉ cho từng người, khách gửi dồn thì câu thừa bị bỏ.
Tiếng ồn `NoiseKind.Voice` bán kính 8 m (mức thì thầm; thẻ và lời nguyền về tai vẫn nhân như giọng nói). Người ở trong 16 m nghe và đọc được.

**Bot** (`Sim/Bots/BotOrders.cs`): trong 16 m, chỉ bot còn đứng, lời sau thay lời trước.

| Câu | Bot làm | Thôi khi |
|---|---|---|
| Theo tôi | tụ quanh người gọi, 2,5 m, 10 s | hết giờ |
| Đợi đã | giữ chỗ 10 s, bị đẩy khỏi chỗ thì quay lại | hết giờ; người gọi đi quá `botLeashDistance`; có người nói "Đi thôi"; bot yếu mà bị áp sát |
| Cần băng gạc | người gọi dưới 60 HP: bot có túi, gần nhất, tới băng trong 15 s; chỉ bắt tay băng khi không có gì săn nó trong 5 m | băng xong, hết túi, người gọi đủ máu |

Có người gục, trùm vào, cửa phòng an toàn mở, người gọi gục hoặc rời máy: bỏ hết ngay. Bắn, đẩy, né không đổi trong lúc nghe lời.
Số ở `SurvivorConfig.quickWordRange, quickWordRest`, `BotConfig.botWordSeconds, botGatherRadius, botWordHeal…`.

**Thêm tiếng, không sửa mã:** đưa câu `VO_S1_QuickGo_01`… vào `lines.json` rồi dựng lại kho giọng; `VoiceBankBuilder` nhận cả `QuickGo` lẫn
`quick_go`. Có tiếng thì phát từ miệng nhân vật (tắt hẳn ở 24 m), phụ đề lấy chữ của câu; chưa có thì hiện chữ của biển.
Mọi máy chọn cùng một câu vì chọn theo bước của sự kiện.

Tệp mới: `Sim/Survivors/QuickWords.cs`, `Sim/Bots/BotOrders.cs`, `Client/Input/QuickWheelLogic.cs`, `Client/UI/Hud/QuickWheel.cs`,
`Client/Audio/Barks/QuickVoices.cs`, `Client/UI/UiText.Social.cs` (chữ của cả năm việc, đủ hai thứ tiếng).

## 2. Ba khoảnh khắc

`Client/Profile/MomentLog.cs` nghe sự kiện trên từng máy, giữ cái hay nhất của mỗi loại trong mỗi chặng; màn kết quả lấy 3 cái nặng nhất rồi xếp
theo giờ. Giờ tính từ đầu chuyến. Ảnh chuyến cũng có, trên tờ bìa bên phải.

| Loại | Ngưỡng | Loại | Ngưỡng |
|---|---|---|---|
| hạ trùm | luôn có | gọi bầy khỏi người gục | ≥ 6 con trong 8 m, bằng giọng, còi hoặc thẻ C01 |
| cứu liền nhiều người | ≥ 2 người, cách nhau ≤ 20 s | người cuối qua cửa hoặc lên xe | cửa đóng sau đó ≤ 5 s, sau người khác ≥ 4 s, ≥ 3 zombie trong 12 m |
| vỡ loa làm khựng bầy | ≥ 8 con | Gánh quét ngã | ≥ 3 người |
| hạ khi đang gục | ≥ 3 con | | |

Không lưu vào `run.json`: thoát game rồi chơi tiếp thì mất các dòng của những chặng trước.

## 3. Trợ năng (cả hai tắt sẵn)

**Báo trước lâu hơn** (`RunConfig.longWarningScale` = 1,5): zombie đặc biệt và trùm lấy đà lâu thêm một nửa, nhân chồng với ×1,3 của Dạo Đêm.
Không đụng điểm, không đụng mức khó. Có hiệu lực từ **chặng sau**; trận đang chạy không đổi. Trong phòng thì theo chủ phòng, sảnh ghi
"Báo trước lâu hơn: chủ phòng đang bật.". Bật bằng dòng lệnh cho QA: `-gz-long-warnings`.

**Chú thích tiếng động:** tối đa 3 dòng ở mép phải, mỗi dòng một mũi tên quay theo hướng tiếng rồi tới tiếng của con nào. Tiếng báo đòn thì vàng và đậm.
Chữ ở `UiText.Heard`; `AudioPool.CaptionOf` đọc từ `AudioCue` xem tiếng nào của con nào.
Tệp mới: `Client/UI/Hud/SoundCaptions.cs`, `Client/UI/Hud/SoundCaptionPanel.cs`.

## 4. Lời báo IP

`UiText.AddressNote`, màn Chơi cùng bạn, dưới danh sách phòng: "Chủ phòng và người vào phòng thấy được địa chỉ IP của nhau." / "The host and
whoever joins can see each other's IP address." Sau này đi qua máy chuyển tiếp của Steam thì câu này hết đúng, nhớ bỏ.

## 5. Chỗ lưu

`Client/Profile/SaveFolder.cs`: cạnh exe là mặc định. Lần đầu cần tới, game thử ghi thật một tệp nhỏ; không ghi được mới dùng
`Application.persistentDataPath`, chép tệp cũ sang nếu bên kia chưa có, và ghi **một** dòng cảnh báo kèm lý do vào log.
`settings.json, profile.json, run.json, run-daily.json, Anh` đi cùng một chỗ. Trong Editor vẫn là `.tmp`. Chỗ dự phòng nằm ở ổ C, nhưng máy
người dùng không rơi vào nhánh đó vì thư mục game ở ổ D ghi được.

## Đã chạy (số thật)

| Phép thử | Kết quả |
|---|---|
| Biên dịch Sim, Host, Net, Client, Editor, Tests.EditMode, Tests.PlayMode | 0 lỗi |
| Bộ test trận (`.tmp/social/test.sh`, 14:51) | 890 qua, 1 hỏng: `GateAndRescueTests.RunnerStepsMatchRaisesEventsAndDetachesBrains` cần `GameObject` thật; cây gốc cũng hỏng y vậy ngoài Unity (827 qua, 1 hỏng) |
| Bộ chữ và giao diện (`.tmp/social/words.sh`) | 197 qua, 0 hỏng |
| Băm 20 trận so với `base-53`, bật và tắt các hệ thống 5.x (`.tmp/social/hash.sh on off`) | **trùng hết** |
| Vẽ giao diện bằng trình duyệt (không phải Unity), mở xem bằng mắt: 14 trang 1920×1080 tiếng Việt, 9 trang 1280×720 và 3 trang 3840×2160 tiếng Anh, 5 trang 1280×960 tiếng Việt | đọc được, không đè nhau. Công cụ có báo hai chỗ: các hàng Cài đặt nằm ngoài khung cuộn (do nó giả cách cuộn), và hộp dòng của "04:49" trong ảnh chuyến chồng 10 px lên dòng trên (nhìn ảnh thì chữ không chạm). Ảnh chuyến mới vẽ ở 1920×1080 |

### Mức thắng khi bật "Báo trước lâu hơn"

6 bot, Đêm Thường, mỗi seed chạy hai lần: thường và bật (`.tmp/social/bench`, tóm tắt bằng `.tmp/social/pairs.py`).

| 132 seed, mỗi seed một cặp | Thường | Báo trước lâu hơn |
|---|---|---|
| Thắng | 45 = 34,1% (khoảng tin cậy 95%: 27–43%) | 62 = 47,0% (39–55%) |
| Chỉ bên này thắng | 18 seed | 35 seed (kiểm định McNemar p = 0,027) |
| Số lần gục mỗi trận, chặng 1 / 2 / 3 | 0,64 / 0,68 / 2,08 | 0,67 / 0,72 / 2,13 |
| Số lần gục mỗi trận, chặng trùm | 10,95 | 7,41 |
| Phút mỗi chuyến | 24,5 | 24,8 |

Đọc: giúp rõ ở trận trùm, ba chặng đầu gần như không đổi; vẫn dưới mức Dạo Đêm (69% ở bản 5.1). Cột "Thường" khớp mốc 35,5% của bản 5.1.
Giữ ×1,5. Đây là bot: người thật biết tận dụng thời gian báo trước nên có thể lợi hơn. Chưa đo ở Dạo Đêm và Thức Trắng.

## Việc cần Unity

1. EditMode đầy đủ, nhất là 2 ca mới trong `SpecialAudioTests` (mọi `AudioCue` của zombie đặc biệt và trùm phải có chú thích): đọc tệp `AudioCue` thật nên chỉ chạy trong Unity.
2. PlayMode: `InterfaceFlowTests` (đã sửa số hàng cài đặt, chưa chạy).
3. `-gz-ui-tour`: ảnh mới `W-01-words-mouse, W-01-words-said, W-01-words-rest, W-02-words-pad, W-02-words-pad-medkit, W-03-sound-captions, W-04-coop,
   Q-07-lobby-long-warnings`; ảnh đổi `Q-05-results-*`, `Q-06-picture-*` (có khoảnh khắc). Chuyến này tự bấm `Q`, chuột, tay cầm, Esc và báo lỗi nếu câu không tới.
4. Nghe thử khi kho giọng đã có câu nhanh.

Ảnh vẽ sẵn để xem trước ở `.tmp/social/look/out/<rộng>x<cao>/`; đáng xem nhất: `wheel-medkit.png`, `results-moments-won.png`, `picture-moments.png`, `lobby-host.png`.

## Chưa làm, biết trước

- Trên máy khách, số zombie "gọi khỏi người gục" bằng giọng nói có thể thiếu vài con so với chủ phòng, vì đếm theo sự kiện tới được máy đó.
- Cửa sổ 4:3, vòng câu đang mở, dòng chú thích trên cùng lại là dòng dài: nó đè mép biển "Theo tôi". Màn 16:9 thì không.
- Chữ "Stranded" ở bảng kết quả tiếng Anh, cửa sổ 1280×720, chạm biểu tượng bên cạnh. Có từ trước, không thuộc phần này.
- Bot không tự nói câu nhanh và không đáp bằng lời.
