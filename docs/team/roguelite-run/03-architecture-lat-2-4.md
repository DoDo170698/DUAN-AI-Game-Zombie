# Hợp đồng M3 lát 3+4 (đợt 1) và lát 2 (đợt 2)

Ngày 2026-12-26. Tiếp nối `03-architecture.md` (**HĐ1**): quy tắc nền, còi, thẻ, đặc biệt ở đó vẫn hiệu lực. Luật và số: `04-game-design.md` (**GD**). Nhãn: [ĐO] đã đo, [ƯỚC] suy ra, chưa chạy.
| Đợt | Người chơi thấy | Chạy trên |
|---|---|---|
| **1 = lát 4 + 3** | Trùm Bầu Sô thay màn cầm cự; Ông Gác; đánh dấu; thẻ C02–C06 | `Level_M1` nguyên ánh sáng, **không nướng lại** |
| **2 = lát 2** | 3 chặng + chặng trùm, phòng an toàn, chọn đường, lưu lượt | Scene mới, sau cổng quyết định nướng sáng (mục 8) |

Ngoài cả hai đợt: Câu Điện, Gánh, thẻ Đ3, Đ4, Đ6–Đ8, C09–C11, C16, mảnh P04+, độ khó 3 mức, thẻ nghề. Tới bản 5.5 đã làm hết những thứ đó, trừ mảnh P07–P09: xem các dòng ghi (5.5) và mục 12.
## 1. Nền mã, thứ tự gộp, cách tắt
- Nền: **sau khi lát 1 (`rogue`, `rogue-gfx`, tiếng) đã gộp và build xanh**, điều phối tạo `.tmp/ws/run` (mã: ghế T, G, C), `.tmp/ws/run-base` (đóng băng) và `.tmp/ws/run-gfx` (dự án Unity: ghế H, A). Trước lúc đó các ghế chỉ viết **tệp mới** ở mục 9 trên bản chép của `rogue`.
- Gộp: khung (C) → T → G → mạng và giao diện → H → A → build → đợt 2. Một ghế giữ khóa Unity mỗi lúc (`.tmp/turn.sh`).
- Tắt được từng phần, mặc định trong mã là tắt, `CFG_*.asset` bật khi đạt nghiệm thu:

| Khóa | Tắt thì |
|---|---|
| `BossConfig.enabled` | Băm trận **trùng lát 1**; `Roguelite.enabled = false` thì trùng M1 dù khóa này bật |
| `Specials.Guard.maxAlive = 0` | Không có Ông Gác, luồng `Specials` không bốc thêm |
| `Specials.Cable.maxAlive = 0`, `Specials.Porter.maxAlive = 0` (5.5) | Không có Câu Điện, không có Gánh |
| `CardDef.enabled` của C02–C06 | Dãy lá mời trùng lát 1 |
| `CardDef.enabled` của C09–C11, C16, Đ3, Đ4, Đ6–Đ8 (5.5) | Băm trận trùng bản 5.3 (đo trên từng cây, trước khi gộp) |
| `RunConfig.enabled` | Vào thẳng `Level_M1` như hiện nay |
## 2. Bước 0: khung chung (ghế C, một lần, chưa có hành vi)
Chỉ thêm ở cuối. Xong thì biên dịch sạch, test cũ đạt, băm không đổi, báo "KHUNG 2 XONG".
```csharp
enum RandomStream { /* cũ */ Boss, Route }
[Flags] enum CommandButtons : ushort { /* cũ */ Mark = 1024 }              // chuột giữa; AllButtons = 0x7FF
enum InteractKind : byte { /* cũ, OpenCabinet = 6 */ ThrowSwitch, HoldBreaker, CloseSafeDoor }   // 7, 8, 9
enum InteractKind : byte { /* cũ, TakeBody = 11 */ StartHorn }             // 12 (5.5): bật Loa Mồi, bấm một lần, không giữ
enum HoldAction  : byte { /* cũ, CallRescue = 5 */ ThrowSwitch, HoldBreaker, CloseSafeDoor }     // 6, 7, 8
enum SpecialKind : byte { None, Helmet, Speaker, Mannequin, Guard, Showman }
enum SpecialKind : byte { /* cũ, Showman = 5 */ Cable, Porter }            // 6, 7 (5.5): Câu Điện, Gánh
enum SpecialPhase : byte { /* cũ, Broken = 4 */ Patrol, Alerted }          // 5, 6: Ông Gác
enum SpecialPhase : byte { /* cũ, Alerted = 6 */ Dying }                   // 7 (5.5): Câu Điện hết máu, không là mục tiêu, không cản đạn
enum CardId : byte { /* cũ, D5 = 10 */ C02, C03, C04, C05, C06 }           // 11..15
enum CardId : byte { /* cũ, C06 = 15 */ C09, C10, C11, C16, D3, D4, D6, D7, D8 }   // 16..24 (5.5)
enum MatchPhase : byte { /* cũ, Ended = 4 */ SafeRoom }                    // = 5, chỉ đợt 2 dùng
enum MatchResult : byte { /* cũ */ StageCleared }                          // = 3, chỉ đợt 2 dùng
enum DamageSource { /* cũ */ BossWave }
enum DamageSource { /* cũ, BossWave = 3 */ Shock, Sweep }                  // 4, 5 (5.5): bị giật, bị đòn gánh quét; là Param của SurvivorDamaged
enum GameplayEventType : byte { /* cũ, 50 loại */
    BossArrived, BossWaveWindup, BossWave, BossChorus, BossShorted, BossSpeakerBroken, BossKilled, SwitchThrown, SwitchBurnt,
    GuardAlerted, GuardWhistleStarted, GuardWhistleEnded, MarkPlaced, LidThrown, LidRang,             // đợt 1: 65 loại
    StageHoldStarted, SafeDoorOpened, SafeDoorClosed, RouteVoteStarted, RouteChosen, SurvivorReturned, BodyTaken, StageEnded } // 73
enum GameplayEventType : byte { /* cũ, 73 loại */
    BellRung, HornStarted, StashTaken, ShockArc, ShockBurst, PorterSweep, SurvivorThrown }       // 80 (5.5)
interface IMatchView { /* cũ, đều có thân mặc định rỗng */ IBossView Boss { get; } IMarkView Marks { get; } IRunView Run { get; } }
struct SurvivorState { /* cũ */ public Vector3 Push; public float PushLeft; }   // bị hất, mục 3.3
```
| Sự kiện | Trường riêng (`Position` luôn có) |
|---|---|
| `BossWaveWindup` / `BossWave` | Direction = trục quạt; Value = giây báo / Amount = số người trúng |
| `BossChorus` | Amount = số zombie gọi, Value = giây tới lần sau |
| `BossShorted`, `BossSpeakerBroken`, `BossKilled` | Actor = người bấm hoặc bắn; Param = pha (1..3); Shorted: Value = giây khựng |
| `SwitchThrown` / `SwitchBurnt` | Target = id vòng, Actor, Value = giây có điện |
| `GuardAlerted`, `GuardWhistleStarted`, `GuardWhistleEnded` | Target = slot; Started: Value = giây; Ended: Param = 1 nếu bị ngắt, Amount = số zombie gọi |
| `MarkPlaced` | Actor, Target = slot zombie hoặc −1, Param = `MarkKind`, Param2 = 1 nếu có hô |
| `LidThrown` / `LidRang` | Direction = điểm rơi − điểm ném, Value = giây bay |
| `BellRung` (5.5, Đ4) | Một sự kiện cho mỗi hướng: Position = chỗ bầy sẽ ra, Amount = số zombie của mọi hướng cộng lại, Param = hướng thứ mấy, Param2 = số hướng, Value = giây tới lúc ra |
| `HornStarted` (5.5, Đ6) | Actor = người bật, Position = chỗ loa, Value = giây |
| `StashTaken` (5.5, Đ7) | Actor, Target = vật phẩm, Amount = số zombie bị gọi |
| `ShockArc` (5.5) | Actor = người bị giật, Target = ô zombie, Position = đầu tia, Direction = từ đầu tới cuối tia, **dài bằng tia**, Amount = HP mất, Param = mắt xích 0..5, 0 là tia từ zombie |
| `ShockBurst` (5.5) | Target = ô zombie, Position = chân zombie, Value = bán kính. Đi trước các `ShockArc` của nó, cùng bước |
| `PorterSweep` (5.5) | Target = ô zombie, Position = chân zombie, Value = bán kính, Amount = số người trúng; trúng 0 người cũng có |
| `SurvivorThrown` (5.5) | Actor = người bị hất, Target = ô zombie, Position = chân người đó lúc trúng, Direction = hướng bay, Value = số mét bay thật. Không có khi người đó gục vì đòn này |
## 3. Trùm Bầu Sô (`Sim/Boss/`, ghế T)
### 3.1 Vị trí trong trận
Trùm **không thêm `MatchPhase`**: gọi bộ đàm xong vẫn vào `Holdout`, vì khoảng 12 chỗ (nhạc, vùng cứu hộ, trần zombie, bot, HUD) đã hiểu đó là trận cuối. Khác biệt duy nhất là `view.Boss.State.Act != None`:
- `MatchFlow`: `Holdout` hết khi trùm chết thay vì khi hết giờ; `HoldoutSeconds = PhaseTimeLeft = 0`. Rồi `RescueArrived` và `Boarding` 30 s y như M1. Thua như M1.
- `PacingSystem`: không gọi `Director` khi trùm sống; `BossSystem` đặt `SpawnOrder` thẳng vào `SpawnQueue`. `HoldoutSchedule`, còi bộ đàm và `SpecialDirector` nghỉ. Trần sống `bossMaxAlive` 90.
### 3.2 Kiểu dữ liệu
Thân trùm là **một slot trong bầy** (`SpecialKind.Showman`): dùng lại NavMesh, tia bắn, bù trễ, ảnh chụp mạng. Luật riêng ở `BossSystem`; `ShowmanAbility : SpecialAbility` chỉ chuyển lời gọi.
```csharp
public enum BossAct : byte { None, Arriving, Roaming, WaveWindup, Shorted, Dying }
public enum CircleMode : byte { Ready, Powered, Cooling, Burnt }
public struct BossState { public BossAct Act; public byte Stage; public ushort Slot;   // Stage 1..3
    public int SpeakerHealth; public float ActLeft, ChorusLeft; public int LouderId;    // người đang dụ, -1 nếu không có
    public int HintCircle; public Vector3 WaveDirection; }
public struct CircleState { public CircleMode Mode; public float Left; }
public interface IBossView { ref readonly BossState State { get; } int CircleCount { get; } ref readonly CircleState Circle(int id); }
public sealed class LevelData { /* cũ */ public IReadOnlyList<CircleDef> Circles; public Vector3 BossSpawn; public IReadOnlyList<GuardPath> GuardPaths; }
[Serializable] public struct CircleDef { public int Id; public Vector3 SwitchPosition, Center; }
[Serializable] public struct GuardPath { public Vector3 A, B, C; }
public sealed class BossConfig { /* CFG_Boss.asset: mọi khóa GD 6.5, mảng 3 phần tử cho số theo pha; validator kiểm */ }
```
- Sân F của `Level_M1`: x 14–58, z 118–154. Tâm vòng khởi điểm: (22, 126), (36, 126), (50, 141), bán kính 5; công tắc cách tâm 6–7 m ngoài vòng. Builder kiểm: cách nhau ≥ 14 m, trên NavMesh, không đè chướng ngại, tới được từ vùng cứu hộ.
- `Shorted` khi trùm đứng trong vòng `Powered`: 8 s, `Part` nhận đủ sát thương. Ngoài lúc đó `Part` ×0,1; thân luôn 0. Vỡ loa cắt ngay `Shorted`, sang pha kế, xóa hồi chiêu sóng.
- **Nghe:** đọc `NoiseBus` **trước** `Horde.Tick`. Điểm mỗi người = Σ bán kính ÷ max(khoảng cách, 1), cửa sổ 2 s; `Voice` mức hét ×1,5; `Gunshot` ×0,5; nguồn −1 bỏ qua. Người đang dụ giữ quyền tới khi người khác hơn 20%.
- Thẻ: C01 kéo zombie thường, không kéo trùm quá mức hét thường. C04, C14 không nhân lên trùm. C12 không áp. C13 áp cho `ThrowSwitch`. Trần sát thương 3 lần vẫn tính.
### 3.3 Hất người chơi
`PushSystem.Apply(id, velocity, seconds)` đặt `Push`, `PushLeft`; `SurvivorMovement` cộng vào vận tốc, motor lo tường. Hủy việc đang giữ E; không hất người gục, người trong vòng `Powered`, người đang miễn thương. `SelfPrediction` đọc `Push` từ ảnh chụp nên không giật quá một lần sửa. Không bao giờ hất ra khỏi NavMesh: điểm rơi không lấy mẫu được thì cắt ngắn.
### 3.4 Bot
Vai mới trong `Bots/BotBossRoles.cs`: `Bait` (≥ 60 HP, thổi còi mỗi 3 s, đứng sau vòng), `Switch` (ưu tiên C13, chỉ bấm khi trùm vào vòng hoặc còn ≤ 1 s sẽ vào), `Gunner` (bắn loa khi `Shorted`, bắn bầy lúc khác). Một người thật thổi còi hoặc đứng ở công tắc 2 s thì bot bỏ vai đó. Mọi bot ra khỏi quạt khi có `BossWaveWindup`.
## 4. Ông Gác, đánh dấu, thẻ Ồn/Im (ghế G)
**Ông Gác** (`Specials/GuardAbility`): `Patrol` theo `GuardPath` 1,4 m/s, đèn soi 20 m; nghe `Voice` ×1,5 bán kính. Phát hiện → `Alerted` (thổi còi 1,5 s) → gọi 12 zombie từ 2 hướng qua `SpawnQueue`, rồi `Active`. Đẩy hoặc khựng ngắt còi. Không gọi lại trong 25 s. Đặt sẵn: `MatchLayout.LiveGuards` lấy từ seed, tối đa 1 trên `Level_M1`; giá 3 điểm; `SpecialNight` thêm trường `guards`. Bot: ngừng bắn zombie chưa đuổi trong 30 m quanh nó trừ khi người thật đã bắn; hạ nó khi đội lộ.
**Đánh dấu** (`Survivors/MarkSystem`): cạnh lên của `Mark`; **chủ phòng** bắn tia từ mắt với `TicksBack`, tối đa 60 m, ưu tiên zombie, rồi vật phẩm, rồi điểm đất.
```csharp
public enum MarkKind : byte { None, Zombie, Pickup, Place }
public struct MarkState { public MarkKind Kind; public bool Called; public ushort Slot, Generation; public Vector3 Position; public float Left; }
public interface IMarkView { ref readonly MarkState Of(int survivorId); }     // mỗi người một dấu, dấu mới thay dấu cũ
```
Có nói hoặc còi trong 1 s **trước hoặc sau** lúc bấm: `Called`, 6 s, bot trong 16 m đổi mục tiêu; im lặng: 2,5 s, bot cộng 15 điểm. Bot không được bỏ người gục hay vai trùm vì dấu. Hồi 0,5 s.
**Thẻ** theo GD 3.2, luật đặt cạnh các luật cũ trong `CardRules`:
| Thẻ | Chỗ sửa | Ghi chú ràng buộc |
|---|---|---|
| C02 Bắt Nhịp (Hiếm) | `WeaponSystem` không cộng độ nở; `VoiceNoise` ×1,5 | `HandState.SteadyLeft` 3 s cho người trong 8 m |
| C03 Ném Vung | `Survivors/LidSystem` | F vẫn đẩy ngay khi bấm; giữ 0,5 s thì ném. Điểm rơi tính một lần lúc ném; kêu 3 s bằng `NoiseKind.Other`, nguồn −1 |
| C04 Chân Đất | `SurvivorMovement`, `DamageService` | "Chưa phát hiện" = `Idle`, `Wander`, `Patrol` và không có mục tiêu. Giá tạm: sóng của Bầu Sô đánh ×1,5 (mục 11) |
| C05 Bịt Nòng (Hiếm) | `WeaponSystem` | Ồn 15 m, `falloffStart` ×0,5 |
| C06 Nín Thở | `ZombiePerception`, `WhistleSystem` | Ngồi yên 2 s: ngoài 4 m mất mục tiêu; còi bị `Reject` |
| C09 Đỡ Hộ (Hiếm, 5.5) | `DamageService`, `CardRules.ShieldOf` | Đồng đội còn đứng gần chủ thẻ nhất trong 5 m: chủ thẻ chịu nửa, làm tròn xuống. Đòn đỡ không chuyển tiếp cho người thứ ba. Phát `HitBlocked` |
| C10 Máu Nóng (Hiếm, 5.5) | `WeaponSystem`, `CardRules.MostHealth` | Súng lục và mã tấu không tính. Trần 60 HP áp cho mọi cách hồi, kể cả phòng an toàn |
| C11 Chưa Xong Đâu (Độc, 5.5) | `LifeSystem`, `CardRules` | Gục giữ súng đang cầm và đổi súng được. Có Đ5 thì cứu chủ thẻ mất 3,75 s |
| C16 Đèn Soi (Hiếm, 5.5) | `Cards/LampSystem` | Ngắm là soi, không thêm phím. Không chậm trùm. Đèn sáng thì không nín thở được (C06) |
| Đ3 Mở Vội (5.5) | `GateSystem`, `PacingSystem` | Thời gian mở chốt lúc gạt công tắc. Chỉ bầy do cổng gọi đông thêm |
| Đ4 Kẻng Báo (Hiếm, 5.5) | `PacingSystem`, `SpawnQueue`, `SpecialAudio` | Game chưa che tiếng theo tường, nên thẻ chỉ kéo dài tầm nghe zombie đặc biệt |
| Đ6 Loa Mồi (Hiếm, 5.5) | `Cards/TeamCards` | Chỉ bật được trong `MatchPhase.Holdout`. Chỗ loa do Sim tự chọn, người dựng màn không phải đặt gì |
| Đ7 Mối Quen (5.5) | `Cards/TeamCards` | Đặt ở điểm vật phẩm đang trống; thiếu chỗ thì ra ít hơn 3 món. Bot không nhặt |
| Đ8 Xả Kho (Độc, 5.5) | `Cards/TeamCards`, `WeaponSystem` | 20 s tính từ lúc vào điểm giữ, có trùm thì từ lúc trùm ra. Luôn chừa ít nhất 1 hộp đạn mỗi chặng |
## 5. Chuyến đi (`Sim/Run/`, ghế C)
**Quyết định chính: mỗi chặng là một `MatchSimulation` mới**, không thay màn giữa trận. Mạng đã có "nhiều trận trong một phòng" (`Round`, `Session`), nên mô phỏng, bầy, NavMesh, ảnh chụp không phải biết tới chuyện đổi màn.
```csharp
public enum RoutePiece : byte { None, P01, P02, P03, P04, P05, P06 }          // thêm ở cuối; P06 có từ 5.5
public enum RouteMark : byte { Familiar, Crowded, Quiet, Rain, Jam }          // thêm ở cuối; Jam (Kẹt Xe) có từ 5.5
public struct StagePlan { public byte Index; public RoutePiece First, Second; public RouteMark Mark; public byte Doors; public ulong Seed; }
public static class RunPlanner {                                              // hàm thuần, chủ phòng và máy khách tự tính
    public static StagePlan Stage(ulong runSeed, int index, byte choices, RunConfig config);     // choices: 1 bit mỗi lần chọn
    public static (StagePlan A, StagePlan B) Offer(ulong runSeed, int index, byte choices, RunConfig config); }
public struct CarriedSurvivor { public bool Dead; public int Health, Medkits; public WeaponState Primary, Pistol;
    public uint Cards; public byte RerollsLeft, Turns; public CardId Newest; public SurvivorStats Stats; }
public sealed class RunCarry { public ulong RunSeed; public byte Stage, Choices; public CarriedSurvivor[] Team; public uint TeamCards;
    public byte TeamTurns; public float Elapsed; public int Kills; }
class MatchSetup { /* cũ */ public RunCarry Carry; public StagePlan Stage; }  // null / mặc định: trận lẻ như hiện nay
public struct RunViewState { public byte Stage, StageCount; public StagePlan OfferA, OfferB; public ushort Votes; public float VoteLeft;
    public float SafeLeft, DoorProgress; public byte Outside; }               // Outside: bit người Khỏe còn ngoài cửa
public interface IRunView { ref readonly RunViewState State { get; } }
```
**Luồng một chặng.** `Advancing` → giữ E cầu dao (`HoldBreaker`) → `Holdout` theo lịch GD 1.3 (`StageHoldSchedule`, số giây cố định) → cửa phòng bắc mở (`SafeDoorOpened`) → mọi người Khỏe vào, giữ E 2 s → `SafeRoom` → `Ended` với `StageCleared` → `RunCarry` → chặng sau.
- **Phòng an toàn nằm ở cuối chặng cũ**, vì phải biết phiếu đường rồi mới biết nạp scene nào. Phiếu đóng → nạp ngầm; mọi người xong thẻ hoặc hết giờ (`safeRoomMaxSeconds`) → màn tối → dời **−148 m theo z** về phòng nam giống hệt → mở cửa. Thẻ chưa chọn được mang sang theo `Turns`.
- Vào `SafeRoom`: xóa bầy, hồi theo GD 1.4, người chết trở lại 50 HP, súng 50%, mất `Newest`; phát lượt thẻ; phiếu đường dùng lại luật phiếu của `CardSystem` (tách ra `Match/TeamVote.cs`).
- **Nhận thân bot:** chết ≥ 15 s và còn bot Khỏe → não người gắn vào thân đó (`SetBrain`), phát `BodyTaken`. Thẻ, đạn, máu thuộc **thân**. `MatchSetup.Seats[]` nhớ ghế gốc; hết chặng trả về ghế gốc. Không còn bot thì xem.
- **Seed:** `StagePlan.Seed = Hash(runSeed, index)`; đường lấy luồng `Route` của `runSeed`. Thẻ dùng `runSeed` và số lượt **toàn chuyến** để chặng nào cũng không lặp lá. Đổi đường không đổi thẻ, đổi thẻ không đổi bản đồ.
- **Lưu lượt** (`Host/RunSaveStore`): chỉ khi một mình; ghi lúc `StageEnded`, tệp JSON cạnh tệp cài đặt, có `format`, `contentHash` (băm cấu hình), ghi tệp tạm rồi đổi tên. Tiếp tục: **xóa tệp trước khi vào trận**. Sai băm hoặc hỏng: bỏ, báo một câu, không ném lỗi.
- Luật ghép GD 2.3: từ 5.5 `RunPlanner` lấy cặp từ bảng `RunPairs.All` (tám cặp). Chặng 1 chọn một trong ba cặp mở màn theo seed; hai bìa của các chặng sau là hai cặp khác nhau, khác cả dấu đường; chặng cuối luôn là P03. Tắt `RunConfig.morePairs` thì về đúng luật cũ (`BeforeThereWasAList`).
## 6. Gói mạng (ghế C giữ `Net/*`)
| Phiên bản | Đợt | Đổi |
|---|---|---|
| 3 | Lát 1 | Khối thẻ, đặc biệt (HĐ1 mục 6). **Nên nới ngay, vì chưa phát hành:** loại sự kiện 7 bit, `InteractKind` và `HoldAction` 4 bit, loại đặc biệt 3 bit |
| **4** | 1 | Dưới đây |
| **5** | 2 | Dưới đây |
| **12** | Bản 5.5 (11 chỉ dùng trong lúc làm) | `Hand` thêm Đèn Soi 6 bit, `Team` thêm nhóm loa và Xả Kho, `Special` thêm máu thúng sau 7 bit (bảng ở HĐ1 mục 6), mỗi chỗ trong gói `Room` thêm mã người 16 bit. Số loại sự kiện tính từ enum. Gói `Room` thêm nghề, lá thứ hai của từng ghế và một bit "Báo trước lâu hơn"; gói `Enter` thêm ghế và lá muốn lấy; gói lệnh thêm 1 bit, có câu nhanh thì thêm 4 bit. Gói to nhất bị chặn cứng ở 1.200 byte (`NetProtocol.cs`), chưa đo lại sau khi gộp |

