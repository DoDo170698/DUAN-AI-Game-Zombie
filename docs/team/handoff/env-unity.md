# G4 + G5: màn chơi trong Unity (ghế graphics)
Bản sao: `.tmp/ws/env`. Gốc gộp lần sau: `.tmp/ws/base-env2`. Cập nhật 2026-12-26 18:45.

## Đã xong
- Nhập kit (105 prefab, 50 vật liệu), dựng hình cả màn và sân PerfHorde, đèn, GI nướng (lightmap + APV + phản xạ). G4 đã duyệt.
- Test trong bản sao: EditMode 125/125, PlayMode 7/7 (13:01–13:05, trước các sửa dưới đây).
- Bộ lọc biến thể `EnvShaderVariants.cs`; sổ giấy phép: 0 tệp thiếu dòng (soi bằng script, 257 tệp).
- Lead đã gộp nhánh vào dự án chính lúc khoảng 14:15.
## Đã viết, đã biên dịch và dựng cảnh trong bản sao (15:00), CHƯA nướng lại
- `EnvBake`: đầu vào chỉ còn mã ánh sáng/hình môi trường + `EnvKit.json` + vị trí hộp va chạm. Sửa nhân vật, HUD, `SceneKit`, `PrefabBuilder`, luật chơi không phải nướng lại. `BuildAll` luôn dựng lại phần gameplay, giữ gốc `Environment`, `Moon` và dữ liệu probe. Hộp va chạm đổi chỗ thì tự dựng lại cả hình và báo cần nướng.
- `EnvBakeSettings.cs` (chất lượng nướng), `EnvLevelObjects.cs` (cánh cổng, dấu tương tác, vòng cứu hộ; không thuộc đầu vào).
- Nền: bỏ mảng loang lớn, sàn chợ chia ô 2 m, vũng nước là lưới riêng đặt dưới đèn. Cửa sổ nhà sáng đèn ngẫu nhiên. Sương 0,0158. Tương phản +12.
- F: ô che + bóng đèn ở trạm radio, đèn hổ phách trên rào, vạch sơn, đèn pha; cổng 1 và 2 có đèn ở cả hai mặt.
## Vòng cuối (15:50, đã biên dịch bằng csc, đang chờ suất Unity để nướng)
- `LevelFurniture.cs` (mới): 21 món mới bày vào A1–A3, D, F và vài xe/đống rác ở A, C, D2. **Món nặng có hộp va chạm** (`Prop ...`, sát tường, không đi lên được) nên NavMesh đổi nhẹ ở mép; `LevelBuilder.Validate` vẫn kiểm mọi tuyến. `LevelBuilder.cs` chỉ thêm 1 dòng `LevelFurniture.Build(collision)`.
- Ti vi, bàn thờ, đèn chân ba có đèn nướng riêng. Máu khô (`T_Env_DecalBlood`), vết bánh xe, vạch đỗ, giấy lá dồn mép sân F.
- Nhà xa: `PlasterCement`/`PlasterMossy` san phẳng mảng loang; lưng và đầu hồi nhà có cửa sổ (20% sáng đèn), một phần mái lợp tôn.
- `KeyArt.cs`: để ở `.tmp/handoff/code/KeyArt.cs` vì cần `ZombieRig` và `SurvivorBody` mà bản sao env không có. Đã biên dịch cùng mã của `ws/chars`: 0 lỗi; CHƯA chạy ra ảnh. Chép vào `Scripts/Editor/Art/` sau khi gộp ghế nhân vật. Sổ đã có dòng `UI/Backdrops/*.png`.
## 8 cải tiến tả thực, theo tác động (chi phí GPU là ước tính ở High, chưa đo)
| # | Việc | Chi phí | Cách làm | Trạng thái |
|---|---|---|---|---|
| 1 | Phản xạ mặt ướt | <0,2 ms | Vũng nước riêng dưới đèn + reflection probe 256/512. URP 17.6 không có SSR; tự viết SSR 1–2 ms, không khuyên | Đã viết |
| 2 | Vệt sáng đèn trong sương | 0,2–0,4 ms | Nón sáng additive ở mỗi đèn + sương theo khoảng cách. Sương thể tích thật 1,5–3 ms, chỉ hợp Ultra | Đã viết |
| 3 | Tiền cảnh kể chuyện | 0,3–0,5 ms | `LevelFurniture`: xe đổ, chướng ngại, hành lý, máu, rác | Đã viết |
| 4 | Lấp trời trống ở hẻm | 0,1–0,2 ms | Dây điện đã có; thêm mái bạt/tôn vươn ngang và dây phơi giữa hai ban công | Chưa |
| 5 | Đèn chập chờn, bạt và dây lay gió | <0,1 ms | Đèn Mixed đổi cường độ; bạt lay bằng vertex shader nhỏ | Chưa |
| 6 | Mưa bụi, giọt rơi từ mái | 0,3–0,6 ms | Hạt GPU quanh camera, chỉ ngoài trời | Chưa |
| 7 | Vật liệu gần mặt | 0,2 ms | Decal nứt, áp phích, gỉ quanh khung cửa; DBuffer có kênh normal thêm khoảng 0,3 ms | Một phần |
| 8 | Chỉnh màu theo vùng | <0,05 ms | Volume cục bộ: nhà D lạnh, chợ ấm, bến xe xanh | Chưa |
## Chạy lại
1. `python -I tools/blender/env_unity_export.py .tmp/ws/env` (chép kit và `EnvKit.json`)
2. `tools\unity-batch.cmd content -quit -executeMethod GameZombie.Editor.ProjectBuilder.BuildAll`
3. `tools\bake-lighting.cmd` (3 lần mở Editor; cache sáng nằm trong `.cache\gi`)
4. Ảnh: `bash .tmp/env-work/run.sh <log> EnvShots.RebuildAndCapture <thư mục trong .tmp/shots> 1`
## Tệp dùng chung đã sửa
- `ProjectBuilder.cs`: `EnvKit.Build()` sau `ArtBuilder.Build()`; `BakeLighting()`; bỏ hai điều kiện `IsCurrent`.
- `PlayerBuilder.cs`: `EnvBake.RequireCurrent(scenes)`. `PerfSceneBuilder.cs`, `LevelBuilder.cs`: `EnvBake.Open(...)` thay `NewScene` + `LightingBuilder.Apply`; `EnvLevelArt.DressSquare(...)`. `Art/PerfViewScenes.cs`: 3 view `beauty-*`.
- Không gộp: `Assets/Resources/PerformanceTestRun*.json`, `preloadedAssets` trong `ProjectSettings.asset` (do trình chạy test sinh).
## Quyết định
- Tường tầng trệt chỉ có 1 LOD vì dùng lightmap (đổi LOD làm nháy). Tầng trên và đồ vật có LODGroup + APV.
- Đồ trang trí không có collider, chỉ đặt sát tường. Hình ở phía ngoài vật cản lệch tối đa 4–12 cm.
## Sự cố ổ C
Lần nướng đầu ghi 912 tệp (~282 MB) vào `%USERPROFILE%\AppData\LocalLow\Unity\Caches\GiCache`. Tôi chưa xoá. Đã chặn: nướng báo lỗi nếu cache ở ngoài dự án. EditorPrefs đã trả về cũ.
Lệnh dọn (người dùng tự chạy): `Remove-Item "$env:USERPROFILE\AppData\LocalLow\Unity\Caches\GiCache\*" -Recurse -Force`

