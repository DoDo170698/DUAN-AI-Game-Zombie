# 5.3 phần B: đổi phím và tay cầm (ghế `keys`, 27/12)

Nơi làm: `.tmp/ws/keys` (gốc `.tmp/ws/keys-base`). Chỉ mã và test. Không đụng `Scripts/Sim`, `Scripts/Host`, `Scripts/Net`,
giao thức, cảnh, prefab, `InputSystem_Actions.inputactions`. **Chưa có gì trong bản này được chạy trong Unity hay với tay cầm thật.**

## 1. Người chơi thấy gì

- Cài đặt có nút **Điều khiển** ở dòng tiêu đề. Màn đó có 20 hàng phím (bấm hàng, nhấn phím hoặc nút chuột mới, `Esc` là thôi), nhóm Tay
  cầm (tốc độ xoay, đảo trục dọc, trợ ngắm, rung), "Về mặc định". Ai đang cầm tay cầm thì nhóm Tay cầm đứng trước.
- Phím đã có chủ thì hai hành động đổi chỗ, dòng dưới bảng nói rõ: "Đã đổi chỗ. Nạp đạn, đổi 3 lá: F · Đẩy lùi: R." Không hành động nào mất
  phím được. Không gán được: `Esc`, phím Windows, phím menu, phím in màn hình.
- Mọi chỗ ghi phím (lời nhắc, thanh máu, đạn, hàng thẻ, bảng thẻ, gợi ý, mục tiêu, micro, bảng phím menu Tạm dừng, thẻ C01 và C03, thử
  thách Nón Bảo Hiểm) lấy phím đang dùng, và đổi sang nút tay cầm khi người chơi vừa dùng tay cầm.
- Với phím mặc định, chữ y hệt bản trước (`KeysTests` so từng câu).

## 2. Bố trí tay cầm cuối cùng

Như bản mô tả, thêm hoặc khác ở chỗ in đậm:

| Nút | Trong trận | Khi bảng thẻ mở | Trong menu |
|---|---|---|---|
| Cần trái / phải | Đi / nhìn | Như trong trận | Chuyển ô / không |
| RT, LT, RB, LB | Bắn, ngắm, nạp, đẩy | Như trong trận | – |
| A | Nhảy; **đang ngồi thì chỉ đứng dậy** | Lấy lá đang chọn | Chọn |
| B | Ngồi hoặc đứng | **Đóng bảng** | **Lùi một bậc** |
| X | Tương tác, giữ để cứu | Đổi 3 lá | **Đổi 3 lá ở màn thẻ mở màn** |
| Y | Đổi súng | – | **Giữ để nói** |
| Chữ thập | Lên băng bó (giữ), trái thổi còi, phải nói (giữ) | Trái, phải chọn lá; **lên, xuống đổi trang** | Chuyển ô |
| Nhấn cần trái / phải | Chạy (tới khi thả cần, bắn, ngắm hoặc ngồi) / chỉ mục tiêu | Như trong trận | – |
| View / Menu | Mở bảng thẻ / tạm dừng | Đóng / đóng | – / tiếp tục, lùi |

Lý do: ở menu chữ thập phải dùng để chuyển ô nên nút nói phải là nút khác; ngón đang giữ View không bấm được chữ thập nên trên tay cầm chữ
ghi "Nhấn View" chứ không "Giữ"; nút có hai nghĩa thì nghĩa chốt lúc bấm xuống (`PadRules`), nên B đóng bảng không làm người chơi ngồi
xuống. Trong phòng nhiều người, ngồi bằng B tự hết sau 12 giây không chạm gì, để luật 20 giây "máy chơi thay" vẫn đúng.

Số để chỉnh sau khi thử tay cầm thật: `StickLook` (150°/s ngang, 100°/s dọc, thêm 130 và 40 khi đẩy hết cần quá 0,35 s, nhân 0,55 khi ngắm),
`AimAssist` (chậm còn 0,5 trong 25 m), `RumbleLevels`, `DeviceChoice` (0,4 s giữa hai lần đổi nhãn, chuột phải đi 40 px mới tính).

