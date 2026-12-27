# Kiến trúc M1: bản chơi được offline

Ngày: 2026-12-25. Đầu vào: `CLAUDE.md`, `01-requirements.md`, `04-game-design.md` (gọi tắt là **04**). Tệp này quyết định cấu trúc; 04 quyết định giá trị và hành vi. Chỗ khác 04 được liệt kê đủ ở mục 3.9.
Hướng hình **tả thực** theo `06-art-direction.md` (**06**) và `07-rendering-plan.md` (**07**): 06 quyết phong cách, nguồn và giấy phép; 07 quyết kỹ thuật dựng hình và ngân sách asset; tệp này quyết cấu trúc, ranh giới và thứ tự lát. **Mọi thay đổi đồ họa có hiệu lực từ lát G1; phạm vi và điều kiện xong của lát 1–5 không đổi.** Chỗ khác 07 ở mục 3.10.
Giao diện theo `04-ui-spec.md` (**UI**): UI quyết bố cục, chữ và điều hướng, kể cả các chỗ lệch có chủ ý với 04 mục 9; tệp này thắng ở cấu trúc và dữ liệu (mục 4.1).
Mục 2 và 3 là **hợp đồng ràng buộc**. Thấy hợp đồng sai thì làm theo và báo lại, không tự đổi. Tài liệu viết khi chưa chạy Unity: các con số hiệu năng là ngân sách, chưa phải số đo.

## 1. Quyết định chính
| # | Quyết định | Lý do | Phương án đã loại |
|---|---|---|---|
| D1 | Mô phỏng là C# thuần trong assembly `GameZombie.Sim`, nhịp cố định **60 Hz**, do `MatchRunner` gọi. Không dùng `FixedUpdate` | Test không cần scene, chạy nhanh hơn thời gian thực, M2 chạy nguyên trên chủ phòng. 60 Hz giữ độ trễ bắn tối đa một nhịp (16,7 ms) | Logic trong MonoBehaviour: khó test, dễ lẫn hiển thị. 30 Hz: rẻ hơn nhưng trễ khi bắn |
| D2 | Zombie là mảng struct cố định 150 ô, tự di chuyển trên NavMesh qua `INavQuery`. **Không** có GameObject, collider hay `NavMeshAgent` cho từng con | Đúng quy tắc "gửi theo lô"; chủ động chia lượt; cùng nhịp với mô phỏng | 150 `NavMeshAgent`: làm nhanh hơn, nhưng chạy theo khung hình Unity thay vì nhịp mô phỏng và khó test |
| D3 | Đạn hitscan: raycast vật lý với thế giới, tính tia–cầu (đầu) và tia–capsule (thân) với zombie bằng toán | Không cần 300 collider di động; test được ở EditMode | Collider cho từng zombie |
| D4 | Phần ghi trạng thái là `internal` trong `Sim`; `Client` chỉ thấy interface chỉ đọc | AC-06 do trình biên dịch chặn, không dựa vào kỷ luật | Chỉ quy ước |
| D5 | **Từ G2:** vẽ zombie bằng `Graphics.RenderMeshInstanced` với ma trận xương nướng từ clip humanoid, bảng xương tính bằng compute mỗi khung hình, 4 LOD. 6 nhân vật dùng `SkinnedMeshRenderer`. **Đến hết G1:** giữ bản 6 khối hộp | Ít lệnh vẽ, trộn được hoạt ảnh, motion vector đúng cho STP. Chi tiết: 07 mục 3 | 150 `SkinnedMeshRenderer` + Animator: quá nhiều lệnh vẽ. Nướng vị trí đỉnh: khó trộn, khó ragdoll. Hỏng ở G2 thì lùi theo 07 mục 7 |
| D6 | Giao diện dùng UI Toolkit (UXML/USS là tệp chữ) | Dựng lại được bằng script, dễ review | uGUI: phải dựng cây prefab bằng code |
| D7 | Build bằng Mono | Editor hiện chỉ cài module Mono cho Windows | IL2CPP: cần cài thêm module, xét lại ở M6 |
| D8 | Cổng cuốn chặn đường bằng **NavMesh area riêng** và mặt nạ truy vấn, không dùng `NavMeshObstacle` | Có hiệu lực ngay trong nhịp, đúng cả khi tua nhanh bằng `StepTicks` | Obstacle khoét lưới: cập nhật trễ theo khung hình. Bake lại lúc chạy: gây khựng |

## 2. Hợp đồng: cấu trúc, assembly, quy ước
### 2.1 Thư mục và asmdef
```
Assets/GameZombie/
  Scripts/Sim/     GameZombie.Sim.asmdef     Core/ Survivors/ Combat/ Zombies/ Director/ Bots/ Match/ Config/
  Scripts/Host/    GameZombie.Host.asmdef    MatchRunner, adapter Physics/NavMesh/CharacterController, *Asset, LevelDefinition
  Scripts/Client/  GameZombie.Client.asmdef  Input/ Camera/ Views/ Vfx/ Audio/ UI/ Settings/ Automation/
  Scripts/Editor/  GameZombie.Editor.asmdef  builder scene, cấu hình, build
  Tests/EditMode/  GameZombie.Tests.EditMode.asmdef
  Tests/PlayMode/  GameZombie.Tests.PlayMode.asmdef
  Config/ Art/{Materials,Shaders,Meshes,Vfx}/ Audio/ Prefabs/ Scenes/{MainMenu,Level_M1,PerfHorde}.unity UI/{Uxml,Uss,Fonts}/
  # từ G1
  Art/Characters/{Zombies,Survivors}/<Tên>/   Art/Weapons/<Tên>/   Art/Animations/{Zombies,Survivors,Arms}/
  Art/Environment/{Modular,Props,Signs}/<Tên>/   Art/Textures/{Surfaces,Decals,Sky}/   Art/{Vfx,Volumes}/
  Restricted/<cùng cây con như Art, và Audio>/   asset cấm phát lại tệp gốc
  Scripts/Client/{Graphics,Views/Zombies}/   Scripts/Editor/Art/
ArtSource/                       tệp nguồn tự làm hoặc đã sửa (.blend, script); trong git (LFS)
.tmp/asset-staging/downloads/<nguồn>/   bản gốc, không sửa; ngoài git
.tmp/asset-staging/processed/<ID>/      bản đã đổi định dạng, giảm cỡ, đổi tên; ngoài git
```
**Asset bên thứ ba: từ tải về tới import** (nguồn ở 06 mục 5, mẫu sổ ở 06 mục 6)
1. **Tải:** `tools/fetch-assets.py` đọc `docs/team/first-playable/asset-manifest.json` (ID, URL, kích thước, SHA-256, giấy phép), tải lại được và bỏ qua tệp đã đúng mã băm. Nhóm cần tài khoản do người dùng tải tay vào `downloads/sketchfab/`, `downloads/mixamo/`, rồi bổ sung mã băm vào kê khai.
2. **Ghi sổ:** `THIRD_PARTY_ASSETS.md` ở **gốc dự án** (theo 06; dùng cho cả các mốc sau M1), bằng chứng ở `docs/licenses/<ID>/`. Trạng thái phải là "Được dùng"; "Chỉ thử nghiệm" chỉ được có trong lát G2 và không có trong bản phát cho người khác.
3. **Xử lý:** script trong `tools/` đổi sang FBX/PNG, đóng gói `_MOS` (đảo rough thành smooth), giới hạn cỡ, đổi tên theo 07 mục 8, xóa logo. Đầu ra ở `processed/`. Sửa tay thì lưu tệp nguồn vào `ArtSource/`.
4. **Chép vào `Assets/`:** chỉ tệp thực sự dùng, xếp theo loại chứ không theo nguồn; điền cột "Tệp trong dự án" của sổ. Không chép tệp nén, `.meta` của nguồn, hay lưới Geno của 100STYLE (chỉ giữ `.anim`).
5. **Import:** `ArtImportPostprocessor` ép cài đặt và báo lỗi tên sai. `ArtBuilder` tạo vật liệu, prefab. Test EditMode (từ G2) báo hỏng khi có tệp ảnh, mesh, clip, âm thanh hoặc font bên thứ ba không khớp dòng nào trong sổ; tệp tự làm khai ở mục "Tự làm" của sổ.

**Quy tắc giấy phép:**
- Asset từ **Fab, Asset Store, Mixamo, Sonniss** và mọi thứ sổ ghi "Cấm phát lại tệp gốc" chỉ nằm trong `Assets/GameZombie/Restricted/`. Tệp dẫn xuất còn trích lại được (clip `.anim`, ma trận nướng `ZA_*`, texture đã đổi cỡ) theo cùng quy tắc.
- Kho git **bắt buộc riêng tư** khi `Restricted/` có trong lịch sử. Muốn công khai thì phải lập kho mới không có thư mục và lịch sử đó; thêm `.gitignore` về sau là không đủ. Không đưa `Restricted/`, `.tmp/` hay bản gốc vào gói chia sẻ nào ngoài bản build.
- Bản build có asset ghi công bắt buộc (CC BY) hoặc phải kèm thông báo (MIT, OFL) thì phải có màn ghi công sinh từ sổ. Không dùng nguồn CC BY-NC.

| Asmdef | Được tham chiếu | Cấm |
|---|---|---|
| `GameZombie.Sim` | chỉ module lõi UnityEngine (`Vector3`, `Mathf`, `Quaternion`) | `MonoBehaviour`, `ScriptableObject`, `Physics`, `NavMesh`, `Time`, `UnityEngine.Random`, `System.Random`, Input System, `Debug.Log` |
| `GameZombie.Host` | Sim, Unity.AI.Navigation | Client, Input System |
| `GameZombie.Client` | Sim, Host, Unity.InputSystem, URP và Core RP runtime; từ G1 thêm Unity.Collections, Unity.Burst, Unity.Mathematics (đã có sẵn theo URP) | – |
| `GameZombie.Editor` (chỉ Editor) | tất cả ở trên, Unity.AI.Navigation(.Editor), URP | – |
| `GameZombie.Tests.EditMode` / `.PlayMode` | Sim, Host / thêm Client; TestRunner, nunit. **Từ G2:** `.EditMode` thêm `GameZombie.Editor` (test sổ giấy phép) | – |

- Sim có `[assembly: InternalsVisibleTo]` cho `GameZombie.Host` và hai assembly test, **không** cho `Client`. Host mở `internal` cho đúng hai assembly test đó, không cho ai khác.
- Namespace theo assembly: `GameZombie.Sim`, `GameZombie.Host`, `GameZombie.Client`, `GameZombie.Editor`, `GameZombie.Tests`. Thư mục con không thêm namespace.
- Tên: interface `IXxx`; asset cấu hình `XxxConfigAsset`; tệp `CFG_*`, vật liệu `M_*`, prefab `PF_*`, mesh `MS_*`, âm thanh `SFX_*`. Mỗi lớp Unity một tệp trùng tên. Thời gian tính bằng giây, góc bằng độ, khoảng cách bằng mét.
- Dự án đang tắt domain reload khi vào Play: không dùng static có trạng thái; nếu bắt buộc thì reset bằng `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]`.
- API Unity 6000.6: dùng `FindAnyObjectByType` / `FindObjectsByType<T>()`, không dùng bản có `FindObjectsSortMode`.

### 2.2 Layer và va chạm
| Layer | Số | Va chạm với | Dùng cho |
|---|---|---|---|
| `World` | 8 | Survivor | tường, sàn, vật cản, tấm cổng; nguồn bake NavMesh; mặt nạ **duy nhất** cho tầm nhìn và đạn |
| `Survivor` | 9 | World | `CharacterController`. Không va chạm nhau, chỉ đẩy mềm, để bot không chặn cửa |
| `Interactable` | 10 | không | vật phẩm, công tắc, bộ đàm (chỉ hiển thị) |
| `ViewModel` | 11 | không | súng góc nhìn thứ nhất |
| `GateBlocker` | 12 | Survivor | khối vô hình giữ người lại đến khi cổng mở xong; không cản tầm nhìn và đạn |
| `Ragdoll` (từ G3) | 13 | World, Ragdoll | xác vật lý, chỉ hiển thị; không vào mặt nạ đạn, tầm nhìn, NavMesh |

Mọi cặp khác tắt. Tag chỉ dùng `MainCamera`. Sim giữ zombie không chồng vào người (đẩy zombie ra).

