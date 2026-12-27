# COOP51 SẴN SÀNG GỘP

Ghế E, 27/12 03:40. Treo máy thì bot cầm hộ, chủ phòng mời được người ra. **Gộp sau ghế G.** Chưa chạy gì trong Unity.

## Gộp
- Cây `.tmp/ws/coop`, gốc `.tmp/ws/coop-base` (đã kéo lên `run` lúc 03:15, có `FrameClock` và trùm mới). `python -I tools/ws-merge.py coop --base .tmp/ws/coop-base --target .tmp/ws/run --dry-run`: 18 tệp mới (9 `.cs` và `.meta`), 35 tệp sửa, 0 xung đột, 0 trùng GUID.
- Đã gộp thử thật `run` + cây G lúc 03:30 + tôi (`bash .tmp/coop51/both.sh`, chạy lại được khi G đổi). Chỉ có 2 xung đột, mỗi cái một dòng:
  - `Net/NetProtocol.cs`: `public const ushort Version = 7;`
  - `Net/RoomState.cs`: `public enum RoomNewsKind : byte { Joined, Left, LostLine, CameBack, Difficulty, WentIdle, Returned }`
- Không có khóa cấu hình, asset hay dòng sổ giấy phép mới.

## Luật
| | |
|---|---|
| Khi nào | Phòng có từ 2 người thật. Không thao tác 15 s: hỏi "Bạn còn đó không?" và đếm ngược, đội thấy "Đang rời tay" cạnh tên. 20 s: bot cầm. Số ở `NetSettings.LeavingTicks`, `IdleTicks` |
| Thao tác | Đi, xoay, phím hoặc nút bất kỳ (kể cả phím không có việc gì), nói, đang mở bảng thẻ |
| Lấy lại | Phím, nút, bước đi. Xoay chuột và tiếng nói chỉ giữ người chơi có mặt, không lấy lại: chạm bàn là chuột nhích |
| Trễ | Chủ phòng 1 bước. Khách: hình về mình ngay khung hình kế, thân về sau một lượt đường truyền |
| Giữ nguyên | Tên, thẻ, máu, súng, lượt thẻ đang mở. Bot chờ 30 s mới chọn thẻ hộ; ở phòng an toàn thì chọn ngay vì cả đội đang chờ |
| Không tính là treo | Người chết; người đã bỏ phiếu hoặc đã chọn xong và chỉ còn chờ người khác |
| Sang chặng | Đếm lại từ đầu. Ai đang được bot cầm thì vẫn vậy tới khi bấm phím; phòng không chờ người đó tải |
| Mời ra | Menu Esc và phòng chờ, chỉ chủ phòng có nút, có hỏi lại. Bot cầm ngay. Vé bị chặn qua mọi chặng, tới khi phòng về phòng chờ hoặc bắt đầu chuyến khác; mời ra lúc ở phòng chờ thì chặn hết chuyến kế tiếp |

Quyết định nằm ở `NetHost`, tính theo lệnh nhận được, đi đúng đường `SetBrain` của lúc mất kết nối. Mô phỏng chỉ thêm `CommandButtons.Present` (bit 11, bị lọc trước khi tới thân) và `BotBrain.standsIn`.

**Tôi tự chốt, đổi được:** bảng thẻ bỏ mở quá 40 s kể từ lần chạm cuối thì hết tính là thao tác (`Attendance.ReadingSeconds`), nếu không lỗi của QA còn nguyên. Đang mở menu Esc là không thao tác; đóng menu là lấy lại ngay. Cú bấm chuột để quay lại không bắn phát nào.

## Đã chạy (ngoài Unity)
| Kiểm | Kết quả |
|---|---|
| 7 assembly bằng csc của Unity, cây tôi và cây đã gộp G | 0 lỗi |
| Test không cần Unity, `bash .tmp/coop51/fast.sh` | 642 đạt, 1 hỏng. Gốc: 600 đạt, hỏng đúng ca đó (`RunnerStepsMatchRaises…`, cần GameObject) |
| Như trên, cây đã gộp G | 672 đạt, 2 hỏng: ca trên và `RP06` của G (xem dưới) |
| Test đã biên dịch bằng DLL Unity thật, `real.sh` | 298 đạt, 11 hỏng, 616 cần Unity. Gốc hỏng đúng 11 ca đó |
| Băm 20 trận, thẻ bật và tắt, gốc với cây tôi | giống hệt |
| Bẻ 18 luật, mỗi lần một luật | test bắt cả 18 |
| Gói lớn nhất | 1026 B, trần 1200 |

