# Mưa Lớn: tiếng
Nguồn `.tmp/ws/rain-audio`, gốc so sánh `.tmp/ws/rain-audio-base` (= `run` + C + d1). Hiệu của hai cây đúng bằng phần của tôi: 11 tệp sửa, `Client/Audio/RainAudio.cs` và `Tests/EditMode/RainSoundTests.cs` mới, `Tests/EditMode/GunSoundTests.cs`, 34 clip + .meta (35,5 MB).
Gộp C (`rain`) và d1 (`rain-gfx`) TRƯỚC: tôi đọc `IMatchView.Rain`, `RunRules.HearingScale`, `CombatVfx.Rain.Struck`.

## Nghe thấy gì
- Bốn nền theo chỗ đứng, đổi trong 0,45 giây: trời trống, mái tôn, bạt/dù, trong nhà. Cường độ theo `Rain`. Nền đêm cũ còn 25 % khi mưa to; tiếng lẻ (chó, tắc kè, xe xa) tắt.
- Mái lấy từ tên hình (`Awning_Tin`, `Roof_Tin`, `Awning_Tarp`, `Canopy_Tarp`, `Umbrella_Market`, `St_Parasol`) lúc dựng cảnh, vì hình không có collider cho tia bắn lên. Không cấp phát mỗi khung theo cách viết; chưa đo bằng profiler.
- Nước mép mái gần nhất (tối đa 3), ống máng ở góc của một nửa số mái tôn (tối đa 2). Chân người và zombie trên đường trống nghe ướt; dưới mái thì khô.
- Sấm 2 tới 6 giây sau chớp, càng trễ càng nhỏ. Không có chớp nào trong 80 giây (gồm cả giảm nháy) thì có sấm nhỏ.
- Zombie thường nghe được ở 0,6 tầm. Không áp cho: zombie đặc biệt, trùm, Ông Gác, cú vồ, tiếng hú bầy, người.
- Mưa lùi 4 dB khi: đặc biệt sắp ra đòn, Ông Gác thổi còi, trùm sắp phát sóng, thoại quan trọng.

## Bắt buộc sau khi gộp
`AudioBuilder.Build` (13 tiếng mới; thiếu thì `AudioLibrary.Get` ném lỗi khi vào trận), rồi dựng lại các cảnh chặng và `Level_M1` (thiếu thì chỉ mất: không biết mái, không có nước mái/ống máng). Không đụng tệp trong băm ánh sáng.

## Đã kiểm
- Editor, TestsEdit, TestsPlay: 0 lỗi (03:27). `RainSoundTests` 12/12, `StreetSoundTests` 5/5, `Bark` 39 đạt + 4 cần Unity.
- Clip: đỉnh thật ≤ -3,2 dBTP, 0 lỗi. Bốn nền lệch phổ nhau 6,7 tới 11,8 dB. Sổ giấy phép ĐẠT (6 dòng tự làm; bước chân ướt vào dòng TPA-114).
- Tính trên tệp ở hệ số trong bảng, chưa kể lùi 4 dB, tiếng cần nghe hơn mưa (năm dải nổi nhất 400-5000 Hz): dưới mái tôn, chỗ khó nhất: còi Ông Gác 25 m +8, Kẹo Kéo rú 20 m +7, zombie vồ 3 m +6, thoại +13 tới +17 dB; ba chỗ còn lại từ +10.

## Chưa
- Chưa chạy trong Unity: chưa kiểm tên hình khớp trong cảnh thật, chưa nghe chuyển mái, chưa thử `Struck`.
- Chưa đo bản trộn trận thật (`-gz-record-mix` + `tools/audio/measure-mix.py`); con số trên là tính từ tệp, không thay được phép đo này.
- Chưa có người nghe. Nghe trước nhất: mái tôn có nhận ra ngay không, sấm có quá to không, mưa có mệt tai sau 5 phút không.

## Thêm: tiếng tiểu liên và mã tấu (03:36, cùng cây)
- 18 clip từ `tools/audio/found_guns.py`: tiểu liên dựng từ bản thu Carl Gustav M45 (TPA-101, CC0), nạp 1,7 giây; mã tấu vung + bổ từ các nguồn Gravity Sound đã có trong sổ. Sổ đã nối, ĐẠT.
- `CombatAudio.cs`: gộp cả C05 (súng 45 %) lẫn vũ khí mới của C. Khi gộp mà xung đột ở tệp này thì LẤY BẢN CỦA TÔI.
- Loạt 16 phát tính từ tệp: tiểu liên nhỏ hơn súng trường 2,6 dB. Vung mạnh nhất ở 45 ms. Chưa ai nghe, chưa chạy trong Unity.
- `GunSoundTests` 1/1; ba assembly 0 lỗi (03:36).

MƯA (TIẾNG) SẴN SÀNG GỘP