## 3. Hợp đồng: API lõi
### 3.1 Lệnh và não
```csharp
[Flags] public enum CommandButtons : ushort {
    None = 0, Fire = 1, Aim = 2, Reload = 4, Jump = 8, Crouch = 16, Sprint = 32,
    Shove = 64, Interact = 128, UseMedkit = 256 }
public enum WeaponSlot : byte { None = 0, Primary = 1, Pistol = 2 }
public enum InteractKind : byte { None, Revive, HealOther, Pickup, OpenGate, CallRescue }
public enum RejectReason : byte { Invalid, OutOfRange, WrongState, Busy, MedkitFull, AmmoFull, NoAmmo, NoMedkit, HealthFull }

public struct SurvivorCommand {            // blittable: M2 gửi nguyên struct này
    public uint Tick; public Vector2 Move;   // Move: hệ nhân vật, độ dài <= 1
    public float Yaw, Pitch;               // độ, tuyệt đối; Pitch dương = nhìn xuống
    public CommandButtons Buttons;         // trạng thái giữ; Sim tự tìm cạnh nhấn
    public WeaponSlot SelectWeapon;        // None = giữ nguyên
    public InteractKind InteractKind; public int InteractTargetId;   // chủ phòng luôn kiểm lại
}
public readonly struct BrainContext {
    public readonly IMatchView View; public readonly int SelfId; public readonly float Dt;
    public BrainContext(IMatchView view, int selfId, float dt) { View = view; SelfId = selfId; Dt = dt; } }
public interface ISurvivorBrain {
    bool IsHuman { get; } void OnAttached(int survivorId); void OnDetached();
    SurvivorCommand Think(in BrainContext ctx);   // đúng 1 lần mỗi nhịp, không cấp phát
}
```
- `BotBrain` ở Sim; `HumanBrain` ở Client (gom input trong `Update`, giữ lại cú nhấn ngắn đến khi `Think` đọc). Thân không biết lớp nào đang điều khiển.
- Tay cầm (từ 5.3) vào cùng `PlayerInput` với bàn phím và chuột: `PadRules` đổi nút thành lệnh, `StickLook` đổi cần thành độ mỗi giây, `AimAssist` chỉ làm chậm tốc độ xoay ở máy khách. `SurvivorCommand` và Sim không biết người chơi cầm gì.
- Đổi não chỉ thay tham chiếu và xóa trạng thái cạnh nhấn; không đụng `SurvivorState`. Nạp đạn đang dở vẫn tiếp tục.
- Sim làm sạch lệnh: kẹp `Move`, `Pitch`, loại NaN. Lệnh không hợp lệ bị bỏ qua, phát `CommandRejected` một lần mỗi cú nhấn.
- Chọn mục tiêu tương tác dùng chung `InteractionQuery.FindFocus(IMatchView view, int survivorId, out InteractKind kind, out int targetId)` cho người, bot và HUD. Người gục được ưu tiên, còn lại lấy vật gần tâm nhìn nhất. `Pickup` là nhấn; các loại khác là giữ. `UseMedkit` là giữ, tự băng cho mình.

### 3.2 Nhân vật và sát thương
```csharp
public enum LifeState : byte { Healthy, Downed, Dead }        // Khỏe, Gục, Chết
public enum WeaponId : byte { Pistol, Rifle, Shotgun }        // súng lục, súng trường, shotgun
public struct WeaponState { public WeaponId Id; public int Magazine, Reserve; /* -1 = vô hạn */ public float Cooldown; }
public struct SurvivorState {
    public int Id; public bool IsHuman; public LifeState Life;
    public Vector3 Position, PrevPosition, Velocity; public float Yaw, Pitch;
    public bool Grounded, Crouching, Aiming; public int Health;
    public WeaponState Primary, Pistol; public WeaponSlot Active;
    public bool Reloading; public float ReloadLeft, EquipLeft, ShoveCooldown; public int Medkits;
    public float AdsProgress, SpreadDeg, RecoilPitch, RecoilYaw;   // HUD, camera đọc; RecoilPitch <= 0 (giật lên)
    public HoldAction Action; public int ActionTargetId; public float ActionProgress;   // 0..1, reset khi hủy
    public float BleedoutLeft, InvulnerableLeft; public int ReviverId;   // -1 = không có
    public SurvivorStats Stats; }
public enum HoldAction : byte { None, Revive, HealSelf, HealOther, OpenGate, CallRescue }
public enum SurvivorOutcome : byte { None, Escaped, LeftBehind, Dead }
public struct SurvivorStats { public int Kills, Headshots, TimesDowned, RevivesDone, ShotsFired, ShotsHit; public SurvivorOutcome Outcome; }

public enum DamageSource : byte { Survivor, Zombie, Debug } public enum HitZone : byte { Body, Head }
public struct DamageInfo { public DamageSource Source; public int SourceId; public WeaponId Weapon;
    public HitZone Zone; public int Amount; public Vector3 Point, Direction; }
public enum DamageResult : byte { Ignored, Applied, Downed, Killed }
internal interface IDamageService {          // đường DUY NHẤT làm giảm máu
    DamageResult DamageSurvivor(int survivorId, in DamageInfo info);
    DamageResult DamageZombie(ZombieHandle zombie, in DamageInfo info); }
```
- Survivor bắn survivor: `Ignored`, đạn đi xuyên. Đánh người chết: `Ignored`. Đánh người gục: trừ `downedHitTimePenalty` vào `BleedoutLeft`, bỏ qua `Amount`; đang được cứu hoặc còn `InvulnerableLeft` thì `Ignored`.
- Sát thương mỗi viên = `damage × headMultiplier × suy giảm × hệ số xuyên`, làm tròn `FloorToInt(x + 0.5f)`. Đã nhẩm khớp số phát TTK ở 04 mục 3.
- **Giật súng là trạng thái Sim:** hướng bắn = `Yaw/Pitch` của lệnh + `Recoil*` + độ tản. Camera cộng cùng `Recoil*`; `BotBrain` tự trừ bù. Shotgun nạp từng viên: `ReloadLeft` là thời gian của viên hiện tại, bắn thì ngắt nạp.
- **Đang giữ thao tác** (`Action` khác `None`: cứu, băng bó, mở cổng, gọi cứu hộ): không bắn, không đổi súng, không nạp; bắt đầu thao tác thì hủy nạp đang dở, không mất đạn. Đẩy lùi vẫn được và hủy thao tác.
- **Đẩy lùi:** 04 đủ giá trị và hành vi chính. Phần còn thiếu, tech lead đặt mặc định, designer có thể đổi: chỉ người Khỏe đẩy được; chọn zombie gần nhất trước, phải có tầm nhìn; choáng bỏ qua `staggerCooldown`; đẩy khi đang giữ thao tác thì hủy thao tác đó.
- **Ngồi:** 04 đủ giá trị. Mặc định bổ sung của tech lead: vướng trần thì không đứng dậy; ngồi và ngắm cùng lúc lấy tốc độ nhỏ hơn. Ngắm, bắn, nạp thắng chạy: đang làm thì nút chạy không có tác dụng.

### 3.3 Bầy zombie
```csharp
public readonly struct ZombieHandle { public readonly ushort Slot, Generation;
    public ZombieHandle(ushort slot, ushort generation) { Slot = slot; Generation = generation; } }
public enum ZombieMode : byte { Inactive, Idle, Wander, Investigate, Chase, WaitTurn, Attack, Stagger }
public struct ZombieState {
    public ushort Generation; public ZombieMode Mode; public byte Variant;
    public Vector3 Position, PrevPosition; public float Yaw, Speed;
    public int Health; public int TargetSurvivorId;       // -1 = không có
    public Vector3 LastKnownPosition; public float ModeTime; }
public interface IZombieHordeView { int Capacity { get; } int AliveCount { get; } ref readonly ZombieState Get(int slot); }
internal interface IZombieHorde : IZombieHordeView {
    bool TrySpawn(in SpawnRequest request, out ZombieHandle handle);   // false khi chạm trần
    void Despawn(ZombieHandle handle); void Tick(uint tick, float dt);
    int RaycastNearest(Vector3 origin, Vector3 dir, float maxDist, out HitZone zone, out float dist);  // slot, -1 = trượt
    int QueryRadius(Vector3 center, float radius, int[] slots); }
internal interface IZombieHordeCombat : IZombieHorde {          // SimContext.Horde dùng kiểu này; bầy thật phải cài nó
    int RaycastNearest(Vector3 origin, Vector3 dir, float maxDist, int[] ignoredSlots, int ignoredCount, out HitZone zone, out float dist);
    DamageResult ApplyDamage(ZombieHandle zombie, in DamageInfo info);          // chỉ DamageService được gọi
    void ApplyShove(ZombieHandle zombie, Vector3 direction, float knockback, float stunSeconds); }
public struct NoiseEvent { public Vector3 Position; public float Radius; public NoiseKind Kind; public int SourceSurvivorId; }  // -1 = không do người; luôn phải gán, vì mặc định 0 là một người thật
public enum NoiseKind : byte { Gunshot, Footstep, Gate, Rescue, Voice, Other }
internal interface INoiseBus { void Emit(in NoiseEvent noise); }
```
- `ApplyDamage`: `Generation` cũ hoặc ô trống trả `Ignored`; chỉ trả `Applied` hoặc `Killed`. Bầy tự lo máu, chậm, khựng, `shotgunKnockback`, ngắt đòn; `DamageService` phát `ZombieHit`/`ZombieKilled` và đếm mạng, bầy **không** phát lại. `shotgunKnockback` tính một lần mỗi phát cho mỗi zombie, không nhân theo số viên. `ApplyShove` bỏ qua `Generation` cũ, ngắt đòn, không trừ máu.
- Con chết trả ô ngay, tăng `Generation`; xác chỉ là hiển thị (tạo từ `ZombieKilled`, theo `corpseSeconds`, `corpseMax`). Xóa do kẹt hoặc quá xa phát `ZombieRemoved`, không tạo xác. Bộ đếm khựng, choáng, chậm, kẹt nằm trong mảng nội bộ.
- Mất dấu: `Chase` → `Investigate` tại `LastKnownPosition`, tìm quanh đó `searchSeconds` → `Wander`. Không đọc vị trí thật của mục tiêu khi không nhìn thấy.
- Zombie của bầy lớn, đợt cầm cự và đợt cuối nhận **một lần** vị trí người sống gần nhất lúc sinh (`HasClue`), sau đó theo BR-13. Nhóm nhỏ ở pha Tích lũy không có.
- Tiếng ồn so theo khoảng cách thẳng, tường không giảm; bán kính nhân `hearingMultiplier`. **Zombie không có đường tới nguồn ồn thì bỏ qua tiếng ồn, chưa tính là bị đánh động.**
- **Kiểm tra đường tới bằng vùng, không tìm đường cho từng con.** `NavRegions` (Sim) coi mỗi `RegionAnchors` là một vùng khi mọi cổng đóng, và gộp hai vùng khi cổng `Open`. Vùng của một điểm = mốc đầu tiên mà `TryPath` trả `complete`. Zombie: tính một lần lúc sinh. Người: tính lại 2 lần/giây và khi cổng mở; ngoài lưới thì giữ vùng cũ. Tiếng ồn: lấy vùng của `SourceSurvivorId`, không có thì tính một lần cho sự kiện. So với từng zombie chỉ là so số nguyên. Các lần tính này dùng chung hạn mức `pathsPerTick`, trừ lúc `Preparing`.
- Cùng luật vùng cho mọi cách phát hiện, để zombie sau cổng không bị xóa oan: nhìn thấy hoặc ở gần người khác vùng (ví dụ qua khe cổng đang cuốn) thì không đuổi; trúng đạn thì vẫn mất máu và khựng nhưng không đuổi, không tính là bị đánh động. Cổng `Open` thì cảm nhận lại bình thường.
- "Bị đánh động" là lần đầu vào `Investigate` hoặc `Chase`. Bộ đếm kẹt chỉ chạy ở hai trạng thái đó, khi mục tiêu cùng vùng, và **dừng khi đang chờ lượt tìm đường**.
- `WaitTurn`: hết suất `maxAttackersPerTarget` thì đổi mục tiêu hoặc đi vòng ở `waitCircleRadius`. Tốc độ đuổi chốt lúc sinh: `min(chaseSpeed × biến thể × speedMultiplier, chaseSpeedCap)`.
- Tầm đánh đo theo mặt phẳng ngang, lệch cao tối đa 1,5 m, phải có tầm nhìn. Vì vậy đứng trên bàn 0,8 m không an toàn, và không đánh xuyên cổng đóng.

