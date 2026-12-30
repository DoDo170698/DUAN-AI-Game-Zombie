# 05 — Báo cáo kiểm thử M1 "first playable"

**Trạng thái (27/12/2026 06:55):** đã đo xong bản 5 trên exe (M1, roguelite, trùm Bầu Sô, Ông Gác, chuyến đi bốn chặng). Bản 5.1 (mưa, vũ khí mới, ba mức đêm, chuyến hôm nay) đang dựng, chưa đo trên exe.

## 1. Kết luận

**Bản 5: KHÔNG CHẶN.** Trận nhanh có trùm, chuyến bốn chặng, phòng hai máy và sáu máy đều chạy trọn. 0 exception, 0 lỗi trong log của game.

**M1 chưa đóng:** 31 tiêu chí đạt, 2 hỏng mức thấp (AC-17, AC-20), 5 còn chờ. Năm tiêu chí chờ:
- AC-25 và AC-29: đo lại khi máy rảnh.
- AC-27 và AC-28: hai lượt chạy dài, làm trên bản 5.1.
- AC-38: lần xem mắt cuối trên bản phát hành.

Trên exe bản 5 có 1.157 mục kiểm: 1.076 đạt, 81 trượt. Các mục trượt gồm:

| Số mục | Vì sao | Ảnh hưởng |
|---|---|---|
| 40 | Lỗi của bộ kiểm, đã sửa và có lượt khác chạy đạt. Còn 4 lần đếm con đi lang thang (AC-02) phải chạy lại ở 5.1 | Không phải lỗi game |
| 32 | L-27: con đặc biệt đặt sẵn đứng trong tầm nhìn lúc vào trận (14 lần vào chặng và 2 trận nhanh, vài lần được chạy lặp) | Thấp, đã sửa trong mã 5.1 |
| 3 | AC-20: một con đứng ép góc tường, cùng một chỗ được chạy lặp | Thấp, đã sửa trong mã 5.1 |
| 3 | Ngoại lệ AC-13 và AC-14 trong trận trùm | Lead duyệt 27/12 |
| 2 | AC-25: mỗi lần đúng 1 khung hình dài lúc máy bận | Đo lại khi máy rảnh |
| 1 | Trùm đứng yên 5,9 giây một lần trong 12 trận | Thấp, theo dõi ở 5.1 |

PlayMode bản 5 của lead: 46/50. QA đọc bốn ca trượt và thấy không ca nào chặn: `CoopFlow` quá 2 mili giây so với mốc 5 giây lúc máy bận; `CalledMarks` và `BossPanel` là lỗi bố cục HUD mức thấp ở 1280×720; ca AC-37 là lỗi của ca test. Ghế G sửa cả bốn trong 5.1.

## 2. Cách kiểm

- Công cụ: `tools/qa/qa.py` (cách dùng: `--help`) và `tools/qa/agent/*.cs`. Bản dựng được chép sang `.tmp/qa/<tên>`, thêm một DLL kiểm thử; các DLL của game giữ nguyên SHA-256.
- Bàn phím và chuột ảo đi đúng đường của người chơi (Input System, UI Toolkit). QA không sửa mã game, `Assets/` hay cấu hình.
- "Đạt" chỉ ghi khi có tệp kết quả của lượt chạy trên bản đó. Test của lead (bản 5: EditMode 1.040/1.040, PlayMode 46/50) là bằng chứng phụ, QA chỉ đọc kết quả.
- Kết quả nằm trong `.tmp/qa/out/<bản>/`. Bảng ở mục 3 lập từ `python -I tools/qa/criteria.py <bản>`, đếm mọi mục kiểm theo từng tiêu chí.

## 3. 38 tiêu chí nghiệm thu

| Mã | Bản 2 | Bản 3–3c | Bản 4 | Bản 5 (lượt và số mục đạt; tệp ở `.tmp/qa/out/{b5,b5t,b5u}/<lượt>.json`) | Bằng chứng của bản 4 (tên là `.tmp/qa/out/<bản>/<lượt>.json`) |
|---|---|---|---|---|---|
| AC-01 | Đạt | Đạt | Đạt | Đạt: `suite` 7 | `b4/suite` 7 mục |
| AC-02 | Đạt | Đạt | Đạt | Đạt: `player` 8, `suite` 28. Riêng 4 lần đếm con đi lang thang phải chạy lại ở 5.1 vì bộ kiểm chưa tính Ông Gác | `b4/suite` 32, `b4/player` 3 |
| AC-03 | Đạt | Đạt | Đạt | Đạt: `player` 2, `suite` 28, `trip-r1` 1, `trip` 3 | `b4/suite` 28 mục phím và chuột, `b4/player` 1; `b4r/walk-*`: 2 lượt đi hết màn bằng phím và chuột ảo |
| AC-04 | Đạt | Đạt | Đạt | Đạt: `suite` 3 | `b4/suite` 3, `b4t/again-1` 3 |
| AC-05 | Đạt | Đạt | Đạt | Đạt: `ArchitectureTests` 10/10 (EditMode của lead 1.040/1.040) | `ArchitectureTests` 10/10 trong lượt EditMode của lead (715/716; mục trượt là độ hiếm của thẻ, không thuộc M1) |
| AC-06 | Đạt | Đạt | Đạt | Đạt: `suite` 2 | `b4/suite` 2 mục; test AC06 |
| AC-07 | Đạt | Đạt | Đạt | Đạt: `suite` 1 | `b4/suite`, `b4t/again-1` |
| AC-08 | Đạt | Đạt | Đạt | Đạt: `suite` 1 | `b4/suite`, `b4t/again-1` |
| AC-09 | Đạt | Đạt | Đạt | Đạt: `suite` 6 | `b4/suite` 6, `b4t/again-1` 5 |
| AC-10 | Đạt | Đạt | Đạt | Đạt: `suite` 1 | `b4/suite`: 20/20 lần |
| AC-11 | Đạt | Đạt | Đạt | Đạt: `suite` 1 | `b4/suite`, `b4t/again-1` |
| AC-12 | Đạt | Đạt | Đạt | Đạt: `suite` 2 | `b4/suite` 2, `b4t/again-1` 2 |
| AC-13 | Đạt | Đạt | Đạt | Đạt, trừ ngoại lệ trong trận trùm (lead duyệt 27/12): `bots-boss` 11 (trượt 1), `cards` 2, `suite` 2, `walk-rifle-1` 1, `bots-again` 3; 40 chặng trong `trips`: 1 lần trúng là ma-nơ-canh đang đóng băng, không tính | 229 trận bot và người giả lập, 0 lỗi; `b4/suite` trượt 1 mục vì bộ kiểm, lặp lại ở `b4t/again-1`: đạt |
| AC-14 | Chờ | Đạt | Đạt | Đạt, trừ ngoại lệ trong trận trùm (lead duyệt 27/12): `bots-boss` 11 (trượt 1), `walk-rifle-1` 0 (trượt 1), `bots-again` 3 | 229/229 trận, gồm 2 lượt người chơi đi hết màn (`b4r/walk-*`) |
| AC-15 | Đạt | Đạt | Đạt | Đạt: `player` 4, `suite` 6 | `b4/suite` 6, `b4/player` 2, `b4t/again-1` 6 |
| AC-16 | Đạt | Đạt | Đạt | Đạt: `suite` 4 | `b4/suite` 4, `b4t/again-1` 4 |
| AC-17 | Đạt | Đạt | **Hỏng hiếm** | **Hỏng, mức thấp** (L-27): con đặc biệt đặt sẵn lúc vào trận đứng trong tầm nhìn hoặc gần hơn 18 m, ở 14 lần vào chặng của 10 chuyến và 2/12 trận nhanh. Sinh ra trong trận: 0 lỗi (1 lần tia nhìn trúng nhưng 0 % thân lộ ra). `bots-boss` 10 (trượt 2), `suite` 1, `walk-rifle-1` 1, `bots-again` 3 | 229 lượt đạt, 1 trượt: `b4s/careful-r6` seed 9, giây 352, thấy 21,9 % thân một con ở 43 m (L-18) |
| AC-18 | Đạt | Đạt | Đạt | Đạt: `bots-boss` 12, `walk-rifle-1` 1, `bots-again` 3 | 229/229 |
| AC-19 | Đạt | Đạt | Đạt | Đạt: `bots-boss` 12, `walk-rifle-1` 1, `bots-again` 3 | 229/229 |
| AC-20 | Đạt | Đạt | **Hỏng hiếm** | **Hỏng hiếm, mức thấp** (L-19): 2 trong 10 chuyến, 10,9 s và 12,6 s. Trận nhanh không gặp: `bots-boss` 12, `walk-rifle-1` 1, `bots-again` 3 | 225 lượt đạt, 4 trượt: đứng yên 10,2–12,1 s ở góc tường (L-19) |
| AC-21 | Đạt | Đạt | Đạt | Đạt: `suite` 2 | `b4/suite` 2, `b4t/again-1` 2 |
| AC-22 | Đạt | Đạt | Đạt | Đạt: `suite` 4 | `b4/suite` 4, giờ giữ 150–240 s. Từ bản 5 trận nhanh có trùm: trùm chết thay cho đồng hồ, luật cũ chỉ còn khi tắt trùm |
| AC-23 | Đạt | Đạt | Đạt | Đạt: `suite` 4 | `b4/suite` 4 |
| AC-24 | Đạt | Đạt | Đạt | Đạt: `suite` 4 | `b4/suite` 4 |
| AC-25 | Đạt | Chờ đo lại | Chờ đo lại | Chờ đo lại khi máy rảnh: `player` 2, `rogue-ui` 6, `suite` 80, `trip-r1` 11, `trip` 8 (trượt 2). Hai mục trượt (315 và 326 ms, mốc 200) đều nằm trong đúng 1 khung hình lúc máy bận | 85 mục đạt, 2 trượt: 246 ms và 452 ms, đều trong đúng 1 khung hình, lúc CPU 100 % (`b4/suite`) |
| AC-26 | Đạt | Đạt | Đạt | Đạt: `suite` 16, `boss` 2 | `b4/suite` 16 mục |
| AC-27 | Đạt | Đạt | Chưa chạy lại | Chờ: lượt 3 × 300 s chạy trên 5.1 (lead 04:28) | Lần cuối: `b3/soak-1..3`, 3 seed × 300 s, 0 exception. Hàng đợi bản 5 có mục này |
| AC-28 | Chờ | Đạt, có ghi chú | Chưa chạy lại | Chờ: lượt 30 phút chạy trên 5.1. 9 trận liền không rò: `suite` 2 | 9 trận liền không rò (`b4/suite` 2 mục). Lượt 30 phút gần nhất: `b3/memory-1`, heap +6,4 % từ phút 5 tới phút 30, +1,9 % nếu tính từ sau trận đầu; bộ nhớ tiến trình 1,80 → 2,10 GB ở trận thứ hai rồi đứng yên |
| AC-29 | Chờ | Chờ | Chờ | Chờ: `horde-close` 152–156 fps, 1 % thấp 79–82; `market-wide` 121–130, 1 % thấp 59–65; mỗi góc 3 lượt hợp lệ. `holdout` 173–177 fps, 1 % thấp 88–97 nhưng **chưa đạt theo luật đo**: trung bình 35,3 xác, luật đòi 38, tải nhẹ hơn quy định 7 %. Lead đo, QA đọc `.tmp/perf/b5/ac29.json`; đo lại ở 5.1 | Đo khi máy rảnh: `qa.py quiet` |
| AC-30 | Đạt | Đạt | Đạt | Đạt: log dựng 0 `error CS`, exe mở và chơi được khi Editor đóng | Log dựng bản 4: 0 `error CS`; exe chạy không cần Editor |
| AC-31 | Đạt | Đạt | Đạt | Đạt: `suite` 10, `trip-r1` 4, `trip` 15 | `b4/suite` 10 mục, `b4r/walk-*` |
| AC-32 | Đạt | Đạt | Đạt | Đạt: `bots-boss` 12, `suite` 7, `walk-rifle-1` 1, `bots-again` 3 | 236 mục đạt, gồm 229 trận |
| AC-33 | Đạt | Đạt | Đạt | Đạt: `suite` 4 | `b4/suite` 4, `b4t/again-1` 3 |
| AC-34 | Đạt | Đạt | Đạt | Đạt: `suite` 2 | `b4/suite` 2, `b4t/again-1` 1 |
| AC-35 | Đạt | Đạt | Đạt | Đạt: `suite` 20 | `b4/suite` 20 mục ở 4 cỡ màn hình |
| AC-36 | Đạt | Đạt | Đạt | Đạt: `check-ledger.py` 187 asset, 316 dòng tự làm, 0 lỗi; `qa.py assets` đạt; kho git chưa có remote | `tools/check-ledger.py`, `qa.py assets`; kho git chưa có remote |
| AC-37 | Đạt | Đạt | Đạt | Đạt trên exe: `suite` 10. Ca PlayMode trượt 0,12 micromet vì ca test bước trước khi vật cản cắt NavMesh, ghế G sửa ca test | `b4/suite` 10/10 |
| AC-38 | Chờ | Chờ | Chờ | Chờ lần xem mắt cuối trên bản phát hành: `suite` 2 | Không khối hộp, không vật liệu lỗi (`b4/suite` 2 mục, `b4r/walk-*`). Còn lần xem mắt cuối trên bản phát hành |

