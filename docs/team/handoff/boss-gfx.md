BOSS GFX SẴN SÀNG GỘP
Ghế H (d1), nguồn `.tmp/ws/run/Assets/GameZombie/`. csc `Editor`, `TestsEdit`, `TestsPlay` 0 lỗi.
**Đã chạy trong Unity (run7, bản chép rogue-gfx, 00:32):** nướng clip và 3 bộ đồ mỗi thân, `SpecialZombieViewTests` 16/16, trùm một mình 12 lệnh vẽ, 150 zombie + 8 đặc biệt 99 lệnh vẽ, 0 byte. GPU ms chưa đo (Editor không trả số).
**Thêm sau run7, chưa chạy Unity (đang xếp hàng run8):**
- `Client/Graphics/{Flashlight,LampLimit}.cs`, `Tests/EditMode/LampLimitTests.cs`: đèn pin không đốt cột mảnh không collider.
- `Art/Shaders/Weapons/GZ_HandheldLit.shader`, `Editor/Art/{WeaponArtBuilder,EnvShaderVariants}.cs`: tay và súng không cháy; phải chạy lại `WeaponArtBuilder`.
- `Client/Views/Boss/{BossCart,BossLayout,StageLights,GuardLamp}.cs`, `ZombieAnimator.cs`, `ContactShadows.cs`, `GZ_ZombieLit.shader`, `GZ_ZombieSkinning.hlsl`, `GZ_StageCircle.shader`, `ZombieSpecialBuilder.cs`: xe loa là nguồn sáng ở pha 2-3, viền ấm cho trùm, vòng Powered là vũng sáng có chùm, vệt chân đậm hơn. Phải chạy lại `ZombieArtBuilder.Build`.
- `Editor/Art/{KeyArt,KeyArtStages}.cs`: năm ảnh nền màn tải. Chạy sau khi nướng các `Stage_*`: `-executeMethod GameZombie.Editor.KeyArt.BuildStages`, thêm `-shots P03_BenXe` nếu chỉ cần một ảnh. Muốn tự chạy trong bản dựng: thêm `KeyArt.BuildStages();` vào đầu khối `try` của `ProjectBuilder.RenderBackdrops` (tự bỏ qua ảnh còn mới).

## Gộp
Mới (đủ `.meta` GUID cố định, đã soát không trùng):
- `Scripts/Client/Views/Boss/{BossLayout,BossArt,BossCart,BossGround,StageLights,GuardLamp,BossStage}.cs`, `Scripts/Client/Vfx/BossVfx.cs`, `Scripts/Editor/Art/ZombieOutfitImporter.cs`
- `Art/Shaders/Zombie/{GZ_BossFan,GZ_StageCircle}.shader`
- `Art/Characters/Zombies/{Special_Showman,Special_Guard}/**`, `Art/Animations/Zombies/A_Special_{Showman_*,Guard_*}.fbx` (42 MB)

Sửa: `Client/Views/ContactShadows.cs`, `Client/Views/Zombies/{ZombieAnimationAsset,ZombieAnimator,ZombieRenderer}.cs`, `Client/Views/Specials/SpecialZombieArt.cs`, `Client/Vfx/{CombatVfx,SpecialVfx}.cs`, `Editor/Art/{ZombieAnimBaker,ZombieArtBuilder,ZombieSpecialBuilder,ZombieAssetImport}.cs`, `Art/Shaders/Zombie/{GZ_ZombieLit.shader,GZ_ZombieSkinning.hlsl}`, `Tests/EditMode/SpecialZombieViewTests.cs`. Gốc trước khi sửa: `.tmp/g8-boss/base-scripts`, `base-tests`.
- `CombatVfx`: chỉ thêm `default: OnBossEvent(e)`. `SpecialVfx`: `CreateBossPools`, `DrawBossEffects`, Bầu Sô không chảy máu.