### 3.4 Điều phối và ngẫu nhiên
```csharp
public enum PacingPhase : byte { Opening, BuildUp, Peak, Rest, Holdout }   // khởi động, tích lũy, cao trào, nghỉ, cầm cự
public struct DirectorSurvivorInput { public LifeState Life; public bool IsHuman; public int DamageTaken, NearChasers; }
public sealed class DirectorInput {                          // dùng lại, không cấp phát
    public float Elapsed, Dt, PhaseTimeLeft; public MatchPhase Match; public int HumanCount;
    public bool GateActivated; public readonly DirectorSurvivorInput[] Survivors = new DirectorSurvivorInput[6]; }
public enum SpawnKind : byte { Initial, Group, Horde, Trickle, HoldoutWave, FinalWave }
public struct SpawnOrder { public SpawnKind Kind; public int Count, Directions; public float DelaySeconds, ReleaseSeconds; }
public struct SpawnRequest { public SpawnKind Kind; public Vector3 Position, Clue; public bool HasClue; public float Yaw, ChaseSpeed; public byte Variant; }
public interface IDirector { PacingPhase Phase { get; } float TeamIntensity { get; }          // 0..100
    void Tick(DirectorInput input, ref SimRandom rng, List<SpawnOrder> orders); }  // mỗi directorTickSeconds; thuần, test AC-07
public enum DeferReason : byte { None, NoValidPoint, AliveCap, RateLimit }
internal interface ISpawnResolver {    // BR-15; không có điểm hợp lệ thì trả false, lệnh được hoãn
    bool TryResolve(IMatchView view, in SpawnOrder order, ref SimRandom rng, out Vector3 position, out DeferReason reason); }

public enum RandomStream : uint { Director = 1, Spawn, ZombieVariant, ZombieAi, Weapon, Bot }
public struct SimRandom { public SimRandom(ulong matchSeed, RandomStream stream, uint index = 0);
    public uint NextUInt(); public float Value01(); public int Range(int minInclusive, int maxExclusive);
    public float Range(float min, float max); }
```
- Mỗi hệ thống một luồng riêng, mỗi bot một `index`: thêm lần gọi ở hệ này không làm lệch hệ kia. Client dùng `UnityEngine.Random` chỉ cho hiệu ứng.
- `Director` chỉ ra lệnh. `SpawnQueue` (Sim) giữ lệnh, phát cảnh báo, rải theo `ReleaseSeconds`, giới hạn tốc độ và trần, thử tối đa 8 điểm mỗi nhịp. Vào `Rest` thì xóa hàng đợi. Lịch cầm cự nằm ở `HoldoutSchedule`, là hàm thuần của thời gian còn lại.
- Cổng được bấm: `GateActivated` bật đúng một lần cập nhật. Pha `BuildUp` chuyển `Peak` ngay; `Rest` và `Opening` ghi nhớ rồi vào thẳng `Peak` khi hết; `Peak` bỏ qua. Bấm bộ đàm thì vào `Holdout` từ mọi pha.
- Kiểm tra nhìn thấy (`VisibilityCheck`, dùng chung cho sinh, xóa zombie và đưa bot về): xét mỗi người **sống** (Khỏe và Gục), hai mức. Dò sơ nhiều chỗ (`AnyoneSeesRoughly`, `AnyoneSees`): 4–5 điểm trên thân (đầu, ngực, hai vai, chân). Đúng chỗ sắp có thân hiện ra hay biến mất (`AnyoneNotices`): 34 điểm trải đều khắp thân, để khe tường hay gầm xe không giấu được ai. Người thật: hình chóp nhìn cộng `spawnViewMarginDegrees`; mức nhìn kỹ cộng thêm độ xoay máy quay mỗi bước × (tuổi hình + 2 bước) và xét cả chỗ người đó sẽ đứng lúc hình tới nơi. Bot: góc ngang `botSpawnViewAngle`. Trong góc và không bị `World` che là "thấy". Camera xem đồng đội đặt đúng mắt người đó và góc ngang không quá `botSpawnViewAngle`.

### 3.5 Trận đấu và khung nhìn chỉ đọc
```csharp
public enum MatchPhase : byte { Preparing, Advancing, Holdout, Boarding, Ended }
public enum MatchResult : byte { None, Won, Lost } public enum LossReason : byte { None, TeamDown, ZoneEmpty }
public struct MatchState { public MatchPhase Phase; public MatchResult Result; public LossReason Reason;
    public ulong Seed; public uint Tick; public float Elapsed, PhaseTimeLeft, HoldoutSeconds; public int ZombiesKilled, EscapedCount; }
public struct SpawnPose { public Vector3 Position; public float Yaw; }
public struct ZombieSpawnPoint { public Vector3 Position; public byte Group; }             // Group = ngách hoặc nhà
public struct RouteNode { public Vector3 Position; public InteractKind Interact; public int TargetId; }   // W1..W12
public struct GateDef { public int Id; public Vector3 SwitchPosition, Center, Size; }
public enum GateMode : byte { Closed, Opening, Open }                                       // một chiều
public struct GateState { public int Id; public GateMode Mode; public float Progress; }     // 0..1
public sealed class LevelData { public SpawnPose[] SurvivorSpawns; public ZombieSpawnPoint[] ZombieSpawns;
    public RouteNode[] Route; public GateDef[] Gates; public PickupState[] Pickups;
    public Vector3[] RegionAnchors;       // một điểm mỗi bên cổng: sân A, sân chợ C, bến xe F
    public Vector3 RadioPosition, RescueZoneCenter; public SpawnPose[] HoldoutPoints; }
public enum PickupKind : byte { Medkit, AmmoBox }              // túi cứu thương, hộp đạn
public struct PickupState { public int Id; public PickupKind Kind; public Vector3 Position; public bool Available; }
public interface IMatchView {
    ref readonly MatchState Match { get; }
    int SurvivorCount { get; } ref readonly SurvivorState Survivor(int id);
    IZombieHordeView Zombies { get; } int PickupCount { get; } ref readonly PickupState Pickup(int id);
    int GateCount { get; } ref readonly GateState Gate(int id);
    PacingPhase Pacing { get; } float TeamIntensity { get; }
    LevelData Level { get; } MatchConfig Config { get; } }
```
Luồng: `Preparing` (đặt `initialWanderers`) → `Advancing` → (giữ bộ đàm đủ `radioHoldSeconds`) `Holdout` → (hết giờ, cứu hộ tới) `Boarding` → (vùng đóng) `Ended`.
- `HoldoutSeconds = clamp(rescueEarliestArrival − Elapsed, holdoutMin, holdoutMax)`, tính **một lần** khi gọi; gọi lại bị từ chối. `Elapsed` không tính tạm dừng.
- `Boarding` kéo dài `boardingSeconds`. Đóng sớm khi mọi người chưa chết ở trong vùng và ít nhất một người Khỏe, liên tục `boardingEarlyCloseSeconds`. Vùng là hình trụ `rescueZoneRadius × rescueZoneHeight`. Luật "trong vùng" chỉ có một chỗ: `public static class RescueZone { public static bool Contains(IMatchView view, Vector3 position); }` ở `Sim/Match` (lát 4 tách từ `MatchFlow.IsInZone`, không đổi kết quả). `MatchFlow`, bot và HUD cùng gọi.
- Cuối mỗi nhịp xét theo thứ tự: không còn ai `Healthy` → **Lost/TeamDown**; vùng đóng mà không ai `Healthy` bên trong → **Lost/ZoneEmpty**; vùng đóng và có người Khỏe → **Won**. `Ended` không đổi nữa. Thoát giữa trận: không có kết quả.
- Khi thắng: người Khỏe hoặc Gục trong vùng là `Escaped`, ngoài vùng là `LeftBehind`. Khi thua: người chưa chết là `LeftBehind`.

**`Level` và `Config` chỉ đọc với Client (AC-06).** Mọi lớp tới được từ `IMatchView` không có trường `public` ghi được, setter `public` hay mảng `public`:
- Giá trị đơn: `[field: SerializeField] public float walkSpeed { get; internal set; } = 4f;` (tên giữ nguyên khóa ở 04, nên mã đọc giá trị đơn không đổi; mảng đổi `.Length` thành `.Count`).
- Mảng: `[SerializeField] private T[]` cộng thuộc tính `IReadOnlyList<T>`, ghi qua setter hoặc phương thức `internal`. Trong nhịp thì duyệt bằng chỉ số, không `foreach`, để khỏi cấp phát.
- `*ConfigAsset` ở Host: `[SerializeField] private` cộng getter `Values`. `ConfigValidator` và test dùng phản chiếu phải đọc theo thuộc tính.
- Đã loại: trả bản sao cho Client (hai nguồn giá trị, ghi nhầm không báo lỗi) và bộ interface chỉ đọc cho hơn 250 khóa (trùng lặp).

**Cổng cuốn.** Giữ công tắc đủ `gateHoldSeconds` → `Opening`, phát `GateActivated` và tiếng ồn `Gate` mỗi `gateNoiseInterval` → hết `gate1OpenSeconds`/`gate2OpenSeconds` → `Open`, không đóng lại. Bấm lần hai bị từ chối (`WrongState`).
- Sim giữ `GateState` và gọi `IGateWorld.Apply` mỗi khi đổi. Host nâng tấm cổng theo `Progress` (collider `World`, nên tầm nhìn và đạn luôn khớp hình), gọi `Physics.SyncTransforms()`, tắt `GateBlocker` và mở NavMesh area **chỉ khi** `Open`.
- NavMesh bake với tấm cổng bị loại khỏi nguồn (`NavMeshModifier.ignoreFromBuild`). Dải qua cổng sâu 1 m, rộng kín ô cửa, thuộc area `Gate1` (chỉ số 3) hoặc `Gate2` (chỉ số 4) bằng `NavMeshModifierVolume`. Mọi truy vấn `INavQuery` dùng chung một `areaMask` bỏ area của cổng chưa mở: tìm đường trả `complete = false`, `MoveAlong` dừng ở mép.
- Bot chỉ được gửi `OpenGate`/`CallRescue` khi người thật đã chết hoặc `AutoPlay` (BR-22); luật này nằm ở `BotBrain`, thân không phân biệt.

**Thứ tự trong một nhịp (cố định):** não → di chuyển người → vũ khí, đẩy, tương tác, vật phẩm → cứu và thời gian gục → cổng → tiếng ồn → zombie (nghĩ, đi, đánh) → điều phối và sinh → đưa bot về → luồng trận → chốt sự kiện. Yêu cầu trùng nhịp xử lý theo `Id` tăng dần.

### 3.6 Sự kiện gameplay
```csharp
public enum GameplayEventType : byte {
    ShotFired, BulletImpact, DryFire, ReloadStarted, ReloadFinished, WeaponSwitched, Shoved,
    ZombieSpawned, ZombieHit, ZombieKilled, ZombieRemoved, ZombieAlerted, ZombieAttack,
    SurvivorDamaged, SurvivorDowned, SurvivorDied, ReviveStarted, ReviveCancelled, SurvivorRevived,
    PickupTaken, HealStarted, HealCancelled, Healed, BrainChanged, BotWarped, CommandRejected,
    MatchStarted, PacingChanged, HordeWarning, HordeStarted, SpawnDeferred, GateActivated, GateOpened,
    RescueCalled, RescueArrived, ZoneClosed, MatchEnded }
public struct GameplayEvent {                     // blittable; trường không dùng để mặc định
    public GameplayEventType Type; public uint Tick;
    public int ActorId, TargetId;                 // survivor id hoặc slot zombie, theo Type
    public Vector3 Position, Direction; public int Amount; public byte Param, Param2; public float Value; }
```
Quy ước: sự kiện do người gây ra có `ActorId` = survivor. `ZombieHit/Killed`: `TargetId` = slot, `Param` = `HitZone`, `Amount` = sát thương. `SurvivorDamaged`: `Direction` = hướng từ kẻ đánh tới nạn nhân. `PickupTaken`, `ShotFired`, `CommandRejected`: `Param` là enum tương ứng. `BulletImpact`: `Direction` = pháp tuyến, một sự kiện mỗi viên.
- **Không có người gây ra thì `ActorId` = −1**, không để 0 vì 0 là nhân vật đầu tiên. Áp dụng từ lát 4 cho `SurvivorDied` (nạn nhân ở `TargetId`) và mọi sự kiện của trận, điều phối, cứu hộ không có người gây ra.
- `HordeWarning`: `Param` = số hướng của bầy; `Position` = tâm các điểm sinh của **nhóm đông nhất**, bằng nhau thì nhóm có `Group` nhỏ nhất. Không lấy trung bình các nhóm, vì hai hướng đối nhau sẽ cho ra điểm ở giữa đội. Mỗi bầy một sự kiện, kể cả đợt cuối. Điều phối chọn nhóm lúc ra lệnh và giữ khi thả bầy; nhóm hết hợp lệ thì chọn lại như thường, không báo lần hai. Từ bản 5.1 bầy thường chỉ báo khi con đầu còn cách người gần nhất `hordeArrivalSeconds` (con đầu có thể đã sinh); `HordeStarted` luôn sau `HordeWarning` đúng `hordeWarningSeconds`. Đợt cuối của điểm giữ vẫn báo ngay lúc ra lệnh.

`MatchLogger` (Host) ghi mỗi dòng một JSON kèm seed và giây trận. Ánh xạ với 04 mục 11.1:
| Log ở 04 | Nguồn | Log ở 04 | Nguồn |
|---|---|---|---|
| `matchStart` | `MatchStarted` | `phaseChanged` | `PacingChanged`: `Param` pha, `Value` teamIntensity |
| `hordeSpawned` | `HordeStarted`: `Amount` số, `Param` số hướng, `Param2` `SpawnKind` | `spawnDeferred` | `SpawnDeferred`: `Param` `DeferReason`, `Amount` số hoãn; gộp mỗi giây |
| `zombieKilled` | `ZombieKilled`: thêm `Param2` `WeaponId`, `Value` khoảng cách | `shotStats` | `SurvivorStats`, đọc mỗi 30 s |
| `damageTaken` | `SurvivorDamaged` | `survivorDowned`, `survivorDied` | sự kiện cùng tên |
| `reviveStarted/Finished/Cancelled` | `ReviveStarted`, `SurvivorRevived`, `ReviveCancelled` | `itemPicked`, `medkitUsed` | `PickupTaken`, `Healed` (`TargetId` người được băng) |
| `botWarped` | `BotWarped` | `gateActivated` | `GateActivated`: `TargetId` cổng |
| `rescueActivated` | `RescueCalled`: `Value` holdoutSeconds | `zoneOpened` | `RescueArrived` |
| `matchEnded` | `MatchEnded`: `Param` kết quả, `Param2` lý do, `Amount` số người thoát | | |

