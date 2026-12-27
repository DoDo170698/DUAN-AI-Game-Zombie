KHUNG 2 XONG
Nơi: `.tmp/ws/run`. Kiểm: 436 test đạt ngoài Unity (1 test cần GameObject, không chạy được ngoài Unity từ trước); biên dịch với DLL Unity (Editor, TestsEdit, TestsPlay) 0 lỗi; băm 20 trận trùng `run-base`, cả khi `Roguelite.enabled` bật và tắt. Chưa chạy trong Unity.

Tệp mới
- `Sim/Boss/BossContracts.cs` (T làm chủ từ đây): `BossAct`, `CircleMode`, `BossState`, `CircleState`, `CircleDef`, `GuardPath`, `IBossView`, `NoBoss`.
- `Sim/Config/BossConfig.cs` (T): số của GD 6.5, mặc định `enabled = false`. Trường theo pha là danh sách 3 phần tử.
- `Sim/Survivors/MarkContracts.cs` (G): `MarkKind`, `MarkState`, `IMarkView`, `NoMarks`.
- `Sim/Run/RunContracts.cs`, `Sim/Config/RunConfig.cs` (C), `enabled = false`.
- `Host/Config/{BossConfigAsset,RunConfigAsset}.cs`.

T cần biết
- `LevelData.Circles/BossSpawn/GuardPaths` mặc định rỗng. Màn không có vòng thì đừng tạo trùm, kể cả khi `enabled`; test cũ dùng màn không vòng. `LevelValidator`: tối đa 3 vòng, id = vị trí. `LevelDefinition` đã có 3 trường này cho builder (H).
- `MatchSimulation` chưa có dòng `Boss =>`: cần thì thêm thẳng dòng đó và chỗ gọi `BossSystem`, báo C.
- `SpecialSystem._abilities`: chỗ 4 (Guard, ghế G) và 5 (Showman, ghế T) đang là `null`; không được `Attach` hai loại này trước khi điền. Máu, tốc độ thân trùm lấy từ `SpecialConfig.Showman`; máu loa chỉ ở `BossConfig`.
- `InteractionSystem` đã nối `InteractKind` ↔ `HoldAction` cho 3 loại mới. Còn thiếu: `InteractionRules.TryGetPoint/Check`, `CardRules.HoldSeconds` (mặc định trả giây băng bó), việc xảy ra khi giữ xong, câu nhắc trong `UiText.Prompt/Doing`.

G cần biết
- `CardId.C02..C06` có số và tên thẻ, nhưng **chưa có `CardDef`** trong `CardConfig`: thiếu dòng nghĩa là không ra lá. Khi viết luật thì thêm `CardDef` (`enabled = false`), câu trong `UiText.CardEffect/CardPrice` cùng lúc, vì test đòi mỗi `CardDef` phải có chữ.
- `SpecialConfig.Guard` có sẵn, `maxAlive = 0`. Câu gợi ý của Ông Gác, Bầu Sô trong `UiText.SpecialHints` là bản tạm. `GameSettings.AllSpecials` chưa gồm hai loại mới.

Mạng: gói hiện tại chưa chở nút `Mark`, sự kiện mới, trùm, vòng, dấu, `Push` (đợi v4). Máy khách từ chối loại sự kiện mới, nên đừng bật khóa khi chơi mạng trước v4.
Trong Unity: chạy `ConfigBuilder.CreateMissing` một lần để có `CFG_Boss.asset`, `CFG_Run.asset`; thiếu thì `CreateMatchConfig` ném lỗi, như lần thêm `CFG_Specials`.
Sửa test cũ: `ArchitectureTests` đếm 14 asset (trước 12); `RogueNetTests` dùng `LastCard + 1` thay số 11.
Khung build riêng: `.tmp/run-c/{run,hash,real}.sh`.