Đếm: bản 2 đạt 34, chờ 4. Bản 3–3c đạt 35, chờ 3 (AC-25, AC-29, AC-38). Bản 4 đạt 31, hỏng hiếm 2 (AC-17, AC-20), chờ hoặc chưa chạy lại 5 (AC-25, AC-27, AC-28, AC-29, AC-38). Tổng mục kiểm của bản 4: 2.152 đạt, 15 trượt; 8 trong 15 là lỗi của bộ kiểm, đã sửa và chạy lại thì đạt.

**Bản 5 đạt 31, hỏng mức thấp 2 (AC-17, AC-20), chờ 5 (AC-25, AC-27, AC-28, AC-29, AC-38).**

## 4. Lỗi

| Mã | Mức | Triệu chứng | Nhóm bản 3 | Bản 4 | Bản 5 |
|---|---|---|---|---|---|
| L-11 | **Cao** | Đứng ở một số chỗ (mép sạp, kệ, thùng xe) thì cả bầy đứng nhìn mà không đánh. Bản 3b: 33/126 chỗ, bản 3c: 28/126 (`b3c/repaired`) | Còn | Hết: 0 chỗ an toàn ở ba bộ vật cản, seed 1, 3, 5 (`b4/safe-*`) | Hết: 0 chỗ an toàn (`b5/safe-1`) |
| L-12 | Vừa | Phím E cạnh công tắc đôi khi thành băng bó cho bot, mất túi: 4/120 lần | Hết ở 3c: 120/120 đúng | Chưa chạy lại | Chưa chạy lại, có trong hàng đợi 5.1 |
| L-13 | Vừa | Tường và đồng đội cháy trắng khi soi đèn pin gần | Hết ở 3b: 234 hướng nhìn, xấu nhất 3,4 % ảnh | Còn nhẹ: 4,7 % ảnh khi soi tường ở khoảng 1 m | Còn nhẹ: 5,4 % ảnh ≥ 240 ở góc xấu nhất (`stage-P04_P02-way-04.png`) |
| L-14 | Vừa | Khung hình dài trong phút đầu: tới 3.592 ms ở giây 21 (`b3w/again`), lúc ổ đĩa đang bận | Chưa tách được khỏi ổ đĩa | Chưa tách được, đo khi máy rảnh | Chưa tách được, đo khi máy rảnh |
| L-15 | Thấp | Thanh độ sáng gần như không đổi hình | Hết ở 3c | Hết: 0,173 → 0,382 khi kéo từ 0 tới 100 (`b4/safe-1`) | Hết (`b5/safe-1`) |
| L-16 | Thấp | Tiếng tiếp đất −40 dB, chìm dưới tiếng nền −37 dB (`b3c/feel`) | Còn | Chưa đo lại | Chưa đo lại, có trong hàng đợi 5.1 |
| L-17 | Thấp | Chữ trong ô tên ở màn "Chơi cùng bạn" không thấy khi ô đang được chọn | Còn | Còn | Chưa chạy lại, có trong hàng đợi 5.1 |
| L-18 | Thấp | AC-17: một con sinh ra ở 43 m với 21,9 % thân trong tầm nhìn; 1 trong khoảng 17.000 lần sinh. Trên năm cảnh chặng dày hơn: 43 trong 88.953 lần lộ quá 5 % thân, nhiều nhất 42 %, đều là bot nhìn (ghế T đo ngoài Unity, QA chưa đo lại) | – | Có, để 5.1 | Không thấy lại: 0 lần trong 40 chặng và 13 trận nhanh |
| L-19 | Thấp | AC-20: con đang đuổi đứng ép vào tường 10–12 s ở vài góc. Nguyên nhân: coi như đã qua đỉnh góc khi còn cách 0,45 m. Bản vá đã thử: lâu nhất 14,4 → 5,2 s trên 40 chuyến | – | Có (4/229 trận), để 5.1 | Có: 2 trong 10 chuyến, 10,9 s tại (17,54; 107,74) ở `Stage_P02_P01` và 12,6 s tại (−20,86; 55,94) ở `Stage_P03`. Nhánh `corner` của ghế T đã sửa góc thứ nhất |
| L-20 | Vừa | Tay cháy sáng ở bến xe và cạnh bộ đàm: 22–23 % điểm ảnh của tay ≥ 225 (mốc 3 %); cột dù cạnh bộ đàm cũng cháy (`b4v/aimed`) | N3 | Có, giao d1 | Hết: 0,0 % điểm ảnh của tay ≥ 225 ở mọi ảnh, sáng trung bình cao nhất 148 (`b5/arms.txt`). Cột dù cạnh bộ đàm vẫn cháy |
| L-21 | **Cao** | Tệp `CFG_Boss.asset` giữ số bầy cũ 16/20/24 trong khi mã mới dùng 36/45/54: trùm chỉ gọi 4–16 con. Bắt được trước khi dựng exe | – | – | Hết: exe đọc đúng số mới (`b5/config` 2/2) |
| L-22 | Vừa | Trong trận trùm, bot lấy túi cứu thương cạnh người chơi đang thiếu máu và không có túi (vỡ AC-13) | – | – | Hết ngoài trận trùm; trong trận trùm là ngoại lệ lead duyệt |
| L-23 | Vừa | Khi cửa phòng an toàn đóng, zombie đứng ở ngưỡng cửa biến mất trước mắt đội ở 4–7 m: 25 lần trong 60 chuyến (ghế C đếm ngoài Unity). `StageFlow.ClearHorde` xóa cả bầy đúng tick cửa bắt đầu đóng | – | – | Có, thấy trên exe (`b5t/trip/trip-doorstep-0.png`, `-1.png`). Đã sửa trong mã 5.1: con đứng ở cửa ngã chết |
| L-24 | Thấp | Cửa cuốn phòng an toàn mở và đóng trong đúng một khung hình: `GateSystem.Set` đặt tiến độ thẳng thành 1 hoặc 0 (đọc mã) | – | – | Có, thấy trên exe, cùng cặp ảnh. Đã sửa trong mã 5.1: cửa trượt 0,5 s |
| L-25 | Vừa | Trùm khựng thì loa hở trên lưng là chỗ bắn, nhưng HUD không chỉ ra loa nào: người mới bắn nhầm chỗ | – | – | Có. Đã sửa trong mã 5.1: khung quanh loa hở |
| L-26 | Vừa | Phòng an toàn không nói phải bấm Tab để chọn thẻ và bầu thẻ; chơi một mình thì chờ mãi | – | – | Có. Đã sửa trong mã 5.1: bảng tự mở, mục tiêu nêu tên phím, 45 s không bầu thì tự chốt |
| L-27 | Thấp | Con đặc biệt đặt sẵn từ nhịp đầu đứng trong tầm nhìn hoặc gần hơn 18 m (vỡ AC-17) | – | – | Có: 14 lần vào chặng trong 10 chuyến, 2/12 trận nhanh. Đã sửa trong mã 5.1; ghế G đo 40 seed: 0 con gần hơn 18 m |
| L-01, L-02 | Vừa | Thước ngắm súng trường che mục tiêu; shotgun khi ngắm có găng tay méo | Hết | Không thấy lại | – |
| L-03 | Thấp | Bước chân của mình quá nhỏ | Hết: −33 dB, nền −37 dB | – | – |
| L-04 | Thấp | Bot không chờ đủ máu trước khi gọi cứu hộ | Hết: 10/10 seed | Chưa chạy lại | Chưa chạy lại |
| L-05 – L-10 | Thấp | Biển cổng 2, đèn công tắc, góc tối W02, chữ dính ở 1280×720, VSync và DLL thừa, công tắc đèn pin | Hết | Không thấy lại | – |