### 3.7 Cổng ra thế giới và chủ phòng
```csharp
public struct WorldHit { public Vector3 Point, Normal; public float Distance; }
public interface IWorldQuery { bool Raycast(Vector3 origin, Vector3 dir, float maxDist, out WorldHit hit);
    bool HasLineOfSight(Vector3 from, Vector3 to); }
public interface INavQuery { bool TrySample(Vector3 pos, float maxDist, out Vector3 onMesh);
    bool TryPath(Vector3 from, Vector3 to, Vector3[] corners, out int count, out bool complete);
    Vector3 MoveAlong(Vector3 from, Vector3 delta); }          // trượt dọc mép NavMesh
public interface ISurvivorMotor { Vector3 Position { get; } bool Grounded { get; }
    void Move(Vector3 displacement); bool TrySetCrouched(bool crouched); void Teleport(Vector3 position); }
public interface IGateWorld { void Apply(in GateState gate); }

public sealed class MatchSetup { public ulong Seed; public WeaponId HumanPrimary; public bool AutoPlay;
    public int HumanSurvivorId = 0; public DebugOptions Debug; }
public struct DebugOptions { public bool Invulnerable, InfiniteReserve, HoldZombieCount; }
public sealed class MatchRunner : MonoBehaviour {              // Host; Client chỉ dùng API này
    public IMatchView View { get; }  public float InterpolationAlpha { get; }
    public bool Paused { get; set; } public float SpeedMultiplier { get; set; }   // >1 chỉ cho test
    public event Action<GameplayEvent> GameplayEventRaised;    // phát sau khi nhịp chốt xong
    public void StartMatch(MatchSetup setup);  public void AbortMatch();
    public void SetBrain(int survivorId, ISurvivorBrain brain); // null = trả về bot
    public void StepTicks(int count); }                        // test chạy nhanh
```
- `MatchSimulation` (internal) nhận `MatchConfig`, `LevelData`, `IWorldQuery`, `INavQuery`, `IGateWorld`, 6 `ISurvivorMotor`. Host cài đặt bằng `Physics`, `NavMesh`, `CharacterController`; test dùng bản giả `FlatWorld`.
- `StartMatch` gắn `BotBrain` cho cả 6; nếu không phải `AutoPlay`, Client gọi `SetBrain(HumanSurvivorId, humanBrain)` ngay sau đó.
- Các bot phối hợp (ai cứu, ai canh, ai nhắm con nào, slot, bot dẫn đường) qua một `BotSquadBoard` trong Sim, chỉ chứa ý định. Não không tự dịch chuyển thân: `BotWarpService` của Sim đưa bot về theo BR-21, chỉ với nhân vật do bot điều khiển.
- Tối đa 4 nhịp mỗi khung hình; phần thừa bị bỏ và đếm vào báo cáo. Hiển thị nội suy `PrevPosition` → `Position`; góc nhìn của người chơi tại chỗ áp ngay theo khung hình.
- Chơi lại: nạp lại scene và tạo `MatchSimulation` mới, không tự reset từng trường (AC-02). Client không giữ `ref` trạng thái qua khung hình. Bỏ đăng ký sự kiện trong `OnDisable`.

### 3.8 Cấu hình
Mỗi nhóm là lớp `[Serializable]` thuần, bọc bởi `XxxConfigAsset : ScriptableObject`. **Tên trường trùng tên khóa ở 04, giá trị và đơn vị lấy từ 04**; ô có nhiều khóa ngăn bằng " / " là nhiều trường. Không chép lại danh sách ở đây để tránh hai nguồn. `CFG_Match` tham chiếu các asset của Sim và tạo `MatchConfig` (một trường mỗi nhóm, `Weapons[]` theo `WeaponId`). Asset là nguồn giá trị sau khi được tạo.

| ID asset | Lớp (assembly) | Khóa lấy từ 04 | Thêm hoặc chuyển |
|---|---|---|---|
| `CFG_Survivor` | `SurvivorConfig` (Sim) | mục 2 | + `fireInputBufferSeconds`, `autoReloadOnEmpty` (mục 3); + `baseFieldOfView` (mục 8) |
| `CFG_Weapon_Pistol/Rifle/Shotgun` | `WeaponConfig` (Sim) | bảng mục 3 | + `id`; `fireMode` là enum `SemiAuto, Auto`; dự trữ vô hạn ghi −1; `reloadPerShellSeconds` > 0 nghĩa là nạp từng viên |
| `CFG_Zombie_Common` | `ZombieConfig` (Sim) | mục 4 | `variantSpeedMultipliers`, `variantWeights` là mảng 3 |
| `CFG_Director` | `DirectorConfig` (Sim) | mục 5.1–5.4, `humanCountSpawnMultiplier` | `difficultyCurve` là mảng `{minute, buildUpRate, hordeSize, maxAlive, speedMultiplier}`; + `hordeWarningSeconds` (mục 8) |
| `CFG_Holdout` | `HoldoutConfig` (Sim) | mục 5.5 | – |
| `CFG_Bot` | `BotConfig` (Sim) | mục 6 | + `botRifleCount`, `botShotgunCount` (mục 3) |
| `CFG_Rescue` | `RescueConfig` (Sim) | mục 7 | `mapMedkits`, `mapAmmoBoxes` chỉ để builder đối chiếu số vật phẩm |
| `CFG_GameFeel`, `CFG_Hud` | `GameFeelConfig`, `HudConfig` (Client) | mục 8, mục 9 | trừ hai khóa đã chuyển sang Sim |
| `CFG_Tech` | `TechConfig` (Sim) | **không có trong 04**; mặc định kỹ thuật do tech lead đặt | `zombieAcceleration` 12, `zombieTurnSpeedDeg` 360, `zombieBodyHeight` 1.8, `zombieSeparationRadius` 0.35, `loseSightSeconds` 0.5, `wanderRadius` 6, `attackMaxHeightDelta` 1.5, `perceptionHz` 5, `pathsPerTick` 6, `spawnPointsPerTick` 8, `spawnViewAspect` 2.4, `maxTicksPerFrame` 4 |

`ConfigValidator.Validate(MatchConfig, List<string> errors)` chạy ở test và khi bắt đầu trận: số dương, min ≤ max, `hardMaxAlive` ≤ 150, `botWarpAfterSeconds` < 15, `chaseSpeedCap` < `sprintSpeed`, `hordeWarningSeconds + hordeReleaseSeconds` ≤ `peakMinSeconds`.

### 3.9 Lệch so với thiết kế ban đầu (designer đã chấp nhận, 04 đã sửa theo)
| 04 | Cách làm ở đây | Lý do |
|---|---|---|
| `retargetInterval`: chọn người gần nhất **theo đường đi** | **Từ chối.** Dùng khoảng cách thẳng trong số người đang thấy hoặc nghe được, cộng `downedTargetDistancePenalty`; bỏ mục tiêu không có đường trọn vẹn | 150 con × nhiều mục tiêu mỗi giây vượt hạn mức 360 lần tìm đường/giây. Mục tiêu nhìn thấy thì hai khoảng cách gần như nhau |
| Xóa zombie xa hơn `recycleDistance` | Zombie lang thang ban đầu được miễn đến khi bị đánh động lần đầu | Màn dài hơn 150 m: nếu không miễn, chúng biến mất sau 15 giây đầu trận |
| `maxAlive` tính mọi zombie sống | Zombie lang thang ban đầu chưa bị đánh động chỉ tính vào `hardMaxAlive` | 20 con sau cổng đóng cộng bầy 16 con vượt trần 35 ở phút 0 |
| `initialWanderers` rải khắp màn | Đặt trong `Preparing`; miễn điều kiện đường đi và khoảng cách tối đa, vẫn giữ tầm nhìn và khoảng cách tối thiểu | Cổng đóng nên không có đường tới đội. BR-15 và AC-17 đã ghi ngoại lệ này |
| `spawnBudgetCap` = 40 | Chỉ giới hạn phần rải nhỏ bị hoãn; bầy và đợt giữ nguyên số đã ra lệnh | `hordeSize` tới 80, `finalWaveSize` 48, đều lớn hơn 40 |
| `hordeWarningSeconds`, `baseFieldOfView` thuộc `GameFeelConfig` | Chuyển sang `DirectorConfig` và `SurvivorConfig`; Client đọc lại | Ảnh hưởng giờ sinh và luật nhìn thấy, nên phải ở phía chủ phòng |
| Khung nhìn người thật theo màn hình | Sim dùng tỉ lệ cố định `spawnViewAspect`; camera không vẽ rộng hơn tỉ lệ này | Chủ phòng không phụ thuộc cửa sổ của người chơi |

Các mục **[P2]** ở 04 mục 11.4 làm sau cùng trong lát tương ứng và không chặn điều kiện xong.

### 3.10 Ranh giới đồ họa tả thực
**Interface của Sim không đổi.** Mã dựng hình chỉ đọc `IMatchView` và `GameplayEventRaised`; mức đồ họa không được đổi số zombie, `MatchConfig` hay luật nhìn thấy.

**Đầu nhìn thấy khớp đầu bắn được (quyết định).** Giữ `HitMath`: tâm cầu đầu nằm trên trục chân, cao `zombieBodyHeight − headHitRadius` (hiện là 1,64 m). Hoạt ảnh phải theo Sim:
- `ZombieAnimBaker` đọc hai giá trị trên từ `CFG_*`, không ghi cứng số. Lỗi nướng khi tâm đầu lệch (đo 3 chiều) quá **0,10 m** ở `Idle`, `Wander`, `Investigate`, `Chase`, `WaitTurn`, hoặc quá **0,15 m** ở `Attack` trước điểm chạm. Cả hai nhỏ hơn bán kính đầu 0,16 m, nên ngắm giữa đầu vẫn trúng đầu.
- `Stagger` không ràng buộc, vì ngắn và dáng ngã là phản hồi cần thấy. Giật cộng thêm khi trúng đạn dời đầu tối đa 0,05 m. Mọi thân cao 1,8 m, biến thể chỉ đổi bề ngang.
- Nếu ở G3 dáng quá cứng: xin tech lead mở phương án hai (bảng lệch đầu theo `ZombieMode` trong `ZombieConfig`). Graphics không tự sửa `Sim`.

**Lát 3–5 phải giữ để không chặn G1–G7** (ràng buộc cách làm, không thêm việc):
- `ZombieRenderer` không bị lớp nào khác gọi hay đọc; thay nó không đụng HUD, âm thanh, gameplay.
- Một camera duy nhất, không camera stacking; súng là con của camera đó. HUD là UI Toolkit phủ màn hình.
- `LevelBuilder` đặt collider dưới `Level/Collision/<Vùng>/<Tên>`, tên ổn định; renderer khối xám tắt được mà collider còn nguyên.
- `PF_Survivor`, `PF_ViewModel_*`, `PF_Pickup_*`, `PF_Gate` để phần nhìn trong một con tên `Visual`; mã tìm `Socket_Muzzle`, `Socket_Eject`, `Socket_Weapon_R`, không tham chiếu mesh hay vật liệu cụ thể.
- VFX chạy từ sự kiện, qua pool. Không đổi `Time.timeScale` cho hiệu ứng, không đổi `QualitySettings` lúc chạy (dành cho `GraphicsTierApplier`).
- `settings.json` thiếu khóa thì lấy mặc định; JSON báo cáo chỉ thêm trường, không đổi tên trường cũ.

**Giả định, người điều phối chấp nhận thay người dùng:** bối cảnh đêm sau mưa; đèn pin chỉ là hiển thị, zombie và luật sinh không biết tới nó; có máu và vết thương nhưng không cắt rời chi, kèm tùy chọn giảm máu.

| 07 | Cách làm ở đây | Lý do |
|---|---|---|
| `BuildAll` xong thì gắn lại dữ liệu sáng | **Từ chối.** Dựng lại scene thì phải nướng lại; sáng cũ là lỗi có báo (mục 4) | Dữ liệu sáng gắn với định danh vật thể trong scene, dựng lại là đổi; gắn lại dễ sai mà không báo |
| Cả `ArtSource/` ngoài git | **Từ chối.** `ArtSource/` chỉ chứa tệp tự làm hoặc đã sửa và vào git LFS; bản gốc tải về nằm ở `.tmp/asset-staging/downloads/` | Tệp đã sửa không tải lại được; mất ổ là mất công |
| Tạo LOD, gộp xương bằng Blender | Máy chưa có Blender (06). Đề nghị bản portable trong `.tools/`, dùng luôn để đổi GLB sang FBX, khỏi thêm gói `gltfast`. **Báo người dùng dung lượng trước khi tải.** Không được duyệt thì dùng LOD tự sinh của Unity và gói `gltfast` | Cần một đường chạy được từ dòng lệnh |
| Xương zombie ≤ 40 do artist giao | `ZombieAnimBaker` tự gộp xương thừa vào xương cha | Rocketbox có khoảng 80 xương |
| 06 mục 5c làm mẫu hẻm B1; 07 làm mẫu B3 và góc chợ C | Theo 07 | Kiểm được cả chỗ hẹp, chỗ rộng và cổng |
| G2 chạy trước lát 3 | **Từ chối.** Lát 3 trước, rồi G1, G2 | Câu hỏi đầu của M1 là bắn có vui không; G2 hỏng cũng chỉ đổi trong Client |
| `SurfaceKind` đặt trên collider `World` | Nhận, nhưng `LevelArtBuilder` gắn component này, `LevelBuilder` không cần biết | Giữ nguyên phạm vi lát 3 |