VIỆC 2 XONG: luật chuyến đi (chưa nối vào trận nào)
- `Sim/Run/RunPlanner.cs`: `Stage`, `Offer`. Chặng 1 luôn là Đường Quen. Chặng 3 trùng cặp mảnh chặng 1 nên luôn khác cửa và khác dấu, tức hai bìa của nó luôn là Đông Người và Im Ắng. Chặng cuối cũng có hai bìa. Đổi đường chỉ đổi dấu, không đổi mảnh, cửa, seed.
- `Sim/Run/RunCarry.cs`: `CarriedSurvivor`, `RunCarry`, `RunCardLog`. **Thêm so với hợp đồng:** `TurnsDone`, `Rerolled`, `TeamTurnsDone`. Người chết mất lá thì không đếm lại số lượt từ `Cards` được, và lá cũ sẽ ra lại.
- `Sim/Run/RunRules.cs`: đóng cửa, gói đồ mang theo (`Leave`), hồi và trả người chết (`Rest`), chọn đường, nhận thân bot. "Một súng đầy 50%" hiểu là: băng đầy, dự trữ 50%, túi cứu thương 0.
- `Sim/Match/TeamVote.cs`: luật phiếu tách ra. `CardSystem` chưa đổi (tệp của ghế G). Khi G rảnh: `CountVotes`, `Winner`, `VotesFor` thay bằng `TeamVote.Tick(_ctx.View, ref _team.Votes, ref _team.VoteLeft, _config.voteSeconds, dt)` và `TeamVote.Winner(_team.Votes, 3, _hostSurvivorId, CardOffers.Dice(_ctx.Match.Seed, -1, _team.Offer.Number))`; test `ItDecidesLikeTheVoteForACard` đã đối chiếu hai bên.
- Còn cho đợt 2: `MatchSetup.Carry/Stage/Seats`, `CardSystem` nhận `RunCarry` (seed chuyến, số lượt đã qua), pha `SafeRoom`, `RunDirector`, lưu lượt.

GÓI MẠNG V4 XONG (NT-01, phần v4) — `.tmp/ws/run`
- Kiểm: 484 test đạt ngoài Unity (1 test cần GameObject như cũ); biên dịch bằng DLL Unity 0 lỗi; băm 20 trận trùng `run-base`, bật và tắt roguelite. Chưa chạy trong Unity, chưa chạy qua UDP thật.
- `Net/BossNet.cs` (mới): trùm, 3 vòng, 6 dấu. Màn không có `Circles` thì khối trùm không gửi gì. Nút 11 bit, đủ 73 loại sự kiện, `Push` + `PushLeft`, `HandState.SteadyLeft` và `LidCooldownLeft` (trường mới, G trừ giờ trong `CardSystem.Tick`).
- Giả lập trận trùm (`Tests/EditMode/Net/BossNetTests.cs`, chưa có luật thật của T), 90 zombie, 5 máy khách: trung vị 615 B, 95 % dưới 837 B, lớn nhất 1.126 B; mất 10 % gói: 624 / 822 / 1.157 B; xuống 12,7 KB/s. Mọi thứ mới cùng lúc: 1.194 B, zombie xa đợi gói sau.
- Báo sóng: máy khách lấy từ ảnh mới nhất chứ không đợi hình, cả sự kiện `BossWaveWindup`; trễ một chiều 150 ms còn 0,52 s, mất 10 % gói còn 0,42–0,52 s. `ActLeft` về 0 đúng lúc `BossWave` hiện.
- Bị hất: sửa đúng 1 lần mỗi cú (75 và 150 ms), hình trượt theo chứ không nhảy.
- T cần biết: `SurvivorMovement.Thrown` đã cộng `Push` và trừ `PushLeft`; `PushSystem.Apply` chỉ việc đặt hai trường và hủy việc đang giữ E. Vận tốc tối đa gửi được 20 m/s mỗi trục, máu loa tối đa 2.047. `MatchSimulation` cần dòng `public IBossView Boss => …`.
- Màn chặng: `LevelDefinition` có `DoorSpot`, `OutOfFirst/IntoSecond/OutOfSecond`, `BreakerPosition`, `SafeDoor`, `SafeRoom`, `RoadCards` (đã chốt với d2).

