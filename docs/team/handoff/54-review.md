# Soát chéo mã 5.3 (cây `.tmp/ws/fix53`)

Bắt đầu 12:55, xong 13:20 ngày 2026-12-27. Đường dẫn tính từ `.tmp/ws/fix53/Assets/GameZombie/`.

## Lỗi đã xác nhận và đã sửa

| # | Tệp, dòng | Tình huống | Mức | Kiểm chứng |
|---|---|---|---|---|
| 1 | `Scripts/Net/RemoteBrain.cs:41` (`Stirs`) | Một khách (đã sửa game) để nhân vật đứng yên tới khi bot giữ hộ, rồi gửi lệnh rỗng có `NewestCommand = uint.MaxValue`. Vòng `number <= _newest` tràn số, không bao giờ dừng: máy chủ phòng treo, cả phòng mất trận. | Nặng | Test treo thật trên mã cũ, đạt trên mã mới |
| 2 | `Scripts/Client/Input/PadRules.cs:75`, `Scripts/Client/UI/GameShell.cs:293` | Bấm B để ngồi (chế độ giữ), rồi chuyển sang bàn phím hoặc rút tay cầm: nhân vật ngồi mãi (chơi một mình), không phím nào cho đứng dậy. | Vừa | Test EditMode cho phần bàn phím; phần rút tay cầm là test PlayMode, chưa chạy |
| 3 | `Scripts/Client/Input/KeyMap.cs:36,51` | Đổi Nạp đạn sang Enter, Space, Tab, mũi tên, WASD hoặc 1-3: ở màn chọn thẻ đầu trận, một lần bấm vừa chọn vừa đổi ba thẻ khác. Nay ở menu các phím đó trả về R, nhãn đổi theo. | Vừa-nhẹ | Test EditMode |
| 4 | `Scripts/Client/UI/Screens/MicrophoneSettings.cs:44` | Đổi phím Nói rồi quay lại Thiết lập: vẫn ghi "Giữ phím V". | Nhẹ | Test PlayMode, chưa chạy |
| 5 | `Scripts/Client/UI/MenuStack.cs:68` (`Contains`) | LINQ `Any` cấp phát mỗi khung hình. | Nhẹ | Đọc mã |

## Test

Chạy ngoài Unity, sau mọi thay đổi ở `Scripts`:
- `csc.sh fix53`: 7 assembly, 0 lỗi (gồm Tests.PlayMode).
- `run.sh` đầy đủ: 833 đạt, 1 hỏng. Test hỏng là `GateAndRescueTests.RunnerStepsMatchRaisesEventsAndDetachesBrains`, vì nó cần `GameObject` thật (`NotSupportedException` của lớp giả). Trước khi sửa: 827 đạt, 1 hỏng.
- `text-keys/run.sh`: KeysTests 63 (trước 54), ReplayText 30, CardText 17, CardBoard 21, Interface 27, Language 33; 0 hỏng.
- **Chưa chạy, chỉ biên dịch:** PlayMode. Cần chạy trong Unity `InterfaceFlowTests` (tệp `.Pad.cs`): `TheSettingsBelowNameTheNewKeyToTalk` (mới) và test rút tay cầm (thêm đoạn ngồi rồi rút).

Test mới: `Tests/EditMode/Net/RoomTests.Hostile.cs` (+ `.meta`), gồm 3 ca số lệnh cuối cùng và 3 seed, mỗi seed 2400 gói giả hoặc ngẫu nhiên (khách khác vẫn ở lại, tiếng vẫn hữu hạn, chủ phòng vẫn chuyển tiếng). `Tests/EditMode/KeysTests.cs` thêm 9 ca.

## Chỉ ghi, chưa sửa

- `KeyMap.InMenus(Talk)`: phím Nói đặt vào Enter hoặc Space thì ở phòng chờ bấm nói cũng bấm nút đang chọn (ví dụ Sẵn sàng).
- `SettingsStore`: `settings.json` bị khóa lúc mở game thì dùng mặc định, và lần lưu đầu ghi đè tệp của người chơi.
- `TeamVoices` tắt tiếng theo tên: người mới trùng tên mặc định bị tắt theo; người bị tắt đổi tên thì nghe lại được.
- `VoiceStream`: cùng một người vào lại trong 1-10 giây có thể im 1-2 giây rồi tự khớp lại.
- `MicrophoneInput.Update`: nếu clip micro báo 0 mẫu sau khi thiết bị khởi động lại thì chia cho 0. Chưa tái hiện được.
- Máy khách bị sửa có thể gửi tiếng to nhưng báo trận là im, nên zombie không nghe thấy.
- `UiText.BrightnessNote`: giữ tên phím Esc/Menu lúc mở màn khi đổi giữa bàn phím và tay cầm.
- `Scripts/Sim/Survivors/SelfPrediction.cs:139`: cùng kiểu vòng lặp như lỗi 1, nhưng số do chính máy đó sinh ra; khách khác không chạm tới được.

