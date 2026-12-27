# Hợp đồng M3 Roguelite, lát 1 "Đêm nào cũng khác"

Ngày 2026-12-26. Ràng buộc cho 5 ghế. Luật và số: `04-game-design.md` (**GD**); màn hình: `04-ui-spec.md` (**UI**). Tệp này thắng khi lệch về kiểu dữ liệu và chủ tệp.
Mục tiêu: `Level_M1`, 10 thẻ, 3 zombie đặc biệt, còi, vật phẩm và vật cản theo seed. Ngoài lát: ghép màn, phòng an toàn, thẻ nghề, đổi thẻ của bot, mở khóa.
Quyết định của điều phối: một người mở tủ thì cả đội nhận lượt; thẻ mở màn là 1 trong 3 lá; Đ1, Đ2 nhóm Kề, Đ5 nhóm Liều.
## 1. Nền mã
| Thư mục | Vai trò |
|---|---|
| `.tmp/ws/rogue` | **Nền của lát 1**, ghế (a) và (b) sửa ở đây. Chép từ `.tmp/ws/net` 17:53 ngày 26/12 (M1 + M2a + M2b đang dở) và đã gộp phần Sim của `.tmp/ws/voice` (`VoiceNoise`) |
| `.tmp/ws/rogue-base` | Bản đóng băng của nền, làm gốc gộp ba chiều. **Không ai sửa** |
| `.tmp/rogue-test/run.sh [tên test]` | Biên dịch Sim + Net + test ngoài Unity. Trên nền: 124 đạt, 0 trượt. **Client chưa được biên dịch**: M2b còn đang sửa lúc chép |
| `.tmp/ws/rogue-gfx` | Dự án Unity đủ cho ghế (d): `python -I tools/ws-snapshot.py rogue-gfx`, chạy sau khi `chars` đã gộp vào dự án chính và Unity chính đã đóng |

- Không dựng trên `net-hold` (đã nằm trong `net`) hay dự án chính (thiếu `Step`, `SelfPrediction`, `HordeHistory`).
- **Thứ tự gộp vào dự án chính:** chars → voice → M2b → (a)+(b) → (d) → (e). Lệnh: `python -I tools/ws-merge.py rogue --base .tmp/ws/rogue-base --dry-run`, xem xung đột rồi `--apply`. Người điều phối gộp; các ghế không tự gộp.
- Trước khi gộp, (a) kéo `net` và `voice` mới nhất vào `rogue` một lần, chạy lại toàn bộ test. M2b giữ `Net/`, `Client/Net`, màn phòng; lát này chỉ thêm vào `Net/` đúng mục 6.
- **Lùi:** `MatchConfig.Roguelite.enabled = false` trả về đúng trận M1: không thẻ, không đặc biệt, không bốc ngẫu nhiên thêm. Phải có test băm chứng minh.
## 2. Bước 0: khung chung
Ghế (a) làm **trước**, một lần, chưa có hành vi; biên dịch sạch, 124 test cũ vẫn đạt, băm trận cũ không đổi, rồi báo "KHUNG XONG". Trong lúc chờ, (b) viết tệp mới trong `Sim/Specials/`; (c), (d), (e) không phải chờ. Từ đó mỗi tệp chỉ một chủ (mục 9).
```csharp
// Sim/Core: thêm vào cuối, không chèn giữa
enum RandomStream { /* cũ */ Cards, Specials, Layout }
[Flags] enum CommandButtons : ushort { /* cũ */ Whistle = 512 }           // AllButtons = 0x3FF
enum InteractKind : byte { /* cũ */ OpenCabinet }                          // = 6, bấm một lần, không giữ
enum RejectReason : byte { /* cũ */ CardGone }                             // lá mời đã đổi hoặc hết lượt
enum HitZone : byte { Body, Head, Part }                                   // Part = loa
enum PickupKind : byte { /* cũ */ AmmoHalf }
enum GameplayEventType : byte { /* cũ, tới MatchEnded */
    CabinetOpened, CardTurnGranted, CardTaken, TeamCardTaken, WhistleBlown, LureStarted, HitBlocked,
    SpecialSpawned, SpecialRevealed, SpecialPartHit, SpecialPartBroken, SpecialWindup, SpecialKilled }
struct SurvivorCommand { /* cũ */ public CardAction Card; public byte CardOffer; }
enum CardAction : byte { None, Take1, Take2, Take3, Reroll, Vote1, Vote2, Vote3 }
struct SurvivorStats { /* cũ */ public int ZombiesLured, NoiseMade, KillsWhileDowned, HelmetsKnocked, WatchTicks,
    SpeakersBroken, LastZoneEntryTick; }                                   // cho 10 danh hiệu, UI mục 5
interface IMatchView { /* cũ */                                            // có thân mặc định: RemoteMatchView và test cũ không vỡ
    ICardView Cards => NoCards.Instance;  ISpecialView Specials => NoSpecials.Instance; }
class MatchSetup { /* cũ */ public StartCard[] StartCards; }               // null: cấp lượt mở màn ở tick 0
struct StartCard { public CardId Card; public bool RerollUsed; }
```
Ý nghĩa sự kiện (`ActorId` người gây, `TargetId` slot zombie hoặc id vật, `Position` luôn có):
| Sự kiện | Trường riêng |
|---|---|
| `CabinetOpened` | Target = id tủ |
| `CardTurnGranted` / `CardTaken` / `TeamCardTaken` | Param = số lượt cộng / `CardId` / `CardId` |
| `WhistleBlown`, `LureStarted` | Lure: Value = giây, Amount = số zombie bị kéo |
| `HitBlocked` | Actor = người được che, Target = zombie. 5.5: Param = 1 khi có người đỡ hộ (C09), Param2 = người đỡ |
| `SpecialSpawned`, `SpecialRevealed`, `SpecialWindup`, `SpecialKilled` | Param = `SpecialKind`; Windup: Actor = nạn nhân, Value = giây báo trước; Killed: Param2 = 1 nếu đã khắc chế đúng cách. 5.5: Windup của Câu Điện có Param2 = 1 là lần phóng lúc chết, khi đó Actor = −1; Windup của Câu Điện và Gánh máy khách nghe ngay, không đợi hình |
| `SpecialPartHit`, `SpecialPartBroken` | Param = `SpecialKind`: mũ rơi (Direction = hướng văng), loa vỡ, vỏ nứt. 5.5: thúng của Gánh, Param2 = 0 thúng trước, 1 thúng sau, mỗi thúng vỡ một lần |

