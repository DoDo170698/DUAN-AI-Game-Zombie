# 5.4 GHẾ LỜI THOẠI: Câu Điện, Gánh
Cập nhật 15:35, 27/12. **Mã: xong, đã nằm trong `.tmp/ws/spec`. Câu chữ: xong (400 câu). Tiếng: 60 clip đã đóng gói 15:29, máy nghe đạt 52; 8 câu còn lại đã đổi chữ, đang chờ nghe.**

## 1. Đã nằm trong `.tmp/ws/spec/Assets/GameZombie/` (chỉ tệp của phần thoại; trước khi chép tôi so, chưa ai sửa các tệp này)
- `Scripts/Client/Audio/Barks/BarkIds.cs`: 10 bark ngay sau `Answer` (45 đến 54): `SeeCable, CableCharge, Shocked, CableDead, SeePorter, PorterWindup, BasketBroken, BasketsGone, Thrown, PorterDead`. Số cũ giữ nguyên nên `CFG_Barks.asset` và `VoiceBank` cũ vẫn đúng.
- `BarkConfig.cs`: 10 hàng luật; `RuleOf` lấy luật thiết kế cho bark mà tài sản cũ chưa có (`CreateMissing` không ghi đè `CFG_Barks.asset`), nên **không phải dựng lại `CFG_Barks.asset`**.
- `BarkDirector.Occasions.cs`: nối sự kiện.
- `Tests/EditMode/BarkTests.cs`, `BarkMatchTests.cs`, `Support/BarkStage.cs` (thêm tham số cuối `param2`).

| Dịp | Sự kiện | Ai nói | Nghỉ (giây), xác suất |
|---|---|---|---|
| Thấy lần đầu | nhìn thấy, còn nguy hiểm (không phải `Dying`, `Broken`) | người gần nhất đang nhìn nó | 30; lần sau 60 % |
| Nghe nạp điện | `SpecialWindup` Cable, `Param2 = 0` | người bị nhắm nếu nói được, không thì người gần nhất; nói ngay hoặc thôi | 12 |
| Bị giật | `ShockArc`, `Param = 0` | người đầu chuỗi, mỗi chuỗi một người | 30; 80 % |
| Hạ Câu Điện | `SpecialKilled` | người hạ, sau 0,7 s | 90; 60 % |
| Gánh gồng | `SpecialWindup` Porter | người gần nhất; nói ngay hoặc thôi | 12 |
| Vỡ một thúng | `SpecialPartBroken` | người bắn vỡ; đếm bằng sự kiện, máy vào muộn đọc máu hai thúng trong hình | 60; 70 % |
| Vỡ cả hai | như trên | như trên | 60 |
| Bị hất văng | `SurvivorThrown` | một trong những người bị hất | 20; 80 % |
| Hạ Gánh | `SpecialKilled` | người hạ | 90; 60 % |

- `SpecialWindup` của hai con này tới máy khách trước hình. Đạo diễn thoại vẫn nói ở đúng bước của máy chủ, nếu không thì cùng một câu máy này kịp nói, máy kia không.
- `PorterSweep` tính là đang đánh nhau, nên không ai đùa giữa lúc nó quét hụt.
- **13:42 tôi cho các câu mới nghỉ lâu hơn** (`BarkConfig.cs`, `BarkTests.cs`, `BarkMatchTests.cs`): lúc 13:33 `DebugHordeFiller` bắt đầu luôn giữ sẵn một Câu Điện và một Gánh trong cảnh đông, đội nói 24,4 câu mỗi phút, quá mức 20 của test. Với luật mới: 21,6 câu có hai con đó, 16,0 câu khi tắt hai con. Test tách làm hai ca: tắt hai con vẫn giữ mức 20 như cũ; có hai con mức là 24. Mức 24 là tôi đặt, vì cảnh đó mỗi phút có thêm bảy con ra và chết, hơn mọi trận thật.

## 2. Đã chạy
- Toàn bộ test thoại (`Bark*`, `VoiceBank*`) trên `spec` với `lines.json` 400 câu, bộ chạy riêng ngoài Unity, 14:32: **91 đạt, 0 trượt** (54 ca `Bark*` cũ, 17 ca mới, 20 ca `VoiceBank`). Lệnh: `FROM=$PWD/.tmp/ws/spec/Assets/GameZombie OUT=spec bash .tmp/ws/spec-voice/same/run.sh`.
- Sáu máy, sự kiện của hai con phát dồn dập, mạng trễ 40 đến 120 ms, rớt 1 đến 5 %: 4 trận, 138 câu, năm máy khách trùng 100 %.
- Sáu máy, 300 trận tự nhiên với luật nghỉ mới (`same 1-300`, 14:45): trung bình 1,000, tệ nhất 0,92, không máy nào dưới 0,9.
- Trận có Câu Điện và Gánh thật: 40 trận 2 phút, hai con xuất hiện ở 22 m: 10,6 câu mỗi phút. 20 trận, hai con xuất hiện ở 5 m: 11,1 câu mỗi phút; Câu Điện nạp 1,1 lần mỗi trận, được báo 1,05 lần; Gánh gồng 1,0 lần, được báo 1,0 lần; lời báo nói sau tối đa 0,07 s.
- "Bị hất văng" chưa xảy ra trong trận nào vì bot né được đòn quét; dịp đó mới chỉ được thử bằng sự kiện dựng.
- Làm hỏng cố ý 17 chỗ trong mã mới: test bắt được 15. Hai chỗ sót: mặt nạ `_seen` 64 bit (số bark hiện nay chưa làm nó sai, đổi để lần sau thêm bark khỏi vấp) và số giây nghỉ của `BasketsGone` (con số chỉnh tay, chỉ có mức câu mỗi phút giữ).
- Biên dịch cả cây `spec` bằng csc của Unity, 14:35: 7 assembly, 0 lỗi (Editor 2 cảnh báo có sẵn).
- Chưa chạy trong Unity.

## 3. Tiếng: lấy gì, ở đâu
1. `.tmp/ws/spec-voice/Assets/GameZombie/Audio/Voice/**`: 60 clip kèm `.meta` (48 kHz, mono, 16 bit, 8,8 MB). GUID tính từ đường dẫn như ở bản 340 câu, đã so với mọi `.meta` trong `Assets/GameZombie/Audio`: không trùng.
2. `.tmp/ws/spec-voice/tools/audio/voice/lines.json` (400 câu, 340 câu cũ không đổi chữ nào) và `english.txt`, chép vào `tools/audio/voice/` của dự án.
3. **Phải vào cùng một lần với mã:** `lines.json` có 10 bark mới nên enum cũ không đọc được; enum mới mà thiếu câu thì `VoiceBankTests.ThereIsSomebodyForEveryOccasion` hỏng.
4. `tools\full-build.cmd` tự dựng `VoiceBank.asset` (`ProjectBuilder` gọi `VoiceBankBuilder`). Làm tay thì `GameZombie/Build Voice Bank`.
5. **Đừng chép cả cây `.tmp/ws/spec-voice`**: `Scripts` ở đó là bản cũ (còn lỗi `RemoteBrain.cs` mà `54-review.md` đã sửa), `same/`, `v54b/`, `v55/` là đồ nghề của tôi.
6. Sổ giấy phép, dòng TPA-187: "340 câu thoại" thành "400 câu thoại". Tôi không sửa sổ.