## Đã đọc, không thấy lỗi

`Net/Voice/*`, nén tiếng, đóng micro khi mất tiêu điểm, rời phòng, thoát; `RoomHost`, `RoomClient`, `RoomPackets`, `UdpTransport`; đọc `settings.json` hỏng hoặc sai kiểu; đổi ngôn ngữ giữa trận; `ControlsScreen`, `KeyCapture`; `MatchMonitor`, `VisibilityCheck`. Đây là đọc mã, không phải chạy game.

## Cần gộp sang cây khác

Lỗi 1 vẫn còn trong `Assets/` của dự án chính, `.tmp/backup/next-52` và các cây đang làm (`.tmp/ws/next`, `social`, `audio54`, `spec-voice`). Tìm nhanh: `grep -n 'number <= _newest' Scripts/Net/RemoteBrain.cs`. Bản 5.4 phải lấy cả sáu tệp `Scripts` đã sửa ở trên.

---

# Lượt hai: sửa tiếp cho bản 5.4 (13:22 đến 14:27)

**Gói mạng đổi:** mỗi ghế trong gói `Room` có thêm 16 bit mã người, nên `NetProtocol.Version` lên 11. Không đưa phần này vào 5.3. `next` lúc 13:44 còn ở 10: khi gộp giữ 11, và nếu 5.4 có thêm thay đổi gói khác thì vẫn chung số 11.

## Đã sửa

| Điểm | Tệp | Nay chạy thế nào |
|---|---|---|
| 1. `settings.json` không đọc được | `Client/Settings/SettingsStore.cs` | Khi lưu thì đọc lại tệp, đặt các thay đổi của phiên này lên trên rồi mới ghi. Vẫn không đọc được thì không ghi, và màn Thiết lập báo chưa lưu. Tệp đọc được nhưng thiếu hoặc sai mục thì lần lưu đầu để lại `settings.bak.json`. Tệp trên 64 KB coi như hỏng. |
| 1. `run.json`, `run-daily.json` | `Host/RunSaveStore.cs`, `Host/RunDirector.cs`, `Client/Profile/DailyRuns.cs` | Cùng kiểu lỗi, còn nặng hơn: tệp bị khóa bị coi là hỏng rồi bị xóa, và chuyến trong ngày bị chốt điểm. Nay tệp giữ nguyên, lần nhìn sau vẫn còn; người chơi mở chuyến mới thì tệp cũ thành `.bak.json`. |
| 1. `profile.json` | không đổi | Đã an toàn từ trước: không đọc được thì không ghi đè. |
| 2. Tắt tiếng theo người | `Net/RoomState.cs`, `Net/RoomHost.cs`, `Client/Voice/TeamVoices.cs`, `RoomVoices.cs` | Chủ phòng phát mã người (`RoomSeat.Person`), không phát vé. Người vào lại bằng vé cũ giữ nguyên mã. |
| 3. Micro chia cho 0 | `Client/Voice/MicrophoneInput.cs` | Mất vòng ghi thì 0,5 giây sau mở lại micro. Thêm: clip bị Unity hủy thì trước đây `Close` bỏ qua `Microphone.End`, micro không được nhả. |
| 3. Phím Nói ở menu | `Client/Input/KeyMap.cs` | Nói đặt vào phím điều hướng thì ở menu dùng V. Nói và Đổi thẻ không bao giờ chung phím ở menu; bản sửa lượt một còn sót trường hợp Nói = R và Nạp đạn = Enter. |
| 3. Ghi chú độ sáng | `Client/UI/Screens/SettingsScreen.cs` | Đổi theo Esc hoặc Menu. |
| 4. Vào lại trong 1-10 giây | `Net/Voice/VoiceStream.cs` | Đồng hồ người nói lệch hơn 1 giây thì khớp lại ngay. Chỉ ca vào lại sau 0,3 giây hỏng trên mã cũ (im suốt đoạn kiểm); ca 1,5 và 5 giây mã cũ cũng qua. |
| 5. Vòng lặp dự đoán | `Sim/Survivors/SelfPrediction.cs` | Không còn tràn số. |