## 4. Dựng scene, NavMesh, build
Không có bước nào phụ thuộc thao tác tay. Chạy khi Editor đóng:
```
tools\unity-batch.cmd compile -quit
tools\unity-batch.cmd content -quit -executeMethod GameZombie.Editor.ProjectBuilder.BuildAll
tools\unity-batch.cmd build -quit -buildTarget win64 -executeMethod GameZombie.Editor.PlayerBuilder.BuildWindows
```
`BuildAll` chạy lại nhiều lần được, theo thứ tự:
1. `ProjectSetup`: layer, ma trận va chạm, danh sách scene (`MainMenu` ở 0; bỏ `SampleScene` khỏi danh sách), area NavMesh `Gate1`, `Gate2`, agent Humanoid bán kính 0,35 m, cao 1,8 m, bậc 0,3 m; bật `runInBackground`, `enableFrameTimingStats`, chọn backend Mono.
2. `ConfigBuilder`: tạo asset `CFG_*` **còn thiếu**, không ghi đè. Ghi lại toàn bộ theo thiết kế là lệnh riêng `ConfigBuilder.ResetToDesign`.
3. `ArtBuilder` (vật liệu, mesh), `AudioBuilder` (WAV tạm tự tạo), `PrefabBuilder` (`PF_Survivor`, `PF_ViewModel_*`, `PF_Pickup_*`, `PF_Gate`).
4. `LevelBuilder`, `PerfSceneBuilder`, `MenuSceneBuilder`: tạo scene mới, đặt khối và `LevelDefinition`, gọi `LightingBuilder.Apply(scene)`, bake, lưu.

- Prefab và scene ghi đè đúng đường dẫn cũ để giữ GUID. Không sửa tay scene do builder tạo.
- `LevelBuilder` dựng theo tọa độ ở 04 mục 10. `LevelDefinition` (MonoBehaviour) giữ mọi trường của `LevelData` (mục 3.5) và tham chiếu tới tấm cổng, `GateBlocker`; `ToLevelData()` chuyển sang bản thuần.
- Builder ném lỗi nếu: điểm nằm ngoài NavMesh; số vật phẩm khác `mapMedkits`/`mapAmmoBoxes`; **cổng đóng** mà vẫn có đường từ sân xuất phát qua cổng; **mở cả hai cổng** mà không có đường tới bộ đàm và vùng cứu hộ, hoặc điểm sinh không tới được tuyến chính.
- **NavMesh:** một `NavMeshSurface`, thu từ physics collider, chỉ layer `World`, agent Humanoid đã chỉnh ở bước 1. Gọi `BuildNavMesh()`, lưu `navMeshData` bằng `AssetDatabase.CreateAsset` vào `Scenes/<Scene>_NavMesh.asset`, gán lại, lưu scene. Cửa hẹp nhất là 1,5 m (khe trong ngách sinh). Mặt trên của sạp, thùng, bàn, xe đặt area `Not Walkable`; mục tiêu đứng ngoài lưới thì zombie đi tới điểm gần nhất trên lưới.
- **Từ G4, nướng sáng là lệnh riêng:** `-executeMethod GameZombie.Editor.ProjectBuilder.BakeLighting`, chạy sau `BuildAll`, không dùng `-nographics`. Lệnh ghi mã băm đầu vào của màn vào `Scenes/<Scene>_Lighting.json`. `BuildAll` bỏ qua scene có mã băm không đổi để khỏi mất sáng; `BuildWindows` ném lỗi nếu scene đã có tệp này mà mã băm lệch. Trước lần nướng đầu tiên phải chuyển cache ánh sáng về `.cache/`; không chuyển được thì dừng và báo.
- **Từ G4, lưới hiển thị:** `LevelArtBuilder` chạy sau `LevelBuilder`, chỉ thêm lưới con không collider và tắt renderer khối xám. NavMesh thu từ collider nên không đổi. Lưới lệch collider tối đa 5 cm.
- **Build:** `Builds/Windows/GameZombie.exe`, không Development. `PlayerBuilder` ném lỗi nếu `BuildReport` không `Succeeded`.
- **Không ghi ổ C:** không dùng `PlayerPrefs`; cài đặt lưu ở `settings.json` cạnh exe (trong Editor: `.tmp/settings.json`). Từ 5.5, chỉ khi thư mục game không cho ghi mới dùng `persistentDataPath` trên ổ C, chi tiết ở mục 4.1. Chạy game bằng `tools\run-build.cmd <log-name> [args]` (engineer tạo ở lát 2): đặt `TEMP`/`TMP` vào `.tmp`, truyền `-logFile`. Mở exe trực tiếp thì Unity vẫn ghi `Player.log` vào hồ sơ người dùng trên ổ C.
- Font: hai họ font OFL, kèm giấy phép, trong `UI/Fonts` (mục 4.1). Chuỗi giao diện nằm hết trong `UiText*.cs`, hai thứ tiếng cạnh nhau qua `T(việt, anh)`; câu có tên phím nằm ở `UiText.Keys.cs`.

**Tham số bản build:** `-gz-autoplay`, `-gz-seed <n>`, `-gz-duration <giây>`, `-gz-perf`, `-gz-shots <thư mục>`, `-gz-report <tệp json>`, `-gz-log <tệp jsonl>`; từ G1 thêm `-gz-quality <low|medium|high|ultra>`, `-gz-view <tên>` (camera cố định). Hết giờ thì ghi báo cáo và thoát: mã 0 nếu không có exception/Error, ngược lại 1. Thêm sau đó: `-gz-speed <n>` (tự chơi nhanh hơn, không dùng để đo), `-gz-walkthrough` (chuột phím ảo chơi hết màn), `-gz-uitour`, `-gz-weapon <rifle|shotgun|pistol>`, `-gz-language <vi|en>` (dùng được cả khi chơi thường; thắng `settings.json`, không ghi ngược), `-gz-record-mix <tệp wav>`, `-gz-film <thư mục>` (quay phim 60 hình/giây không theo thời gian thật; dùng qua `tools\film.cmd <tên> [tham số]`, ra `.tmp\film\<tên>\film.mp4`).

Thêm ở 5.5:
- `-gz-long-warnings`: bật "Báo trước lâu hơn" cho lần chạy này. `-gz-road` nhận thêm `ketxe`.
- `-gz-special <helmet|speaker|mannequin|guard|showman|cable|porter>`: zombie đặc biệt chỉ ra loại đó, con đầu sau 10 giây, con sau 25 giây sau khi con trước chết; zombie thường vẫn ra. Đi cùng `-gz-road`, `-gz-difficulty`, `-gz-host`. `showman` chỉ ở trận nhanh hoặc chặng 4. Có `-gz-join` thì báo lỗi.
- `-gz-camera <tệp json>`: máy quay bay theo kịch bản, không HUD. Tệp có mỗi `from` thì quay bằng mắt người chơi từ mốc đó. Tệp sai thì thoát mã 1. Định dạng: `tools/film/cameras/README.md`.
- `-gz-camera-log <tệp jsonl>`: đi cùng `-gz-camera`, ghi lúc bắt đầu từng cảnh và chỗ đứng của mọi người.
- `-gz-no-hud`: mắt người chơi, không HUD, không phụ đề, không tiếng giao diện.
- `-gz-no-music`: tắt nhạc, mọi tiếng khác giữ nguyên.

### 4.1 Giao diện và cài đặt
**Font (K1): hai họ.** Be Vietnam Pro (Regular, Bold) cho câu chữ, Barlow Condensed SemiBold cho số và tiêu đề; chỉ ba tệp `.ttf` này.
- Vào `Assets/GameZombie/UI/Fonts/` ở **đầu lát 5**, theo mục 2.1. Trước đó artist đổi TPA-117 và TPA-118 sang "Được dùng" và điền `Tệp trong dự án`; chưa đổi thì engineer không chép. Kiểm sổ (AC-36) đã chạy từ G2 nên sẽ chặn nếu làm ngược.
- **Đạn vô hạn:** Be Vietnam Pro không có `∞`, Barlow Condensed có (đã đọc bảng ký tự của các tệp). Dự trữ là nhãn riêng dùng lớp Barlow `.t-number`, hiện `UiText.Infinite` khi `Reserve` < 0. Tách chuỗi gộp của `UiText.Ammo` hiện nay. Không đưa `∞` vào nhãn Be Vietnam Pro, không vẽ biểu tượng thay.

**Tên game** là tên tạm. Nguồn duy nhất là `productName` trong `ProjectSettings`; menu hiện `Application.productName.ToUpperInvariant()`. Không ghi tên game trong `UiText`, UXML hay scene. Tên tệp `GameZombie.exe` giữ nguyên.

**Hướng bầy (K2):** nhận `HordeWarning` như mục 3.6. `Param` = 1 thì thêm mũi tên chỉ về `Position`; từ 2 trở lên chỉ hiện câu, không có mũi tên. Tiếng hú phát từ `Position` ở cả hai trường hợp.

**Vùng cứu hộ (K3):** HUD gọi `RescueZone.Contains`. Câu "{n}/{m} người trong vùng": `m` là số người chưa chết (gồm người gục), `n` là số trong đó đang ở trong vùng. Hai câu của K3 thêm vào `UiText`, hiện khi `Boarding`.

**Cài đặt (K4):** `GameSettings` (dữ liệu) và `SettingsStore` (đọc, ghi, sự kiện `Changed`) ở `Client/Settings/`, tạo ở lát 5 với **đủ khóa ngay từ đầu**; hàng nào hiện lúc nào thì theo UI mục 4.2.
| Khóa | Kiểu, khoảng | Mặc định | Hàng hiện từ |
|---|---|---|---|
| `mouseSensitivity` | số, 0.2–3.0 | 1.0 | lát 5 |
| `masterVolume` | nguyên, 0–100 | 80 | lát 5 |
| `reduceFlashes` | bật/tắt | tắt | lát 5 |
| `reduceCameraShake` | bật/tắt | tắt | lát 5 |
| `primaryWeapon` | `"rifle"`, `"shotgun"` | `"rifle"` | menu, lát 5 |
| `flashlight` | bật/tắt | bật | G6 |
| `qualityTier` | `"low"`, `"medium"`, `"high"`, `"ultra"` | `"high"` | G7 |
| `brightness` | nguyên, 0–100 | 50 | G7 |
| `reduceGore` | bật/tắt | tắt | G7 |
| `language` | `"vi"`, `"en"` | `"vi"`; chưa có tệp thì theo Windows | 5.3 |
| `keys` | chữ, chỉ ghi phím khác mặc định: `"Reload=<Keyboard>/k;…"` | rỗng | 5.3, màn Điều khiển |
| `padSensitivity` | số, 0.2–3.0 | 1.0 | 5.3, màn Điều khiển |
| `padInvertY` | bật/tắt | tắt | 5.3, màn Điều khiển |
| `aimAssist` | bật/tắt | bật | 5.3, màn Điều khiển |
| `rumble` | bật/tắt | bật | 5.3, màn Điều khiển |
| `soundCaptions` | bật/tắt | tắt | 5.5 |
| `longWarnings` | bật/tắt | tắt | 5.5; có hiệu lực từ chặng sau, trong phòng theo chủ phòng |

- **Nơi lưu:** thư mục chứa exe, tức thư mục cha của `Application.dataPath`; bản build hiện tại là `Builds/Windows/settings.json`. Trong Editor: `.tmp/settings.json`. Tệp không đi kèm bản phát; `BuildWindows` không tạo tệp này. Ghi ra `settings.json.tmp` rồi thay tệp cũ. Từ 5.5 `Client/Profile/SaveFolder.cs` chọn chỗ một lần cho `settings.json`, `profile.json`, `run.json`, `run-daily.json` và thư mục `Anh`: cạnh exe nếu ghi thử được, không thì `Application.persistentDataPath`, chép tệp cũ theo và ghi một dòng vào log.
- Thiếu khóa, sai kiểu hoặc tên lạ thì lấy mặc định; số ngoài khoảng thì kẹp lại. Không ghi được thì giữ trong phiên và báo người chơi như UI mục 4.2.
- **Chạy tự động không đọc và không ghi tệp này**, dùng mặc định: khi có `-gz-perf`, `-gz-view`, `-gz-autoplay`, `-gz-walkthrough` hoặc `-gz-duration`. Nếu đọc, cài đặt của người chơi sẽ làm lệch số đo AC-29.
- `-gz-quality` luôn thắng `qualityTier` và không được ghi ngược. `SettingsStore` gọi `GraphicsTierApplier.Apply` có sẵn của G1; không sửa lớp đó.

