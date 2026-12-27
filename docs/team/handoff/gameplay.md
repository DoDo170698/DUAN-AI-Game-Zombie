# Bàn giao gameplay (bản làm việc `.tmp/ws/gameplay`)

## Lát 4: xong (bot, nhịp độ, cầm cự, tự chơi)
Đường dẫn dưới đây tính từ `Assets/GameZombie/`.
- Sim mới: `Match/RescueZone`, `Director/{Director,HoldoutSchedule,SpawnQueue,SpawnResolver,RouteGuide,PacingSystem}`, `Bots/{BotSquadBoard,BotMover,BotGunner,BotBrain,BotWarpService}`.
- Host mới: `MatchMonitor`, `MatchLogger`. Client mới: `Automation/AutoPlayRun`.
- Test mới: `EditMode/{DirectorTests,BotTests}`, `PlayMode/AutoPlayTests`.

Kết quả: PlayMode 11/11. EditMode 157/158, một ca sai vì kỳ vọng cũ (bot không mở cổng trong pha Khởi động); đã sửa, chạy lại cùng lát 5. Build 106 MB.

### Lệch hợp đồng 03, cần biên tập lại tài liệu
- `ISpawnResolver`: `Survey/Reset/TryChooseGroups/TryResolve(group)/CenterOf`, thêm `SpawnGroups`.
- `DirectorInput.HoldoutSeconds`, `IZombieHorde.UndisturbedCount`, tham số `-gz-speed <n>`.
- `HordeWarning` và `HordeStarted` mang thêm `Amount` (số con), `Param2` (`SpawnKind`). `SpawnDeferred.Value` là thời gian chờ lâu nhất.
- `ActorId` = −1 khi không có người gây ra.
- Bot lùi lại khi zombie áp sát (`BotBrain.StepsBack`: 1,8 m, 0,6 s, nghỉ 2 s) không có trong 04 mục 6. Không có nó bot thua cả 6 trận thử.
- Bot không bấm công tắc cổng khi còn pha Khởi động.

### Lỗi cũ đã sửa
- `HordeData.Rest/Investigate` xóa mục tiêu trước khi trả chỗ đánh, gây `IndexOutOfRange` khi nạn nhân chết. Có test hồi quy.

## Lát 5: giao diện và âm thanh
- Client mới: `Settings/{GameSettings,SettingsStore}`, `UI/{GameShell,MenuStack,UiKit,Palette,GzIcon,ObjectiveTracker}`, `UI/Hud/*` (9 tệp), `UI/Screens/*` (4 tệp), `Camera/Spectator`, `Audio/*` (11 tệp), `Automation/{MainMenuSession,HudStage,UiTour}`, `AssemblyInfo`.
- Editor mới: `AudioBuilder`, `MenuSceneBuilder`. Test mới: `EditMode/InterfaceTests`, `PlayMode/InterfaceFlowTests`.
- Nội dung mới: `Audio/**` (169 wav), `UI/{Fonts,Uss}`, `Config/CFG_Audio.asset`, `Prefabs/PF_GameShell.prefab`, `Scenes/MainMenu.unity`.
- Chạy vòng tự động: `GameZombie.exe -gz-uitour -gz-seed 2 -gz-report <json> -gz-shots <thư mục>`.

### Kết quả trên mã cuối
- EditMode 175/175, PlayMode 18/18 (`gameplay/.tmp/test-results/*.xml`). Build 118 MB.
- Vòng giao diện bằng exe, 1920 x 1080, seed 2: mã thoát 0, 29/29 mốc, 0 lỗi, 3 trận, 215 s. Đi từ menu, cài đặt, trận, tạm dừng, bỏ trận, ba trận đến kết quả có chơi lại, rồi về menu.
- Trong lần chạy này cửa sổ mất tiêu điểm một lần, nên 3 lần bấm phím được gửi thẳng vào giao diện thay vì qua bàn phím ảo. Lần chạy ngay trước đó (chỉ khác cách xếp dấu chỉ đường) không mất tiêu điểm và cũng đạt 29/29.
- 44 ảnh ở `.tmp/shots/slice5/`. Các ảnh `H-*` dựng trạng thái giả chỉ cho HUD, nên súng và cảnh phía sau không đổi theo.