## Gói tin hoặc tệp cố ý sai có làm treo, tắt, hết bộ nhớ không

Có ba chỗ, đã sửa cả ba:

| Tệp | Tình huống | Mức |
|---|---|---|
| `Net/NetHost.cs` (`Welcome`) | Một khách gửi `Hello` với phiên mới liên tục, tới 40 lần mỗi giây. Mỗi lần chủ phòng cấp khoảng 0,5 MB lịch sử (ước tính từ kích thước mảng), và bảng vé lớn mãi. Nay mỗi ghế có 4 lần, thêm 1 lần mỗi giây; trong phòng không giữ bảng vé. | Vừa |
| `Net/EventStream.cs` (`EventReceiver`) | Chủ phòng gửi sự kiện ở tương lai hoặc đứt chuỗi: danh sách chờ của khách lớn không giới hạn. Nay tối đa 4096. | Vừa |
| `Net/NetClient.cs` (`Accept`) | Chủ phòng gửi `Accept` với số dòng tăng dần: mỗi gói khách cấp khoảng 0,5 MB. Nay tối đa một lần mỗi giây. | Vừa |

Không thấy chỗ nào khác, sau khi đọc `Net/*`, `Client/Net/*`, hồ sơ và bản lưu. Kiểm bằng gói thật bị sửa rồi niêm lại (cả hai chiều, 3 seed, có trùm và dự đoán) và bằng tệp cỡ tối đa: chậm nhất 0,8 giây.

## Giới hạn, để nguyên

- Máy khách bị sửa có thể nói to nhưng báo trận là im, nên zombie không nghe thấy.
- Người bị tắt tiếng thoát hẳn game rồi vào lại (không còn vé) là người mới, nên nghe lại được. Muốn chặt hơn cần Steam ID.
- Nói đặt vào Enter: ở menu phải dùng V, nhưng nhãn trong Thiết lập vẫn ghi phím của trận.
- Chủ phòng bị sửa có thể gửi sự kiện với `Param` ngoài bảng (`WeaponViewModel.cs:104`, `SurvivorBody.cs:55`): khách ném ngoại lệ mỗi khung hình và nhật ký lớn dần, nhưng không treo và vẫn thoát được. Chưa siết vì siết sai sẽ bỏ cả gói của chủ phòng thật.
- Chủ phòng bị sửa đổi thân của khách mỗi gói: khách dựng lại phần dự đoán mỗi lần, tốn rác bộ nhớ nhưng không lớn dần.

## Test lượt hai

- `csc.sh fix53`: 7 assembly, 0 lỗi, sau thay đổi cuối ở `Scripts`.
- `run.sh` đầy đủ lúc 13:37: 854 đạt, 1 hỏng (vẫn là `RunnerStepsMatchRaisesEventsAndDetachesBrains`, cần Unity).
- `text-keys`: KeysTests 70, InterfaceTests 36, Language 33, ReplayText 30, CardBoard 21, CardText 17; 0 hỏng.
- `real.sh` (bản biên dịch của Unity): VoiceToTeamTests 31, MicrophoneTests 34, DailyRunsTests 11; 0 hỏng, 2 ca cần engine. Cả bộ: 622 đạt, 716 cần engine, 11 hỏng ở LevelRogueTests (9), NavMeshHordeTests, ViewModelAimTests; chưa đối chiếu với base-53, chạy lại trong Unity.
- **Lượt cuối, 14:26, sau mọi thay đổi:** `run.sh` 856 đạt, 1 hỏng (vẫn ca cần Unity); gồm test giới hạn `Accept`. `text-keys`, VoiceToTeamTests, MicrophoneTests như trên, 0 hỏng.
- 11 ca hỏng của `real.sh` cũng hỏng y như vậy trên `base-53` (9 + 1 + 1), nên không do lượt sửa này.
- **Cần Unity:** `InterfaceFlowTests` có 2 test mới (nhãn phím Nói, ghi chú độ sáng) và 1 test thêm đoạn rút tay cầm.