- **v4:** nút 11 bit. `Boss`: hành động 3, pha 2, slot 8, loa 11, tick hết 16, tick điệp khúc 16, người dụ 3, vòng gợi ý 2, hướng sóng 8. `Circle` × 3: 2 + tick 16. `Mark` × 6: loại 2, hô 1, slot 8 + thế hệ 16 hoặc điểm 47, tick 16. `Survivor`: `Push` 12×3 + tick 16. `Hand`: `SteadyLeft`, hồi ném vung, 16 bit mỗi số.
- **v5:** `Accept` thêm `RunSeed`, chặng, `Choices`, băm nội dung, và `RunCarry` rút gọn (thẻ, lượt); ảnh chụp thêm "thân của bạn" 3 bit và khối `Run`. Giới hạn 256 byte phía máy khách giữ nguyên.
- Tất cả là nhóm delta, đứng yên tốn 1 bit mỗi nhóm. Mốc: trận trùm 90 zombie, 6 máy, trung vị ≤ 1.000 byte mỗi gói, không gói nào quá 1.200.
- **Đổi chặng:** chủ phòng gửi kế hoạch, mỗi máy tự nạp; chờ tối đa 20 s, máy chưa xong thì bot giữ thân. `ConfigHash` phủ `BossConfig`, `RunConfig` và **mọi** scene chặng.
- Không dự đoán: sóng, vòng điện, dấu, cửa. Báo sóng 0,7 s phải còn ≥ 0,45 s trên máy khách ở độ trễ 150 ms; máy khách vẽ theo tick kết thúc, không theo lúc nhận.
## 7. Hình, tiếng, ngân sách
| Việc | Tên tệp và luật |
|---|---|
| Trùm | `Special_Showman`: thân `MS_Special_Showman.fbx`, xương `Bip01` phóng 1,35 lần, 4 LOD; xe loa là **lưới tĩnh rời đúng cỡ thật** (`_Cart_Base`, `_Cart_Wheel` × 4, `_Cart_Speaker_{A,B,C}` và bản `_Broken`), cả bộ ≤ 25.000 tam giác LOD0, 9 vật vẽ theo thiết kế (đo trong Editor 2026-12-27: trùm, xe, quạt, vòng và dây cộng lại 12 lệnh vẽ, hạn 15); mỗi atlas 2K `{BC,N,MOS,ID,E}`; `special_showman_cart.json` ghi điểm móc, hộp trúng, thứ tự vỡ C → B → A |
| Động tác | Kéo xe, dậm sóng 0,7 s, khựng, gục; nướng qua `ZombieAnimBaker`, thêm ở cuối bảng `ZombieMotion` |
| Ông Gác | `Special_Guard`: mũ, áo bảo vệ, chùm chìa khóa, đèn pin; đưa còi lên miệng 1,5 s |
| Vòng điện | Đèn sân khấu thật + decal bán kính 5 m; 4 trạng thái đọc được khi đổi sang xám; quạt sóng vẽ trên đất |
| Tối sân ở pha 2 | **Không nướng bản thứ hai**: tắt 3 đèn `Flood` thật của sân F, hạ phơi sáng bằng volume; ánh sáng gián tiếp đã nướng còn lại là chấp nhận |
| Tiếng | `Specials/SFX_Showman_{Step,WaveWindup,Wave,Short,SpeakerBreak,Death}`, `SFX_Guard_{Step_Loop,Whistle,WhistleCut}`, `World/SFX_Circle_{On,Off,Burn}`, `World/SFX_Lid_Ring`, `UI/SFX_UI_Mark`; nhạc `Music/MUS_Boss_{L1,L2,L3}` cùng nhịp, cùng độ dài, mỗi loa vỡ tắt một lớp. Tự soạn, ghi sổ |
| Câu Điện, Gánh (5.5) | `Special_Cable`, `Special_Porter`: `MS_*.fbx` và `T_*`. Đòn gánh, hai thúng, hai thúng rách và sáu món hàng rơi là lưới rời. Động tác riêng: `A_Special_Cable_{Charge,Discharge,Dying}`, `A_Special_Porter_{Carry,Brace,Sweep,Empty}` |
| Dáng zombie (5.5) | `ZombieMotion` chỉ để vẽ, không qua mạng, nên từ 5.5 giá trị mới nằm cả ở giữa bảng. Mã và bản nướng `ZA_*.asset` phải đi cùng nhau |
| Tiếng (5.5) | 16 tiếng, thêm ở cuối `AudioCue`: `Specials/SFX_Cable_*`, `SFX_Porter_*`, `SFX_Basket_*`, `World/SFX_Alarm_Gong`, `SFX_Lure_Music`. Làm bằng `tools/audio/special.py`; thiếu clip nào thì `AudioBuilder.Build` báo lỗi |
| Thoại (5.5) | 10 dịp mới của `Bark`, số 45 đến 54. Câu Điện: thấy, nạp điện, bị giật, hạ. Gánh: thấy, gồng, vỡ một thúng, vỡ cả hai, bị hất, hạ |