### Tệp dùng chung đã sửa
- `Scripts/Client/Automation/AutomationOptions.cs`, `MatchSession.cs`
- `Scripts/Editor/ProjectBuilder.cs`, `LevelBuilder.cs` (gán `_shellPrefab`), `SceneKit.cs` (`HudPanel` thành public)
- `ProjectSettings/AudioManager.asset` (48 giọng thật, 96 giọng ảo), `EditorBuildSettings.asset` (MainMenu, Level_M1, PerfHorde)
- Được sinh lại bởi `ProjectBuilder.BuildAll`: `Scenes/{Level_M1,PerfHorde}.unity`, `Prefabs/{PF_Gate,PF_Pickup_Medkit}.prefab`. Nên chạy lại `BuildAll` sau khi gộp thay vì gộp tay.

### Móc nhỏ trong vùng của ghế đồ họa (giảm chớp sáng, giảm rung)
- `Client/Vfx/CombatVfx.cs`: `FlashScale`; tắt đèn lửa nòng khi nhỏ hơn 1.
- `Client/Views/ZombieRenderer.cs`: `FlashScale` nhân vào thời gian nháy trúng đạn.
- `Client/Views/SurvivorView.cs`: `ShowShadowOnly(bool = true)` để hiện lại thân khi theo dõi.

### Số tệp so với `.tmp\ws\base` (không tính `.meta`, không xóa tệp nào)
Hai lát cộng lại: 237 mới, 37 sửa.
- Mới: Audio 169, Scripts/Client 38, Scripts/Sim 12, UI 6, Tests 5, Scripts/Host 2, Scripts/Editor 2, Config 1, Prefabs 1, Scenes 1.
- Sửa: Scripts/Client 12, Scripts/Sim 11, Scripts/Editor 3, Tests 3, Prefabs 2, Scenes 2, ProjectSettings 2, Scripts/Host 1, UI 1.

### Lệch đặc tả, đã tự quyết
- Giao diện dựng bằng C# và USS, không có UXML. Màn hình, hộp thoại và màn tải chung một `UIDocument`, xếp lớp theo thứ tự con.
- Không dùng AudioMixer; mức âm và ducking nằm trong `AudioMix`.
- `CFG_Audio.asset` luôn được sinh lại từ bảng trong `AudioBuilder`: chỉnh bảng, không chỉnh asset.
- Nhãn trên cảnh 3D (khoảng cách, tên, phiên bản) dùng nền tối thay viền chữ, vì viền ăn mất nét chữ mảnh.
- Vùng ghim dấu chỉ đường là x ±520 thay cho ±600, để không đè bảng đội. Dấu trùng chỗ tự dạt ra, không đi qua tâm ngắm.
- Vài ô HUD rộng hơn đặc tả (ô đạn 372 x 132).
- `-gz-view` không kèm đo hiệu năng thì bot và nhịp độ vẫn chạy.

### Còn mở
- Chưa ai nghe âm thanh trong game; mới kiểm bằng test và bằng việc chạy không lỗi. Vị trí nguồn âm nền là hằng số tạm.
- Âm trúng kim loại chưa phát vì cảnh chưa có nhãn vật liệu.
- Cân bằng: vòng giao diện seed 2 thua cả 3 trận (344 đến 351 s); tự chơi seed 1 đến 6 là 3 thắng, 3 thua.
- Chưa có mục cài đặt G6, G7 và màn ghi công.
- AC-37 (giảm chớp, giảm rung không đổi mô phỏng) cần thêm ca vào `PresentationIsolationTests`, không thuộc quyền sửa của ghế này.
- Khi cửa sổ mất tiêu điểm, phím Enter và mũi tên có vẻ không tới menu, còn Esc vẫn ăn. Một lần chạy trước đã trượt ở màn kết quả, nhiều khả năng vì lý do này; chưa tái hiện riêng. Không ảnh hưởng người chơi bình thường.

## Sau lát 5: gộp, tất định, sổ giấy phép

### Công cụ gộp `tools/ws-merge.py` (dự án chính)
`python -I tools/ws-merge.py gameplay --dry-run`, rồi `--apply`. Không xóa tệp, không đụng sổ giấy phép. Khi xung đột, tệp đích giữ nguyên và bản có dấu nằm ở `.tmp/ws/merge-gameplay/conflicts/`. `--apply` dừng nếu Unity đang mở dự án chính và cất bản cũ vào `merge-gameplay/backup-<giờ>/`. Bài tự kiểm: `.tmp/ws-merge-selftest.py`.