CHUYẾN ĐI ĐÃ NỐI VÀO TRẬN (đợt 2) — `.tmp/ws/run`, `RunConfig.enabled` vẫn `false`
- Kiểm: 522 test đạt ngoài Unity (1 test cần GameObject như cũ), biên dịch bằng DLL Unity 0 lỗi. CT-02: 30/30 seed trùng băm khi lưu, tắt, tiếp tục sau mỗi chặng. CT-03 thử 30 seed, 6 bot, `Level_M1`: thắng 20/30 (đích 20–40 %), lượt thắng 1.588–1.644 s, chỉ thua ở chặng 4. Tắt chuyến đi thì 20 trận trùng băm `run-base`, bật và tắt roguelite. Chưa chạy trong Unity: phần `Client`, `LevelDefinition`, `GateWorld`, `ObstacleWorld` mới chỉ biên dịch.
- Một trận là một chặng khi và chỉ khi `MatchSetup.Carry != null`; seed trận lấy từ `RunPlanner`, bỏ qua `setup.Seed`. `MatchSimulation.Stage` (`StageFlow`) giữ luật chặng, `SimContext.Stage` (`StageRules`) giữ số.
- **Khác hợp đồng:** không có `MatchSetup.Stage/Seats` (suy ra từ `Carry`; trả thân bot làm ngay trong trận); bỏ `RunCardLog` (`CardSystem` tự đếm); thưởng Đông Người là thêm 1 lần đổi thẻ (`crowdedRerolls`), không phải 4 lá, vì gói mạng và bảng thẻ chỉ có 3 chỗ; hết chặng phát `StageEnded`, không phát `MatchEnded`; cửa mở xong pha vẫn là `Holdout` với `DoorProgress = 1`.
- `CardSystem` (tệp của G) đã đổi: seed chuyến (`RunRules.CardSeed`), `GrantAll`, `Unpack/Pack`, `LoseNewest`, `AllTurnsDone`, `TeamVote` thay ba hàm đếm phiếu cũ.
- Màn không có `LevelData.Exit` tự nhận cầu dao ở bộ đàm và "phòng" ở vùng cứu hộ, nên `Level_M1` đóng được cả 4 chặng.
- d2: `LevelDefinition.ToLevelData(doors)` ghép `Route`, `Gates`, `Exit` theo bộ cửa; `MatchRunner` bật các `Shut` không dùng (cùng `ObstacleWorld`, chờ NavMesh khoét xong mới chạy) và dời `GatePanels[0]/GateBlockers[0]` tới cửa đã chọn. `Gates[0].Center` là cửa đã chọn, đúng thứ `StageDoorsView` chờ. Tên scene: `Stage_P01_P02`, `Stage_P02_P01`, `Stage_P03`; chưa có trong bản build thì dùng `Level_M1`. Test: `Tests/EditMode/Level/StageCompositionTests.cs`.
- T: chặng trùm hiện kết thúc như M1 (bộ đàm, cầm cự, lên xe). Trùm chỉ được ra khi `ctx.Stage == null || ctx.Stage.Hold == null`, vì `Level_M1` có vòng ở cả 4 chặng.
- G: `Client/UI` đã thêm `UiText.Run.cs` và dòng trong `UiText`, `ObjectiveTracker`, `ObjectivePanel`, `PromptPanel`, `AlertPanel`, `CombatHud` (`TakeBodyIn`), `MainMenuScreen`, `PauseScreen`, `ResultsScreen`. Đọc lại tệp trước khi sửa. Bìa đường mới là câu nhắc khi nhìn vào chỗ đặt, chưa phải màn thẻ thật.
- Lưu lượt: `run.json` cạnh `settings.json`, chỉ khi chơi một mình. Bỏ dở từ menu thì giữ bản lưu của đầu chặng; thua hoặc thắng thì xóa; bấm "Chơi tiếp" là xóa tệp trước khi vào trận.
- Tự chạy cả chuyến bằng 6 bot trên bản build: `-gz-run -gz-seed N -gz-report tệp` (không cần bật `RunConfig.enabled`).
- Công cụ ngoài Unity: `bash .tmp/run-c/Level/runs.sh seeds=1-30 threads=6 show=run save=1 [Run.holds[0].seconds=…]`.
- Phòng nhiều người vẫn chơi trận đơn cho tới gói v5.