**Khung hình:** ≥ 60 fps theo AC-29 trên GTX 1660 SUPER, cảnh trùm pha 3 với 90 zombie. Trùm + 3 vòng + hiệu ứng: ≤ 15 lệnh vẽ, tối đa 1 đèn đổ bóng thêm. (Đo trong Unity 26/12: 12 lệnh vẽ, 0 byte; đám đông 150 con với 8 con đặc biệt 99 lệnh.) Mô phỏng trận trùm không chậm hơn 150 con thường của nền, đo cùng máy, cùng phiên. Không cấp phát khi chạy ổn định.
## 8. Tách màn và nướng sáng (chỉ đợt 2, cổng quyết định)
**Số đo hiện có [ĐO]:** `Level_M1` nướng **920 s** trên GPU máy này (3 lightmap 2K), `PerfHorde` 87 s. Dữ liệu: 118 MB lightmap và phản xạ, 21 MB probe. Con số "hơn 1 giờ" là cả lần dựng đầu gồm nhập asset và shader. Build gần nhất: nội dung 219 s, player khoảng 14 phút.
**Phát hiện chặn cách của GD 2.1:** dự án dùng Adaptive Probe Volumes. Gói URP Core đang dùng chỉ nhận **một** `ProbeVolumeBakingSet` cho mọi scene đang mở; scene thuộc set khác bị bỏ qua lặng lẽ (`ProbeReferenceVolume.AddPendingSceneLoading`). Vậy "mỗi ô một scene, một bản nướng riêng, ghép tự do" cho lightmap thì được, nhưng nhân vật và zombie sẽ mất ánh sáng gián tiếp ở một ô.
| Cách | Cách làm | Nướng lại khi sửa một mảnh | Dung lượng |
|---|---|---|---|
| **A. Scene theo cặp (chọn cho đợt 2)** | `Stage_P01_P02.unity` chứa phòng nam, ô 1, khớp, ô 2, khớp, phòng bắc; một set riêng; đúng đường ống `EnvBake` đang chạy | Các cặp có mảnh đó, khoảng 16 phút mỗi cặp [ƯỚC] | khoảng 145 MB mỗi cặp [ƯỚC] |
| **B. Lightmap theo ô, probe theo cặp** | Scene ô chỉ có lightmap và phản xạ; scene mỏng `Probes_P01_P02` giữ set của cặp; nạp cộng dồn | Chỉ ô đó (khoảng 6–8 phút [ƯỚC]) và probe của các cặp chứa nó | 9 mảnh × 2 ô khoảng 0,7 GB + 22 cặp × 21 MB = khoảng 1,2 GB [ƯỚC] |