Lead đã gộp nhánh này vào dự án chính 2026-12-26 khoảng 14:15. Từ đó dùng gốc `.tmp/ws/base-gameplay2`: `python -I tools/ws-merge.py gameplay --base .tmp/ws/base-gameplay2 --dry-run`. Số liệu mới nhất ở mục cuối.

### Cùng seed ra trận khác nhau: lỗi ở vòng tự động, không ở mô phỏng
- Mô phỏng tất định: seed 2, 20.920 bước, trùng từng bit (sự kiện, người, zombie theo từng bước) khi chạy 600 bước mỗi khung, 1 đến 13 bước mỗi khung, và theo thời gian khung hình thật ở tốc độ 6x.
- Nguyên nhân: `UiTour` trao người chơi cho bot sau 0,3 s thời gian thực, nên rơi vào bước khác nhau tùy tốc độ tải. Tái hiện được: trao ở bước 20 thì trận dài 20.823 bước, ở bước 26 thì 21.071 bước; trao cùng bước thì trùng hoàn toàn.
- Sửa: `UiTour` trao ở bước 0 (trong `LateUpdate`, khi màn tải còn che), và tự so mã băm sự kiện của các trận cùng seed. Không sửa mã mô phỏng.
- Phạm vi: chỉ `-gz-uitour`. `-gz-autoplay` vốn bắt đầu bằng bot từ bước 0.
- Test hồi quy: `PlayMode/DeterminismTests` (2 ca).
- Giới hạn: mới chứng minh trên cùng máy, cùng bản dựng.

### Kết quả sau khi sửa
EditMode 175/175, PlayMode 20/20. Vòng `-gz-uitour` sau khi sửa **chưa có kết quả**: lần chạy đầu trượt vì `UiTour` bỏ lỡ bước 0 khi cảnh tải nhanh, đã sửa lại bằng `LateUpdate`, rồi máy khởi động lại trước khi chạy lại xong.

### Sổ giấy phép
Đã điền cột tệp cho TPA-117 và TPA-118; `check-ledger.py` ĐẠT.

## Ghi công, cài đặt đồ họa, limiter, AC-37
- **Ghi công:** `Editor/CreditsBuilder` đọc sổ, ghi `UI/Credits.json`; gọi từ `MenuSceneBuilder.BuildShell` (nên có trong `BuildAll`) và `PlayerBuilder`. Hiện 57 dòng bắt buộc, còn 51 câu khác nhau; câu trùng chỉ hiện một lần. Màn `UI/Screens/CreditsScreen` mở từ menu chính. Khi sổ đổi mà chưa chạy lại builder, test AC-35 báo lỗi. `PlayerBuilder` chép `LICENSE*`, `OFL*` vào `Licenses/` cạnh exe; cần `docs/licenses`, chỉ có ở dự án chính, nên phần chép chưa chạy thử.
- **Cài đặt:** thêm hàng Mức đồ họa và Độ sáng. `Client/Settings/BrightnessVolume`: volume toàn cục, ưu tiên 20, chỉ `postExposure`, tắt khi bằng 50. Profile khác không được ghi đè `postExposure`. Chạy tự động không đọc `settings.json`. Hàng Đèn pin và Giảm máu đã có, lưu và đặt lại như các hàng khác; ghế này chỉ làm khóa cài đặt và hàng giao diện. Hiệu ứng trong trận (`Flashlight.On`, `CombatVfx.ReduceGore`) do ghế đồ họa làm và nối trong `MatchSession`; chưa gộp phần đó thì hai công tắc không đổi gì trong trận.
- **Limiter:** trước đó chưa có, vì dự án không dùng AudioMixer. Đã thêm `Client/Audio/MasterLimiter` ở đầu ra của `AudioListener`: trần -0,4 dB, nhìn trước 2 ms (tiếng trễ thêm 2 ms). Chưa ai nghe thử.
- **AC-37:** thêm ca giảm chớp, giảm rung, độ sáng 0 và 100, tắt đèn pin, giảm máu, chạy trong `Level_M1` thật qua `MatchSession`.
- **Tệp dùng chung sửa thêm:** `Editor/PlayerBuilder.cs`, `Client/Automation/UiTour.cs`, `Tests/PlayMode/GameZombie.Tests.PlayMode.asmdef` (thêm 2 tham chiếu URP).
- **Test (14:59, mã cuối):** EditMode 178/178, PlayMode 24/24. Hai ca đèn pin và giảm máu của AC-37 chạy khi chưa có hiệu ứng thật; phải chạy lại sau khi gộp phần đồ họa.
- **Chạy thử gộp với `--base .tmp/ws/base-gameplay2`:** 12 mới, 16 chép đè, 1 gộp sạch (`PlayerBuilder.cs`), 0 xung đột, 0 trùng GUID.
- **Sau khi gộp phải chạy `MenuSceneBuilder.BuildShell` hoặc `BuildAll`:** sổ giấy phép ở dự án chính đã khác bản trong nhánh, nên `Credits.json` cũ và test AC-35 sẽ báo lỗi.
- **Chưa chạy lại:** lượt chạy giao diện bằng exe sau lần sửa cuối của `UiTour`.