V5: LOG CÂN BẰNG VÀ CHUYẾN ĐI QUA MẠNG — `.tmp/ws/run`
- Kiểm: 575 test đạt ngoài Unity (1 test cần GameObject như cũ); băm 20 trận trùng `run-base`, bật và tắt roguelite; 10 chuyến 6 bot lưu và tiếp tục trùng 10/10, thắng 8/10. Biên dịch bằng DLL Unity 0 lỗi **khi bỏ `Client/Audio/Barks`** (thư mục đang viết dở, xem cuối mục). Chưa chạy trong Unity, chưa chạy chuyến đi qua UDP thật.

Log (`Host/MatchLogger.cs`, test `Run/MatchLogTests.cs`)
- Trận thuộc chuyến thì mọi dòng có thêm `run` (seed chuyến) và `stage` (từ 0).
- `cardOffered` {survivor (-1 là đội), offer, a, b, c}, `cardPicked` {survivor, offer, card}: ghép bằng `survivor` + `offer`, đừng ghép theo thứ tự dòng (bộ bài kế tiếp có thể đứng trước lá vừa lấy).
- `specialSpawned` {kind, zombie}, `specialCountered` {how}, `specialKilled` {by, how, lifeSeconds, nearSeconds}, `specialLeft` (không ai giết). `how`: `helmetOff`, `speakerShot`, `cracked`, `speakersBroken`, hoặc `health` khi bắn hết máu. CR-08 dùng `nearSeconds`: tính từ lúc có người đứng trong 25 m (số tôi chọn, `NearDistance`; thiết kế chưa ghi "vào tầm" là bao xa).
- `voiceNoise` {survivor, zombie, distance}: một dòng cho mỗi zombie bị giọng nói kéo. `targetCalled`, `bossPhase` {phase 1/2/3/killed}, `stageStarted`, `stageEnded`, `routeChosen` {road, mark, other}, `safeRoomClosed` {by}, `survivorReturned` {lostCard, leftOutside}, `bodyTaken`, `runEnded` {result, runSeconds; thiếu khi chuyến tiếp tục từ bản lưu}. `safeDoorClosed` cũ đổi tên thành `safeRoomClosed`.

Mạng (phiên bản 5)
- Mỗi chặng là một trận mới của phòng (`Round` tăng). `RoomState.Run` (`Sim/Run/RunStage.cs`: seed chuyến, chặng, đường đã chọn) đi kèm gói phòng, đủ để máy khách tự tính cửa, dấu, hai bìa và nạp đúng scene. Vào giữa chuyến là vào thẳng chặng đang chơi.
- Chờ nhau: trận đứng yên ở bước 0 (`RoomHost.Holds`, `MatchRunner.Held`) tới khi mọi người có hình, nhiều nhất `NetSettings.GatherSeconds` = 30 s kể từ lúc chủ phòng nạp xong. Quá hạn thì bot chơi, người đó vào sau. Áp dụng cả cho trận đơn trong phòng.
- Khối `Run` trong ảnh chụp (`Net/RunNet.cs`): cửa, ai ở ngoài, phiếu, đường, hai đồng hồ. Đóng cửa, chọn đường, thẻ đi bằng lệnh input như cũ. Phiếu và chặng vô lý bị từ chối.
- Người chết chơi tiếp bằng bot: lệnh mới `InteractKind.TakeBody`, dùng chung cho chơi một mình và qua mạng (`MatchRunner.TakeBody` đã bỏ). Ảnh chụp mang 3 bit "thân của bạn"; chủ của thân quay lại thì người mượn về thân mình. Mất mạng 3 s cũng về thân mình.
- Chuyến của phòng không lưu, và không đụng tới bản lưu chơi một mình của chủ phòng (`RunDirector.Saves = false`).
- Chủ phòng thoát: khách nhận `Bye` trong 0,3 s, kể cả khi đang tải; `RoomFlow.HostLeft` hiện "Chủ phòng đã rời" rồi về menu.