**Độ sáng (K5):** đổi `ColorAdjustments.postExposure` theo EV = (`brightness` − 50) / 50, tức −1 đến +1, 50 là không đổi.
- `Client/Graphics/BrightnessVolume.cs` (tệp mới, graphics tạo ở **G7**): một `Volume` toàn cục tạo lúc chạy, độ ưu tiên 20, chỉ ghi đè `postExposure`; API `public void Set(int brightness)`. Bằng 50 thì tắt `Volume`. Engineer nối thanh trượt với hàm này. Khoảng ±1 EV được chỉnh ở G7 sau khi xem ảnh, mốc 50 = 0 EV không đổi.
- Volume có ưu tiên cao **thay** giá trị chứ không cộng. Vì vậy mọi profile khác, kể cả `VP_Global` và volume theo vùng ở G4–G5, không được ghi đè `postExposure`; chỉnh sáng cảnh bằng đèn và trời. `VP_Global` của G1 và phần khử màu trong `FirstPersonCamera` hiện đã đúng, không phải sửa.

**Trợ năng (chủ dự án giao quyết, 2026-12-25):** hai công tắc, mặc định tắt, chỉ đổi hiển thị, chịu cùng luật với BR-33 và AC-37. Thêm hai khóa `reducedShakeScale` = 0.25 và `reducedFlashScale` = 0.3 vào `GameFeelConfig`.
- "Giảm rung màn hình": nhân mọi độ rung camera với `reducedShakeScale`, thêm vào `cameraShakeScale`. Không đổi độ giật nòng, vì đó là mô phỏng.
- "Giảm chớp sáng": tắt đèn chớp nòng; cỡ và độ sáng lửa nòng, nháy trắng của zombie trúng đạn, độ đậm viền đỏ nhân `reducedFlashScale`; phần tử HUD đang "nháy" hoặc "đập" chuyển sang màu tĩnh. G3 và G6 khi thay `ZombieRenderer`, `Client/Vfx` phải giữ hành vi này.

**Việc bắt buộc, sửa lỗi của lát 1–3:**
| Lát | Việc | Kiểm |
|---|---|---|
| 4 | `SurvivorDied` và các sự kiện không có người gây ra đặt `ActorId` = −1 (mục 3.6) | EditMode |
| 4 | Tách `RescueZone.Contains`; test cũ của `MatchFlow` vẫn xanh | EditMode: tâm, mép bán kính, trần, sàn |
| 5 | `Busy` là từ chối chung của Sim (đẩy đang hồi, vũ khí đang bận, người khác đang cứu) và **giữ nguyên**. HUD chỉ hiện "Đã có người cứu" khi `Param` = `Busy` **và** `Param2` = `Revive`; `Busy` khác thì im lặng | PlayMode: đẩy hai lần liền không hiện câu |
| 5 | Esc lùi đúng một tầng. Một `MenuStack` (`Client/UI`) là nơi **duy nhất** đọc phím `Pause`: có bảng thì đóng bảng trên cùng, không có thì mở Tạm dừng; đang tải hoặc trận `Ended` thì bỏ qua. Nút Menu của tay cầm là cùng phím đó, còn B chỉ lùi khi đang có bảng mở (5.3). `MatchSession` thôi đảo `Paused`, chỉ nhận lệnh từ `MenuStack`. Bỏ qua `NavigationCancelEvent` của UI Toolkit, vì cùng phím Esc sẽ lùi hai tầng | PlayMode: Trận → Tạm dừng → Cài đặt, ba lần Esc |
| 5 | `UiText.Objective` theo bảng ở UI mục 3.4: `Closed` ở gần là "Mở cổng…", `Opening` là "Chờ cổng … mở". Ngưỡng 12/16 m giữ ở HUD, không đưa vào Sim | PlayMode: đủ các dòng của bảng |

## 5. Hiệu năng
Mục tiêu 16,67 ms mỗi khung hình với 6 nhân vật và 150 zombie. CPU và GPU chạy song song; mỗi bên có ngân sách riêng. Cột GPU, dòng "Vẽ zombie" và danh sách cắt dưới đây áp dụng **đến hết lát 5**; từ G1 xem cuối mục.

| CPU luồng chính | ms | | GPU 1080p | ms |
|---|---|---|---|---|
| Zombie: đi, tách nhau, đánh | 1,5 | | Bóng đổ | 2,5 |
| Zombie: nghĩ, tầm nhìn, tìm đường | 1,5 | | Vật thể và ánh sáng | 5,0 |
| 6 người, bot, vũ khí, điều phối | 1,5 | | SSAO, hậu kỳ, VFX | 3,5 |
| Hiển thị, VFX, HUD, âm thanh | 2,5 | | Giao diện | 0,5 |
| Dựng lệnh vẽ URP | 4,0 | | Dự phòng | 5,2 |
| Dự phòng | 5,7 | | | |

- **Chia lượt:** di chuyển mỗi nhịp cho tất cả; cảm nhận 5 Hz (một phần 12 số ô mỗi nhịp, tối đa 2 mục tiêu gần nhất mỗi con); tối đa 6 lần tìm đường mỗi nhịp qua hàng đợi, tuổi đợi lâu nhất trước. Nếu `NavMesh.Raycast` tới đích thông thì đi thẳng, không tìm đường. Bot nghĩ theo `botThinkInterval`, lệch pha, nhưng trả lệnh mỗi nhịp.
- **Tách nhau:** lưới băm không gian dựng lại mỗi nhịp, tối đa 8 hàng xóm mỗi con.
- **Chống kẹt:** theo `stuckMoveThreshold`, `stuckRepathSeconds`, `stuckRemoveSeconds` ở 04; chỉ xóa khi không ai thấy; không áp dụng cho `WaitTurn`, `Attack`, `Stagger`; điều kiện vùng ở mục 3.3.
- **Bộ nhớ:** mảng cấp sẵn, `GetCornersNonAlloc`, một `NavMeshPath` dùng lại. Mục tiêu 0 byte GC mỗi khung hình khi đang đánh nhau, kiểm bằng Profiler trong Editor hoặc bản Development. VFX, tiếng, vệt đạn, xác đều dùng pool có trần.
- **Vẽ zombie:** ma trận gom theo biến thể × bộ phận, vật liệu bật instancing, đặt `RenderParams.worldBounds`. Cả lô bị cắt theo một khung bao, nên phần ngoài hình tự lọc theo hình chóp nhìn trước khi gửi (con cần đổ bóng gần camera vẫn giữ).
- **Nếu vượt ngân sách, cắt theo thứ tự:** cascade bóng 4 → 2, tầm bóng, SSAO nửa độ phân giải, zombie xa không đổ bóng, cảm nhận 5 → 3 Hz, đưa phần di chuyển sang Job. Không giảm số zombie.

**Cảnh đo `PerfHorde`:** dựng ở lát 2, trước mọi nội dung khác. `DebugOptions` bật bất tử, đạn vô hạn, giữ đủ 150 con (mô phỏng bù ngay và phát `NoiseKind.Other` theo chu kỳ để cả bầy đuổi). Chạy:
`tools\run-build.cmd perf1 -gz-perf -gz-seed 1 -gz-duration 70 -gz-report <đường dẫn tuyệt đối tới .tmp\perf\run1.json> -screen-width 1920 -screen-height 1080 -screen-fullscreen 0`
Bỏ 10 giây đầu, đo 60 giây, 3 lần, lấy lần thấp nhất. Báo cáo JSON: `avgFps`, `low1PercentFps` (1000 / trung bình ms của 1% khung chậm nhất), `cpuMsAvg`, `gpuMsAvg` (`FrameTimingManager`), `simMsAvg`, `simMsMax`, `gcCollections`, `droppedTicks`, `minAliveZombies`. `minAliveZombies` < 150 thì phép đo không hợp lệ.

**Từ G1 (tả thực):**
- Ngân sách GPU theo 07 mục 2.4 (tổng 13,2 ms), asset và VRAM theo 07 mục 5 (trần game cấp 3,5 GB), thứ tự cắt theo 07 mục 6. CPU: luồng chính ≤ 11 ms, gồm các dòng Sim ở bảng trên; `ZombieAnimator` và gửi lô ≤ 0,8 ms. Tất cả là ước lượng đến khi G2 đo.
- Bốn mức đồ họa; mốc 60 fps **dự kiến** ở mức **Cao** trên GTX 1660 SUPER. Màn hình 1080p nhưng dựng ở khoảng 1478×832 rồi nâng bằng STP; báo cáo luôn ghi `qualityTier` và `renderScale`.
- **Ba góc đo của AC-29** (tên theo 07 mục 6), chạy bằng `-gz-perf -gz-view <tên>`. Tọa độ theo 04 mục 10, camera ở tầm mắt 1,65 m, FOV dọc `baseFieldOfView`:

| Tên | Scene | Camera | Người và zombie | Vì sao chọn | Hợp lệ khi, ngoài đủ 150 zombie |
|---|---|---|---|---|---|
| `horde-close` | `PerfHorde` | Mắt nhân vật 0, theo hướng ngắm (camera sẵn có của lát 2) | như lát 2 | Zombie LOD0 phủ màn hình, lửa nòng, súng | `zombiesWithin10mAvg` ≥ 40 |
| `market-wide` | `Level_M1` | Cố định (7, 1.65, 62), nhìn tới (52, 1.2, 94) | 6 người ở x = 25, 29, 33 trên z = 71.5 và 78.5; sinh từ ngách S6–S10 | Đường chéo dài nhất của sân chợ: nhiều vật thể, đèn, zombie xa nhất | đủ 6 người và zombie trong khung nhìn |
| `holdout` | `Level_M1` | Cố định (18, 1.65, 122), nhìn tới (36, 1.2, 144) | Người 0 ở (25.5, 136) cạnh bộ đàm; 5 người ở điểm phòng thủ; sinh từ ngách S13–S17 | Đèn, khói, sương và xác nhiều nhất | `matchPhase` là `Holdout` suốt phép đo; `corpsesAvg` ≥ 38 |

- **Cách dựng góc, không đổi API Sim/Host:** component `PerfViewPoint` (`Client/Automation`, do builder đặt trong scene) giữ tên, camera, 6 chỗ đứng, các `Group` điểm sinh. Trước `StartMatch`, phiên đo ghi đè `SurvivorSpawns` và lọc `ZombieSpawns` trên `LevelDefinition` đã nạp. Cổng vẫn đóng; người và điểm sinh ở cùng một vùng. `HoldZombieCount` bật thì `Director` không sinh gì.
- Ở `holdout`, `PerfBrain` của người 0 giữ bộ đàm trong 10 giây khởi động rồi mới bắn; cầm cự ít nhất 150 s nên phủ hết phép đo 70 s. Riêng góc này xác không tan trong lúc đo, để luôn đủ trần 40; đây là việc của Client.
- `-gz-view` không kèm `-gz-perf` chỉ đặt camera để chụp ảnh. Tên lạ hoặc không có trong scene: ghi lỗi, thoát mã 1. Tọa độ camera chỉ được chỉnh ở G5 nếu bị vật thể che; sau đó khóa, đổi thì phải đo lại số cũ. `-gz-perf-wide` của lát 2 giữ để chẩn đoán, không dùng cho AC-29.
- **Báo số:** một lần chạy = một góc = một tệp `.tmp/perf/<lát>/<góc>-<lần>.json`; thêm `view`, `valid`, `invalidReason`, `zombiesWithin10mAvg`, `corpsesAvg`, `matchPhase`. `tools/perf-gate.py <thư mục>` đọc mọi lần chạy, cần 3 lần hợp lệ mỗi góc, lấy lần hợp lệ thấp nhất, ghi `ac29.json` và in bảng. Kết quả mỗi góc là "đạt", "không đạt" hoặc "chưa đo"; mã 0 chỉ khi cả ba đạt ở `qualityTier` = `high`, `renderScale` 0,86 (trước bản 5.1: 0,77), 1920×1080. Lần không hợp lệ thì chạy lại theo quy tắc dưới; giữ tệp, không xóa.
- **Quy nguyên nhân khung chậm** (G1, graphics; trong `PerformanceRecorder` và `perf-gate.py`). Lát 2 cho low1% 112 / 36 / 33 fps với cùng seed, khung chậm dồn thành cụm ở giây khác nhau, và Sim có nhịp mất 19,7 ms dù trung bình ≤ 0,28 ms. Dấu hiệu này hợp với việc bị hệ điều hành cắt ngang nhưng **chưa chứng minh được**: các số đó đều là thời gian đồng hồ, nên cũng phình ra khi luồng bị tạm dừng.
  - *Mỗi khung trên 16,67 ms* (`slowFrames`, tăng từ 64 lên 1.024 phần tử, thêm `slowFramesDropped`): `second`, `frameMs`, `simMs`, `ticks`, `mainCpuMs`, `processCpuMs`, `renderThreadMs`, `gpuMs`, `gcCount`, `ioReadBytes`, `cause`. `mainCpuMs` và `processCpuMs` là thời gian CPU **thật**, lấy từ `QueryThreadCycleTime` và `QueryProcessCycleTime`, đổi ra ms bằng vòng lặp hiệu chuẩn lúc khởi động. Không dùng `GetThreadTimes` vì bước đo khoảng 16 ms. `FrameTimingManager` trả số trễ vài khung: ghép đúng khung bằng `frameStartTimestamp`.
  - *Máy, mỗi giây một mẫu* (`GlobalMemoryStatusEx`, `GetSystemTimes`): `availableRamMBStart`, `availableRamMBMin`, `commitUsedMBMax`, `processPrivateMBMax`, `otherCpuPercentAvg`, `otherCpuPercentMax` (tải toàn máy trừ game). Không ghi tên tiến trình khác. API nào lỗi thì ghi −1.
  - `cause` = `external` khi đủ cả: `mainCpuMs`, `renderThreadMs`, `gpuMs` đều ≤ 16,67; `processCpuMs` ≤ 2 × p95 của các khung không chậm; `gcCount` = 0; `ioReadBytes` = 0. `cause` = `game` khi `mainCpuMs` hoặc `gpuMs` > 16,67, hoặc có GC. Còn lại, kể cả thiếu số, là `unknown` và **tính như lỗi của game**.
  - Báo cáo thêm `avgFpsNoExternal`, `low1PercentFpsNoExternal` (bỏ khung `external`). Hai số này chỉ để phân loại lần chạy, **không bao giờ dùng để kết luận đạt**.