- Đợt 2 cần 2 cặp + `Stage_P03`: khoảng **0,35 GB**, dưới mức 0,7 GB đã duyệt; nướng khoảng **40–45 phút** lần đầu [ƯỚC], sửa một mảnh thì nướng lại tối đa 2 cặp. A không mở rộng được: đủ 22 cặp là khoảng 3,2 GB và 6 giờ.
- **`EnvBake` phải đổi:** `InputHash` đang băm chung mọi tệp nguồn nên sửa một mảnh làm hỏng mọi scene. Đổi sang băm theo scene = nguồn chung + `Editor/Art/Pieces/<Mảnh>.cs` + `plan` của scene đó. Hiện chỉ nướng `LevelScene` và `PerfScene`: đổi thành danh sách.
- Tách mảnh trong mã: `ILevelPiece.Build(PieceContext, Transform)` với gốc cục bộ; `LevelBuilder` chỉ còn ghép. **Trước tiên dựng lại `Level_M1` từ các mảnh và chứng minh `plan` không đổi**, nên `Level_M1` không phải nướng lại.
- Cửa, vật cản, biến thể là vật động, không vào bản nướng. NavMesh: mỗi scene cặp một bản dựng sẵn; vật cản khoét như lát 1. Không dựng NavMesh lúc chạy.