Loa nổ gây choáng cả bầy là một `SpecialPartBroken`; không phát sự kiện cho từng con.
## 3. Thẻ (`Sim/Cards/`)
```csharp
public enum CardId : byte { None, C01, C07, C08, C12, C13, C14, C15, D1, D2, D5 }  // lưu và gửi bằng số, chỉ thêm ở cuối
public enum CardGroup : byte { On, Im, Ke, Lieu, Kheo }   public enum CardRarity : byte { Common, Rare, Unique }
[Serializable] public sealed class CardDef { CardId id; CardGroup group; CardRarity rarity; bool team; bool botRefuses; bool enabled; }
public sealed class CardConfig { CardDef[] cards; /* + từng số của luật, vd lureRadius 25, lureSeconds 4, lureCooldown 20 */ }
public struct CardOffer { public CardId A, B, C; public byte Number; }     // Number 1..15 xoay vòng, 0 = không có lời mời
public struct HandState {                                                   // mỗi người
    public uint Owned; public CardOffer Offer; public byte Turns, RerollsLeft;   // bit = (int)CardId
    public float TurnAge, LureLeft, LureCooldownLeft, BlockCooldownLeft; }        // giây
public struct TeamCardState {
    public uint Owned; public CardOffer Offer; public byte Turns, OpenedCabinets;
    public ushort Votes; public float VoteLeft;                              // 2 bit mỗi người, 0 = chưa bỏ; VoteLeft < 0: chưa đếm
    public int VoteOf(int survivorId); }
public interface ICardView { ref readonly HandState Hand(int survivorId); ref readonly TeamCardState Team { get; } }
public static class CardOffers {   // hàm thuần, màn mở màn gọi trước khi có trận
    public static CardOffer Personal(ulong seed, int survivorId, int turnIndex, int reroll, uint owned, CardConfig config);
    public static CardOffer Team(ulong seed, int turnIndex, uint owned, CardConfig config); }
public static class CardRules {   // hàm thuần trên IMatchView: mô phỏng, dự đoán ở máy khách, bot, HUD cùng gọi
    public static bool Has(IMatchView v, int id, CardId card);              // gồm cả thẻ đội
    public static float ReloadScale(IMatchView v, int id, out int donorId); // C08, D5; sàn 0,5
    public static bool MayReload(IMatchView v, int id);                     // C14
    public static bool BodyCountsAsHead(IMatchView v, int id);              // C14, theo băng TRƯỚC khi trừ viên
    public static float HoldSeconds(IMatchView v, int id, HoldAction a);    // C13, D5; cứu không dưới 2 s
    public static float ShoveCooldown(IMatchView v, int id);                // C15; sàn 0,6
    public static float BleedoutSeconds(IMatchView v);                      // D5
    public static int BlockerBehind(IMatchView v, int id);                  // C07, -1 nếu không có
    public static bool IsActiveNow(IMatchView v, int id, CardId card); }    // viền sáng ô thẻ, UI mục 3
```
**Áp vào mô phỏng.** Không có bảng hệ số chung. Mỗi luật được hỏi đúng chỗ nó đổi hành vi:
| Thẻ | Chỗ gọi (chủ tệp) |
|---|---|
| C08, C14, D5 | `WeaponSystem.TryStartReload` (a): thời gian chốt lúc bắt đầu nạp; người cho đạn mất 5 viên dự trữ lúc **nạp xong**, thiếu thì mất hết phần còn. C14 trong `PelletDamage`: chỉ đổi hệ số, `Zone` vẫn là `Body` |
| C15 | `ShoveSystem` (a) đọc hồi chiêu và gọi `ApplyShove(..., domino: true)`; dây chuyền ở bầy (b), một cấp, mỗi con khựng một lần |
| C13, D1, D2, D5 | `InteractionSystem` (a). C13 phát `NoiseKind.Gate` 20 m lúc bấm |
| C07 | `DamageService.DamageSurvivor` (a), trước khi trừ máu; phát `HitBlocked` |
| D5 | `LifeSystem` (a): 25 s áp cho lần gục **sau khi** có thẻ, người đang gục giữ giờ cũ |
| C01 | `WhistleSystem` (a) gọi `IHordeEffects.Lure`; đặc biệt không bị kéo |
| C12 | `SpecialSystem` (b) chọn mục tiêu bằng `CardRules.Has`; (a) thả `AmmoHalf` khi đặc biệt chết |

