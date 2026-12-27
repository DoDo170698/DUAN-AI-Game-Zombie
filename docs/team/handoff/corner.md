# corner (ghế T) cho bản 5.1

**ĐỢT 1 SẴN SÀNG GỘP** (27/12 06:45). Cây `.tmp/ws/corner`, gốc `.tmp/ws/corner-base` (= `run` 03:14).
Gộp cả cây một lần: mã của đợt 2 đã nằm sẵn trong đó và đã qua test. Đợt 2 (hạn 07:20) chỉ còn có thể đổi vài **số mặc định** trong `RunConfig`/`BossConfig`.

## Đợt 1: kẹt góc và AC-17
- Đứng ở góc tường: 224 giờ chơi mô phỏng (600 chuyến), **0 lần đứng từ 2 s** (đích ≤ 5 s; trước: dài nhất 6,4 s). Ba nguyên nhân: cua góc sớm (`ZombieLocomotion`), ma-nơ-canh đứng yên chắn góc (`Separation`, `IsStatue`), `NavMeshQuery.MoveAlong` trả điểm sau tường khi đứng đúng mũi góc.
- AC-17: chỗ định sinh, xóa hoặc dời bot được nhìn kỹ bằng 34 điểm thân, cộng tốc độ xoay máy quay và tuổi hình của người chơi. Khảo sát nhiều điểm vẫn dùng 4 điểm nên số tia mỗi bước không tăng.

## Đợt 2: chạy vượt không còn lợi hơn đi cẩn thận
- **Bầy bị bỏ lại** (`LeftBehind.cs`): nợ = `wayZombies` − đã hạ − đang đuổi. Mỗi 24 con nợ thành một đợt, cách 20 s, tới trước các đợt của điểm giữ; cửa mở muộn đúng chừng đó. HUD báo trước lúc bật cầu dao: "thủ thêm 2:00 vì bầy bị bỏ lại".
- Phòng an toàn: túi cứu thương dùng trong phòng được bù lại lúc rời đi (`StageFlow._medkits`), có gợi ý trên HUD.
- Số hiện tại: `wayZombies` 220 / 200 / 210 / 70, trận nhanh 100; `runChorusScale` 1,1.

200 chuyến mỗi kiểu, seed 1–200, cây `corner` (`runChorusScale` 1,09):
| | Trước: thắng, qua 3 chặng, lượt thắng | Sau |
|---|---|---|
| Chạy vượt | 39,0 %, 99 %, 704 s | 18,5 %, 92 %, **1.103 s** |
| Cẩn thận | 22,0 %, 82 %, 1.593 s | **32,0 %**, 92 %, 1.609 s |
| 6 bot | 32,0 %, 96 %, 1.554 s | 41,0 %, 93,5 %, 1.546 s |

Đang đo lại trên cây gộp thử (`next` + `corner`) với `runChorusScale` 1,1.

## Việc của C khi gộp
1. Gộp thử với `next` lúc 06:37: 0 xung đột, 7 assembly 0 lỗi, test 760 đạt, 1 hỏng (`RunnerStepsMatchRaises…`, cần GameObject, hỏng từ gốc).
2. `Sim/Run/RunVariant.cs`, hàm `Scaled`, thêm một dòng, nếu không Dạo Đêm bắt người cẩn thận trả nợ:
   `stage.wayZombies = Nearest(original.wayZombies, level.hordeScale);`
3. **`CFG_Run.asset` phải là bản gọn** (486 byte, như dự án chính). Bản trong `rogue-gfx` đã bị Unity ghi đầy đủ lúc 06:15 (3.754 byte, có `_stages` không có `wayZombies`): để vậy thì khóa mới đọc ra 0 và luật bầy bị bỏ lại tắt. `CFG_Boss.asset` cũng dùng bản gọn.
4. Băm trận đổi so với `run` (đường đi, tầm nhìn, cân bằng): so băm với `corner`, đừng so với `run`. Khuôn gói và bản lưu không đổi; `StageHoldStarted`/`RescueCalled` dùng thêm `Amount` = số đợt nợ.

## Tệp theo chủ
- T: `Sim/Boss/BossSystem`, `Sim/Director/{Director,DirectorContracts,InitialWanderers,PacingSystem,SpawnResolver}`, mới `LeftBehind`, `Sim/Zombies/{VisibilityCheck,ZombieBehaviour,ZombieHorde,ZombieLocomotion}`, `Config/{BossConfig,DirectorConfig}`.
- C: `Config/RunConfig`, `Core/SimContext`, `Match/{MatchFlow,MatchSimulation}`, `Run/StageFlow`, `Host/NavMeshQuery`, `Tests/Net/RunNetTests`.
- G: `Survivors/SurvivorMovement`, `Bots/BotWarpService`, `Client/UI/{UiText,UiText.Run,UiText.Boss}`, `Client/UI/Hud/{AlertPanel,ObjectivePanel,PromptPanel,RogueHints}`, `Tests/Cards/CardKit`.
- Test mới: `CornerTests` (3), `SightTests` (15); thêm ca ở `DirectorTests`, `StageFlowTests`, `BossFightTests`.

## QA đo lại trên exe 5.1
- AC-20 (đứng ở góc), AC-17, 10 chuyến seed 10. `.tmp/qa/bench/level/RealWorld.cs` cần chép `MoveAlong` mới của `NavMeshQuery.cs`.
