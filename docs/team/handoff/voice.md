# Bàn giao: zombie nghe được giọng bạn (chơi một mình, M4)
Nguồn `.tmp/ws/voice`, gốc `.tmp/ws/base-1735`. **Đã gộp vào dự án chính lúc 18:38** (17 tệp mới, 28 tệp đổi, 0 xung đột); so lại từng dòng sau khi `net` và `rogue` cũng gộp: không mất dòng nào.
**Còn một tệp cần chép thêm** (chỉ là test, đổi 3 dòng sau lúc gộp cho chặt hơn): `Tests/EditMode/MicrophoneTests.cs`. Chép đè được, bản trong dự án chính chưa ai sửa.

**Tệp mới** (kèm `.meta`): `Sim/Survivors/VoiceNoise.cs`; `Client/Voice/{LoudnessMeter,MicrophoneInput,PlayerVoice}.cs`; `Client/UI/Hud/VoicePanel.cs`; `Client/UI/Screens/MicrophoneSettings.cs`; `Tests/EditMode/{VoiceTests,MicrophoneTests}.cs`.
**Tệp sửa:** Sim `SurvivorCommand, SimContext, SurvivorConfig, ConfigValidator, HordeData, ZombiePerception, GameplayEvent, MatchSimulation`, `CFG_Survivor.asset`; Client `GameSettings, AutomationOptions, MatchSession, UiTour, HumanBrain, PlayerControls, GameShell, CombatHud, GzIcon, UiKit, UiText, HintPanel, AlertPanel, TeamPanel, HudContext, SettingsScreen, CreditsScreen`, `GameZombie.uss`; test `InterfaceFlowTests`.

## Số đã chọn
| Mức | Byte `Voice` | Bán kính | Ở ngưỡng mặc định (30 = -49 dBFS) |
|---|---|---|---|
| Thì thầm / Nói / Hét | 1 / 80 / 200 | 8 / 16 / 28 m | từ -49 / -36 / -15 dBFS |
- Bán kính và nhịp 0,5 s theo `roguelite-run/04-game-design.md` 4.1. Tiếng đầu chờ 0,15 s cho lời đạt đúng độ to, rồi mức to nhất trong nhịp được tính.
- Thang ngưỡng 0–100 là -70 đến 0 dBFS; hét kịch thang ở -6 dBFS. Đặc tả gợi ý +12/+24 dB, nhưng như vậy người nói thường qua tai nghe (-20 dBFS) đã bị tính là hét.
- Chống loa lọt vào micro: tiếng phải cao hơn mức nền 2 giây 12 dB (nâng tối đa 15 dB so với ngưỡng), bỏ qua 0,35 s sau mỗi phát súng của mình, bỏ tiếng gõ phím dưới 40 ms.

## Hành vi cần biết khi gộp
- `ZombieAlerted` nay phát lại **mỗi lần** giọng kéo zombie khỏi việc đang làm, với `ActorId` = người nói, `Param` = `NoiseKind.Voice`. Nguyên nhân khác như cũ, `Param` = 0. HUD dựa vào đây; gói tin của ghế mạng đã chở đủ hai trường.
- Còi: gọi `VoiceNoise.Emit(id, VoiceLoudness.Shout)`; chữ ký giữ nguyên như bản `rogue` đang dùng.
- `Voice` = 0 thì trận không đổi: 8/8 mã băm (4 seed, có và không có bầy lớn, 180 s) trùng gốc.
- H14 đè hàng cuối danh sách đồng đội, nên danh sách tự nâng 16 px khi micro bật. Phần hàng của Cài đặt nay cuộn, hai nút cuối cố định.
- Câu riêng tư dùng nguyên văn của người giao việc, khác câu trong đặc tả 1.1.
- Phím V gán bằng mã trong `PlayerControls`; có action `Talk` trong `.inputactions` thì tự dùng cái đó.

## Đã chạy (ngoài Unity)
- Bản sao dự án chính sau khi gộp `net`, `voice`, `rogue` (18:45): csc của Unity 7 assembly 0 lỗi; Sim 173 đạt, 0 hỏng (đủ 25 `VoiceTests`); `MicrophoneTests` 34 đạt; `InterfaceTests` 20 đạt, 1 cần Unity.
- Bản `voice`: 6 assembly 0 lỗi, `.tmp/voice-test/run.sh` 173 đạt, `real.sh voice MicrophoneTests alloc` 34 đạt.
- Thử phá mã micro 37 chỗ (`.tmp/voice-test/mutate.txt`): test bắt được cả 37, trong đó 2 chỗ nhờ bản `MicrophoneTests.cs` mới.

## CHƯA chạy, cần Unity
1. PlayMode `InterfaceFlowTests` (`EverySettingHasARowThatChangesIt`, `TheHudShowsHowLoudThePlayerIsAndWhetherZombiesHear`, `AC35_TheMenuOpensTheCredits`).
2. `-gz-uitour -gz-shots <thư mục>`: ảnh `S-02-mic-*` và `H-14-voice-*` ở 1080p và 720p. Tour không mở micro thật.
3. `tools\play.cmd -gz-voice 40`, `120`, `255`: zombie lang thang trong 8, 16, 28 m phải quay lại, HUD báo "Zombie nghe thấy!".
4. Micro thật: Cài đặt > Micro > Luôn mở; rút micro giữa trận; tắt quyền micro của Windows; đo khung hình lúc mở micro (mở dưới màn tải để giấu khựng).

## Còn hở
- Chưa thử với giọng thật: ngưỡng 30 và mốc nói/hét là số khởi điểm. Tiếng game đột ngột từ loa vẫn có thể lọt khi "Luôn mở"; nên dùng tai nghe hoặc "Giữ phím V". Tai nghe Bluetooth có thể giảm chất lượng âm khi mở micro.
VOICE SẴN SÀNG GỘP