**Lượt chọn.** Mở màn 1 lượt cá nhân; tủ cạnh cổng 1 và cổng 2: cổng `Open` mới mở được, cả đội **còn sống** nhận 1 lượt cá nhân, cộng 1 lượt đội. Bốc theo luồng `Cards`, khóa = (người, lượt, lần đổi), nên thứ tự bấm của người khác không đổi lá của ai. Trọng số 60/30/10 chuẩn hóa trên các độ hiếm còn lá; ba lá khác nhau, không trùng thẻ đang có; thiếu lá thì ô là `None` và UI ẩn ô đó.
**Lệnh.** Não giữ nguyên `Card` + `CardOffer` tới khi `Offer.Number` đổi hoặc bị `CardGone`; Sim chỉ nhận ở cạnh lên và khi số khớp. Mất gói hay bấm đúp không lấy nhầm lá. Đang gục hoặc chết: từ chối, giữ lượt.
**Thẻ đội.** Một người thật: `VoteN` chốt ngay. Từ hai: phiếu đầu mở 20 s, đủ phiếu đóng sớm, hòa theo phiếu của `HumanSurvivorId`, rồi theo seed. Người rời phòng mất phiếu. Không có người thật: Sim chọn bằng `BotCards` của người 0 sau 2 s.
**Bot.** `BotCards.Decide(IMatchView, selfId)` (a viết, hàm thuần) trả `CardAction`; `BotBrain` (b) chỉ chép vào lệnh. Điểm theo GD 3: +3, +2, −5, hòa theo seed; chờ 2 s sau khi mọi người thật hết lượt, hoặc `TurnAge` ≥ 30 s. C12 chỉ khi ≥ 2 bot có thẻ Kề.
**Mở màn offline.** Menu tạo `Seed` trước, gọi `CardOffers.Personal(seed, 0, 0, …)`, rồi truyền `StartCards`. "Chơi lại" dùng seed mới. Chơi mạng: `StartCards = null`.
## 4. Còi, theo seed
- Phím **T** = `CommandButtons.Whistle`. `WhistleSystem` gọi `VoiceNoise.Emit(id, VoiceLoudness.Shout)` có sẵn: 28 m, `NoiseKind.Voice`, hồi 3 s. Bot dùng được; người gục cũng thổi được. **Luật:** cơ chế nào nghe tiếng người thì chỉ đọc `NoiseKind.Voice`, không đọc `command.Voice`, nên còi luôn thay được micro.
- C01 kích bởi còi **hoặc** tiếng hét (`VoiceLoudness.Shout`) khi hết hồi. Đang hồi thì còi vẫn kêu.
```csharp
public sealed class LevelData { /* cũ */ public CabinetDef[] Cabinets; public MannequinSpot[] MannequinSpots; public int ObstacleGroups; }
public struct CabinetDef { public int Id, GateId; public Vector3 Position; }
public struct MannequinSpot { public Vector3 Position; public float Yaw; public byte Pose; }   // Pose 0..3
public sealed class MatchLayout {   // hàm thuần của (seed, level, config), luồng Layout; máy khách tự tính từ Seed đã có trong bắt tay
    public bool[] PickupActive; public int ObstacleGroup; public byte[] LiveMannequins;  // các chỗ còn lại là tượng thật
    public static MatchLayout Choose(ulong seed, LevelData level, MatchConfig config); }
```
- `LevelData.Pickups` chứa **mọi** chỗ có thể (khoảng gấp rưỡi) và 4 ô cuối dành cho `AmmoHalf` rơi ra; chỗ không được chọn có `Available = false`. Số túi và hộp mỗi trận vẫn bằng `mapMedkits`, `mapAmmoBoxes`; mỗi vùng giữa hai cổng có ít nhất 1 túi, 1 hộp.
- Vật cản: 3 nhóm `Obstacles_0..2` trong scene; Host bật một nhóm **trước** khi trận bắt đầu, khoét NavMesh (`NavMeshObstacle` carve) và chờ khoét xong mới chạy tick 0. Máy khách bật cùng nhóm để tia chắn khớp. Mỗi nhóm phải chừa lối ≥ 1,6 m.
## 5. Zombie đặc biệt (`Sim/Specials/`)
Vẫn là một slot thường trong `HordeData` (tính vào 150, `Variant` 0, `ZombieMode` cũ). Phần riêng nằm ở mảng nhỏ song song; **không** thêm trường vào `ZombieState`, không thêm `ZombieMode`.
```csharp
public enum SpecialKind : byte { None, Helmet, Speaker, Mannequin }
public enum SpecialPhase : byte { Dormant, Active, Windup, Cracked, Broken }   // Broken: mất mũ hoặc loa. Dormant: giả tượng
public struct SpecialState {
    public SpecialKind Kind; public SpecialPhase Phase; public ushort Slot, Generation; public int PartHealth;
    public int OtherPartHealth;                          // 5.5: thúng sau của Gánh, PartHealth là thúng trước; loại khác là 0
    public float PhaseLeft; public byte Watchers;        // bit = survivorId đang canh mắt
    public bool Revealed, Countered; }
public interface ISpecialView { int Capacity { get; }  /* 8 */ ref readonly SpecialState Get(int index);
    int IndexOf(int slot); }                              // -1 = zombie thường, O(1)
internal interface IHordeEffects {                         // ZombieHorde (b) hiện thực, ghế (a) gọi
    int Lure(int survivorId, float radius, float seconds);  int StunAround(Vector3 center, float radius, float seconds); }
internal interface ISpecialAbility {                       // mỗi loại một lớp, trạng thái nằm trong SpecialState
    void Tick(int index, float dt);                        // chuyển pha; đặt tốc độ, đích, đòn
    bool Raycast(int index, Vector3 origin, Vector3 dir, float maxDist, out float dist);          // Part
    int FilterDamage(int index, in DamageInfo info);       // máu thật sự mất, có thể 0
    void OnShoved(int index, int byId, Vector3 dir); }
```
- **147 con thường không chậm đi:** `HordeData.SpecialIndex` là `sbyte[150]`; vòng lặp bầy thêm đúng **một phép so** mỗi con. Quầng Kẹo Kéo tính 10 Hz, ghi bit "miễn khựng" theo slot. Không gọi interface, không cấp phát cho con thường.
- **Canh mắt:** `VisibilityCheck.Sees` 10 Hz, thêm 8°, bot và người gục có tính. Hết người canh 0,4 s mới đi. Người canh không cần đúng mục tiêu của nó.
- **Máy trạng thái:** Mũ `Active → Broken` (đẩy). Loa `Active → Broken` (loa hết máu, `StunAround` 6 m 3 s). Tượng `Dormant → Active ↔ Windup`, đẩy → `Cracked` 3 s → `Active`. Tượng `Dormant` dậy khi có người trong 8 m không nhìn nó, hoặc bị bắn, hoặc bị đẩy. Câu Điện (5.5) `Active ↔ Windup` 1,2 s; bị đẩy lúc nạp thì về `Active`, không có sự kiện riêng; hết máu thì `Dying` 0,6 s, phóng lần cuối rồi mới chết. Gánh (5.5) `Active ↔ Windup` 0,7 s; vỡ thúng thứ hai thì `Broken` tới khi chết.
- **Số liệu:** `SpecialConfig` (`CFG_Specials.asset`): mỗi loại `health, partHealth, chaseSpeed, damage, windupSeconds, attackInterval, cost, maxAlive` + số riêng; giá trị GD 6.2 và 9. `Host` chỉ bọc; `ConfigValidator` kiểm.
- **Điều phối:** `SpecialDirector` riêng, luồng `Specials`, **không đụng** `Director`: 10 điểm mỗi trận, giá 1/3/3, tối đa 6/1/2; không ra ở `Rest`; không ra loại lớn khi ≥ 2 người gục hay trong 15 s sau khi có người gục. Lần đầu mỗi loại ra một mình ở `BuildUp`; nó đặt `SpawnQueue.HoldHordeUntil` 20 s. Seed chọn trước danh sách mua, nên ba trận liền có ba tổ hợp khác nhau. Tượng lấy chỗ từ `MatchLayout`, vẫn trừ điểm.
- **Bot** (`Bots/`, b) chỉ đọc `IMatchView.Specials`. `BotSquadBoard` thêm vai `Watcher, Shover, SpeakerShooter`, mỗi con một người mỗi vai, đổi khi người giữ vai gục. Hành vi theo GD 6.2; bot giữ vai canh không được quay đi nạp đạn nếu là người canh duy nhất. Bot dùng C01, C07, C08, C13, C14, C15 theo cột bot của GD.
## 6. Gói mạng
Ghế (a) làm ở **đợt 2**, sau khi M2b ngừng sửa `Net/`. Đợt 1 chỉ sửa ba chỗ để biên dịch và chạy: `EventStream.TypeCount = (int)SpecialKilled + 1` (50 loại, vừa 6 bit), nút 10 bit và `NetProtocol.Version = 3`.
| Khối | Trường (bit) |
|---|---|
| `Hand` × 6 | nhóm 1: Owned 32, lá 6+6+6, số 4, lượt 3, đổi 1; nhóm 2: tick hết kéo 16, hết hồi C01 16, hết hồi C07 16, còi 16. 5.5: thêm thời gian Đèn Soi còn lại 6 (bước 0,1 s) |
| `Team` × 1 | nhóm 1: Owned 32, lá 6+6+6, số 4, lượt 3, tủ 2; nhóm 2: phiếu 12, tick đóng 16; nhóm 3 (5.5): tick hết Xả Kho 16, loa mồi 2, tick hết loa 16, chỗ đặt loa 17+13+17, món đồ có dấu 24 |
| `Special` × 8 | nhóm 1: loại 2, slot 8, pha 3, lộ 1, khắc chế 1; nhóm 2: máu bộ phận 7 (phần trăm), tick hết pha 16, người canh 6. 5.5: loại 3 bit, thêm máu thúng sau 7. Loại và pha nay kín 3 bit: thêm giá trị nữa là phải nới |
| `Drop` × 4 | X 17, Y 13, Z 17 của `AmmoHalf` |
| Lệnh | `Card` 3 + `CardOffer` 4 bit, sau một bit "có thẻ"; `InteractKind` 3 bit đủ chỗ |
| Chỉ số danh hiệu | thêm vào nhóm cuối của `Survivor`; `WatchTicks` gửi theo giây |

