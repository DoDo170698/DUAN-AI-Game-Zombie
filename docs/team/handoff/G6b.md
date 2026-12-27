# G6b: đồng đội là người thật (bản sao `.tmp/ws/chars`)

## Trạng thái
- 15:0x: mã đồng đội, đèn pin, giảm máu đã viết; biên dịch sạch bằng csc của Unity ngoài Editor (chưa mở Unity, chờ "chars: SẴN SÀNG").

## Cách làm
- `SM_Survivor.asset`: 11 clip Quaternius lưu dạng góc xoay khớp so với tư thế T, dùng chung cho mọi thân.
- `SurvivorAnimator` tính tư thế từ `SurvivorState` (chỉ đọc); `SurvivorBody` đặt xương, bàn chân, súng; `SurvivorView` tạo thân lúc Awake.
- Ba súng của thân dùng lại `ViewModelRig` (IK, băng đạn, khóa nòng) với lưới LOD1.
- Thân theo id: 0 Worker, 1 Nurse, 2 Doctor, 3 Guard, 4 Vendor, 5 Mechanic. Người chưa có tệp được người có tệp thế chỗ;
  thêm thư mục vào `Art/Characters/Survivors/` rồi chạy `ProjectBuilder.BuildAll` là đủ.

- Đèn pin: `MatchSession` tự tạo `Flashlight` nên không đổi cảnh; không dùng cookie nên không cần sửa `EnvShaderVariants`. Đèn mình đổ bóng, tối đa 3 đèn đồng đội trong 12 m không bóng.
- Giảm máu: `CombatVfx.ReduceGore` chuyển tiếp sang `ZombieRenderer.BloodScale`.

## Tệp dùng chung đã sửa
- `Editor/PrefabBuilder.cs` (chỉ `BuildSurvivor`; đổi mã băm nên phải nướng lại ánh sáng), `Editor/ArtBuilder.cs` (bỏ `M_Survivor`)
- `Editor/Art/{WeaponArtBuilder,ZombieRig,ZombieAnimBaker,ZombieAssetImport}.cs`; mới: `HandPoser`, `SurvivorArtBuilder`, `SurvivorMotionBaker`, `SurvivorPreview`
- `Client/Views/{ViewModelRig,WeaponViewModel,SurvivorView}.cs`, `Client/Vfx/CombatVfx.cs`; mới: `Client/Views/Survivors/*`
- `Client/Automation/{MatchSession,PerfHordeSession}.cs`, `Client/Views/Zombies/{ZombieAnimator,ZombieRenderer}.cs` (`BloodScale`), `Tests/PlayMode/PresentationIsolationTests.cs`; mới: `Client/Graphics/Flashlight.cs`, `Tests/EditMode/TeammateBodyTests.cs`
- Không sửa `SceneKit`, `Sim`, `Host`.

## Kết quả kiểm G6b (bản sao, đủ mã đã gộp lúc 16:28)
- EditMode 281/281 đạt. PlayMode 24/24 đạt. AC-37: 6 mức/tùy chọn ở PerfHorde cùng hash `c4c8fb754eb98333`, 7 thiết lập ở Level_M1 (có đèn pin, giảm máu) cùng hash `874af82376e45876`.
- Không phải gộp bù tệp nào: `Flashlight.cs` (giảm cháy sáng sát tường) và `CombatVfx.cs` (không lỗi khi không có camera chính) trong dự án chính đã trùng bản sao.
- Sổ: dự án chính CHƯA có `Assets/GameZombie/Art/Characters/Survivors/SM_Survivor.asset` ở dòng TPA-146; chép dòng đó từ `.tmp/ws/chars/THIRD_PARTY_ASSETS.md`.
- Còn mở: ragdoll (07 §3.9) chưa làm; vùng trúng đầu của Sim chưa theo đầu người thấp (Vendor); đo khung hình cần bản exe của dự án chính.
G6b SẴN SÀNG GỘP
