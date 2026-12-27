BARKS SẴN SÀNG GỘP

Lời thoại tiếng Việt của 6 người sống sót, loa phường, bộ đàm và Bầu Sô: chọn người và câu, phát tiếng, phụ đề, cài đặt. Nguồn: `.tmp/ws/run`. Cập nhật 27/12 01:32.

## Tình trạng gộp
01:30: đã so 60 tệp (kèm `.meta`) của phần này, `Assets/` và `run` giống hệt nhau, không còn gì phải chép. Tệp mới: `Client/Audio/Barks/*`, `Client/UI/UiText.Barks.cs`, `Client/UI/Hud/{Portrait,SubtitlePanel,SubtitlePages}.cs`, `Client/Automation/UiTour.Barks.cs`, `Editor/VoiceBankBuilder.cs`, test `{BarkTests,BarkMatchTests,VoiceBankTests}.cs`, `Support/BarkStage.cs`, `InterfaceFlowTests.Speech.cs`.

## Test cần chạy trong Unity
Mỗi dòng là một chuỗi cho `-testFilter`, không có `;` và `|`.

| Chế độ | Bộ lọc | Gồm |
|---|---|---|
| PlayMode | `Speech` | 4 test, 5 ca: phụ đề hiện và tắt được; câu dài nhất cạnh chân dung; hai người nói cùng lúc (cỡ chữ 1080p và 720p); nhịp nói 10 phút trong màn thật |
| PlayMode | `EverySettingHasARow` | 1 test: bốn hàng cài đặt mới |
| PlayMode | `AC37_DisplaySettings` | 1 test: tắt hết lời thoại thì trận không đổi. Nằm trong `PresentationIsolationTests`, nên `Tests\.[DIOLS]` của bản 4 không bắt được |
| EditMode | `Bark` | 54 ca, gồm băm trận và 6 máy |
| EditMode | `VoiceBank` | 16 ca |

Ảnh để xem bằng mắt: `.tmp/test-results/pictures/speech-*.png`; lượt chụp giao diện có `V-01-speech-*` (14 ảnh).

## Hai việc lead hỏi lúc 01:13
1. **Người chơi mới**: Giọng nói 100, Phụ đề bật, Đồng đội nói chuyện "Đầy đủ", Nhân vật của tôi tự nói bật. Test `EverySettingHasItsAgreedKeyAndDefault` đạt. Tệp `settings.json` cũ chưa có các khóa này cũng nhận đúng các giá trị đó.
2. **Hai người nói cùng lúc ở 720p**: trước đó có lỗi. Đo bằng phông của game: 9 trên 340 câu xuống dòng ở 720p, hai bên cùng nói thành 3–4 dòng và đè ô gợi ý. Nay câu dài được chia trang, hiện nối tiếp theo giọng đọc, ngắt ở dấu câu. Mỗi bên luôn một dòng, ở mọi tỉ lệ màn.

Vị trí, tính trong vùng an toàn cao 984 (số lấy từ mã, chưa xem trên màn; 27/12 07:40 đổi vì mọi người nói đều có chân dung, mỗi hàng cao 48):

| Lúc | Phụ đề | Khối gần nhất |
|---|---|---|
| Đang chơi | 880–984 | ô gợi ý hết ở 872; máu bên trái, đạn bên phải cách 16 trở lên |
| Mở bảng thẻ | 206–310 | thanh trùm hết ở 140, cảnh báo hết ở 200, vùng quanh tâm ngắm bắt đầu ở 312, bảng thẻ ở 636 |
| Xem đồng đội | 804–908 | ô "Đang xem" bắt đầu ở 912 |

## Thêm giọng về sau, không sửa mã
1. Đặt tên clip `VO_<người>_<dịp>_<hai số>.wav`; câu gọi tên ai thì thêm `_To<1-6>`. Ví dụ `VO_S1_Reload_07.wav`, `VO_S1_Reload_07_To3.wav`. Người: `S1`–`S6`, `Ward`, `Radio`, `Showman`. Tên dịp: `Client/Audio/Barks/BarkIds.cs`.
2. Bỏ vào `Assets/GameZombie/Audio/Voice/`, thư mục con nào cũng được: mã chỉ đọc tên tệp.
3. Viết chữ vào `tools/audio/voice/lines.json` với cùng `id`. Thiếu bước này clip vẫn phát, nhưng không có phụ đề; Console sẽ nhắc và test `EveryLineCanBeRead` báo hỏng.
4. Chọn `GameZombie/Build Voice Bank` (nhập clip rồi dựng kho). `Build All Content` cũng làm việc này.