- Nhóm đứng yên tốn 1 bit: khoảng 30 bit mỗi gói. `RulesHash` phủ thêm `CardConfig`, `SpecialConfig`. Người vào giữa trận nhận đủ từ ảnh chụp, không dựa vào sự kiện cũ.
- Dự đoán ở máy khách: `SelfPrediction` gọi `CardRules` trên `RemoteMatchView`, nên nạp nhanh và hồi đẩy không giật. **Thẻ, phiếu, còi không dự đoán**: hiện "Đang lấy…".
- Không tin máy khách: giá trị ngoài miền về `None`; lá không có trong lời mời hiện tại bị `CardGone`.
## 7. Giao diện nhận gì (UI mục 6)
| UI cần | Đọc từ |
|---|---|
| Ba lá, số lượt, đổi lá | `Cards.Hand(id).Offer / Turns / RerollsLeft` |
| Phiếu, giờ đóng, người đã bỏ | `Cards.Team.Votes / VoteLeft` |
| Thẻ đang có, hồi C01, C07 | `Owned`, `LureLeft`, `LureCooldownLeft`, `BlockCooldownLeft`; viền sáng: `CardRules.IsActiveNow` |
| Loại, còn mũ, còn loa, nứt vỏ | `Specials.Get(i).Kind / Phase / PartHealth`; loa choáng 3 s: `SpecialPartBroken` |
| Ai canh mắt, đã lộ chưa | `Watchers`, `Revealed` |
| Rơi mũ, vỡ loa, chặn đòn, mở tủ | sự kiện mục 2 |
| Danh hiệu | `SurvivorStats`; công thức ở `Client/UI/RunTitles.cs` |

