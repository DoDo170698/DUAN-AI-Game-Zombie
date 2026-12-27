# M2b "Chơi cùng bạn" — M2b SẴN SÀNG GỘP

Nguồn: `.tmp/ws/net/` (gồm cả M2a). Bản gốc chung: `.tmp/ws/base-1735`. **Chưa chạy lần nào trong Unity.**

## Gộp
- 40 tệp mới, 34 tệp sửa trong `Assets/GameZombie`, tất cả có `.meta`. Thư mục mới: `Scripts/Net`, `Scripts/Client/Net`, `Tests/EditMode/Net` (đem cả `.meta` của thư mục).
- Ngoài `Assets`: `tools/net-compare.py`, `docs/team/coop-network/03-architecture.md` (thay bản cũ).
- Gộp thử ba chiều với `Assets/` hiện tại: không xung đột.
- Gộp thử với `.tmp/ws/voice`: hai chỗ, đều **giữ cả hai bên**:
  - `Client/Automation/AutomationOptions.cs`: hàm `PortNumber`, `SetPoorLine` (mình) và `Loudness` (voice).
  - `Client/UI/GameShell.cs`, `Update()`: `Rooms.Update(...)` trước, `Voice.Update(...)` sau.
  - `SurvivorCommand.Voice` trùng khớp, tự gộp thành một.
- Prefab, cảnh, `.asset`: không đổi. `GameZombie.Net` là assembly mới, cần dựng lại exe.
- Băm luật chơi đổi theo cấu hình: hai máy phải dùng cùng một bản dựng.

## Tệp mới chính
| Tệp | Việc |
|---|---|
| `Net/RoomHost.cs`, `RoomClient.cs`, `RoomState.cs`, `RoomPackets.cs` | phòng, chỗ, vé, nhiều trận trong một phòng |
| `Net/RoomFinder.cs`, `PlayerName.cs`, `UdpTransport.cs` (viết lại) | tìm phòng, làm sạch tên, chặn dồn gói |
| `Client/Net/RoomSession.cs`, `RoomFlow.cs` | phòng sống qua các cảnh; nối phòng với màn hình |
| `Client/UI/Screens/CoopScreen.cs`, `LobbyScreen.cs`, `MessageBox.cs`, `Client/UI/Hud/LinePanel.cs` | giao diện theo `04-ui-spec.md` |
| `Tests/EditMode/Net/RoomTests.cs`, `Tests/PlayMode/CoopFlowTests.cs` | test |

## Chạy
- Ngoài Unity: `bash .tmp/net-test/run.sh` (mọi test), `bash .tmp/net-test/unity.sh Client|Editor|TestsEdit|TestsPlay` (biên dịch).
- Trong Unity: EditMode `RoomTests`, `NetTests`, `NetPlayTests`, `InterfaceTests`; PlayMode `CoopFlowTests`, `InterfaceFlowTests`; `-gz-uitour` (đã sửa số lần bấm phím vì menu có thêm một nút).
- Sáu tiến trình: `bash .tmp/turn.sh <ghế> bash .tmp/net-test/exe6.sh bench 90 [50,2]`, hoặc `play` để có sáu cửa sổ chơi tay.
- Cờ: `03-architecture.md` mục 6.

## Còn mở
1. Trong Unity chưa kiểm: hình thức các màn, ô nhập chữ (W A S D, Space, bộ gõ tiếng Việt), Tab và Esc, chép địa chỉ, hai máy thật, câu hỏi tường lửa.
2. Hàng "Zombie nghe micro" ở phòng chờ: thêm sau khi gộp ghế voice (chỗ trống sẵn ở y 496).
3. "Thử lại" tìm phòng khi mất mạng: tự dò lại mỗi 6 giây, không có nút.
4. Phòng ở cổng khác 27015 không hiện trong danh sách của máy dùng cổng mặc định; vào bằng địa chỉ.
5. Chủ phòng chưa đuổi được người; UDP không mã hóa.
6. Màn kết quả của chủ phòng có thêm "Chơi lại" (theo đề bài) bên cạnh "Về phòng chờ" và "Đóng phòng" (theo đặc tả).
