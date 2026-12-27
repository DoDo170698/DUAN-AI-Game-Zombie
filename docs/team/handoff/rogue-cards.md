# M3 ghế (a): thẻ + giao diện + gói mạng v3. Nơi làm: `.tmp/ws/rogue`

| Mốc | Trạng thái |
|---|---|
| Khung, tủ, lượt chọn, phiếu, 10 thẻ, còi, bot chọn thẻ, `MatchLayout` | xong, có test luật / giá / trần |
| Giao diện: chọn thẻ mở màn, bảng Tab, hàng thẻ H15, dấu báo đặc biệt, thẻ + danh hiệu ở kết quả | mã xong, **chưa thấy trong Unity** |
| Gói mạng v3 (mục 6 + bề rộng của mục 6 lát 2–4) | xong, 21:34 |

## Kiểm (ngoài Unity, 21:29–21:34, gồm tệp mới nhất của ghế b)
- 7 assembly 0 lỗi bằng csc của Unity. `run.sh`: **472 đạt, 1 trượt** (`GateAndRescueTests.RunnerStepsMatch…` cần GameObject thật).
- Tắt roguelite: băm 20 trận trùng nền. RT-01..05, 08, 09 đạt; RT-10 đạt phần Sim. Quy tắc nguồn của `ArchitectureTests` đạt.
- **Chưa chạy vì cần Unity:** mọi test PlayMode (`InterfaceFlowTests.Cards`, `ObstacleTests`), ảnh `UiTour` `R-01…R-09`, import hình, `GameZombie.uss`.

## Mạng v3
- `Tests/EditMode/Net/RogueNetTests.cs` (20 ca): giá trị lớn nhất của từng trường hai chiều (loại sự kiện 0–127, `InteractKind` 15, `HoldAction` 15, `SpecialKind` 7), gói giả bị từ chối, vào giữa trận, chọn thẻ khi mất gói, phiếu hai máy, trận đủ dài dưới trần.
- Ma-nơ-canh (RT-09): trễ một chiều 30/75/150 ms, mất 0–20 %: hình trượt 0,0 cm khi đang bị nhìn. Máy khách giữ hình ngay khi nhìn, chủ phòng đặt nó về đúng chỗ người chơi đã thấy.
- Byte mỗi gói, trung vị / lớn nhất; trần 1.200; 5 máy khách, `Level_M1` không tường:

| Trận | v2 | v3 tắt roguelite | v3 bật |
|---|---|---|---|
| Thường, seed 1 | 100 / 693 | 105 / 704 | 50 / 560 |
| Thường, seed 3, mất 10 % | 137 / 804 | 143 / 824 | 122 / 817 |
| Luôn 150 zombie | 328 / 1.188 | 334 / 1.189 | 373 / 1.188 |
| 150, mất 10 % | 505 / 1.191 | 515 / 1.193 | 597 / 1.190 |
| 150, mất 20 % | 509 / 1.193 | 519 / 1.193 | 603 / 1.195 |

- KB/s xuống khi luôn 150 zombie (mốc cũ 7,4 / 11,6 / 11,7): tắt 7,10 / 11,00 / 11,10; bật 7,80 / 12,34 / 12,47, cao hơn mốc vì cảnh này nay luôn có thêm 8 con đặc biệt. Lên ≤ 0,64 KB/s.
- Giới hạn mới: tối đa 2 tủ mỗi màn (`LevelValidator`) và 8 con đặc biệt mỗi trận.

## Tệp
- Net: mới `RogueState.cs`, `WatchedMannequins.cs`; sửa `WorldLayout, Quantize, Snapshots, RemoteMatchView, NetClient, NetHost, InputPacket, RemoteBrain, EventStream`. Sim: `SelfPrediction.Sees`, `SurvivorRuntime.PictureAge`.
- Sim: `Cards/*`, `Survivors/WhistleSystem`, `Match/{MatchLayout,RunVariety}`, `Config/{CardConfig,RogueliteConfig}`; Host `ObstacleWorld`; Client `UI/Cards/*`, `UI/Hud/{CardRowPanel,RogueHints,MarkerLayer.Rogue}`, `UI/RunTitles`, `Automation/{HudStage,UiTour.Rogue}`; hình `UI/Cards/T_Card_*.png`.

## Lead / GD cần duyệt
- **C14 chỉ tính súng chính** (21:18, ghế b đề nghị, lead đồng ý): súng lục đạn vô hạn làm bot thắng 200/200. Chữ mới: "5 viên cuối băng súng chính: trúng thân như trúng đầu. Shotgun chỉ 2 viên." / "Súng chính chỉ nạp được khi hết băng." Cần sửa theo ở `04-game-design.md` và `04-ui-spec.md`.
- C14 là lá Hiếm duy nhất nên có trong khoảng 70 % lượt đầu: hạ trọng số Hiếm hoặc thêm lá Hiếm.
- Lệch đặc tả giao diện: dải giá cao 84/77 px, chữ 22/20 px; thẻ nhỏ không có dấu "CẢ ĐỘI"; màn hẹp hơn 16:9 bảng thu còn 0,8.
- C07 "sau lưng" = 75°, 2 m. Đ2 "gần nhất" = 10 m. Bot chọn 2 s sau người cuối cùng hoặc ở 30 s.

## Sổ giấy phép
Hai bảng "Dự thảo dòng sổ" của `cards-art.md`, cộng một dòng "Tự làm" cho `T_Card_Strip_*.png`: `tools/art/cards.py`, cắt bằng `cards_art.py` (chép `.tmp/rogue-a/cards_art.py` vào `tools/art/`), 2026-12-26, không có ảnh AI.

CARDS SẴN SÀNG GỘP
MẠNG V3 SẴN SÀNG GỘP