## 3. Tệp

**Mới** (đã có `.meta`, guid theo công thức của `metas.py`):
- `Scripts/Client/Input/`: `KeyMap` (bảng phím, đổi chỗ, lưu), `PadRules` (nút tay cầm có nghĩa gì), `StickLook`, `AimAssist`, `DeviceChoice`,
  `RumbleLevels`, `PadRumble`, `PlayerDevices` (thiết bị vừa dùng, rút tay cầm, phím dùng cả ở menu).
- `Scripts/Client/UI/UiText.Keys.cs` (mọi câu có tên phím, hai thứ tiếng), `Scripts/Client/UI/Screens/ControlsScreen.cs`.
- `Scripts/Client/Automation/VirtualPad.cs`, `UiTour.Keys.cs`.
- `Tests/EditMode/KeysTests.cs`, `Tests/PlayMode/InterfaceFlowTests.Pad.cs`.

**Sửa:** `Input/PlayerControls`, `Automation/MatchSession`, `UiTour` (gọi `PadAndKeys` sau `Stage`), `Settings/GameSettings`, `SettingsStore`,
`UI/GameShell`, `UiKit` (`KeySign`, `FollowKeys`), `CombatHud`, `UI/Hud/{CardRowPanel, HintPanel, HudContext, ObjectivePanel, PromptPanel,
RogueHints, SelfPanels, VoicePanel}`, `UI/Cards/{CardBoard, CardBoardLogic, CardFace, OpeningScreen}`, `UI/Screens/{DifficultyScreen, PauseScreen,
SettingsScreen}`, `UiText.cs`, `UiText.Run.cs`, `UiText.Replay.cs`, `Cards/UiText.Cards.cs`; test `InterfaceTests`, `CardBoardTests`.

`settings.json` thêm `keys` (chỉ ghi phím đã đổi, rỗng là mặc định), `padSensitivity`, `padInvertY`, `aimAssist`, `rumble`. Tệp cũ đọc được.
"Đặt lại mặc định" ở Cài đặt giữ nguyên năm khóa này và nói rõ trong hộp hỏi; chúng có nút riêng ở màn Điều khiển.

## 4. Gộp với bản tiếng Anh

Có sẵn kịch bản, đã thử với `.tmp/ws/lang` lúc 12:24: gộp hết, không còn chỗ mở.

```
python -X utf8 -I .tmp/replay-g/merge-keys.py <workspace đã có phần lang> [--write]    # không có --write thì chỉ báo
bash .tmp/replay-g/try-keys.sh [lang]     # chép mã của workspace đó sang .tmp/ws/keys-lang, gộp, biên dịch, chạy test chữ
```

- Đích là bản đã gộp `lang` và **chưa** có phần keys (gộp hai lần sẽ xung đột); kịch bản tự chặn, và không nhận chính `lang`, `keys` hay hai bản gốc.
  Nơi nào chưa có luật thì để nguyên dấu xung đột và in dưới `OPEN:`.
- Thử với `next` lúc 12:27 (chưa có `lang`): 29 tệp chép thẳng, không tệp nào phải gộp, vì `next` chưa đổi tệp nào của phần này.
- Bốn tệp chữ lấy bản của ghế lang rồi: xóa các mục đã chuyển sang `UiText.Keys.cs` (`SpectatingTip`, `Hints`, `TalkKey`, `MicModes`, `VoiceHint`,
  `BrightnessNote`, `Controls`, `TakeBody`, `HintShelf`, `BoardKey`, `RerollKey`, `WhistleKey`, `OtherPage`, `TeamPage`, `AlertCabinet`,
  `NoticeBotCards`, `HintCards`, `SpecialHints`), chèn tên phím vào câu C01, C03, thử thách Nón Bảo Hiểm và `Objective`.