## VÁ BOT DẪN ĐƯỜNG SẴN SÀNG
Nguồn `.tmp/ws/gameplay/Assets/GameZombie/`, ghi đè đúng 2 tệp (hai bản gốc trong dự án chính chưa đổi so với nền), không có mã mạng:
- `Scripts/Sim/Bots/BotBrain.cs`
- `Tests/EditMode/BotTests.cs` (thêm 3 test)
Đổi hành vi: bot chỉ bấm công tắc/bộ đàm khi `Lead` đã xét tại chỗ là đội sẵn sàng hoặc hết kiên nhẫn. Kiên nhẫn đếm lại từ lúc tới công tắc, nên một điểm có thể chờ tối đa hai lần `botLeaderMaxWaitSeconds` (một lần trên đường, một lần tại chỗ).

## Nền mạng M2 và M2a (CHƯA GỘP, chờ M1 nghiệm thu)
- Mã đang để ở `.tmp/ws/net-hold/{Scripts,Tests}` (bản sao gameplay chỉ giữ M1). Nền ba chiều: `.tmp/ws/base-gameplay2`. Đã gồm bản vá bầy, bản vá bot và số cân bằng của dự án chính lúc 17:17.
- Mới: `Scripts/Net/`, `Scripts/Client/Net/`, `Scripts/Host/IMatchSource.cs`, `Scripts/Sim/Survivors/SelfPrediction.cs`, `Scripts/Sim/Zombies/HordeHistory.cs`, `Tests/EditMode/Net/` (kèm .meta); `tools/net-compare.py`, `docs/team/coop-network/03-architecture.md` trong `.tmp/ws/gameplay`.
- Sửa: `Host/MatchRunner.cs`; `Client/{GameZombie.Client.asmdef,Automation/AutomationOptions.cs,Automation/MatchSession.cs}`; `Sim/Combat/{ShoveSystem,WeaponSystem}.cs`, `Sim/Core/SimContext.cs`, `Sim/Match/MatchSimulation.cs`, `Sim/Survivors/{SurvivorCommand,SurvivorMovement}.cs`, `Sim/Zombies/{ZombieContracts,ZombieHorde}.cs`; `Tests/EditMode/{ArchitectureTests,InterfaceTests}.cs`, `GameZombie.Tests.EditMode.asmdef`.
- Chạy ngoài Unity: `bash .tmp/net-test/run.sh [traffic]`, `bash .tmp/net-test/bench.sh <giây> <ms> <% mất>`, `bash .tmp/net-test/unity.sh Client` (biên dịch với DLL của Unity).
- **Mốc chạy được (26/12):** `bash .tmp/net-test/two.sh <ms một chiều> <% mất>`: chủ phòng có người chơi riêng và 4 bot, tiến trình thứ hai vào, rời, vào lại rồi bị giết, vào lần ba, cùng một trận qua UDP nội bộ. Bot nhận lại ngay khi rời, sau khoảng 3 giây khi bị giết; người vào lại nhận tiếp đúng số zombie đã hạ của nhân vật đó. Trễ từ lúc ra lệnh tới lúc nhận kết quả của chủ phòng: 70–112 ms (đường truyền 0 ms), 196–222 ms (50 ms, mất 2%). Xuống 1,5–3,0 KB/s, lên 1,3–1,5 KB/s. Chạy bằng `dotnet`, sàn phẳng, chưa có Unity.