Ghi chú nhỏ:
- N1: khi người chơi đứng yên cả trận, 2 lần sinh để lộ 6–9 % dáng zombie ở 28,5 m (`b3/extra`). Phép thử năm tia của thiết kế vẫn đạt.
- N2: cột ô cạnh bộ đàm cháy sáng nhẹ; khói xanh dày trong vùng cứu hộ.
- N3: tay và súng bạc trắng trong đúng khung hình bắn ở sân bến xe (`b3c/walk-rifle-1/5-holdout.png`).
- N4: đáy vỏ đạn bay là đĩa vàng phẳng; màn tải chưa có tranh.
- N5: 63 góc nhìn có trung bình 9,7 % ảnh gần đen, nhiều nhất 54 % (W08 nhìn về tây). Xem ảnh thì vẫn đọc được đường đi.
- N6 (bản 5, chữ): dòng nhắc "Giữ [E] Chưa đóng được, còn người ở ngoài" không nên có chữ "Giữ"; nhãn cầu dao bị cần gạt che; dòng "nghỉ lần chót" trên bản đồ chạm hình đầu lâu; biển "PHỞ BÒ TÁI" che dấu của "TẠP HÓA CÔ MẬN" ở `Stage_P04_P02`; ban công và chậu cây che biển "BẾN XE BẾN SƯƠNG".
- N7 (bản 5, cảnh): hộp cầu dao nằm đè lên cửa chớp (`Stage_P02_P01`) và lên cửa ra vào (`Stage_P01_P02`); thùng xốp gần như trắng; vào chặng thì người chơi quay mặt vào tường.

Hai điều cần nói thẳng về phép đo của QA:
- Lượt quét chỗ đứng đầu tiên bỏ sót những chỗ đã biết. Bộ quét được viết lại rồi mới dùng số.
- QA từng hạ ngưỡng của mục thanh độ sáng từ 1,2 xuống 1,1 và vì thế che mất L-15. Ngưỡng đã trả lại và siết thêm.

## 5. Cân bằng so với CB (04 mục 11.2)

Đây là việc chỉnh số, không phải lỗi. Số in đậm nằm ngoài mục tiêu. Mỗi cột đo trận 6 bot cùng một cách.

| Mã | Mục tiêu | Bản 2, 30 seed | Bản 3c, 30 seed | Bản 4, 30 seed (giờ giữ 240 s / 210 s) |
|---|---|---|---|---|
| CB-02 Tỉ lệ thắng của bot | 40–60 % (lead chốt) | 47 % | 47 % (14/30) | 50 % / 53 % |
| CB-03 Trận thắng dài | 480–720 s | **362 s** | 510 s | 511 / 504 s |
| CB-05 Hạ mỗi phút, đi đường / cầm cự | 25–45 / 70–100 | 36 / 98 | 29 / 94 | 33 / **109** và **111** |
| CB-06 Tổng hạ khi thắng | 330–460 | **473** | **494** (lead đã ghi nhận) | **570** / **567** (lead chấp nhận: roguelite thêm bầy) |
| CB-08 Số lần gục khi thắng | 3–8 | 8 | 8 | 6 / 6 |
| CB-09 Cứu được / số lần gục | 65–85 % | 66 % | **59 %** (trận thắng 86 %) | **63 %** / 65 % (trận thắng 90 / 92 %) |
| CB-10 Đạn dự trữ lúc gọi bộ đàm | 30–60 % | **62 %** | **62 %** | 46 % |
| CB-11 Chu kỳ trước cứu hộ | 2–4 | **1,0** | 2,0 | 2,0 |
| CB-12 Bầy bị hoãn quá 10 s | < 15 % | 0 % | 0 % | 0 % |
| CB-16 Đưa bot về | ≤ 2 mỗi trận | 0 | 0 | 0 |

- Mọi trận thua đều xảy ra trong lúc cầm cự, khi cả đội gần hết đạn súng chính.
- CB-04, người chơi đứng yên (`b3/extra`): bot trụ 6,5–10,6 phút, trung bình 9,3; mục tiêu 5–9 phút.
- **Người chơi vội thua hết.** Mọi lượt kịch bản chạy thẳng tới bộ đàm mà đi trọn trận đều thua (3b seed 1, 2; 3c seed 1, 2, 4, 6). Gọi bộ đàm ở giây 113–118 thì phải cầm cự đủ 240 s, và cả đội không nhặt thùng đạn nào.

## 6. Phần roguelite (ngoài 38 tiêu chí M1)

### 6.1 Bản 4, trên exe: lát 1

| Mã | Nội dung | Kết quả |
|---|---|---|
| RT-01 | Tắt roguelite thì giống hệt bản trước | Đạt: 10/10 trận trùng băm (`b4s/off`) |
| RT-02 | Cùng seed chạy hai lần | Đạt: 6/6 (`b4s/twice`) |
| RT-03 | Chia thẻ: không trùng, đúng độ hiếm | Đạt: 8/8 mục |
| RT-04 | 10 thẻ: luật, giá, trần | Đạt: 75/75 mục |
| RT-05 | Phiếu cả đội, tủ đồ | Đạt: 49 mục; 1 mục trượt là lỗi của bộ kiểm, lặp lại thì đạt |
| RT-06 | Nón Bảo Hiểm, Kẹo Kéo, Ma-nơ-canh | Đạt: 26/26 mục |
| RT-07, CR-08 | Bot khắc chế ba con | Đạt: 95–100 %; trung vị 6,2 s từ lúc vào tầm tới lúc chết |
| RT-08 | Còi gọi | Đạt: 6/6 mục |
| RT-10 | Ba bộ vật cản, vật phẩm, tủ | Đạt: 11/11 sau khi sửa bộ kiểm; chỗ hẹp nhất 1,65 m |
| RT-11 | Bot thắng 45–60 %, trận 480–600 s | Đạt: 50 %, 511 s (giữ 240 s); 53 %, 504 s (giữ 210 s) |
| Giao diện thẻ | Bảng thẻ, tủ, phiếu bằng phím và chuột | Đạt: 37/37 mục (`b4s/rogue-ui`) |
| RT-09, PF-01, PF-02 | Mạng, ngân sách mô phỏng và hình | RT-09: test của lead. PF: chờ máy rảnh |

- Con đặc biệt gần như không gây sát thương cho đội bot: điểm yếu thật của thiết kế, không phải lỗi (lead ghi nhận).

### 6.2 Bản 5, chạy ngoài Unity: luật, trùm, chuyến đi

Mô phỏng bằng mã thật của game trên hình học và sàn đi được đọc từ scene, không có hình, tiếng và khung hình thật. Kết quả trên exe ở mục 6.3.

Bộ luật đầy đủ: 225/225 mục đạt trên hình học của scene thật (mã `run` 02:25, tệp `.tmp/qa/out/bench/rules-0236.txt`).