- Sau khi gộp, đổi ngôn ngữ cũng tự đổi các nhãn phím (`UiText.KeysVersion` gồm cả ngôn ngữ).
- `HintPanel` và `RogueHints` đã viết theo đúng dòng của ghế lang nên không xung đột; vì vậy trong riêng `keys` hàm `Reword` của `HintPanel` chưa ai gọi.

## 5. Đã chạy (ngoài Unity)

Trên mã cuối cùng của `.tmp/ws/keys` (12:21):

| Lệnh | Kết quả |
|---|---|
| `bash .tmp/replay-g/csc.sh keys` | Bảy assembly: 0 lỗi. 2 cảnh báo CS0618 ở `Editor` có sẵn từ `next`. Riêng `Client` biên dịch thêm một lần không có `UNITY_EDITOR` như bản dựng exe: 0 lỗi. |
| `bash .tmp/replay-g/text-keys/run.sh` | 149 qua, 0 hỏng: `KeysTests` 54, `ReplayTextTests` 30, `CardTextTests` 17, `CardBoardTests` 21, `InterfaceTests` 27. |
| `NoBoard=1 R=$PWD/.tmp/ws/keys/Assets/GameZombie bash .tmp/replay-g/run.sh` | 826 qua, 1 hỏng: `GateAndRescueTests.RunnerStepsMatchRaisesEventsAndDetachesBrains`. |
| `bash .tmp/replay-g/try-keys.sh` (gộp thử với `lang`, 12:24) | Gộp hết, bảy assembly 0 lỗi, 174 qua, 0 hỏng (149 ca trên và `LanguageTests` 25). |

- Ca hỏng không do phần này: nó cần `GameObject` thật, chạy ngoài Unity thì bản `lang` và các bản trước cũng hỏng đúng ca đó.
- Bộ 826 ca không gồm `KeysTests` và `CardBoardTests` (chúng cần lớp giao diện, chạy ở `text-keys`).
- `text-keys/run.sh` là bản riêng của bộ `text/`; muốn chạy trên cây khác thì đặt `S=<cây>/Assets/GameZombie` trước lệnh.

## 6. Phải chạy trong Unity

PlayMode, tệp `InterfaceFlowTests.Pad.cs` (4 ca, dùng `Gamepad` ảo, tạm tắt chuột và bàn phím thật trong lúc chạy):
- `AGamepadIsEnoughFromTheMenuToThePause`: menu, kiểu đêm, thẻ mở màn, vào trận, đi, nhìn, bảng thẻ, bắn, tạm dừng, rút tay cầm.
- `AKeyChangesPlacesWithTheOneItReplaces`, `EveryKeyHasARow` (hai cỡ chữ).
- Chạy lại cả `InterfaceFlowTests`, `CoopFlowTests`, `RunFlowTests`: `EverySettingHasARowThatChangesIt` nay có thêm nút Điều khiển ở dòng tiêu đề.
- Khi cửa sổ không có tiêu điểm, UI Toolkit không đọc thiết bị, nên test và chuyến tham quan tự gửi sự kiện mà nút đó sẽ thành (như `UiTour.Press`
  đang làm). Muốn chứng minh A và chữ thập đi qua đúng đường thật thì chạy `-gz-uitour` với cửa sổ ở trước.

`-gz-uitour` có đoạn mới sau `Stage` và trước `Abandon`, khoảng 15 giây, 25 điều kiểm.

## 7. Ảnh cần nhìn

- Chuyến tham quan: `K-01-pad-hud`, `K-02-pad-board`, `K-02-pad-board-team`, `K-03-pad-prompt`, `K-04-pad-pause`, `K-05-settings`,
  `K-06-controls-pad`, `K-07-unplugged`, `K-08-controls-keys`, `K-09-new-key`, `K-10-swapped`, `K-11-pause-new-keys`.
