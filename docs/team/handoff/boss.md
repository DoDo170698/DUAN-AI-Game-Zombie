# Bầu Sô: luật, bot, số (ghế T)
**SỐ TRÙM CHỐT** (27/12, 02:39). Mọi số là mặc định trong `.tmp/ws/run/Assets/GameZombie/Scripts/Sim/Config/BossConfig.cs`. `CFG_Boss.asset` của bản chính còn bầy 16/20/24: xóa để tạo lại từ mặc định.

| Khóa | Pha 1 / 2 / 3 |
|---|---|
| Máu loa | 2.000 / 2.000 / 2.000; lúc khựng nhận ×0,65, ngoài khựng ×0,03 và không vỡ |
| Một lần khựng (8 s) lấy nhiều nhất | 60 % một loa (`shortedMaxShare`): mỗi pha cần ít nhất 2 lần, không nhảy pha được |
| Điệp khúc | 36 / 45 / 54 con, mỗi 40 / 35 / 30 s, pha 3 kèm 1 Nón và sóng đôi. Cuối chuyến đi ×1,11 = 40 / 50 / 60 (`runChorusScale`) |
| Bầy theo số người còn đứng mà hắn nghe trong 30 s | 6 người ×1, 5 ×0,65, 4 ×0,45, ít hơn ×0,25 (`chorusShare`) |
| Vòng đèn | 10 s có điện, hồi 20 s, ba vòng chung cầu chì; vòng vừa dùng nghỉ thêm 15 s; loa 2 vỡ thì cháy một vòng |
| Đạn | gọi cứu hộ: ai dưới 70 % được nạp tới 70 % (`callAmmoShare`); mỗi loa vỡ rơi 2 nửa hộp (`speakerAmmoDrops`) |

## Đo (ngoài Unity, đủ 15 lá, hình học màn thật)
| Đội | Trận nhanh Level_M1 | Cả chuyến 5 màn, chặng trùm qua / cả chuyến thắng |
|---|---|---|
| 6 bot | 283/500 = 57 % | **×1,11 (chốt): trùm 147/381 = 39 %, cả chuyến 146/400 = 36,5 %** (T seed 1–200, QA 301–500). ×1,07: 49 % / 47 %. ×1,15: 31 % / 28 % |
| 1 người cẩn thận + 5 bot | 135/300 = 45 % | chưa đo |
| 1 người vội + 5 bot | 66/100 | chưa đo |
| 1 người đứng yên từ lúc gọi + 5 bot | 51/100 | chưa đo |
Tới được trùm 95 %, nên khung "cả chuyến 30–38 %" và khung "trùm 40–50 %" chỉ gặp nhau quanh 40 %; tôi ưu tiên khung cả chuyến. Độ dốc lớn: thêm 1 % bầy là mất khoảng 2 điểm. Muốn chỉnh độ khó thì chỉ động vào `chorusSize` và `runChorusScale`. 40 chuyến là quá ít để kết luận (cùng số ra 34 % và 52 %).

## Nghiệm thu
| Mã | Kết quả |
|---|---|
| BT-01 | Tắt khóa: 20/20 trận trùng băm với nền `run-g/base2` |
| BT-02 | `BossBotTests.TheSameSeedGivesTheSameFight` đạt; QA kiểm lại đạt |
| BT-03 | 381 trận ở số chốt: hạ trùm trung vị 171 s (162–275), không trận nào > 420 s; số lần khựng trung bình 2,0 / 2,0 / 2,4, trong khoảng 1–3 ở 100 / 100 / 99 %. Gần như mọi trận thua là ở pha 3 |
| BT-04 | Khựng đầu ≤ 45 s: 381/381 (trung vị 8 s, muộn nhất 22 s). Người dụ gục, người khác gọi trong 5 s: 80–88 % (trung vị 0,3–0,7 s); muộn khi mọi người khác đang cứu hoặc giữ C06. Bỏ vai khi người thật làm: đạt |
| BT-05 | Trong vòng điện không dính sóng: đạt. 10.000 cú hất (`PushTests`): không ai xuyên tường hay ra ngoài |
| BT-06 | Người chơi bỏ máy sau khi gọi cứu hộ: QA 52/100, tôi 52 % của 200 (cần ≥ 35 %) |
| Test | 633 đạt, 1 trượt đã biết (`GateAndRescueTests.RunnerSteps…` cần GameObject). Trận trùm 0,07 ms một bước lúc máy rảnh, 0 byte cấp phát mỗi bước |

## C06 "Nín thở"
Nguyên nhân: có C06 thì không thổi còi được; trong chuyến đi cả 6 bot đều nhặt nó nên không ai dụ (hắn theo vai dụ 11 % thời gian). Luật của G trong `BotCards` (bot chừa ít nhất 3 đồng đội thổi được còi) sửa đúng chỗ: nay 80–82 %. Trận nhanh chỉ mở C06: 53 %, không mở: 60 % (100 trận, trong sai số), và số người giữ C06 không làm tỉ lệ thắng đổi theo.

## Luật khác tài liệu gốc (đã sửa 04-game-design.md mục 6.5)
- Mỗi người chỉ tính tiếng to nhất trong 3,5 s, không cộng dồn. Loa chỉ vỡ lúc khựng. Loa vỡ rồi thì điệp khúc kế tới trong nhiều nhất 12 s. Sóng thứ hai cũng báo trước 0,6 s. Xe tới 7 s sau khi hắn chết.
- Trong trận trùm, ĐẠN gần người chơi thiếu đạn chỉ được giữ 6 s rồi bot lấy (`Bot.botBossPickupDelay`); trước đó 5 bot bỏ mốc cả hai nửa hộp. Túi cứu thương giữ luật cũ.

## Cho ghế khác
- UI (G): chưa có dòng báo "được tiếp đạn" lúc gọi cứu hộ, người chơi sẽ thấy đạn tự tăng. Màn: nên có thùng đạn cạnh bộ đàm để người chơi hiểu đạn từ đâu.
- Để 5.1: zombie đứng tới 14 s ở góc tường, bản vá của QA ở `.tmp/qa/snapfix` (đổi đường đi của mọi zombie nên phải cân bằng lại).
- Chưa mở trong Unity lần nào từ ghế này.