| Mã | Phải đạt | Đo được |
|---|---|---|
| BT-01 | Tắt khóa thì trùng băm bản trước | Ghế T đo 20/20; QA chỉ đọc kết quả |
| BT-02 | Cùng seed cùng trận, khác seed khác lịch gọi bầy | Đạt: hai lượt trùng tới bước cuối, ba seed ba trận khác nhau |
| BT-03 | Hạ trùm 45–65 %; trung vị 150–240 s; không trận nào quá 420 s; mỗi loa 1–3 lần khựng | Đạt, trận nhanh: 57 % trên 500 seed (gộp số của ghế T và QA); 174 s, dài nhất 242 s; 100 % |
| BT-04 | Khựng đầu ≤ 45 s ở ≥ 90 % trận; người dụ gục có người thay ≤ 5 s | Đạt: 100 %, trung vị 7 s; thay sau 0,3 s |
| BT-05 | Trong vòng điện không trúng sóng; 10.000 lần hất không ai lọt sàn | Đạt: 0 lần trúng; 10.002 lần, 0 lỗi |
| BT-06 | Người chơi bỏ máy sau khi gọi, 5 bot vẫn hạ trùm ≥ 35 % | Đạt: 52/100 |
| GT-01 | Còi Ông Gác không xong ≥ 70 %; đẩy ngắt 100 %; không gọi lại trong 25 s | Đạt: 91 % (đội bot), 79 % (người cẩn thận); 20/20; 25,0 s |
| GT-02 | Dấu có hô: bot đổi mục tiêu ≤ 0,5 s, không bỏ người đang cứu | Đạt |
| GT-03 | C02–C06: luật, giá, trần; mỗi thẻ lệch tỉ lệ thắng ≤ 15 điểm | Đạt: 23/23 luật; lệch nhiều nhất 7 điểm trên 100 seed |
| CT-01, CT-02 | Ghép chặng, bìa đường, mang đồ qua chặng, người chết trở lại | Đạt 39/39 luật. Trên exe: mục 6.3 |
| CT-03 | Cả chuyến 20–40 % (lead: 30–38 %), 1.260–1.620 s, ≤ 2 lần đưa về mỗi chặng, không kẹt cửa | Đạt: 146/400 = 36,5 % (sai số 32–41; seed 1–200 của ghế T, 301–500 của QA, QA tự đọc cả hai tệp); lượt thắng 1.544 s; nhiều nhất 1 lần; 0 cửa kẹt. Trùm trong chuyến 147/381 = 38,6 %, trung vị 171 s, dài nhất 275 s. Số chốt của trùm: bầy 36/45/54, cuối chuyến ×1,11 |
| NT-01, HT-01 | Gói mạng; ngân sách hình, nhận ra trùm ở 25 m | Xem mục 6.3 |

Trận nhanh có trùm theo kiểu người chơi: cẩn thận 45 % (300 seed của ghế T; QA 42/100); vội 63 %, bỏ máy sau khi gọi 51 %, đứng yên từ đầu 0 % (100 seed mỗi kiểu). Số "cẩn thận" và "vội" trong bản nháp trước 03:15 bị bỏ: người giả lập của QA không nhìn thấy trùm, đã sửa và đo lại.
- **Chuyến đi dồn hết sức ép vào trùm.** 238 trong 254 chuyến thua là ở chặng trùm; 384 trong 400 đội tới được chặng đó. Việc cho 5.1.
- **Chạy thẳng một mạch thì xong chuyến trong 12 phút mà không mất gì.** Người giả lập dẫn 5 bot, 100 seed mỗi kiểu:

  | Ai dẫn đội | Thắng cả chuyến | Rơi ở chặng 1 / 2 / 3 / trùm | Lượt thắng dài |
  |---|---|---|---|
  | 6 bot (400 seed) | 36,5 % (32–41) | 1 / 4 / 11 / 238 | 1.544 s |
  | người cẩn thận | 23 % (16–32) | 3 / 2 / 12 / 60 | 1.575 s |
  | người ngắm kém | 20 % (13–29) | 7 / 2 / 14 / 57 | 1.611 s |
  | người vội | 29 % (21–39) | 0 / 0 / 0 / 71 | **714 s** |

  Lời hứa 20–30 phút một lượt chỉ đúng với người đi chậm. Ghế T sửa ở 5.1.
- AC-20 trong chuyến đi: 6 trong 400 chuyến có một con đứng ép góc tường 10–15 s (L-19).
- AC-17 (L-18) tái hiện được ngoài Unity: con zombie lộ một dải dọc 12–24 cm bên phải trục thân qua đầu tường `Wall Z104 27.8`; năm điểm dò của `VisibilityCheck` nằm ở 0 và ±30 cm nên lọt khe. Đề nghị thêm hai điểm ±15 cm, ghế T làm ở 5.1.
- **Người vội lợi hơn người cẩn thận.** Cùng một kiểu người, tới bộ đàm lúc 92 s thắng 63/100, tới lúc 288 s thắng 45/100. Hai tủ thẻ trên đường không giúp thắng (42/100 có mở, 98/200 không mở). Trùm không mạnh lên theo phút và cuộc gọi nạp đạn cho mọi người tới 70 %, nên đi đường không có lãi. Bản 4 thì ngược lại (17–47 %). Việc cho 5.1.
- **Lệch so với AC-13, lead duyệt 27/12 (03:00):** trong trận trùm, thùng đạn cạnh người chơi đang thiếu chỉ được giữ 6 giây, rồi bot cần đạn được lấy (người chơi đang nhìn nó thì vẫn giữ). Thiết kế M1 ghi nhường không giới hạn thời gian. Túi cứu thương giữ luật cũ. Đã đo cả hai: 6,15 s và không ai lấy trong 25 s.
- Đứng yên từ đầu trận thì đội không bao giờ tới bộ đàm, vì người thật còn sống thì bot không mở cổng (AC-32). Lead giao C cho 5.1: 20 giây không thao tác thì bot tạm cầm nhân vật.

### 6.3 Bản 5, trên exe: trùm, Ông Gác, chuyến đi, mạng

Tên lượt là tệp trong `.tmp/qa/out/<bản>/`.

| Mã | Kết quả trên exe | Bằng chứng |
|---|---|---|
| BT-02 | Đạt: 3/3 trận trùng nhau tới bước cuối | `b5/bots-boss` so với `b5t/bots-again` |
| BT-03 | Khớp với số ngoài Unity: bot thắng 8/12 trận nhanh, trận thắng 508 s. Mẫu nhỏ, kết luận vẫn dựa vào 500 seed ở mục 6.2 | `b5/bots-boss` |
| BT-04, BT-05 và luật trùm | Đạt: 46/47 mục; mục trượt là một lần trùm đứng yên 5,9 s tại (6,52; 31,37) | `b5/cards`, `b5t/boss` 37/38 (mục trượt là lỗi bộ kiểm) |
| BT-06 | Chưa kiểm trên exe; ngoài Unity đạt 52/100 | – |
| GT-01, GT-02, GT-03 | Đạt: 52/52 mục | `b5/cards` |
| CT-01, CT-02 | Đạt: ghép cửa 27 cách mỗi chặng, mang đồ qua chặng, lưu rồi tắt game rồi chơi tiếp | `b5t/stages` 52/54 (2 mục trượt là lỗi bộ kiểm), `b5/trip-r1` 68/69, `b5/trip-r1-again` 8/8 |
| CT-03 | Đạt: thắng 4/10 chuyến, lượt thắng 1.533 s, 0 lần đưa bot về, không kẹt cửa; trùm chết sau 167 s | `b5t/trips` |
| NT-01 | Đạt với hai máy (19 mục) và sáu máy: khách nhận 8,4 KB/s, giây nặng nhất 12,6; gói dài nhất 1.194 trên 1.200 byte; 0 gói bị bỏ; vị trí lệch trung bình 0,2 cm | `b5t/trip2`, `b5/net6` |
| HT-01 | Đạt theo ảnh: nhận ra trùm ở 25 m; bốn trạng thái vòng đèn phân biệt được khi ảnh xám. Ông Gác ở 25 m và ngân sách hình: chưa kiểm | `b5t/boss/boss-25m.png`, `circle-*.png` |
| Lời thoại | Đạt: 6/6 mục | `b5/barks` |
| Quay phim | Đạt: 1.200 ảnh cho đúng 20,00 s | `b5/film` |
| Giao diện thẻ và chuyến đi | Đạt: 67/67 mục và các lượt `trip` | `b5/rogue-ui`, `b5t/trip` |

- **Gói 1.194 byte là do thiết kế.** Phần không tách được đi trước, zombie lấp phần còn lại tới trần 1.200, con nào chưa vừa thì đi ở gói sau. Kiểm ngoài Unity trên mã 5.1: 45/45 đạt; thế giới đầy nhất có phần không tách được là 616 byte (`.tmp/qa/out/bench/packets-0645.txt`).
- **Vì sao `holdout` thiếu xác khi đo AC-29:** xác tan sau 7 s, bot hạ 5,3 con mỗi giây nên không bao giờ quá 37 xác. Mã 5.1 giữ xác trong lúc đo, như 03 mục 5 yêu cầu. Ngoài Unity: đủ 40 xác từ giây 11–15.

## 7. Chưa kiểm được hoặc chỉ kiểm không có hình

- Các lượt `bots` và `trips` (tỉ lệ thắng, AC-14, AC-17 đến AC-20) chạy không cửa sổ, mô phỏng nhanh hơn thật.
- Số ở mục 6.2 và phép kiểm gói mạng đầy nhất chỉ chạy ngoài Unity: mã thật của game, không có hình và tiếng.
- Hai máy và sáu máy ở đây là nhiều tiến trình trên cùng một máy tính. Chưa thử qua mạng thật.
- Số khung hình và thời gian tải QA đo lúc máy bận chỉ để tham khảo, không dùng cho AC-25 và AC-29.
- CB-01 và CB-07 cần người chơi thật, QA không đo được.
- Cảm giác tay, mức thú vị và âm thanh qua loa thật chưa có người thử; QA chỉ đo bằng số và ảnh.

## 8. Bản 5.3 trên exe (27/12/2026, exe dựng xong 16:15)

**Trạng thái: dừng lúc 17:29 theo lệnh lead, để máy dựng 0.5.5.** Đã chạy 115 phép: 114 đạt, 1 trượt do bộ kiểm; không thấy lỗi chặn. Ca nhanh, không đo tốc độ khung hình. Năm phần chưa chạy trên 5.3 chuyển sang 0.5.5 (mục 9).

5.3 thêm so với 5.1: nói chuyện theo khoảng cách, giao diện và phụ đề tiếng Anh, đổi 20 phím, tay cầm, sửa hình năm chặng. Bản 5.2 không có exe riêng.