- PlayMode: `pad-nights`, `pad-opening`, `pad-hud`, `pad-board`, `pad-pause`, `pad-unplugged`, `controls`, `controls-new-key`, `controls-swapped`,
  `pause-swapped`, `controls-end`, `controls-end-720p`, `hud-long-keys`, `hud-long-keys-720p`.
- Nhìn kỹ: hình chữ thập và mũi tên (vẽ bằng `Painter2D` vì phông không có chữ này); dòng tiêu đề Cài đặt có chứa nổi nút không; khung chọn lá
  trên bảng thẻ; ô đạn khi phím chọn súng có tên dài (ô rộng 372 px, tên như "Chuột phải" có thể tràn sang trái).

## 8. Câu cần đổi trong `docs/`

- `docs/HUONG-DAN-CHOI.md`: đầu mục "Phím" thêm "Đây là phím mặc định. Đổi ở **Cài đặt > Điều khiển**."; thêm bảng "Tay cầm" lấy từ mục 2; dòng "Giữ phím V"
  ở mục Micro thêm "(hoặc phím bạn đã chọn)"; mục Đồ họa không đổi.
- `docs/team/first-playable/03-architecture.md`: bảng khóa ở mục 4.1 thêm năm khóa ở trên; đoạn 103 thêm "Tay cầm vào cùng `PlayerInput`: `PadRules`
  đổi nút thành lệnh, `StickLook` đổi cần thành độ mỗi giây, `AimAssist` chỉ đổi tốc độ xoay ở máy khách".
- `docs/team/first-playable/04-ui-spec.md`: 4.2 thêm màn Điều khiển và câu "Đặt lại mặc định không đổi phím và tay cầm"; 4.3 "Mở bằng Esc, Menu của tay
  cầm, khi cửa sổ mất tiêu điểm hoặc khi rút tay cầm lúc chơi một mình"; H8, 370, 374 và 6.2: `E`, `4`, `F`, "WASD"… là phím mặc định, chữ thật lấy từ `UiText.Keys.cs`.
- `docs/team/roguelite-run/04-ui-spec.md`: dòng 86, 93, 100, 101, 110, 112, 117, 124 như trên; mục 2.3 thêm hàng "Tay cầm: View mở, chữ thập chọn, A lấy, X đổi 3
  lá, B đóng; tay không rời cần".
- `docs/team/coop-network/04-ui-spec.md`: dòng 17, 42, 50, 58, 61 (`V` là phím mặc định).
- `docs/team/first-playable/01-requirements.md` dòng 54: tay cầm và đổi phím đã có từ 5.3.
- `docs/team/first-playable/09-phat-hanh-steam.md` dòng 167: tick được "Partial Controller Support". Chưa tick "Full": tên người chơi và địa chỉ phòng còn cần bàn phím.

## 9. Chưa làm, còn nghi ngờ

- **Cần người cầm tay cầm thật:** tốc độ xoay và đường cong, lực trợ ngắm, lực rung, tín hiệu rút cáp của XInput (mã nghe cả `Removed` lẫn `Disconnected`),
  tay cầm không dây hết pin.
- Tay cầm PlayStation chạy được nhưng nhãn vẫn ghi A, B, X, Y theo Xbox.
- Nút tay cầm không đổi được (bản mô tả không yêu cầu). Lăn chuột đổi súng, phím 1 / 2 / 3 ở màn thẻ mở màn và màn kiểu đêm, Enter và mũi tên ở menu là cố định.
- Rung khi trùm giậm dựa vào sự kiện `BossWave`; ở máy khách trong phòng cũng nhận sự kiện này nên cũng rung, chưa thử qua mạng.
- Hiện nút Điều khiển đứng trên các hàng cài đặt: từ ô đầu tiên bấm Lên một lần (hai lần khi có hàng Ngôn ngữ).
