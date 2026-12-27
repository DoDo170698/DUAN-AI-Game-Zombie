# Tiểu liên và mã tấu: mã luật (`.tmp/ws/rain`, gộp sau bản 5)

Khóa `Roguelite.foundGuns`, mặc định **tắt**. `ConfigBuilder.OfferGuns()` tự bật khi cả hai mô hình có trong `Assets/GameZombie/Art/Weapons/Weapon_{Smg,Machete}`. Tắt khóa và tắt mưa: 24 chuyến và 40 trận băm trùng `rain-base`.

## Luật
- Mỗi chặng tối đa một tiểu liên (60 %) và một mã tấu (50 %), nằm ở chỗ thuốc/đạn mà seed không dùng (`MatchLayout.Guns`); đồ khác không đổi chỗ. Không còn chỗ trống thì không có.
- Nhặt là đổi: súng cũ nằm lại đúng chỗ, còn nguyên đạn, đổi lại được. Vũ khí theo sang chặng sau. Tiểu liên có 100 viên dự trữ khi nhặt; hộp đạn thêm 100.
- Tiểu liên: 34 sát thương, 900 phát/phút, băng 40, giảm sát thương từ 10 đến 25 m còn 40 %, không xuyên, tiếng ồn 40 m.
- Mã tấu: 55, 100 nhát/phút, tối đa 3 con trong 2,1 m và 100 độ, đẩy lùi 0,5 m, tiếng ồn 8 m; không ngắm, không nạp, tường chặn.
- Bot: đổi sang tiểu liên khi súng còn ít đạn; chỉ lấy mã tấu khi gần hết đạn, và rút ra khi zombie trong 3 m, còn lại dùng súng lục.
- Mạng: loại súng 3 bit, khối `WorldLayout.Gun`, giá trị lạ bị từ chối, máy khách chỉ biết loại súng nằm đất. `NetProtocol.Version = 8` (replay 6, coop 7).

## Số đo
Giây để hạ 6 zombie, ngắm chuẩn:

| | đứng yên 6 m | 12 m | 25 m | chạy tới từ 8 m |
|---|---|---|---|---|
| Súng trường | 1,7 | 1,8 | 5,6 | 1,7 |
| Tiểu liên | 1,2 | 2,3 | quá 30 | 1,2 |
| Shotgun | 4,8 | 13,9 | quá 30 | 3,2 |
| Mã tấu | | | | 4,8 |

Cả 6 bot cùng một loại súng, 24 chuyến mỗi dòng (bot, 5 cảnh chặng thật; sai số khoảng ±20 điểm):

| | thắng cả chuyến | ngã ở trùm |
|---|---|---|
| Súng trường | 13/24 | 9,1 |
| Tiểu liên | 9/24 | 11,3 |
| Shotgun | 4/24 | 14,1 |
| Mã tấu | 3/24 | 14,6 |

Đội thường: khóa tắt 7/24, khóa bật 20/48. Trong 185 chặng có 118 tiểu liên và 101 mã tấu; bot lấy 61 và 26 lần.

## Phải làm khi gộp
- Ghế góc nhìn thứ nhất: `WeaponArtBuilder.Describe`, tay một bên, dáng chém. Thiếu nhánh thì vũ khí mới hiện ra hình súng ngắn.
- Ghế âm thanh: `CombatAudio` đang mượn tiếng súng trường và tiếng đẩy.
- QA: `.tmp/qa/bench/level/StageLevels.cs` phải bỏ qua trường `[NonSerialized]` (đã nhắn).
- Ghế G: `RunShortcut.To` và `RunDirector.BeginAt` thêm `RunVariant` trước `road`, xem `.tmp/ws/replay`.
- `rain-base` cũ hơn `run`: gộp ba bên với `run` sau khi `run` đóng.

## Chạy lại
`bash .tmp/run-c/rain/t.sh GunTests`, `bash .tmp/run-c/rain/hash.sh`, `bash .tmp/run-c/rain/guns.sh <tên> "Roguelite.foundGuns=1" 1-24 [sáu tên súng]`.