| Phần | Đạt / trượt | Ghi chú | Tệp trong `.tmp/qa/out/` |
|---|---|---|---|
| Cấu hình trong exe | 3 / 0 | 1.512 số, chỉ `Roguelite.foundGuns` khác mã, đúng ý định | `b53/config.json`, `.tmp/lead-check/config53.txt` |
| Đổi phím và mở lại game | 43 / 0 | 20 phím, phím trùng thì đổi chỗ, phím cấm bị từ chối, về mặc định | `b53/rebind.json`, `rebind-again.json` |
| Hai thứ tiếng trên mọi màn hình | 45 / 1 | Mục trượt do bộ kiểm: coi dòng giấy phép tiếng Anh ở Ghi công là chữ sai | `b53/tongue.json` |
| Ngôn ngữ ở lần mở đầu, 6 kiểu tệp cài đặt | 12 / 0 | Máy mới, từ 5.1, tiếng Anh, tệp lạ, tệp hỏng, tham số dòng lệnh | `b53/start-*.json` |
| Lần chơi đầu, mở lại, tệp cài đặt hỏng, tệp của bản 4 | 11 / 0 | Chơi một mình không mở cổng mạng nào (593 lần nhìn) | `b53/player*.json` |
| Một chuyến: đêm, thẻ, chặng, lưu, tắt, chơi tiếp | chưa chạy | Chuyển sang 0.5.5 | `b53/trip.json` |
| Hai máy nói với nhau; máy bản 5.1 bị từ chối | chưa chạy | Chuyển sang 0.5.5 | `b53/voice.txt` |
| Gói tin lạ từ khách đã sửa game | chưa chạy | Chuyển sang 0.5.5 | `b53/mean2.txt` |
| Sáu bot đi hết chuyến | chưa chạy | Chuyển sang 0.5.5 | `b53t/trips.json` |
| Nâng cấp từ 5 và 5.1 | chưa chạy | Chuyển sang 0.5.5 | `b53/upgrade.txt` |

Lỗi thấy ở 5.3:

| Mã | Mức | Triệu chứng | Ở 5.5 |
|---|---|---|---|
| L-41 | Thấp | Bảng Chuyến Hôm Nay viết dính "27/12(hôm nay)" | Đã sửa trong mã |
| L-42 | Thấp | Cài đặt: hàng có mô tả từ hai dòng trở lên thì chữ chạm đường kẻ (Trợ ngắm; Voices, Team chatter) | Đã sửa trong mã |
| L-43 | Thấp | Ghi công bản tiếng Anh còn một câu tiếng Việt "Giọng nói trong game do máy tạo" | Đã sửa trong mã |
| L-44 | Thấp | Tay zombie sát đầu nòng cháy trắng khi bắn (`b53/best/best-4-boss-12m-1.png`) | Đã sửa trong shader, chờ so ảnh trên exe |

## 9. Bản 0.5.5 (bản cuối, 27/12/2026)

**Trạng thái: chờ exe.** Phần dưới đây đã chạy ngoài Unity, trên mã cuối và trên tệp cảnh mà Unity ghi ra.

### 9.1 Đã chạy ngoài Unity

| Phần | Kết quả | Cách chạy |
|---|---|---|
| Sáu bot đi hết chuyến trên hình học cảnh thật, 160 hạt giống mỗi đêm | Dạo Đêm thắng 118/160 = 74 % (66–80); Đêm Thường 70/160 = 44 % (36–51); không chuyến nào kẹt | `.tmp/qa/t/walk/balance.sh`, số ở `trips160/` |
| Đồ dày cảnh dưới 2,6 m có vật lơ lửng không | 0 trên 9 cảnh | `loose.py` |
| Đồ có che chỗ phải dùng không (cần gạt, hộp đồ, tủ, cầu dao, cửa an toàn, thẻ đường) | 0 trên 252 chỗ | `hide.py` |
| Bot và zombie có đi xuyên đồ không, 24 chuyến, 93 chặng | Thân bot nằm trong đồ 0,19 % thời gian, zombie đang đuổi 0,04 %; lối đi chính không ai xuyên | `summary.py` |

### 9.2 Lỗi thấy trước khi có exe

| Mã | Mức | Triệu chứng | Trạng thái |
|---|---|---|---|
| L-45 | Thấp | Bot đứng trong đồ ven tường ở đầu chặng (x ±3,7, z 0,5) | Đã sửa, đã kiểm trên cảnh thật |
| L-46 | Thấp | Dây phơi lơ lửng cách lan can 0,41 m | Đã sửa, đã kiểm trên cảnh thật: 0,02 m |
| L-47 | Thấp | 92/521 dây phơi và 146/645 tay đỡ dây điện treo trước tường không có ban công | Đang sửa trong lượt dựng cảnh lần chót |
| L-48 | Thấp | 16 tấm chữ trên tường bị vỏ xe hoặc gương cắt tóc che | Đang sửa trong lượt dựng cảnh lần chót |
| L-49 | Thấp | Mọi nhà mang số "7/12" (739 biển trên 9 cảnh); 182/245 nhà có hai số khác nhau, 44 nhà hai biển đè lên nhau | Đã đưa lead tệp ảnh sửa một ô: `.tmp/qa/t/sign/T_Env_Signs_BC.png` |

## 10. Bản 0.6.0 "Mở Đường Máu / Dead Way Out" (28/12/2026)

Ba thay đổi lớn: 13 vũ khí, 3 loại đạn và 6 món đồ nhặt trên bản đồ thay cho màn chọn súng; cửa cuốn đi qua được ngay khi thân vừa lọt; tên mới.

### 10.1 Bài kiểm tự động

| Phần | Kết quả |
|---|---|
| EditMode trong Unity, 2.290 bài, mã lúc 16:53 | 2.289 đạt, 1 hỏng: `RogueNetTests.AGunTakenByAClientLiesThereForEverybody`. Lỗi của bài kiểm (bot lấy súng trước khi máy khách vào phòng), đã sửa |
| EditMode ngoài Unity, mã cuối với ba số độ khó mới, 2.292 bài | 1.875 đạt, 3 hỏng, 414 bài cần engine nên không chạy ở đây. Ba bài hỏng là do bài kiểm ghi cứng ngòi nổ 1 giây hoặc chỉ đúng với một số seed; đã sửa, hai lớp đó đạt 41/41 |
| PlayMode | Chạy ngay trong bản exe cuối, mở như người chơi mở: **96/96 đạt**, 0 lỗi trong nhật ký, 360 giây (phòng chơi chung 6/6, cửa cuốn 4/4, giao diện 69/69, chuyến đi nhiều chặng 5/5, BOT chơi trọn trận 4/4, màn chơi 6/6, vật cản 1/1, chỗ đứng an toàn 1/1). Mục canh ngôn ngữ nêu 8 dòng có dấu tiếng Việt trong bản tiếng Anh, đều là tên riêng (Bầu Sô, cô Mận, tên người chơi thử) và tên tiếng Việt của game in nhỏ dưới tên tiếng Anh, không phải lỗi. Hai lớp chưa chạy lại với bản này: `DeterminismTests` (so hai lần chạy cùng seed) và `PresentationIsolationTests` (mức đồ họa không đổi trận) |

### 10.2 Độ khó với kho đồ mới

Sáu bot đi hết chuyến trên hình học cảnh thật, mã và cấu hình hôm nay (`.tmp/qa/t/walk60/can-bang.sh`).

| Đêm | 0.5.5 (160 chuyến) | Đồ mới, số zombie cũ | Đồ mới, số chốt |
|---|---|---|---|
| Dạo Đêm | 74 % | 92 % (37/40) | 72 % (29/40) |
| Đêm Thường | 44 % | 70 % (28/40) | 40 % (16/40) |
| Thức Trắng | không đo | 21 % (5/24) | 9 % (3/32), đo khi `runChorusScale` còn là 1,15 |

- Bỏ hết đồ dọc đường thì Đêm Thường về 50 % (12/24): chính đồ nhặt làm đội mạnh lên, không phải súng lúc đầu.
- Đã chỉnh: `Roguelite.spawnMultiplier` 1,15 → 1,3; `Boss.runChorusScale` 1,04 → 1,2; `Gear.grenadeFuse` 1 → 0,35 giây, vì bầy đang chạy đã ra khỏi tầm trước khi lựu đạn nổ. Số zombie sống cùng lúc không đổi, nên tải máy không đổi.
- Không chuyến nào kẹt. Mỗi chuyến bot nhặt khoảng 5,7 áo, 5,4 bom xăng, 5,3 lựu đạn, 2,6 dây pháo, 7,7 hộp đạn đặc biệt, và bắn 10 loại súng. Súng phóng lựu và ổ quay bot không lấy, để lại cho người chơi.

### 10.3 Trên exe

Bản Windows cuối, dựng xong lúc 19:18 ngày 28/12 (2.396 MB). Lượt `arsenal` (game thật, phím và chuột thật, 130 giây): **35 đạt, 0 hỏng, nhật ký không có lỗi**. Đã xem cả 16 ảnh của lượt này.

- Cả sáu người bắt đầu với mã tấu và súng lục.
- Mọi món nằm trong màn đều đi bộ tới được, hiện đúng tên và nhặt được bằng **E**.
- Tám vũ khí mới cầm, ngắm, bắn trúng, nạp đạn được; súng bắn tỉa có ống ngắm.
- Lựu đạn, bom xăng, dây pháo ngắm và ném được bằng **G**.
- Cửa cuốn đang lên: ngồi chui qua sau 9,7 giây, khi mới hở 1,45 m; đứng đi qua sau 13,3 giây, khi hở 2,0 m. Cửa mở hết mất 20 giây.
- Chữ trên màn hình không bị cắt khi mang đủ áo giáp, đồ ném và đạn đặc biệt.