- **Lần đo hợp lệ cho AC-29.** Ngưỡng giữ nguyên: 60 fps trung bình, 45 fps low1%, tính trên số thô có đủ mọi khung.
  1. Sai tải hoặc sai cấu hình (dưới 150 zombie, điều kiện của góc, độ phân giải, mức đồ họa): không hợp lệ. `errors` > 0: không đạt.
  2. Số thô đạt cả hai ngưỡng: hợp lệ, đạt, dù máy bận; nhiễu chỉ làm số xấu đi.
  3. Số thô không đạt, máy yên và hai số `NoExternal` cũng không đạt: hợp lệ, **không đạt**.
  4. Số thô không đạt, còn lại: không hợp lệ, `invalidReason` = `external` hoặc `machineBusy`.
  - Máy yên: `availableRamMBStart` ≥ 4.096 và `otherCpuPercentAvg` ≤ 10. Hai mức này là ước lượng, G1 chỉnh một lần theo số đo rồi khóa.
  - Mỗi góc chạy đến khi có 3 lần hợp lệ, tối đa 6 lần. Một lần hợp lệ không đạt là góc đó không đạt. Hết 6 lần chưa đủ thì ghi "chưa đo", không phải "đạt".
  - Trước khi đo, đóng Unity Editor, trình duyệt, IDE, WSL, SQL Server. Người dùng tự đóng ứng dụng của mình; agent không tắt hộ.
  - Số low1% của lát 2 giữ làm tham khảo, không kết luận AC-29. G1 đo lại `PerfHorde` khối hộp bằng bộ ghi mới **trước khi** đổi đồ họa, để có mốc so sánh.
- JSON thêm cho mọi góc: `qualityTier`, `renderScale`, `drawCalls`, `triangles`, `gfxMemoryMB`, `visibleZombiesPerLod`, `frameMsMax`. Bộ đếm không có trong bản phát hành ghi −1.
- Ổ đĩa theo 07 mục 5.4: luôn chừa ít nhất 10 GB trống, kiểm đầu mỗi lát, báo trước mỗi lô trên 1 GB.

## 6. Kiểm thử
- **EditMode:** Sim với `FlatWorld` và motor giả; gọi thẳng nhịp, không chờ thời gian thực. Thêm test ranh giới: đọc asmdef và quét mã `Scripts/Sim` tìm các API bị cấm ở 2.1; dùng phản chiếu đi từ `IMatchView` và các `*ConfigAsset` để chặn trường, setter, mảng ghi được. Thêm: máy trạng thái cổng, zombie khác vùng không phản ứng với tiếng súng, tầm nhìn, đạn và không bị xóa sau 60 giây, cổng mở thì phản ứng, `HoldoutSeconds` ở ba mốc giờ, đóng sớm, lịch đợt, và TTK (CB-14).
- **PlayMode:** nạp scene thật, NavMesh thật; tua bằng `StepTicks`. Khói: `Level_M1` chạy 60 giây tự chơi, 0 exception, 0 Error. Mỗi cổng: đóng thì không có đường, `Open` thì có ngay trong nhịp đó. Tỉ lệ trúng của bot (CB-13).
- **Tự chơi trên bản build:** log và báo cáo JSON. Ngoài log ở 3.6, báo cáo ghi: mỗi lần sinh (vị trí, khoảng cách gần nhất), số zombie cao nhất, khoảng cách bot xa nhất, thời gian zombie đứng yên lâu nhất, kết quả.
- **Ảnh bằng chứng:** cách chính là bản build chạy cửa sổ với `-gz-shots`, chụp ở cuối khung hình bằng `ScreenCapture`, có cả HUD, lưu `.tmp/shots/`. Trong batch mode: **không** dùng `-nographics`, không chờ `WaitForEndOfFrame`; cho camera vẽ vào `RenderTexture`, `ReadPixels`, ghi PNG. Ảnh kiểu này không có HUD trừ khi `PanelSettings.targetTexture` cũng trỏ vào texture.

| Nhóm AC | Loại test |
|---|---|
| 04–09, 13, 15, 16, 19, 21, 22, 23, 33, 34 | EditMode. 09 gồm người đang được cứu bị đánh; 15 gồm súng chính lấy từ `MatchSetup.HumanPrimary`; 16 gồm manh mối một lần của bầy; 22 gồm đóng đúng giờ, đóng sớm, và không đóng sớm khi còn người ngoài vùng |
| 31, 32 | EditMode cho trạng thái cổng và luật bot; PlayMode cho đi qua cổng thật; 32 có thêm log tự chơi |
| 01, 02, 11, 12, 17, 24 | PlayMode, scene thật (11 và 12 có thêm bản EditMode) |
| 10, 14, 18, 20 | PlayMode tua nhanh, kiểm lại bằng log tự chơi |
| 26, 27, 28 | Bản build tự chơi; 28 so `managedUsedBytes` và `processUsedBytes` ở phút 5 và phút 30 (`ProfilerRecorder`: `GC Used Memory`, `System Used Memory`); giá trị 0 là phép đo hỏng, khi đó lấy bộ nhớ tiến trình từ Windows |
| 29 | Bản build, ba góc đo ở mục 5, `tools/perf-gate.py`. Lát 2 chỉ đo `PerfHorde`; `horde-close` từ G1, `market-wide` chốt ở G5, `holdout` chốt ở G6, cả ba ở G7 |
| 30 | Batch compile, build, chạy exe |
| 03, 25 và phần M của 02, 22, 24, 26, 30, 31, 35 | Chơi tay; QA chuẩn bị danh sách bước và ảnh |
| 35 (lát G7, engineer) | EditMode so dữ liệu ghi công với sổ; PlayMode mở màn ghi công từ menu, so chữ đang hiện, quay lại; ảnh chụp để xét dấu và cắt chữ |
| 36 (từ G2, graphics; artist giữ sổ) | EditMode quét `Assets/` so với sổ, `BuildWindows` chạy lại và chặn build. Rà tay phần máy không biết |
| 37 (G1, graphics; mở rộng ở G6, G7) | PlayMode, `GameZombie.Tests.PlayMode`: so băm sự kiện và trạng thái |
| 38 (G4 duyệt mẫu; G3, G5, G6 thay hết; G7 chốt) | Builder tự kiểm, chụp ảnh từng vùng, QA đi hết màn. Ảnh G4 gửi người dùng xem, delivery lead duyệt thay (không chặn G5) |

**Lệch đã biết sau lát 2:**
- `-gz-autoplay` và `-gz-log` (mục 4) báo lỗi có chủ ý cho tới lát 4. Trước đó không test hay script nào được dùng hai tham số này.
- Bản sao `TestResults.xml` trong `AppData\LocalLow` trên ổ C do gói `com.unity.test-framework.performance` ghi (gói này đi kèm `com.unity.collections`), không phải do `-testResults`. Theo mã nguồn gói, thêm `-perfTestResults "%CD%\.tmp\test-results\perf.json"` vào lệnh test sẽ chuyển sang bộ ghi không tạo bản sao đó. **Chưa chạy thử**: engineer kiểm ở lần test kế tiếp bằng giờ sửa của tệp, đúng thì cập nhật ví dụ trong `tools/unity-batch.cmd`. Không đúng, hoặc khi chạy test từ cửa sổ Editor, thì chấp nhận: khoảng 82 KB, bị ghi đè, không lớn dần.