**Cổng quyết định, theo thứ tự, chỉ cặp P01–P02:**
1. Hình thô chưa nướng: đi hết chặng, đổi chặng, nạp < 5 s trên máy này. Trượt thì dừng.
2. Cách A: nướng, đo giờ và MB, chụp 6 góc ở hai phòng và khớp. **Đạt:** ≤ 25 phút, ≤ 170 MB, hai phòng an toàn lệch sáng không thấy khi nhấp nháy ảnh, fps theo AC-29.
3. Cách B trên cùng cặp, chỉ sau khi 2 đạt và **trước khi** làm P04: probe hai ô đúng, không vệt nối trong khớp. Đạt thì các mảnh mới dùng B; trượt thì giữ A và chọn tay 6–8 cặp.
## 9. Chia việc: mỗi tệp một chủ
Đường dẫn dưới `Assets/GameZombie/Scripts/`. Cần sửa tệp ghế khác thì gửi chủ tệp đúng dòng gọi.
| Ghế | Đợt 1 | Đợt 2 |
|---|---|---|
| **T** luật trùm (engineer) | `Sim/Boss/*`, `Sim/Specials/ShowmanAbility`, `Sim/Survivors/PushSystem`, `Sim/Director/*`, `Sim/Zombies/*`, `Sim/Bots/{BotBossRoles,BotSquadBoard,BotRoles}`, `Config/BossConfig` | Cân bằng 3 chặng, `StageHoldSchedule`, bot giữ cầu dao và đóng cửa |
| **G** Ông Gác, đánh dấu, thẻ, giao diện (engineer) | `Sim/Specials/*` còn lại, `Sim/Cards/*`, `Sim/Survivors/*` trừ `PushSystem`, `Sim/Combat/*`, `Sim/Bots/*` còn lại, `Config/{CardConfig,SpecialConfig}`, `Client/Input/*`, `Client/UI/*` (thanh trùm, dấu, mũi tên vòng) | Màn chọn đường, cửa, xem đồng đội, tiếp tục lượt |
| **C** chuyến đi, khung, mạng (engineer) | Khung mục 2; `Sim/Match/*`, `Sim/Core/*`, `Config/{MatchConfig,ConfigValidator}`, `Host/*`, `Net/*`, `Editor/ConfigBuilder`; viết sẵn `Sim/Run/*` ngoài Unity | `Sim/Run/*`, `Host/{RunDirector,RunSaveStore}`, `Client/Net/*`, v5 |
| **H** hình (Blender + graphics) | `tools/blender/special_*`, `Client/Views/*`, `Client/Vfx/*`, `Client/Graphics/*`, `Editor/Art/*`, `Editor/LevelRogueBuilder` (vòng, đường tuần), `Art/**`, scene, dòng sổ | `Editor/Art/Pieces/*`, `EnvBake`, K01, scene cặp, cổng mục 8 |
| **A** tiếng | `Client/Audio/*`, `Editor/AudioBuilder`, `Audio/**`, `CFG_Audio`, `tools/audio/*`, dòng sổ | Phòng an toàn, cửa, chuông 15 s |