Ca khó đã có test: mất gói 25 %, trễ 150 ms; đang gục; cửa đóng trước, đúng và sau bước giao thân; đã bỏ phiếu và chưa bỏ phiếu; chết trong tay bot; đứt mạng lúc đang treo; người khác đang mượn thân; mọi gói "mời ra" đều mất (UDP thật).

## Cần chạy trong Unity
- EditMode, lọc lần lượt: `Attendance`, `RunNetTests`, `RoomTests`, `RogueNetTests`.
- PlayMode: `CoopFlowTests` (3 ca mới, mới chỉ biên dịch), `InterfaceFlowTests` (tôi có chạm bảng đội, báo lớn, hộp hỏi lại). Ảnh để xem mắt ở `.tmp/test-results/pictures/`: `coop-still-there`, `coop-bot-plays`, `coop-lobby-host`, `coop-menu-host`, `coop-menu-guest`, `coop-send-away`, `coop-sent-away`.
- Thử tay, hai cửa sổ trên một máy: `GameZombie.exe -gz-host -gz-players 2 -gz-name Lan` và `GameZombie.exe -gz-join 127.0.0.1 -gz-name Mai`, thêm `-screen-fullscreen 0`. Không chạm phím 20 s; rồi Esc ở máy Lan, bấm "Mời ra".

## Hạn chế
- Chặn theo vé của một lần vào phòng, không theo IP hay danh tính (đúng yêu cầu), nên ai tắt game mở lại thì vào được.
- Chuột tự rung, hoặc micro "Luôn mở" có tiếng ồn vượt ngưỡng, làm người chơi luôn "có mặt".

## Cho ghế G (đã nhắn)
- `RunVariantTests.RP06` hỏng trên `run` vì ghi cứng `safeAmmoShare` 0,7; `run` đã là 0,85.
- `ChallengeCounter` sẽ tính cả đòn của bot lúc bot cầm hộ, nên nghe thêm `BrainChanged`.

## Câu cần đổi trong tài liệu (tôi chưa sửa tệp nào)
**`docs/HUONG-DAN-CHOI.md` dòng 54–55**, thay bằng:
> Vào giữa trận thì nhận nhân vật từ máy; rời đi thì máy nhận lại. Mất kết nối có 10 giây để tự nối lại.
> Khi phòng có từ hai người, ai không chạm phím 20 giây thì máy chơi thay, có hỏi trước 5 giây. Bấm phím bất kỳ là chơi tiếp.
> Chủ phòng mời được người khác ra, ở phòng chờ hoặc trong menu Esc; người đó chỉ vào lại được sau khi phòng chơi xong. Đường truyền chưa mã hóa, nên chỉ chơi với người quen.

**`docs/team/coop-network/03-architecture.md`**: dòng 82, câu cuối thành "Chủ phòng mời người ra được (`RoomHost.SendAway`); vé của người đó không mở được chỗ nào tới khi phòng chơi xong." Dòng 133 bỏ "đuổi người".

**`docs/team/coop-network/04-ui-spec.md`**: mục 3, hàng của khách ở máy chủ phòng có nút "Mời ra" 132×48 ở cuối và nhận tiêu điểm. Mục 4: khối "Bạn còn đó không?" / "BOT đang chơi thay bạn" tại y 140, thay chỗ báo lớn; nhãn "Đang rời tay" (warn) và "BOT" cho người thật; H7 thêm "{tên} đã rời tay, BOT chơi thay" và "{tên} đã trở lại"; menu Esc có bảng "Người chơi" tại 120, 560, rộng 480.

## Kiểm cửa của bước dựng player, ngoài Unity (vài giây)
- `bash .tmp/barks/ledger.sh`: chính `AssetLedgerAudit` của bản dựng trên dự án chính; `tools/check-ledger.py` không quét tệp dưới `Assets/` nên không thay được. Bản 5 thiếu dòng cho `Scenes/Stage_*` (221 tệp), lead đã thêm.
- `python -X utf8 -I .tmp/coop51/baked.py [đường dẫn Assets/GameZombie]`: màn nào sẽ bị `EnvBake.RequireCurrent` chặn vì sáng nướng đã cũ.
- Cây gộp 5.1 của ghế C (`.tmp/ws/next`, 03:42): không mất dòng nào của lớp này; khung test ngoài Unity 702 đạt, 1 hỏng (ca `GateAndRescueTests` cần GameObject, hỏng từ gốc). Số phiên bản mạng do C đặt (đang là 6).