- Thu lại một câu: chép đè cùng tên. Tên sai quy tắc thì bị bỏ qua và báo lỗi trong Console.
- Số mới phải lớn hơn số cũ. Mã gọi theo thứ tự các câu của `Announce`, `RadioAnswer`, `RadioWait`, câu `Taunt` thứ ba và ba câu `LureVoice` đầu, nên đừng chèn hay đổi số. Thêm câu cho ba dịp đầu cần sửa mã.
- Giọng từ nguồn khác cần dòng sổ riêng. Dòng TPA-187 dùng `Audio/Voice/**`, nên bộ kiểm sổ sẽ không tự phát hiện là thiếu.

## Cách hoạt động
- `BarkDirector` đọc `GameplayEvent` và `IMatchView`, chọn người và câu bằng băm của seed và nội dung sự kiện. Không gửi mạng, không đổi mô phỏng. Cài đặt của người chơi chỉ lọc ở đầu ra (`BarkVoices`), nên mọi máy vẫn chọn cùng câu.
- Bảng ưu tiên và thời gian nghỉ: `BarkConfig`, tài sản `Config/CFG_Barks.asset`. `CreateMissing` không ghi đè tệp đã có: đổi số trong mã thì xóa tệp đó rồi dựng lại, hoặc dùng `Reset Config To Design` (đặt lại mọi cấu hình).
- Chỗ móc vào tệp cũ: `MatchAudio`, `MatchSession`, `GameShell`, `CombatHud`, `TeamPanel`, `ResultsScreen`, `SettingsScreen`, `GameSettings`, `Palette`, `UiTour`, `ConfigBuilder`, `ProjectBuilder`, `MenuSceneBuilder`.

## Kết quả đo ngoài Unity
Đo trên mã `run` lúc 00:50, sau khi cân bằng làm trận khó hơn; độ dài câu lấy từ clip thật.

| Mục | Mục tiêu | Đo được |
|---|---|---|
| Câu của đội mỗi phút, lúc thường | 6–10 | 6,4 (có một người thật: 6,3) |
| Câu của đội mỗi phút, lúc đông | 12–16 | 15,0 (có một người thật: 14,5) |
| Riêng lúc đánh trùm | | 19,3 |
| Số người nói cùng lúc | 1 + 1 | đúng, kể cả 10 phút sự kiện ngẫu nhiên × 3 seed |
| 6 máy nghe cùng câu, trễ 40–120 ms, mất 1–5 % | cùng câu | 27-12 11:46: giống hệt ở 592/600 trận, xấu nhất 85 % (xem `next.md`) |
| Băm trận khi có và không có lời thoại | trùng | trùng ở cả 8 seed |
| Cấp phát mỗi khung hình (`BarkDirector`) | 0 | 0 byte |

Clip: 340/340 có đủ. Biên dịch bằng DLL Unity: Editor, EditMode, PlayMode 0 lỗi (01:26).

## Khác tài liệu, và lý do
- Chọn câu bằng băm ở mỗi máy, không phải chủ phòng gửi số: theo hợp đồng của lead.
- Phụ đề ở đáy màn, không phải ngay trên lời nhắc: chỗ đó đã có lời nhắc và ô gợi ý.
- Thêm `breathSeconds` 2 s: lúc đông, câu nhỏ (mức 0–1) phải chờ đội im 2 giây. Nhờ vậy trận khó hơn không làm đội nói dày hơn mãi.
- Một người không lặp lại một câu trong 180 s nếu còn câu khác.
- Đổi số để đạt nhịp: `Reload` 50 % và 16 s mỗi người (tài liệu 35 % và 14 s); `LowAmmo` 80 % (60 %); `FoundAmmo`, `FoundMedkit` mức 1, 8 s, 100 % (mức 0, 30 s, 45 %).
- `FriendlyFire` không có sự kiện, nên suy từ băng đạn giảm và hướng ngắm: khoảng 13 câu mỗi chuyến.
- Tiếng loa phường phát ở cột đèn gần nhất vì màn chưa có mô hình loa.

## Chưa kiểm
- Chưa chạy gì trong Unity: ba nhóm test PlayMode ở trên, dựng `VoiceBank.asset`, nghe thử, chân dung lật ngang để nhìn về phía chữ.
- Màn 4:3 cỡ nhỏ (1024×768): mỗi dòng chỉ chứa khoảng 34 ký tự kể cả tên, câu dài nhất chia 4 trang.

## Thấy khi chạy test, không thuộc phần này
`CardTextTests.TheNumbersFollowTheConfig` sẽ hỏng trong bản 5: thẻ D5 nay viết "gấp đôi", dòng 75 của test vẫn chờ "gấp 2 lần".