**AC-36, sổ giấy phép** (`AssetLedger` đọc sổ, `AssetLedgerAudit` kiểm; cả hai ở `GameZombie.Editor`):
- Sổ là một bảng Markdown, mỗi asset một dòng, tìm cột theo **tên tiêu đề**. Tách riêng các cột 06 mục 6 đang gộp mà máy cần: `ID`, `Tên`, `Tác giả`, `Giấy phép`, `Bắt buộc ghi công`, `Cấm phát lại tệp gốc` (Có/Không), `Dòng ghi công`, `Tệp trong dự án`, `AI`, `Trạng thái`. `Tệp trong dự án` nhận nhiều đường dẫn cách nhau bằng `;` và mẫu `**`. Mục "Tự làm" là bảng thứ hai: đường dẫn, script hoặc người tạo.
- Quét **toàn bộ** `Assets/` với đuôi ảnh, HDR, mesh, `.anim`, âm thanh, font, cùng `ZA_*.asset`. Lỗi khi: tệp không khớp dòng nào; trạng thái khác "Được dùng" (riêng G2 cho "Chỉ thử nghiệm"); dòng "Cấm phát lại" có tệp ngoài `Restricted/`; ô `AI` trống. Dòng không có tệp nào chỉ cảnh báo.
- Máy không kiểm được: khai "Tự làm" sai sự thật, đọc sai giấy phép, chế độ riêng tư của kho từ xa. Ba điểm này QA rà tay ở lát 7, đối chiếu thư mục ở cột `Bằng chứng`.
- **Bằng chứng:** `Bằng chứng` là cột máy đọc, trỏ tới một thư mục có thật trong `docs/licenses/`. Giấy phép chung cả nguồn dùng `source-<nguồn>/`; giấy phép riêng dùng `<ID>/`. Quy định này thay cho đường dẫn `docs/licenses/<ID>/` ở mục 2.1 bước 2.
- **Hai công cụ, một cổng:** `AssetLedgerAudit` (C#, G2) là **cổng chặn build duy nhất**, vì nó thấy `Assets/` và chạy trong `BuildWindows`; sổ sai định dạng thì nó cũng phải báo lỗi. `tools/check-ledger.py` giữ lại cho artist: chạy vài giây không cần Unity, kiểm định dạng, bằng chứng và độ khớp với kê khai. Build không gọi nó. Hai bên lệch nhau thì theo mục này và sửa bên sai.

**AC-35, màn ghi công:** `CreditsBuilder` (Editor) sinh `UI/Credits.json` từ các dòng "Được dùng" có `Bắt buộc ghi công` = Có, chép nguyên văn cột `Dòng ghi công`, trong `BuildAll` và lại trong `BuildWindows`. Dòng bắt buộc mà ô này trống thì build lỗi. Màn hình cuộn được, tự xuống dòng. `CreditsBuilder` **chỉ đọc sổ**, không đọc trường `attribution` trong `asset-manifest.json` (câu cũ).
- `BuildWindows` chép toàn văn giấy phép: với mỗi dòng "Được dùng" có `Bắt buộc ghi công` = Có, lấy các tệp `LICENSE*` và `OFL*` trong thư mục ở cột `Bằng chứng`, chép vào `Builds/Windows/Licenses/<tên thư mục đó>/`, mỗi thư mục một lần. Dòng MIT hoặc OFL mà không có tệp nào thì build lỗi.

**AC-37, hiển thị không đổi mô phỏng** (`PresentationIsolationTests`):
- Nạp `PerfHorde` thật có Client; từ G7 thêm `Level_M1`. Seed cố định, 6 não kịch bản của test chỉ phụ thuộc số nhịp và trạng thái Sim, đủ 150 zombie. Đặt `SpeedMultiplier = 0`, mỗi khung hình gọi `StepTicks(2)` rồi chờ khung kế, để phần hiển thị thật sự chạy xen giữa; tổng 1.800 nhịp.
- So hai băm: (a) toàn bộ `GameplayEvent` theo thứ tự, mọi trường; (b) `MatchState`, `SurvivorState`, `ZombieState`, `PickupState`, `GateState` mỗi 60 nhịp. Băm **từng trường** theo bit của số thực, không băm vùng nhớ vì có byte đệm. Lệch thì in nhịp và trường đầu tiên khác nhau.
- Chạy cấu hình gốc hai lần trước. Hai lần gốc đã khác nhau thì báo "mô phỏng chưa lặp lại được trên cùng máy" và là lỗi cần sửa riêng, không kết luận về đồ họa. Sau đó so với: `low`, `ultra`; từ lát 5 bật giảm chớp sáng và giảm rung; từ G6 bật/tắt đèn pin; từ G7 giảm máu và độ sáng 0, 100. Không chạy bằng `-nographics`.
- Phạm vi: cùng máy, cùng bản build. Không hứa trùng khớp giữa các máy.

**AC-38:** từ G5, `LevelArtBuilder` ném lỗi nếu còn renderer bật dưới `Level/Collision`, hoặc renderer dùng vật liệu khối xám, thiếu vật liệu, shader lỗi. `BuildWindows` kiểm tương tự với prefab nhân vật, súng, vật phẩm từ G7. Ảnh chụp mỗi vùng A, B1, B2, B3, C, D, E, F một góc `-gz-view` tên `area-<vùng>`; ảnh G4 dùng `area-B3` và `area-C`.

Các chỉ số CB ở 04 mục 11.2 tính từ log; chỉ CB-13 và CB-14 là lỗi khi lệch. Kết quả XML đọc lại để đếm số test đã chạy; 0 test chạy được tính là hỏng.

## 7. Kế hoạch build
Chỉ một tiến trình Unity mở dự án tại một thời điểm, nên **các lát chạy tuần tự**. Việc ngoài Unity (Blender, chọn asset, soạn shader) làm song song được.
Thứ tự: **1 → 2 → 3 → G1 → G2 → 4 → 5 → G3 → G4 → G5 → G6 → G7 → 7 → 8.** Mỗi lát kết thúc khi compile sạch và toàn bộ test cũ còn xanh.

| Lát | Ghế | Nội dung và tệp sở hữu | Xong khi |
|---|---|---|---|
| 1. Lõi | `senior-game-engineer` | asmdef, toàn bộ kiểu ở mục 3, `Scripts/Sim/{Core,Config,Survivors,Combat,Match}` gồm trạng thái cổng và cứu hộ, `Tests/EditMode` | Test AC-04, 05, 06, 08, 09, 21–23, 34 và phần EditMode của 31 xanh |
| 2. Bầy và đo tải | `senior-game-engineer` | **Đầu tiên, trước khi tạo asset `CFG_*`:** đổi `*Config`, `MatchConfig`, `LevelData`, `*ConfigAsset` sang chỉ đọc (mục 3.5), thêm test. Sau đó: `Sim/Zombies` (cài `IZombieHordeCombat`), `Scripts/Host`, `Editor/*` (gồm bản tối giản của `ArtBuilder`, `LightingBuilder`), `ZombieRenderer` tối giản, `PerfHorde`, `Client/Automation`, `tools/run-build.cmd` | AC-15, 33 và TTK xanh; có exe; **có số đo 150 zombie**. Dưới 60 fps thì xử lý theo mục 5 trước khi sang lát 3 |
| 3. Người chơi, màn, cổng | `senior-game-engineer` | `Client/{Input,Camera,Views,Vfx}` với phản hồi bắn ở 04 mục 8 (làm và thử ở sân C trước), bổ sung `InputSystem_Actions.inputactions` (Aim, Reload, Shove, UseMedkit, chọn vũ khí, Pause), `LevelBuilder`, `GateWorld` và NavMesh area | Đi hết màn qua hai cổng và bắn được trên exe; AC-31 xanh |
| 4. Bot và nhịp độ | `senior-game-engineer` | `Sim/Bots` (bám, bắn, cứu trước; rồi vật phẩm, bot dẫn đường mở cổng), `Sim/Director`, `HoldoutSchedule`, `MatchLogger`, tự chơi trọn trận; hai việc của lát 4 ở mục 4.1 | AC-07, 10 đến 14, 16 đến 20, 32 đạt; tự chơi 3 seed có kết quả |
| 5. Giao diện | `senior-game-engineer` | Theo `04-ui-spec.md`, các mục [L5]: `Client/UI`, `Client/Settings`, `UI/*` (gồm font), `Client/Audio`, menu, tạm dừng, kết quả, cài đặt, xem đồng đội; hai công tắc trợ năng; các việc của lát 5 ở mục 4.1 | Menu → trận → kết quả → chơi lại; đủ mục HUD; test ở mục 4.1 xanh |
| G1. Nền dựng hình | `senior-game-graphics` | `Assets/Settings/*`, `Art/Volumes`, `Client/Graphics`, `Editor/Art/RenderSetupBuilder.cs`, nhận `LightingBuilder`; thêm hai tham số, `PerfViewPoint`, trường JSON mới vào `Client/Automation`; `tools/perf-gate.py`, `PresentationIsolationTests` | Theo 07 mục 7; AC-37 xanh với các mức đồ họa; `horde-close` có số đo |
| G2. Chứng minh zombie | `senior-game-graphics` | Nhận `ZombieRenderer`, chuyển vào `Client/Views/Zombies`; `Art/Shaders/Zombie`, `ZombieAnimBaker`, `AssetLedger`, `AssetLedgerAudit` | Theo 07; kiểm sổ (AC-36) xanh; dùng thân Rocketbox làm mẫu; **cổng quyết định**: hỏng thì lùi, khối hộp vẫn dùng được đến khi thay |
| G3. Zombie hoàn chỉnh | `senior-game-graphics` | + `Art/Characters/Zombies`, `PF_ZombieRagdoll`, layer `Ragdoll` | Theo 07; kiểm đầu ở mục 3.10 xanh; không còn asset "Chỉ thử nghiệm" |
| G4. Góc cảnh mẫu | `senior-game-graphics` | `LevelArtBuilder`, `BakeLighting`, `Art/{Environment,Textures}` | Theo 07; delivery lead duyệt ảnh thay người dùng rồi sang G5 (người dùng yêu cầu ngày 2026-12-25: không hỏi lại việc không liên quan bảo mật; ảnh vẫn gửi họ xem, phản hồi thì sửa ở lát sau) |
| G5. Cả màn | `senior-game-graphics` | như G4 | Theo 07; AC-31 và test NavMesh vẫn xanh; `market-wide` đạt; kiểm khối xám của AC-38 xanh |
| G6. Súng, đồng đội, VFX | `senior-game-graphics` | Nhận `Client/Vfx`, `ArtBuilder`, phần `Visual` của prefab; `Art/{Weapons,Vfx,Characters/Survivors}` | Theo 07; `holdout` đạt; AC-37 xanh khi bật/tắt đèn pin |
| G7. Chỉnh và khóa | `senior-game-graphics`; engineer làm mục cài đặt đồ họa, giảm máu, độ sáng và màn ghi công trong `Client/UI` theo `04-ui-spec.md`, các mục [G7]; graphics tạo `BrightnessVolume` (mục 4.1) | tất cả ở trên | AC-29 đạt ở cả ba góc, mức Cao; AC-35 đến 38 đạt; toàn bộ test xanh |
| 7. Kiểm thử | `senior-game-qa` | `Tests/PlayMode` bổ sung, `05-test-report.md` | Kết luận từng AC kèm bằng chứng |
| 8. Sửa lỗi | ghế sở hữu tệp | theo báo cáo QA | QA chạy lại phần hỏng và hồi quy |

Quay lui: M1 không có dữ liệu người dùng cần chuyển đổi. Người dùng nên cho commit sau mỗi lát, vì repo hiện chưa có commit nào.

## 8. Điểm gắn mạng ở M2 và rủi ro
| M1 | M2 (nếu chọn Netcode for GameObjects 2.x) |
|---|---|
| `HumanBrain` cấp lệnh tại chỗ | Máy khách gửi `SurvivorCommand` (không tin cậy, kèm vài lệnh trước); chủ phòng có `RemoteBrain : ISurvivorBrain` đọc hàng đợi |
| `MatchRunner.SetBrain` | Vào giữa trận: Bot → Remote; mất kết nối: Remote → Bot |
| `SurvivorState` | 6 `NetworkObject`; máy khách dự đoán di chuyển của chính mình, nội suy người khác |
| `ZombieState[]` | Một `NetworkBehaviour` gửi ảnh chụp theo lô 10–20 Hz: slot, generation, mode, vị trí và góc nén |
| `GameplayEvent` | Gom theo nhịp, gửi một RPC; loại quan trọng gửi tin cậy |
| `MatchState`, `PickupState`, `GateState` | `NetworkVariable` hoặc trạng thái đầy đủ khi vào phòng |
| `IMatchView` | Thêm `ReplicatedMatchView` ở máy khách; HUD, VFX, âm thanh giữ nguyên |
| `Paused` | Tắt khi có từ 2 người |

Chưa làm ở M1: dự đoán, bù trễ khi bắn, tuần tự hóa. Không thêm lớp trừu tượng cho chúng.

| Rủi ro | Mức | Giảm thiểu | Chủ |
|---|---|---|---|
| Zombie tự di chuyển kẹt góc hoặc rung khi đông | Cao | Chống kẹt ở mục 5, test hẻm hẹp ở lát 2. Vẫn hỏng thì đổi cài đặt sau `IZombieHorde` sang `NavMeshAgent`; hợp đồng giữ nguyên | engineer |
| Không đạt 60 fps | Cao | Đo ở lát 2, G2 và cuối mỗi lát G; danh sách cắt ở mục 5; mức Vừa là phương án lùi | engineer, graphics |
| Điều phối thiếu điểm sinh hợp lệ vì cả 6 người nhìn nhiều hướng | Trung bình | 76 điểm sinh trong ngách và nhà theo 04; theo dõi CB-12 | engineer, designer |
| Cảm giác bắn trễ | Trung bình | Nhịp 60 Hz, góc nhìn theo khung hình; người dùng chơi thử sau lát 3 | engineer |
| Cổng mở lệch giữa NavMesh, collider và hình | Trung bình | Một đường ghi duy nhất là `IGateWorld.Apply`; test hai phía cổng | engineer |
| Client lách qua ranh giới chủ phòng | Trung bình | `internal`, test ranh giới; QA rà mã | QA |
| Đầu zombie trên hình lệch vùng bắn | Cao | Kiểm tự động khi nướng (mục 3.10); phương án hai cần tech lead duyệt | graphics |
| Motion vector instanced không chạy với STP | Cao | Thử đầu tiên ở G2; lùi theo 07 mục 9 | graphics |
| Asset sai giấy phép hoặc không đồng nhất | Cao | Sổ giấy phép bắt buộc; delivery lead duyệt ảnh ở G4, người dùng xem và phản hồi sau | artist |
| Ổ D đầy (còn khoảng 31 GB) | Trung bình | Trần ở 07 mục 5.4 | graphics, artist |

## 9. Thay đổi đã chấp nhận khi thi công (2026-12-26)
Khi mục này khác các mục trên thì mục này đúng.

| Chỗ | Đã làm khác | Lý do |
|---|---|---|
| 3.1–3.7 | `ISpawnResolver` có `Survey/Reset/TryChooseGroups/TryResolve(group)/CenterOf` và `SpawnGroups`; thêm `DirectorInput.HoldoutSeconds`, `IZombieHorde.UndisturbedCount` | Chọn nhóm điểm sinh theo tầm nhìn cả đội |
| 3.6 | `HordeWarning`, `HordeStarted` mang thêm `Amount` (số con) và `Param2` (`SpawnKind`); `SpawnDeferred.Value` là thời gian chờ lâu nhất; `ActorId` = −1 khi không có người gây ra | HUD và nhật ký cần |
| 04 mục 6 | Bot lùi khi zombie áp sát (1,8 m trong 0,6 s, nghỉ 2 s); bot không bấm công tắc cổng khi còn pha Khởi động | Không có thì bot thua mọi trận thử |
| D5, 07 mục 3.5 | Clip zombie chuyển xương bằng góc xoay tương đối so với tư thế nghỉ, không qua Humanoid | Giữ đúng tư thế của xác sống trong clip gốc |
| 07 mục 4.3 | Vết đạn và máu dùng shader `GZ_ImpactDecal` đọc depth, vẽ theo lô, không dùng `DecalProjector` | Một lệnh vẽ cho mỗi loại, không thêm Renderer Feature |
| 07 mục 9 | Chỉ dùng Direct3D 12 | Mọi số đo ở DX12; nửa số biến thể shader phải biên dịch. Máy không có DX12 không chạy được |
| 4 | `BuildAll` luôn dựng lại phần gameplay và giữ môi trường đã nướng khi đầu vào ánh sáng không đổi (`EnvBake`); `PlayerBuilder` từ chối ánh sáng cũ và tệp thiếu dòng trong sổ giấy phép | Sửa nhân vật, HUD, luật chơi không phải nướng lại |
| 4 | `tools\full-build.cmd`: từ mã nguồn tới exe trong hai lần mở Editor | Mỗi lần mở tốn vài phút đọc ổ đĩa |
| 4.1 | Giao diện dựng bằng C# và USS, không UXML; không dùng AudioMixer mà dùng `AudioMix` và `MasterLimiter` | Ít tệp nhị phân, kiểm bằng test được |
| Asset | Mặt 6 nhân vật sống sót được che (khẩu trang, khăn rằn, nón, mũ) | Chưa xác nhận quyền dùng khuôn mặt của bộ mẫu |