Gói lớn nhất từ chủ phòng, 5 khách, trễ 50 ms, mất 2 % (`Net/RunNetTests.cs`)
| Lúc | Lớn nhất |
|---|---|
| Đang chơi chặng, màn thử ít zombie | 155 B |
| Đóng cửa, vào phòng an toàn | 205 B |
| Nhận thẻ, bỏ phiếu, đổi chặng (ảnh đầu) | 362 B |
| Trùm thật của T + giữ 90 zombie, 60 s | 978 B (trung vị 548 B) |
| Trùm giả lập, đủ dấu, mất 10 % | 1.162 B |
| Mọi thứ mới cùng lúc | 1.191 B |

Ba dòng đầu đo trên phố phẳng nên ít zombie; trên màn thật ảnh đầu sẽ lớn hơn, bộ gửi luôn cắt ở 1.200 B.

Test chỉ chạy được trong Unity (chưa chạy)
- `StageCompositionTests.EverySetOfDoorsMakesALevel`
- `StageCompositionTests.TheGateGoesToTheChosenPlaceAndOpensThere`
- `StageCompositionTests.ALevelOfItsOwnStaysAsItWasBuilt`
- `InterfaceTests.EveryObjectiveOfAStage`

Cần thử bằng tay hai máy trên bản build (phần `Client` mới chỉ biên dịch): màn chờ đồng đội, đổi chặng cho khách, nhấn E khi chết, chủ phòng thoát giữa chuyến.
Ghế âm thanh: `Client/Audio/Barks/BarkDirector*.cs` dùng `MatchSimulation.TeamSize`, mà `MatchSimulation` là internal của `Sim`; `Client` phải dùng số khác, ví dụ `RoomState.SeatCount`.

## GIAO DIỆN CHUYẾN ĐI (26/12, 23:50) — chưa chạy trong Unity

**Tệp mới**: `Client/UI/Run/{RunMapLayout,RunMap,RouteBoards}.cs`, `Tests/EditMode/RunMapTests.cs`, `Tests/PlayMode/RunFlowTests.cs`; cuối `GameZombie.uss`.

- Màn tải của chặng: `LoadingScreen.SayStage`. Bản đồ rộng tối đa 1500 px, nét của chặng này vẽ dần trong 1,4 s. `GameShell.LoadScene` giữ `allowSceneActivation = false` tới khi bản đồ đã hiện 2,5 s (`LoadingScreen.MapSeconds`), nên trận sau chưa bắt đầu dưới tấm bản đồ. Trận lẻ và về menu không chờ.
- Hai bìa chọn đường: hiện khi đứng cách quầy dưới 4 m và quay về phía quầy; xếp trái/phải đúng như trên quầy; ghi rủi ro, phần thưởng, số người chọn. Câu nhắc E còn "Chọn …".
- Kết quả: bản đồ nhỏ góc phải trên; thua thì tiêu đề nhỏ lại để không chui dưới bản đồ.
- Menu khi `RunConfig.enabled`: "Chuyến đi · 4 chặng, 20–30 phút" (chính), "Trận nhanh · Bến xe, 8 phút" (phụ). Có chuyến đang giữ thì "Chơi tiếp" là nút chính. Phòng chờ: chủ phòng chọn giữa hai kiểu. `GameShell.QuickMatch` nhớ kiểu cho nút "Chơi lại".
- `RoutePiece` thêm `P04`, `P05` ở cuối. Chặng 3: đường A là P04 → P02, đường B là P01 → P05. Bản đồ vẽ Xóm Trọ cho đường A, Phố Quán cho đường B.