Số trong câu thẻ đọc từ `CardConfig`. UI không giữ luật và không tự đếm giờ ngoài nội suy.
Khi giữ Tab, `PlayerControls` nuốt 1/2/3 và R trước khi thành `SelectWeapon`, `Reload`.
## 8. Hiển thị, mô hình, âm thanh
**Cách vẽ:** instanced như bầy, bảng xương chung; **không** SkinnedMeshRenderer. Phụ kiện đã gộp vào lưới thân (GD 6.1), mỗi biến thể là một thân mới sau 4 thân cũ. `ZombieAnimator` chọn thân bằng `Specials.IndexOf(slot)`; `Phase` đổi thân ngay khung đó.
| Tệp ghế (c) giao, ở `.tmp/asset-work/special/<Tên>/` | Ghi chú |
|---|---|
| `Special_Helmet`: `MS_Special_Helmet.fbx`, `_Bare.fbx`, `_Drop.fbx`; `T_Special_Helmet_{BC,N,MOS,ID}.png` | Đã có trên đĩa. `Bare` = sau khi rơi mũ, `Drop` = mũ rời, lưới tĩnh |
| `Special_Speaker`: `MS_Special_Speaker.fbx`, `_Broken.fbx`; 4 texture + `_E` (đèn nháy, màng loa) | Tệp `.json` ghi tâm và bán kính vùng trúng của loa theo xương lưng |
| `Special_Mannequin`: `MS_Special_Mannequin.fbx`; 4 texture + mặt nạ vết nứt trong `ID` | Nứt vỏ đổi bằng tham số vật liệu, không thêm lưới |