Cần `Scripts/Sim/Boss`, `Sim/Config/BossConfig.cs`; test cần `Tests/EditMode/Net/NetFixture.cs` (`StagedView`). Gộp cùng lượt.

Hoạ sĩ sửa mô hình/clip hoặc giao bộ đồ sau khi gộp: `python -I .tmp/g8-boss/apply.py D:/DuAn/DUAN-AI/Game-Zombie/Assets/GameZombie` (chạy lại được nhiều lần, giữ GUID).

## Sau khi gộp
`BuildAll` như cũ. `ZombieArtBuilder.Build` tự nướng lại hoạt ảnh vì số clip đổi, sinh `M_Special_Showman(_Cart)`, `M_Special_Guard`, `M_Boss{Cable,Beam,Fan}`, `M_StageCircle`, 12 lưới xe trong `SpecialZombies.asset`, và `TA_<Thân>.outfits`. Không nướng sáng lại. Chạy `SpecialZombieViewTests` trước.

## Cái gì hiện khi nào
Mọi thứ trừ hiệu ứng một lần đọc từ `view.Boss.State` nên vào giữa trận vẫn đúng.
- Xe là một lưới, một ô xương thêm sau xác: vỡ C, B, A theo `Stage`; bánh quay theo quãng đường; ở lại khi trùm chết, đèn tắt.
- Quạt 90°/8 m trong `WaveWindup`, sóng quét và bụi khi `BossWave`. Giật màn hình đã có sẵn từ `SurvivorDamaged` trong `FirstPersonCamera`; không thêm gì.
- Vòng: mỗi trạng thái một hình riêng, một lệnh vẽ. Đèn thật: 1 cho mỗi vòng, chỉ vòng `Powered` gần nhất đổ bóng. Chưa điều khiển vật liệu `Glass` của d2 (dùng chung `M_Env_BossRing`); nếu hình cho thấy cần thì thêm sau.
- Pha 2: tìm đèn tên `Flood` và lưới `Light Cone` cạnh chúng để tắt. **Đổi tên là mất hiệu ứng, có `LogError`.** Volume chỉ dùng `colorFilter`; phơi sáng vẫn của `BrightnessVolume`.
- Ông Gác: nón sáng cho mọi người, 1 đèn thật cho người gần nhất trong 28 m; `Alerted` đổi sang thân ngậm còi.

Ước lượng lệnh vẽ (chưa đo): thân 4, xe 4, vòng 1, quạt 1-2, nón sáng 1, dây 1, tia điện 1 = 13-14 trên hạn 15. `TheLastStandStaysInItsBudgetAndAllocatesNothing` chốt con số này và 0 byte.

## Bộ đồ zombie thường
Đặt `T_<Thân>_BC_B.png`, `_C.png`… cạnh `T_<Thân>_BC.png` (cùng cỡ, liền chữ, không bỏ chữ nào) rồi chạy `ZombieArtBuilder.Build`; số bộ để ngỏ. Hiện chưa có tệp nào, mỗi thân 1 bộ và nhìn như cũ. Hai ô liền nhau không bao giờ cùng bộ khi cùng thân; hai con đứng cạnh nhau do đi lại vẫn có thể trùng. Không thêm lệnh vẽ theo thiết kế; VRAM thêm ước khoảng 43 MB cho 2 bộ mỗi thân (log in số thật). `TA_*.outfits` chỉ chứa tên tệp, điểm ảnh nằm trong Library.

## Sổ giấy phép
Câu chữ đầy đủ ở `boss-models.md`, mục cuối. TPA-083 thêm đích: `Art/Characters/Zombies/Special_Showman/**`, `Special_Guard/**`, `Art/Animations/Zombies/A_Special_*`. Chưa sửa sổ.

## Còn phải xem bằng hình
Vòng và quạt khi ảnh xám và trong tối; độ sáng đèn sân khấu; xe khớp tay cầm; pha 2 còn đọc được zombie; nhận ra Bầu Sô/Ông Gác ở 25 m (HT-01); đám đông với bộ đồ mới.
