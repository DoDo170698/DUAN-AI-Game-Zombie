# BOSS LEVEL SẴN SÀNG GỘP
Ghế d2, nguồn `.tmp/ws/run/Assets/GameZombie/`. Biên dịch csc `Editor` sạch. **Chưa chạy trong Unity** (chưa thấy hình trong màn, `LevelRogueTests` chưa chạy).

**Tệp**: `Scripts/Editor/{LevelRogueBuilder,LevelRogueCheck}.cs`, `Scripts/Editor/Art/LevelRogueShots.cs`, `Scripts/Client/Views/Level/LevelLayoutView.cs`, `Tests/EditMode/Level/LevelRogueTests.cs`, `Art/Environment/Rogue/{MS_Env_BossRing_Frame,Glass,Lever}.fbx`, `T_Env_BossRing_{BC,N,MOS}.png` (có `.meta`); `tools/blender/{_props,boss_ring,boss_textures}.py`; 2 dòng sổ (`check-ledger` 0 lỗi). Không đụng tệp nào trong danh sách băm: **không phải nướng lại**.

**Neo cho d1**, dưới `Rogue/Arena/Ring 1..3` (trục z của vòng chỉ ra công tắc; `Arena` tắt sẵn trong scene, `LevelLayoutView` bật khi `Roguelite.enabled && Boss.enabled`):
- `Floor`: tâm sàn cho decal bán kính 5 m. `Above`: cao 2,8 m, chỗ đặt đèn.
- `Glass`: bóng đèn và đèn báo công tắc; đổi vật liệu hoặc độ phát sáng ở đây để ra bốn trạng thái. Không đổ bóng.
- `Lever`: chốt xoay, góc X 0 = đóng điện, 115 = ngắt.
- `Switch`: hộp va chạm World 0,5×1,6×0,4 m + `NavMeshObstacle`.
Mỗi vòng 3 lệnh vẽ, một vật liệu chung `M_Env_BossRing`.

**Dữ liệu**: `Circles` tâm (22,126), (36,126), (50,141), công tắc (19,131.8), (42.4,125), (51.5,147.3), cách tâm 6,5 m; `BossSpawn` (55.2,125); `GuardPaths` A(20.2,79) B(34.7,78.6) C(34.7,92.4).

**Bộ kiểm** `LevelRogueCheck.Arena`: vòng cách nhau ≥ 14 m, trong 5 m không có vật cản, đứng được ở công tắc, có đường NavMesh từ vùng cứu hộ tới vòng, công tắc, chỗ trùm ra và ba điểm tuần, với từng nhóm vật cản. Lỗi in `Rogue problem …`.