Lượt đầu, trên bản dựng 17:30, có 4 mục hỏng. Một là lỗi thật: lựu đạn nổ chậm nên bầy đang chạy đã ra khỏi tầm, sửa bằng ngòi 0,35 giây. Ba mục còn lại là cách kiểm sai (so tên có chữ hoa, đếm phát trúng thay vì số con bị hạ).

### 10.4 Lỗi thấy khi xem hình, đã sửa trong bản cuối

| Mã | Lỗi | Cách sửa |
|---|---|---|
| L-50 | Ở chặng đầu, tấm bạt bày súng nằm đè lên hai thau trái cây (cả 9 cảnh chặng). Bộ đặt đồ chỉ nhìn vật có khối va chạm, mà thau thì không có | `LootPlacer` đọc cả hình của mọi vật trong cảnh. Đã đặt lại ở 10 cảnh và chụp hình từng cảnh: bạt trống, mỗi khu 10–12 chỗ dọc đường |
| L-51 | BOT lấy hết súng trên bạt sau 10 giây, người chơi chưa kịp xem | BOT chờ tới khi mọi người chơi gần đó có súng, lâu nhất 30 giây (`botMatDelay`). Hai bài kiểm mới |
| L-52 | Đi sát cột dù ở chợ thì cột cháy trắng vì đèn pin và chớp súng | Đèn giảm tiếp ở gần dưới nửa mét; chớp súng của người chơi cũng tính cột |

### 10.5 Chưa kiểm

- Âm thanh mới chỉ đo bằng máy, chưa có người nghe.
- Bản macOS chưa chạy trên máy Mac thật.
- Chưa có số tốc độ khung hình hợp lệ với đồ mới. Một lượt đo ở góc chợ rộng với 150 zombie được trung bình 80 fps, 1 % thấp nhất 44 fps, nhưng lúc đó chương trình khác chiếm 43 % CPU nên không tính (0.5.5 đo lúc máy rảnh: 129 và 78). Tải vẽ gần như không đổi: 7.172 lệnh vẽ so với 7.111, 3,47 triệu tam giác so với 3,50 triệu.

## 11. Bản 0.6.1: ngắm bằng một lần bấm (28/12/2026)

Bấm chuột phải để ngắm, bấm lại để thôi, không phải giữ nữa. Trạng thái nằm ở `SightLatch`; luật trận và giao thức mạng không đổi. Cò tay cầm vẫn là giữ.

- Tự thôi ngắm khi chạy, đổi vũ khí, giơ đồ ném, mở menu, gục hoặc chết. Nạp đạn chỉ tạm hạ súng, nạp xong súng lên lại. Trong phòng nhiều người, 12 giây không đụng phím chuột thì thôi ngắm, để người bỏ máy vẫn được BOT thay.
- EditMode ngoài Unity: 8 bài mới của `SightLatch` cùng các lớp về phím, phòng chờ và giao diện, 171 đạt, 0 hỏng, 5 bài cần engine nên không chạy ở đây.
- Trên bản Windows dựng xong lúc 21:37, bấm bằng chuột ảo: lượt `click` 7 đạt, 0 hỏng; lượt `arsenal` 35 đạt, 0 hỏng; nhật ký không có lỗi.
- Lượt `arsenal` đầu có một mục hỏng do cách kiểm: nhắm vào một điểm cố định nên mũi tên duy nhất của nỏ lọt giữa hai zombie. Nay nhắm vào một con.
- Bản macOS dựng từ cùng mã nguồn lúc 22:39: có đủ mã mới, mọi thư viện có cả Intel lẫn Apple Silicon, 252 mục trong chữ ký đều khớp. Chưa mở trên máy Mac thật.
- Chưa chạy lại bộ PlayMode cho 0.6.1.

## 12. Bản 0.6.2: sửa các lỗi nhỏ còn lại (29/12/2026)

Danh sách lấy từ 32 mục hỏng của đợt kiểm 0.5.5 trên exe. Mỗi mục được truy tới chỗ gây ra trong code trước khi sửa.

| Mã | Lỗi thấy được | Nguyên nhân | Cách sửa |
|---|---|---|---|
| L-53 | Kính xe cứu hộ là những mảng vàng phẳng | Mỗi tấm kính chỉ có một màu sáng | Hình nội thất riêng cho từng ô kính, dựng bằng `tools/blender/coach_inside.py`: hai dãy ghế, rèm, giá hành lý, bác tài, biển "CỨU HỘ". `CoachWindows` đặt hình cách mặt kính 1 cm, sau gạt nước và khung |
| L-54 | Cửa sổ sáng đèn của nhà ngoài phố bị tối trong bản 0.6.0 và 0.6.1 | Vật liệu đặt cờ `None`; shader của URP chỉ giữ phát sáng khi có cờ của đèn, nên tắt lúc đọc tệp | `LitPicture` đặt cờ `RealtimeEmissive`, dùng chung cho kính xe. Lỗi này thấy lúc làm L-53, chưa có trong danh sách |
| L-55 | Đường yên tĩnh ở chặng 3 có 4 túi cứu thương thay vì 5 | Hai túi hứa thêm được chọn sau cùng, khi khu trước cổng đã hết chỗ | `MatchLayout` chọn phần đã hứa trước, hết chỗ thì sang khu kế tiếp. 100 seed trong bài kiểm mới |
| L-56 | BOT đứng lọt trong két chai ở cửa đầu của `Stage_P04_P06` | Góc trống dành cho đội chỉ khai cho `Stage_P04_P02` | Khai cho mọi chặng bắt đầu bằng P04, dựng lại cảnh đó |
| L-57 | Chữ mở khóa thẻ nghề có thể rơi thêm một dòng và tràn ô ở cửa sổ 1280×800 | Ô chữ rộng đúng bằng câu chữ, nên lệch chưa tới 1 px cũng xuống dòng | Ô chữ rộng hết khung, câu ngắt dòng cố định |
| L-58 | Chữ "Stranded" chạm biểu tượng ở bảng kết quả tiếng Anh, 1280×720 | Cột tình trạng hẹp | Thêm 20 px cho cột đó, bớt ở hai cột khác |
| L-59 | Thẻ ai cũng có bị đóng dấu "mới" sau khi lên từ hồ sơ rất cũ | Hồ sơ cũ không ghi các thẻ khởi đầu | Khi đọc hồ sơ, thẻ khởi đầu luôn coi là đã xem |

Ba mục là báo động giả của chính bài kiểm, game không sai, nay đã sửa bài kiểm: hộp đạn ở đường kẹt xe "không tới được" (bài kiểm hỏi lúc cổng đầu còn đóng), "được mời nhập xác khác" (bài kiểm chỉ làm nhân vật gục nên bot cứu dậy) và "hai chữ chạm nhau" ở bảng kết quả (bài kiểm không tính phần đệm 40 px của ô). Lượt `jobs` trước đây luôn dừng giữa chừng vì tìm nút "Trận nhanh" trong khi menu lúc đó chỉ có nút "Chơi"; nay chạy hết.

Giao thức mạng lên 14 vì cách xếp túi cứu thương được mỗi máy tự tính: **0.6.2 không vào chung phòng với 0.6.1**. Chuyến đang lưu từ 0.6.0 trở lên vẫn chơi tiếp được.

### 12.1 Tốc độ khung hình

Đo trên bản Windows cuối (dựng xong lúc 01:16 ngày 29/12), GTX 1660 SUPER, i5-11400F, 1920×1080, mức đồ họa Cao, tỉ lệ dựng hình 0,86, luôn có 150 zombie và 6 nhân vật. Mỗi lượt đo 60 giây. Mốc AC-29: trung bình từ 60 fps, 1 % thấp nhất từ 45 fps, ba lượt hợp lệ cho mỗi góc.

Mỗi ô là trung bình / 1 % thấp nhất, trong ngoặc là phần CPU mà chương trình khác chiếm.

| Góc nhìn | Lượt | Lượt | Lượt | 0.5.5, lượt thấp nhất, máy rảnh |
|---|---|---|---|---|
| Chợ nhìn rộng | 118,3 / 65,9 (18 %) | 119,2 / 63,8 (15 %) | 106,9 / 45,0 (26 %) | 129 / 78 |
| Bầy zombie áp sát | 147,4 / 107,6 (10 %) | 140,2 / 75,9 (17 %) | 145,9 / 101,5 (11 %) | 139 / 114 |
| Trận cố thủ có trùm | 165,5 / 85,0 (15 %) | 164,3 / 89,8 (14 %) | 160,3 / 81,3 (16 %) | 169 / 111 |

**AC-29: đạt ở cả ba góc.** Đây là số hợp lệ đầu tiên kể từ khi có đồ nhặt trên bản đồ.

- Máy không rảnh hẳn trong lúc đo. Theo luật đo, lượt đạt luôn được tính vì máy bận chỉ làm số thấp đi; lượt dưới mốc chỉ tính khi chương trình khác dùng không quá 10 % CPU. Có hai lượt dưới mốc bị loại theo luật này: bầy áp sát 130,3 / 31,5 và chợ nhìn rộng 111,1 / 39,9, lúc chương trình khác chiếm tới 73 % và 59 % CPU trong vài giây.
- Trừ lượt chợ thứ ba, tám lượt hợp lệ còn lại chỉ có 0 đến 15 khung hình chậm hơn 16,7 ms trong 7.000–9.900 khung hình.
- Lượt chợ thấp nhất vừa đúng mốc (45,0) cũng là lượt bị chiếm CPU nhiều nhất. Muốn so chính xác với 0.5.5 thì phải đo lại lúc máy rảnh.
- Tải vẽ gần như không đổi: chợ nhìn rộng 7.173 lệnh vẽ (0.5.5: 7.111). `settings.json` và `profile.json` của người chơi không đổi sau khi đo.