- Đích trong dự án: `Art/Characters/Zombies/Special_<Tên>/`, vật liệu `M_Special_*`, bản nướng `ZA_Special_*[_Bare|_Broken].asset`. Cùng xương `Bip01`, 4 LOD `_LOD0..3`, một atlas 2K. Phụ kiện thêm tối đa 2.500 / 1.200 / 450 / 150 tam giác.
- **Ngân sách:** bầy và đặc biệt chung trần 110 lệnh vẽ và trần số con mỗi LOD hiện có; đặc biệt chỉ được ưu tiên hạng LOD, không thêm chỗ. Kẹo Kéo tối đa 1 đèn điểm không bóng, tầm 5 m. Mũ rơi: gộp tối đa 6, mất sau 20 s.
- Tượng đứng im khi bị canh: giữ nguyên khung hoạt ảnh (`Watchers != 0` hoặc `Dormant`), không về Idle. Tượng thật ở `MannequinSpots` không sống phải **trông giống hệt** `Dormant`: (d) nướng từ cùng 4 tư thế.
- **Mũ của zombie thường:** `ZombieHeadwears.Shares` của ba mũ bảo hiểm về 0, dồn sang nón lá, mũ vải, khẩu trang. Nếu không, người chơi không phân biệt được Nón Bảo Hiểm.
- **Âm thanh:** tên, bus, khoảng cách theo bảng của `.tmp/handoff/special-audio.md`, giữ nguyên. `AudioCue` thêm ở cuối: `HelmetBreath, HelmetHit, HelmetDrop, KeoKeoMusic, KeoKeoScreech, KeoKeoSpeakerDie, MannequinStep, MannequinCrack, MannequinWindup, Whistle, CardLocker, CardDeal, CardPick, CardTeam`. Đặc biệt không phát `ZombieIdle`, không tính vào `Crowd`; tiếng lặp đọc từ `ISpecialView`, tiếng một lần đọc từ sự kiện.
## 9. Chia việc: mỗi tệp một chủ
Đường dẫn dưới `Assets/GameZombie/Scripts/`. Cần sửa tệp của ghế khác thì nhắn chủ tệp đúng một dòng gọi cần chèn.
| Ghế | Sở hữu |
|---|---|
| **(a)** Thẻ + giao diện, ở `rogue` | `Sim/Cards/*`, `Sim/Match/*`, `Sim/Core/*`, `Sim/Combat/*`, `Sim/Survivors/*` (gồm `WhistleSystem`), `Sim/Config/{MatchConfig,ConfigValidator,CardConfig,RogueliteConfig}`, `Host/*`, `Net/*` (mục 6), `Editor/ConfigBuilder`, `Client/Input/*`, `Client/UI/*` (`UI/Cards/*`, `Hud/CardRowPanel`, `Hud/SpecialMarkers`, `UiText`, `GzIcon`), hình thẻ |
| **(b)** Đặc biệt + bot, ở `rogue` | `Sim/Specials/*`, `Sim/Zombies/*`, `Sim/Bots/*`, `Sim/Director/*`, `Sim/Config/{SpecialConfig,ZombieConfig,BotConfig,DirectorConfig}` |
| **(c)** Blender | `tools/blender/special_*.py`, `.tmp/asset-work/special/*`; dòng sổ dự thảo trong `.tmp/handoff/special-models.md`. Không ghi vào `Assets/` |
| **(d)** Đồ họa, ở `rogue-gfx` | `Client/Views/*`, `Client/Vfx/*`, `Client/Graphics/*`, `Editor/Art/*`, `Editor/LevelRogueBuilder.cs` (tủ, chỗ vật phẩm, vật cản, chỗ tượng), `Art/**`, scene, dòng sổ của mô hình |
| **(e)** Âm thanh | `Client/Audio/*`, `Editor/AudioBuilder`, `Audio/**`, `CFG_Audio.asset`, `tools/audio/special.py`, dòng sổ âm thanh |