- Test: T `Tests/EditMode/Boss/*`; G `Specials/*`, `Cards/*`, `MarkTests`; C `Run/*`, `Net/*`, `Support/*`. `Bots/` có hai chủ theo tệp; `BotBrain` của G, T chỉ xin một dòng gọi `BotBossRoles`.
- H và A lấy `Sim/` từ `run` sau "KHUNG 2 XONG", chỉ đọc. H dùng thân `Male_Adult_05` phóng 1,35 làm hình tạm, nên T không chờ mô hình.
## 10. Nghiệm thu bằng bot
| Mã | Phải đạt | Ghế |
|---|---|---|
| BT-01 | Tắt từng khóa ở mục 1: băm 20 trận trùng bản trước | C |
| BT-02 | Cùng seed hai lần trùng băm khi bật tất cả; hai seed khác nhau cho lịch gọi bầy khác nhau | T |
| BT-03 | 100 trận trùm, 6 bot, trên màn thật: hạ trùm 45–65%; thời gian trùm khi thắng trung vị 150–240 s, không trận nào > 420 s; mỗi pha cần 1–3 lần khựng | T |
| BT-04 | Vai bot: khựng đầu tiên ≤ 45 s ở ≥ 90% trận; người dụ gục thì có người thay ≤ 5 s; bỏ vai khi người thật làm | T |
| BT-05 | Sóng: đứng trong vòng điện không bao giờ trúng; 10.000 lần hất không ai ra ngoài NavMesh hay xuyên tường | T |
| BT-06 | 1 người thật đứng yên + 5 bot vẫn hạ được trùm ≥ 35% | T |
| GT-01 | Ông Gác: bot đi qua hoặc hạ mà còi không xong ≥ 70% của 50 lần; đẩy ngắt còi 100%; không gọi lần hai trong 25 s | G |
| GT-02 | Dấu có hô: ≥ 4 trong 5 bot trong 16 m đổi mục tiêu ≤ 0,5 s; không bot nào bỏ người đang cứu | G |
| GT-03 | C02–C06: test luật, giá, trần như RT-04; 100 seed, thẻ lệch tỉ lệ thắng ≤ 15 điểm % | G |
| CT-01 | `RunPlanner` 10.000 seed: đúng luật ghép, hai bìa khác dấu; chủ phòng và máy khách tính giống nhau | C |
| CT-02 | Chuyển chặng: máu, đạn, thẻ, chỉ số đi qua đúng; người chết trở lại đúng luật; lưu → tắt → tiếp tục cho băm bằng chơi liền | C |
| CT-03 | Cả chuyến 30 seed, 6 bot: thắng 20–40%, 1.260–1.620 s, không kẹt cửa, đưa về ≤ 2 lần mỗi chặng (CR-01, 02, 09) | C, T |
| NT-01 | v4, v5: mã hóa hai chiều, nhiễu, vào giữa trận trùm và giữa phòng an toàn; mốc gói mục 6 | C |
| HT-01 | Ngân sách mục 7; trùm và Ông Gác nhận ra ở 25 m; trạng thái vòng phân biệt được khi ảnh xám | H |
## 11. Rủi ro, thử sớm, việc cần quyết
| Rủi ro | Thử sớm | Chủ |
|---|---|---|
| **Lớn nhất đợt 1: bot không đánh được vòng "dụ – bấm – bắn"**, khi đó chơi một mình bế tắc | Trước mô hình và tiếng: T viết `BossSystem` + vai bot, chạy BT-03 ngoài Unity trên sân F thật bằng khung chạy màn thật của ghế đặc biệt. Hạ trùm < 20% sau hai vòng chỉnh: vòng có điện 10 → 14 s, vòng gần nhất tự bật mỗi 45 s | T |
| **Lớn nhất đợt 2: probe và nướng theo ô** | Cổng mục 8; phần Sim không phụ thuộc kết quả | H |
| Hất người chơi giật trên máy khách | Hai tiến trình, trễ 150 ms, đo sai lệch sửa vị trí ngay khi có `PushSystem` | C, T |
| Lát 1 chưa đóng (gói mạng v3 chưa có, RT-11 chưa đo) | Không mở `run` trước khi lát 1 build xanh; ghế viết tệp mới trước | điều phối |
| Tiếng ồn: chỉ súng nổ thì trùm chạy theo người bắn nhiều nhất | BT-03 ghi tỉ lệ "người dụ là Bait"; dưới 60% thì hạ hệ số súng 0,5 → 0,3 | T |

