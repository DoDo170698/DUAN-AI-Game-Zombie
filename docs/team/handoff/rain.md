DẤU ĐƯỜNG "MƯA LỚN" XONG
Nơi: `.tmp/ws/rain` (gốc `.tmp/ws/rain-base`, chép từ `run` lúc 01:50). Chưa chạy trong Unity.

Dùng trạng thái mưa
- `IMatchView.Rain` (float): 0 là khô, 1 là mưa to nhất. Lên mượt trong `RunConfig.rainFadeSeconds` = 6 giây đầu chặng rồi giữ nguyên. Đọc qua biến kiểu `IMatchView` (thành viên mặc định của interface). Chủ phòng và máy khách tự tính, không gửi gì thêm, không đổi gói mạng.
- `RunRules.HearingScale(view)`: 0,6 khi mưa, 1 khi khô, có ngay từ đầu chặng. Tiếng zombie phía người nghe nên nhỏ dần nhanh hơn theo số này; đó là nửa "cho cả hai phía" mà mô phỏng không tự làm được cho người thật.

Luật
- `RouteMark.Rain` thêm ở cuối. `RunConfig.rainChance` = 0,5: mỗi lần chọn đường vào chặng 2 và 3, nửa số seed có một trong hai bìa đổi thành Mưa Lớn. Mảnh, cửa, seed chặng giữ nguyên. `rainChance = 0` là tắt.
- `rainNoiseScale` = 0,6 nhân mọi tiếng ồn trong `NoiseBus` (súng, bước chân, giọng nói, cổng, cầu dao, vung nồi). Bot cũng chỉ nghe zombie ở 0,6 khoảng cách.
- Chưa làm: "nước đọng làm Câu Điện phóng xa ×1,5", vì Câu Điện thường chưa có trong game, và chặng trùm không có mưa.

Thử nhanh
- `-gz-road quen|dong|imang|mua`, đi kèm `-gz-stage N` (không ghi thì là chặng 2). Mưa chỉ có ở chặng 2, 3. Seed không có đường đó thì lấy seed kế tiếp có, nên mã chuyến hiện trên màn có thể khác `-gz-seed`.

Kiểm (ngoài Unity)
- 605 test đạt, 1 trượt có từ trước (cần GameObject). Editor, TestsEdit, TestsPlay biên dịch với DLL Unity: 0 lỗi.
- `rainChance = 0`: 24 chuyến, từng chặng trùng hoàn toàn với gốc.
- 150 chuyến, `rainChance = 1`, qua chặng / số lần gục: chặng 2 Mưa 99 % / 1,16 (68 lần), Quen 100 % / 0,76 (33); chặng 3 Mưa 90 % / 2,81 (70), Quen 100 % / 2,38 (29). Mưa không dễ hơn Đường Quen; số con phải giết ít hơn khoảng 11 %.
- `tools/qa/trips.py` đã đọc dấu "Rain" ở dòng "road"; QA đã được báo.

Gộp: `Sim/Run/{RunContracts,RunPlanner,RunRules,RunShortcut,StageRules}`, `Sim/Config/RunConfig`, `Sim/Core/Noise`, `Sim/Match/{MatchContracts,MatchSimulation}`, `Sim/Boss/BossHearing`, `Sim/Bots/{BotGunner,BotRoles}`, `Host/RunDirector`, `Client/Automation/{AutomationOptions,AutoPlayRun,PerfHordeSession}`, `Client/UI/{GameShell,UiText.Run,Run/RouteBoards}`, `UI/Uss/GameZombie.uss`; test mới `Run/RainTests`, sửa `RunPlannerTests`, `StageFlowTests`, `RunMapTests`, `InterfaceTests`, `Net/RunNetTests`.
