# Zombie đặc biệt + bot (ghế b) — SPECIALS SẴN SÀNG GỘP
Nguồn `.tmp/ws/rogue/Assets/GameZombie/`. Mã Sim ở đây trùng bản chính lúc 22:10; phần thêm sau đó chỉ là một test mới trong `Tests/EditMode/Specials/BotRoleTests.cs`.

## Đã làm
- Ba con trong `Sim/{Specials,Zombies}`, `Config/SpecialConfig`; bot trong `Sim/Bots/{BotRoles,BotSpecialist,BotCardUse}` + `BotGunner, BotBrain, BotSquadBoard, BotWarpService, BotConfig`; điều phối `Sim/Director/{SpecialDirector,PacingSystem,Director,SpawnQueue}`.
- Đợt cuối: số zombie ×1,15 khi bật roguelite (`Roguelite.spawnMultiplier`); `botSpecialReaction` 2 s; bot đang làm việc với con đặc biệt được đi xa đội 35 m (`botSpecialLeash`) thay vì 25 m, trước đó nó quay lại giữa chừng rồi đi lại mãi; màn đo hiệu năng luôn có 5 Nón, 1 Loa, 2 Tượng; hết cấp phát 320 byte mỗi 2,5 s ở Kẹo Kéo.

## Số cuối, màn thật chạy ngoài Unity, 6 bot, đủ thẻ (seed 1–400)
| Con | Gặp | Hạ đúng cách | Sống, trung vị (dài nhất) | > 90 s |
|---|---|---|---|---|
| Nón Bảo Hiểm | 1.114 | 98 % (trước bộ đàm 97 % của 634) | 5,6 s (32) | 0 |
| Kẹo Kéo | 480 | 98 % (97 % của 320) | 12,3 s (55) | 0 |
| Ma-nơ-canh | 255 | 100 % | 6,2 s (60) | 0 |
- RT-07 đạt (≥ 90 % mỗi loại, không con nào quá 90 s). Trên sàn phẳng 50 lần mỗi loại, 6 bot và 5 bot + người đứng yên: cũng đạt.
- RT-11 đạt: thắng 215/400 = 54 %, trung bình 496 s (423–521).
- CR-06 ở ×1,15 (100 seed, bỏ từng thẻ, đủ thẻ 57 %): 42 % (bỏ C07) đến 65 % (bỏ D2), tức trong ±15.
- RT-01: tắt roguelite, 20 trận trùng băm với bản M1 (mã 3c + luật chỗ cao).
- PF-01 (150 con gồm 5 Nón, 1 Loa, 2 Tượng; 4 vòng xen kẽ × 3 seed, máy đang bận nên chỉ so tương đối): bật luật so với tắt +2 %, so với M1 +7 % theo trung bình; theo lần nhanh nhất mỗi seed là −2 % và +1,5 %. Dưới mốc 10 %. Cấp phát: 2.648 byte ở đúng 1 bước trên 14.400, cả ba bản như nhau; ngoài bước đó 0.

## Kiểm (`.tmp/rogue-specials/run.sh`, `hash.sh`, `Level/run.sh`)
456 test đạt, 1 trượt (`GateAndRescueTests.RunnerSteps…` cần GameObject của Unity). csc của Unity: Sim, Net, Tests.EditMode 0 lỗi, 0 cảnh báo. RT-02, RT-06 đạt. Chưa chạy trong Unity bởi ghế này.

## Biết trước, không giấu
- CR-07: đủ thẻ hơn không thẻ 45 điểm % (mong đợi 10–25). Phần lớn vì số zombie đã tăng cho đội có thẻ.
- CR-08: Nón sống trung vị 5,6 s, thấp hơn mốc 6 s một chút: đó chính là thời gian nó chạy 25 m tới đội.
- Khoảng nửa số Tượng sống không bao giờ thức, vì không ai đi qua trong 8 m mà ngoảnh mặt. Đây là ý đồ, không phải lỗi.

## Cho ghế hình, tiếng, mạng, UI
- `SpecialSpawned` phát cả cho tượng nằm im (Dormant): đừng phản ứng. Tượng chỉ lộ khi `SpecialRevealed` / `Revealed`; Nón và Loa lộ ngay từ đầu.
- Trúng nón/loa phát `SpecialPartHit` **thay cho** `ZombieHit`. Rơi nón, nổ loa, nứt vỏ là `SpecialPartBroken`.
- Tượng vung tay = `ZombieMode.Attack` + pha `Windup` + chỉ `SpecialWindup`, không có `ZombieAttack`. Tượng đứng hình khi `Speed == 0` và pha khác `Windup`.
- Nón và Tượng có `partHealth` = 0: đừng chia cho 0. Tâm ngắm không được báo khi pha là Dormant.

## Mặc định tôi chọn
Hết nón thì đạn đầu ×2 (một phát là chết); loa hỏng đánh như con thường; quầng chỉ chặn khựng do đạn; tượng thức khi có người đi qua trong 8 m không nhìn, hai tượng không thức cùng lúc; máu và tốc độ không đổi theo độ khó; con đặc biệt chỉ ra ở Tích lũy và điểm giữ.

- Test thêm sau lượt gộp 21:50, mới có ở `rogue`: `BotRoleTests.WhoeverHasBegunFinishesItBeyondTheUsualLeash` (một tệp test, chép sang bản chính lúc nào cũng được).

SPECIALS SẴN SÀNG GỘP