**Điều phối cần quyết** (chưa trả lời thì dùng mặc định):
1. Đợt 2 nướng theo **cặp** (cách A), khác GD 2.1 "mỗi mảnh một scene". Kết quả: giữ cách A cho mọi mảnh tới 5.5, chọn tay tám cặp.
2. Giá của C04 trong GD dựa vào Câu Điện chưa có. Mặc định: sóng Bầu Sô đánh ×1,5.
3. Pha 2 chỉ tắt đèn thật, không nướng bản tối. Mặc định: đồng ý.

## 12. Bản 5.5 thêm gì
Bản cuối về nội dung. Mục này chỉ ghi phần khung; luật và số ở `04-game-design.md`, chữ và màn hình ở `04-ui-spec.md` mục 8.

**Phiên bản:** `NetProtocol.Version` 12, `RunContent.Version` 3, `RunSaveStore.Format` 3. Chuyến đang lưu của bản cũ bị bỏ, hồ sơ và cài đặt giữ nguyên.

```csharp
enum Job : byte { None, Worker, Nurse, Doctor, Guard, Vendor, Mechanic }     // đúng thứ tự nhân vật 0..5: Of(survivorId) = survivorId + 1
static class JobCards { bool AreOn(MatchConfig); Job Of(int survivorId); int SurvivorOf(Job); CardId Card(MatchConfig, int survivorId, bool second); }
class RogueliteConfig { /* cũ */ bool jobs; IReadOnlyList<JobDef> jobCards; bool botRerolls; int botRerollBelow = 1; }
class RunConfig { /* cũ */ float longWarningScale = 1.5f; bool morePairs; float jamChance = 0.35f; int jamAmmoBoxes = 2; }
static class RunPairs { IReadOnlyList<RoutePair> All; }                       // tám cặp, nguồn duy nhất
enum QuickWord : byte { None, Go, Wait, Follow, Careful, Medkit, Thanks, Sorry, Quiet }
enum GameplayEventType : byte { /* cũ, SurvivorThrown */ QuickWordSaid }      // Actor, Param = QuickWord, Value = tầm zombie nghe
enum BotGoal : byte { /* cũ, Horn */ Gather, Wait }
```

| Chỗ | Luật phải giữ |
|---|---|
| Nghề | Nghề gắn với nhân vật, chọn nghề là chọn nhân vật. Người chơi một mình **không còn luôn là nhân vật 0**: dùng `CombatHud.PlayerId` hoặc `RoomSession.Seat`. `MatchSession.PlayerId` là hằng 0, chỉ còn cho máy tự chơi |
| Phòng | `RoomState.HostSeat` là thuộc tính, chủ phòng đổi được ghế ở phòng chờ. Mỗi ghế có thêm `RoomSeat.SecondCard`. Chủ phòng chốt ghế và lá, khách chỉ xin |
| Ngẫu nhiên | Luồng `Route` thêm hai phần: cặp cảnh `0x700`, kẹt xe `0x800`. Nghề của Chuyến Hôm Nay lấy từ luồng `Cards` |
| Câu nhanh | Đi trong gói lệnh như còi; chủ phòng đếm 2 s nghỉ, câu gửi dồn bị bỏ. Lệnh cho bot nằm ở `Sim/Bots/BotOrders.cs`. Mọi máy chọn cùng một câu thu vì chọn theo bước của sự kiện |
| Thoại | `Bark` 55 đến 62 là tám câu nhanh (`QuickGo` tới `QuickQuiet`), 63 còn trống, 64 là `Announce` |
| Báo trước lâu hơn | Một bit trong gói `Room`, nhân vào `warningScale` lúc áp `RunVariant`, nên băm cấu hình gốc không đổi. Có hiệu lực từ chặng sau |
| Chỉ để hiển thị, không vào băm và gói mạng | Xe cứu hộ (`Client/Views/Level/RescueBus.cs`, `RescueBusTrack.cs`, `PF_RescueBus.prefab`), zombie giật khi trúng đạn (`ZombieFlinch.cs`, `ZombieMotion` thêm 5 dáng), chú thích tiếng động, ba khoảnh khắc (`MomentLog.cs`) |
| Phố và nhà dày hơn | `Editor/LevelDress*.cs`, gọi một dòng trong `StageBuilder.Build`: dây điện, dây phơi, bạt, xe máy, quán dọn hàng, bàn thờ ông Địa, vũng nước, rãnh nước, vạch sơn, tờ dán, đồ bếp và đồ phòng ở, cửa sổ sáng, trời mới. Nằm dưới `Level/Dress`, không vật cản, không đổ bóng, không phải nướng lại sáng. Tắt khi dựng cảnh: biến môi trường `GZ_DRESS=none`, hoặc chỉ bật từng phần (`overhead,walls,ground,rooms,far`) |
| Dựng lại | Đổi `ZombieMotion` thì phải nướng lại zombie (`GameZombie/Bake Zombies` hoặc `tools\full-build.cmd`), không thì trận báo lỗi "The bodies are out of date" |

**Tắt từng phần:** `Roguelite.jobs = 0` (về màn thẻ mở màn), `Run.morePairs = 0` và `Run.jamChance = 0` (kế hoạch chuyến đi trùng bản 5.3: 24/24 chuyến cùng thống kê). `Roguelite.botRerolls` (bot tự đổi thẻ) có trong mã nhưng **tắt sẵn**: đo thấy không có lợi, lại lấy mất lượt đổi của người vào giữa chuyến. Luật gốc "người thật đổi thẻ của bot" **chưa làm**.

**Tham số mới của exe:** `-gz-long-warnings`, `-gz-road ketxe`.