### 12.2 Đã kiểm

- Biên dịch mọi phần: 0 lỗi. EditMode ngoài Unity, bốn lớp dính tới chỗ sửa (chặng, sơ đồ trận, hồ sơ, nghề): 60 đạt, 0 hỏng. Hai lớp có bài mới: đường yên tĩnh giữ đúng lời hứa trên 100 seed, và thẻ ai cũng có không bị gọi là mới.
- `tools/check-light.py`: cả 11 cảnh vẫn dùng được ánh sáng đã nướng.
- Trên bản Windows cuối: `bus` 8 đạt, 0 hỏng; `jobs` tiếng Việt 1280×800 và tiếng Anh 1280×720, mỗi lượt 26 đạt, 0 hỏng. Nhật ký không có lỗi. Đã xem ảnh xe vào bến và bảng kết quả của cả hai thứ tiếng.
- Trên bản dựng ngay trước đó (sau nó chỉ đổi chữ thẻ nghề và kính góc xe): `dress` 4 đạt, 0 hỏng và `jam` 5 đạt, 0 hỏng, đều trên `Stage_P04_P06`.
- Bản macOS dựng từ cùng mã nguồn lúc 09:57 ngày 29/12: Unity trả mã 0, 6 tệp máy đều có cả Intel lẫn Apple Silicon, 252 mục trong chữ ký đều khớp.
- Cảnh xe vào bến trong hai phim và ảnh README quay lại bằng bản này, trong một trận 6 BOT thắng.

### 12.3 Chưa kiểm

- Bộ PlayMode chạy lần cuối ở 0.6.0 (96/96), chưa chạy lại cho 0.6.1 và 0.6.2.
- Bản macOS nào cũng chưa chạy trên máy Mac thật.
- Âm thanh và tay cầm thật chưa có người thử.

## 13. Bản 0.7.0: mã phòng, Karaoke Ngõ Nhỏ, Cúp Điện, đồ họa mới (29–30/12/2026)

### 13.1 Có gì mới

| Phần | Nội dung |
|---|---|
| Chơi khác mạng | Mã phòng 8 ký tự, không cần VPN, không cần tài khoản. Hai máy tìm nhau qua STUN (Cloudflare, Google) và hộp thư ntfy.sh rồi nối thẳng với nhau bằng UDP |
| Mã hóa | Mọi gói tin và tiếng nói: X25519, HKDF-SHA256, ChaCha20-Poly1305 |
| Đổi chủ phòng | Chủ phòng thoát hoặc rớt mạng thì người kế nhiệm mở lại phòng cùng mã, chơi tiếp từ đầu chặng |
| Khu mới | Karaoke Ngõ Nhỏ (P07): 200 mẫu riêng, 8 dàn loa bật được để dụ zombie, hai chặng `Stage_P02_P07` và `Stage_P05_P07` |
| Đường mới | Cúp Điện: ba chặng ban đêm không có điện, chỉ còn trăng và đèn pin; trạm điện ở xa bật lại được |
| Đồ vật | 251 mẫu mới từ 168 món miễn phí, cho dùng thương mại; danh sách ở `ASSET_MANIFEST.csv`, giấy phép ở `LICENSES.md`. Mỗi chặng có khoảng 1.500 món (0.6.2: khoảng 1.100). Màn trận nhanh `Level_M1`, trước chưa có lớp trang trí này, nay dùng chung |
| Tường, mặt đường | 10 bản quét đúng cỡ thật thay bản cũ bị kéo giãn; mặt đường ướt, vũng nước, khói bụi quanh đèn |
| Sáu nhân vật | Lưới mới (LOD0 khoảng 22–24 nghìn tam giác, trước 7–10 nghìn), quần áo có nếp, tóc có sợi, mỗi người một bộ đồ mang |
| Zombie | Vẽ lại bốn thân và bảy con đặc biệt, miệng há, áo rách; zombie thường có thể mang ba lô, bao, túi chéo, tạp dề |
| Bóng đổ từ đèn đường | Người và zombie đứng gần đèn đường nay đổ bóng thật lên đường, tường, đồ vật và lên nhau; bóng sắc ở chân, mờ dần ra xa. Trước chỉ có một vệt tròn mờ dưới chân, vì đèn đường là ánh sáng nướng sẵn. Mức Vừa: 2 đèn cùng lúc, Cao: 3, Rất cao: 4, Thấp: không có |
| Ánh đèn trên người | Đèn đường nay chiếu lên người, zombie, súng và tay đúng từ phía nó treo, có viền sáng khi đèn ở sau lưng. Trước chỉ có ánh sáng chung quanh nên thân người trông phẳng |
| Màu phim | Cân bằng trắng nghiêng về lạnh, bớt một phần năm sắc cam: tường, đường và da không còn cùng ngả màu mù tạt dưới đèn natri |

### 13.2 Lỗi tìm ra và đã sửa trong lúc ghép

| Mã | Lỗi | Nguyên nhân | Cách sửa |
|---|---|---|---|
| L-60 | Trời mưa: `NullReferenceException` mỗi khung hình ở lớp khói bụi | Camera vẽ bản đồ mái nhà cho mưa chỉ có chiều sâu, không có ảnh màu | `StreetAirFeature` và `StreetMirrorFeature` bỏ qua camera chỉ có chiều sâu |
| L-61 | Không dựng được hai cảnh karaoke: `Kr_Cabinet has no slot KrNeonPink` | Phòng cháy đổi màu cả những mặt mà mẫu không có | `KaraokeArt.Put` chỉ đổi mặt có thật |
| L-62 | Khoảng 580 món mới mỗi cảnh được đặt nhưng không vẽ ra | Lưới gộp không có khung bao nên camera tưởng nó nằm ngoài hình | `LevelDress` đặt khung bao cho lưới gộp |
| L-63 | Ảnh pháp tuyến của đồ mới nặng 560 MB | Quy tắc cỡ ảnh chỉ chạy lúc nhập lần đầu | Hạ còn 2048 cả trong quy tắc lẫn trong `.meta` |
| L-64 | Chữ neon, tivi, dải LED của khu Karaoke đen thui | Vật liệu đặt cờ phát sáng `None` nên URP tắt phát sáng khi đọc tệp (cùng lỗi với L-54) | `KrKit` đặt cờ `RealtimeEmissive` |
| L-65 | Phòng karaoke chỉ sáng trần, sàn và ghế gần đen; phòng cháy đen hẳn | Đèn hắt khe trần chiếm hết ánh sáng; tranh tường cháy gần đen tuyệt đối | Các đèn khác sáng gấp đôi, thêm 11 đèn mềm rọi xuống, tường cháy đổi sang màu bồ hóng |
| L-66 | Phòng hát có quầy hàng chợ, phố ít xe máy | Bộ đặt đồ chọn theo diện tích, không theo công năng phòng | Phòng hát không nhận hàng chợ; xe máy được đặt trước các đồ khác |
| L-67 | Xe máy đổ giữa đường vẫn là mẫu cũ | Bộ thay đồ bỏ qua mọi món nằm nghiêng | `HqSwap.Lying` đặt xe mới nằm đúng tư thế do sức nặng của nó, điểm thấp nhất chạm đất |
| L-68 | Lưới gộp của 14 cảnh nặng 730 MB trong Git LFS | Tệp `_Dress.asset` lưu dạng chữ | `DressMeshes` cho Unity lưu dạng nhị phân, còn khoảng một nửa |
| L-69 | Màn trận nhanh chỉ nhận 171 món, trong khi các chặng có khoảng 1.500 | Danh sách tường chỉ có sau khi dựng khối, mà lớp trang trí được đưa một bản vẽ mới tinh chưa có tường | `LevelBuilder.PlanM1WithWalls` đưa bản vẽ đã có tường |
| L-70 | Hai ảnh nền menu dính hình nộm màu hồng | Công cụ chụp thử `EnvShots` để lại hình nộm trong cảnh đang mở, `KeyArt` mở lại cùng cảnh đó thì Unity không đọc lại từ đĩa | `EnvShots.Capture` chụp xong thì mở cảnh trống |
| L-71 | Tủ ngăn kéo gỗ dán màu sáng lạc giữa đồ cũ | Mẫu gốc là nội thất mới | Nhuộm sang màu gỗ cũ ngay trên ảnh vật liệu, ghi vào `tools/blender/hq_table.py` để dựng lại vẫn ra màu đó |
| L-72 | Người đứng ngược sáng đen kịt, chỉ còn cái bóng | Ánh sáng quanh người lưu ở dạng một dải sóng hài, đèn mạnh sau lưng thì phần âm của nó trừ luôn ánh trời ở phía khuất | `GzLampBody` trả lại phần bị trừ và cộng một phần mười ánh đèn hắt lại từ mặt đường |
| L-73 | Ảnh chụp trong Editor dính mảng tường của cảnh mở ngay trước đó | Bộ vẽ thường trú của URP chỉ bỏ cảnh cũ ở khung hình kế tiếp, công cụ thì mở cảnh rồi chụp ngay | `SceneKit.OpenForPicture` khởi động lại bộ vẽ đó trước khi mở cảnh; bảy công cụ chụp ảnh đều dùng. Trong game không có lỗi này |
| L-74 | Hai chặng karaoke: `NullReferenceException` mỗi khung hình, đèn màu chạy theo nhạc không hiện | `CombatVfx` chỉ tìm chỗ đứng của mắt khi trời mưa, phòng karaoke hỏi chỗ đó cả lúc tạnh | Tìm mắt trước khi vẽ mưa lẫn đèn karaoke; chưa có camera thì bỏ qua |
| L-75 | Đầu ruồi súng trường cháy trắng khi zombie áp sát | Đèn pin đặt cách mắt 0,3 m nên chỉ cách đầu ruồi nửa mét; lúc đám đông tới gần chùm sáng nở rộng và rọi thẳng vào đó | `GZ_HandheldLit` coi mọi chùm sáng cách súng ít nhất một mét |
| L-76 | Bài thử phòng theo mã dừng giữa chừng | Lỗi của bài thử: máy chủ phòng vào trận ngay khi có người, máy khách chưa kịp xem phòng chờ; hàm ghi tình trạng lại hỏi phần mô phỏng mà máy khách không có | Chủ phòng chờ máy khách báo đã xem xong; `QaCore.Describe` chạy được trên máy khách |
| L-77 | Đèn lồng giấy sáng đều một màu như nhựa, cả phần gỗ cũng sáng | Ảnh phát sáng chính là ảnh màu của giấy | `tools/blender/hq_lantern_glow.py` tính ánh sáng của bóng đèn lên mặt trong tờ giấy: sáng cạnh bóng, sẫm dần về hai đầu, nan tre tối |
| L-78 | Gỗ và băng đạn của súng trường đỏ như nhựa | Mẫu gốc gần như chỉ có một màu đỏ, vân gỗ quá mờ | `tools/blender/_seasoned.py`: vân rõ hơn, màu gỗ đánh vec-ni và nhựa bakelite cũ |
| L-79 | Tóc đen, nón lá và vai áo của zombie ngả xanh, kể cả trong phòng sáng đèn | `GZ_ZombieLit` có một viền sáng lạnh cố định, thêm từ trước để dễ thấy zombie trong tối; `GzLampBody` trừ phần của đèn theo từng kênh màu nên phần còn lại dư màu xanh | Viền lấy màu của ánh sáng quanh nó; phần còn lại giữ đúng sắc mà lưới ánh sáng ghi được |
| L-80 | Bản macOS đầu tiên của 0.7 báo dựng xong nhưng thiếu 2 trong 22 biến thể của `GameZombie/BodyLit`, là shader vẽ người sống sót | Máy hết bộ nhớ giữa chừng nên trình biên dịch shader bị ngắt; Unity chỉ ghi lỗi vào nhật ký rồi vẫn báo thành công | `PlayerBuilder` đọc lại lời báo của lần dựng, có dòng `Shader error in` thì coi là dựng hỏng. Dựng lại thì đủ 22 biến thể |