## Vòng cuối (18:45), đã nướng
- Nướng xong 17:53, mã băm `77c8d16d…`: Level_M1 3 lightmap 920 s, PerfHorde 2 lightmap 87 s. `BuildAll` lần hai giữ nguyên ánh sáng ("Kept the baked environment" ở cả hai cảnh). Dự án chính đã có đúng bản này (so `Level_M1_Lighting.json`).
- Test trong bản sao: EditMode 125/125 lúc 17:38, trước lần nướng cuối và trước lần sửa màu vũng nước. PlayMode KHÔNG chạy vòng này theo ý lead.
- Tệp mới: `Scripts/Editor/LevelFurniture.cs`, `Scripts/Editor/Art/KeyArt.cs`, `T_Env_{Litter,TyreMark}_{BC,N,MOS}.png`, `M_Env_{Litter,PuddleFloor,WireBlack,LampShut,LampOpen}.mat`.
- Tệp sửa: `LightingBuilder.cs`, `EnvAssetImport.cs`, `EnvBake.cs`, `EnvKit.cs`, `EnvLevel{Art,Lamps,Objects,Props}.cs`, `EnvMaterials.cs`, `EnvShots.cs`, `EnvKit.json`, `MS_Env_Gate_Leaf_{4m,5m}.fbx`, texture Asphalt/Concrete/Puddle/Signs; `LevelBuilder.cs` chỉ thêm `LevelFurniture.Build(collision)` trong `BuildObstacles`.
- Dữ liệu nướng: `Scenes/Level_M1.unity`, `Scenes/Level_M1/`, `Level_M1_Lighting.json`, `Level_M1_Probes*`, `Level_M1_NavMesh.asset`, `Art/Environment/Generated/*_Meshes.asset`, và bộ tương ứng của PerfHorde. Phải lấy trọn bộ từ một phía.
- Không gộp: `VP_Global.asset`, `Assets/Resources/PerformanceTestRun*.json`, `preloadedAssets` trong `ProjectSettings.asset`, 16 tệp zombie cũ mà dự án chính đã xóa.
- Gộp thử (`ws-merge.py env --base .tmp/ws/base-env2 --dry-run`, 18:26): 138 mới, 28 chép đè, 1 gộp sạch (`LevelBuilder.cs`), 4 xung đột đều là tệp nướng (`*_Lighting.json`, `*_Probes.asset`), 42 tệp nhị phân chọn tay, 0 trùng GUID.
- `KeyArt.cs`: `IsStale()`, `Build()`; biên dịch cùng mã dự án chính 0 lỗi, CHƯA chạy ra ảnh. Cần Level_M1 đã nướng, rồi gọi TRƯỚC `MenuSceneBuilder` (tệp nền chỉ được gán nếu đã có). Bản sao env không còn biên dịch được vì thiếu mã nhân vật.
- Tùy chọn: `T_Env_Puddle_{BC,MOS}.png` trong bản sao mới hơn bản đã duyệt (nước phản chiếu rõ hơn, sửa 18:20). Không thuộc đầu vào nướng. Ảnh market-wide, holdout, radio-post, area-B2, area-C, area-E trong `env-g5b` là bản mới này.
- Còn lại: soi tia 28 biển, 26 đọc được trọn; "CHỢ BẾN SƯƠNG" phía hẻm B3 bị khung cửa sổ tầng trên che khoảng 30%, một biển dọc ở E bị biển bên cạnh che 11%. Sửa hai chỗ này phải nướng lại.
- `EnvLevelObjects.Verify` nhận `M_Pickup_*`, vẫn còn ngoại lệ `Medkit*`/`AmmoBox*`; bỏ được trong dự án chính (hàm này không thuộc đầu vào nướng).

ENV SẴN SÀNG GỘP
MÀN CHƠI VÒNG CUỐI SẴN SÀNG GỘP