**Lỗi luồng đã sửa**
1. Mở thẳng `Level_M1` (Editor, PlayMode) bắt đầu một chuyến và xóa `run.json` đang giữ. Nay là trận lẻ; chỉ scene `Stage_*` mở thẳng mới bắt đầu chuyến, và không lưu.
2. Alt-Tab trong lúc tải: vào chặng mà không tạm dừng. Nay menu tạm dừng mở ngay khi tải xong.
3. Màn kết quả có thể mở trong lúc đang tải scene khác. Nay bị chặn.
4. Shell bị hủy khi scene đang chờ mở sẽ làm kẹt mọi lần tải sau. Nay được thả trong `OnDestroy`.

**Đọc mã, không thấy lỗi**: đăng ký sự kiện (mọi chỗ có hủy đăng ký theo scene), DontDestroyOnLoad (chỉ `GameShell` khi chơi thật), nhạc menu và âm nền, con trỏ, bảng thẻ đang mở lúc đổi chặng, gục/chết lúc cửa đóng, tạm dừng.

**Cần chạy trong Unity**: `RunFlowTests` (2 ca, ca dài tới 30 phút), `RunMapTests.EveryPictureTheStyleSheetNamesIsThere`, `InterfaceFlowTests`, `CoopFlowTests`. Nhìn bằng mắt: màn tải, hai bìa, kết quả, menu ở 1080p, 720p, 4:3.

## VÀO THẲNG CHẶNG, CÂN BẰNG, VÁ LỖI (27/12, 01:45) — chưa chạy trong Unity

- `-gz-stage <1..4>`: `RunShortcut` (Sim) dựng hành trang theo seed, `RunDirector.BeginAt` không lưu. Không có kho lưu nên `run.json` không bị đọc hay ghi. Bản 5 cần `BossConfig.enabled` bật, nếu không chặng 4 không có trùm và `-gz-view boss` báo lỗi "never came".
- `-gz-walkthrough` + `-gz-stage` (hoặc `-gz-run`): bot điều khiển nhân vật 0, máy quay nhìn qua mắt nhân vật đó. Phim của các trận sau trong `-gz-run` nằm ở thư mục con `match-N`.
- `-gz-view boss` (chặng 4, giữ 90 zombie, khởi động 25 s) và `room` (chặng 1–3). Góc đứng gắn vào scene lúc build: `PerfViewScenes`.
- `ConfigBuilder.OfferRuns` tự bật `RunConfig.enabled` khi đủ scene, thiếu thì tắt và cảnh báo.
- `NavMeshQuery.MoveAlong`: zombie không còn kẹt ở góc lỗ khoét; test `NavMeshHordeTests.NobodyIsCaughtOnACornerOfTheMesh`.
- `NetTests.ABadLine...`: chủ phòng đặt ma nơ canh lùi 2,6 m một bước khi người đường truyền xấu nhìn nó. Đây là luật, nên phép đo bỏ qua đúng các bước đó và đếm chúng; ngưỡng 1,5 m giữ nguyên.
- Số cân bằng trong `RunConfig`: `startMinute` 4 / 2 / 3, `maxAlive` 100 / 110 / 120, sóng chặng 1 (18, 34) và chặng 2 (20, 36), `safeAmmoShare` 0,85, `crowdedHordeScale` 1,15. Đo bằng `.tmp/run-c/trips.sh` trên 5 scene thật (bàn đo của QA).
- Cần Unity: `RunFlowTests` (thêm `AStageIsEnteredDirectly`), `NobodyIsCaughtOnACornerOfTheMesh`, hai góc `boss` và `room`.