- (d), (e) cần kiểu mới: chép `Sim/` từ `rogue` sau "KHUNG XONG", **chỉ đọc**; khi gộp lấy `Sim/` của `rogue`. (e) làm trong `rogue-gfx`; chỉ một ghế mở Unity mỗi lúc, giữ khóa trong `.tmp/locks/`.
- M2b đang sửa `CombatHud`, `GameShell`, `MenuStack`: đợt 1 (a) viết phần thẻ ở tệp mới, chỉ chèn lời gọi vào ba tệp này khi kéo M2b. `LevelBuilder` thuộc ghế bối cảnh: (d) chạy `LevelRogueBuilder` sau nó, không sửa nó.
- Test: `Tests/EditMode/Cards/*`, `Net/*` của (a); `Tests/EditMode/Specials/*` và test bot của (b); phụ kiện chung `Tests/EditMode/Support/*` của (a).

**Mốc có giá trị riêng:** M1 khung + còi + tủ đồ. M2 đủ 10 thẻ, chơi được với hình tạm. M3 Nón Bảo Hiểm trọn vẹn (Sim, bot, hình, tiếng) làm mẫu. M4 Kẹo Kéo, Ma-nơ-canh. M5 layout theo seed. M6 mạng và cân bằng. Từ M1 trở đi mỗi mốc đều gộp được; con nào chưa đạt 90% của bot thì `maxAlive = 0`.
## 10. Test bắt buộc và mốc hiệu năng
| Mã | Phải đạt | Ghế |
|---|---|---|
| RT-01 | `Roguelite.enabled = false`: băm trận bằng nền trên 5 seed | a |
| RT-02 | Bật: cùng seed hai lần cho băm bằng nhau; ba seed liền có ba bộ thẻ mời và ba tổ hợp đặc biệt | a, b |
| RT-03 | `CardOffers` 10.000 seed: không trùng lá, không lá đang có, tỉ lệ độ hiếm lệch ≤ 2 điểm %, người khác bấm không đổi lá của mình | a |
| RT-04 | Mỗi thẻ: một test luật + một test giá phải trả + một test trần (cứu ≥ 2 s, nạp ≥ 50%, đẩy ≥ 0,6 s, sát thương ≤ 3 lần) | a |
| RT-05 | Phiếu: hòa, đổi phiếu, rời phòng, một người, không người; `CardGone`; gục khi đang chọn | a |
| RT-06 | Mỗi loại: chuyển pha, vùng trúng, khắc chế; loa vỡ choáng đúng 6 m; tượng không nhích khi có người canh, kể cả bot | b |
| RT-07 | Bot khắc chế ≥ 90% trên 50 lần mỗi loại; không con nào sống > 90 s | b |
| RT-08 | Còi: đủ mọi thứ mà tiếng hét làm được; hồi 3 s | a |
| RT-09 | Mã hóa hai chiều mọi khối mục 6; gói nhiễu không làm vỡ; vào giữa trận thấy đúng thẻ và mũ; tượng ở độ trễ 150 ms không trôi khi bị nhìn | a |
| RT-10 | `MatchLayout`: 200 seed đủ số túi, hộp; mọi nhóm vật cản còn đường từ đầu tới bến | a, d |
| RT-11 | Cân bằng 30 seed: bot thắng 45–60%, trận 480–600 s | b |
| PF-01 | Mô phỏng 150 con gồm 1 Kẹo Kéo + 2 tượng + 5 mũ: trung bình tăng ≤ 10% so với 150 con thường của nền, **đo cùng máy, cùng phiên**; không cấp phát khi chạy ổn định | b |
| PF-02 | Cảnh bầy gần, 3 loại cùng lúc: ≥ 60 fps theo AC-29, lệnh vẽ bầy ≤ 110, đặc biệt nhận ra ở 25 m | d |