### 13.3 Cảnh dựng và ánh sáng

- 14 cảnh chặng, trong đó 5 cảnh mới: `Stage_P02_P07`, `Stage_P05_P07` (karaoke), `Stage_P02_P01_Dark`, `Stage_P04_P06_Dark`, `Stage_P04_P02_Dark` (cúp điện).
- Nướng sáng trên GTX 1660 SUPER: cảnh karaoke 16 phút, mỗi cảnh cúp điện 3,4 phút. Cảnh cũ không phải nướng lại vì đồ mới nằm ngoài phần nướng.
- Đo độ tối dọc đường ở ba cảnh cúp điện, không bật đèn pin: 52 chỗ đứng, 1 chỗ người cách 15 m chỉ lộ 31 % thân (mốc 33 %), các chỗ còn lại nhìn rõ. Không chỗ nào quá nửa khung hình đen.

### 13.4 Tốc độ khung hình

Đo trên bản Windows dựng xong lúc 18:43 ngày 30/12, GTX 1660 SUPER, i5-11400F, 1920×1080, mức đồ họa Cao, tỉ lệ dựng hình 0,86.

**Từng con phố**, khoảng 95 zombie quanh người chơi (`kiem-07.sh pho`). Mốc: trung bình từ 60 fps, 1 % thấp nhất từ 45 fps.

| Phố | Trung bình | 1 % thấp nhất |
|---|---|---|
| `Stage_P01_P02` | 93 | 35 |
| `Stage_P01_P05` | 94 | 62 |
| `Stage_P02_P01` | 100 | 78 |
| `Stage_P02_P01_Dark` | 106 | 51 |
| `Stage_P02_P07` | 100 | 74 |
| `Stage_P03` | 107 | 68 |
| `Stage_P04_P02` | 90 | 68 |
| `Stage_P04_P02_Dark` | 97 | 74 |
| `Stage_P04_P06` | 88 | 54 |
| `Stage_P04_P06_Dark` | 90 | 58 |
| `Stage_P05_P01` | 91 | 58 |
| `Stage_P05_P04` | 91 | 69 |
| `Stage_P05_P07` | 93 | 63 |
| `Stage_P06_P02` | 91 | 60 |

13 trong 14 phố đạt cả hai mốc. `Stage_P01_P02` trung bình 93 fps nhưng 1 % thấp nhất chỉ 35. Đây là phố đầu tiên được mở sau khi bật game; ở bản dựng ngay trước đó cùng phố này được 46. Chưa tìm nguyên nhân; nghi là lúc nạp lần đầu.

**AC-29**, ba góc nặng nhất với 150 zombie, 70 giây mỗi góc (`tools/perf-gate.py`):

| Góc | 0.7.0: trung bình / 1 % thấp nhất (CPU chương trình khác dùng) | 0.6.2 (ba lượt) |
|---|---|---|
| Chợ nhìn rộng | 85,0 / 49,3 (28 %) | 107–119 / 45–66 |
| Bầy zombie áp sát | 95,8 / 65,4 (25 %) | 140–147 / 76–108 |
| Trận cố thủ có trùm | 114,9 / 66,4 (24 %) | 160–166 / 81–90 |

Cả ba góc đều trên mốc 60 / 45, nhưng mỗi góc mới đo **một lượt**; `tools/perf-gate.py` đòi ba lượt nên AC-29 của 0.7.0 chưa được chấm. So với 0.6.2, trung bình chậm hơn khoảng 20–35 %. Nhiều khả năng do bóng đổ từ đèn đường, nhân vật nhiều chi tiết hơn và khoảng 400 món đồ thêm ở mỗi cảnh; chưa tắt riêng từng thứ để đo. Lúc đo, chương trình khác dùng 24–28 % CPU (lần đo 0.6.2: 10–26 %).

### 13.5 Đã kiểm

- Biên dịch mọi phần: 0 lỗi, 0 cảnh báo mới. EditMode ngoài Unity, cả bộ 2.483 bài: 2.035 đạt, 1 hỏng, 1 bỏ qua, 446 bài cần Unity nên không chạy. Bài hỏng là `LoadingPictureTests`, vì lúc đó chưa có ảnh chờ của khu Karaoke; có ảnh rồi chạy lại riêng bài này thì đạt.
- `tools/check-light.py`: cả 14 chặng và `Level_M1` đều dùng được ánh sáng đã nướng.
- Sổ giấy phép: `tools/asset-library.py` và `tools/check-ledger.py` đều đạt (372 món của người khác, 294 món có mặt trong game, 117 dòng ghi công).
- Mạng, ngoài Unity: 569 bài đạt. Hai chương trình qua Internet thật (STUN của Cloudflare và Google, ntfy.sh) vào phòng sau 3,8 đến 5,3 giây; chủ phòng rớt thì người kia mở lại phòng sau 21 giây.
- Trên bản Windows: hai bản chạy trên cùng máy, qua hộp thư Internet thật. Chủ phòng 7 điểm đạt, máy khách 15 điểm đạt, 0 lỗi: gõ mã rồi vào phòng chờ sau 3,5 giây, vào trận, chủ phòng bị treo thì máy khách làm chủ phòng mới và đội chơi lại từ đầu chặng, chủ cũ được báo **Phòng đã có chủ mới** và chọn sang phòng đó hay ở lại.
- Trên bản Windows: mỗi chặng trong 14 chặng được mở, thả 100 zombie, chụp một ảnh; nhật ký 0 lỗi (bản dựng trước: 3.114, xem L-74). Đã xem từng ảnh.
- Cả 13 vũ khí cầm trên tay và phố treo đèn lồng đã được xem trên ảnh chụp trong Editor.
- `settings.json` và `profile.json` của người chơi trong `Builds/Windows` không đổi sau khi dựng và kiểm.
- Bản macOS dựng trên Windows: 0 lỗi shader, mỗi shader của game có đủ biến thể như bản Windows, mọi tệp trong app khớp chữ ký. Tệp zip của cả hai bản mở lại được, từng tệp khớp mã kiểm.

### 13.6 Chưa kiểm

- Mã phòng giữa hai nhà thật. Hai bộ định tuyến đều thuộc loại khó (NAT đối xứng) thì không nối thẳng được; game báo **Không nối được hai máy** và chỉ cách khác.
- Chơi hết một chuyến bằng tay người trên bản 0.7. Các trận thử là BOT chơi hoặc bài kiểm bấm phím.
- Bộ PlayMode chạy lần cuối ở 0.6.0, chưa chạy lại cho 0.7.
- Chưa bản macOS nào chạy trên máy Mac thật.
- Âm thanh khu Karaoke và tay cầm thật chưa có người thử.
- Hai phim giới thiệu, ảnh cửa hàng và một phần ảnh README vẫn quay từ bản 0.6.2. Sáu ảnh README đã quay lại bằng bản này: hẻm, phòng an toàn, mưa, bãi giữ xe, karaoke, cúp điện.
- Còn một món chưa vừa mắt: tủ ngăn kéo (`DrawerCabinet`) đặt trong hẻm đã nhuộm màu gỗ cũ (L-71) nhưng mặt gỗ vẫn quá sạch.