Mốc tham chiếu: M1 đo 0,30–0,58 ms mô phỏng với 150 con; bầy gần 114 lệnh vẽ **toàn cảnh**, khoảng 106 fps.
## 11. Rủi ro và lựa chọn đã bỏ
| Rủi ro | Giảm | Chủ |
|---|---|---|
| Bốn bản sao cùng sửa `Sim`, `Client/UI`, `ZombieRenderer` | Nền đóng băng, một chủ mỗi tệp, thứ tự gộp mục 1 | điều phối |
| Tượng "đi khi đang bị nhìn" do trễ mạng | Lề 8° + 0,4 s; RT-09 trượt thì `maxAlive = 0` khi chơi mạng | a, b |
| 5 thân mới vượt 110 lệnh vẽ | Đo PF-02 ngay ở mốc M3 với một loại; trượt thì đặc biệt bỏ LOD1 và bóng xa | d |
| Vật cản khoét NavMesh làm bot kẹt | RT-10; trượt thì tắt nhóm đó | d |

Đã bỏ: SkinnedMeshRenderer riêng (hai đường vẽ, lệch hoạt ảnh); thêm trường vào `ZombieState` (đổi ảnh chụp mạng và `HordeHistory` của cả 150 con); bảng hệ số chỉ số cho thẻ (không diễn tả được C07, C14, C15); gửi `MatchLayout` qua mạng (tính lại từ seed là đủ).
