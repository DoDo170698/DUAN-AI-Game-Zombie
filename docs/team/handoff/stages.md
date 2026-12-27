# STAGES (đã nướng xong 7 cảnh, đã gộp vào dự án chính)
Nguồn: `.tmp/ws/run/Assets/GameZombie/Scripts/`. Bản đồ mặt bằng: `.tmp/env-work/stages/map/all.png` (M1, P01P02, P02P01, P03; đi được hết, không vùng cụt, kiểm bằng lưới 0,125 m ngoài Unity).

## Gộp trùm trước, không kéo theo nướng lại
**Không** mang các tệp này (mới hoặc đổi, đều ảnh hưởng băm ánh sáng của `Level_M1`/`PerfHorde`, hoặc phụ thuộc vào chúng):
- Băm: `Editor/LevelFurniture.cs`, `Editor/Art/{EnvLevelArt,EnvLevelProps,EnvLevelLamps,EnvBakeSettings,EnvBake,EnvKit}.cs`, `Art/Environment/{EnvKit_K01.json,K01/*}`, `Art/Textures/Surfaces/T_Env_K01_*`, `Editor/Art/Pieces/*`.
- Phụ thuộc: `Editor/{LevelBuilder,StageBuilder,ProjectBuilder}.cs`, `Editor/Art/EnvLevelObjects.cs`, `Client/Views/Level/StageDoorsView.cs`.

Mang được, đứng riêng (chỉ thuộc phần trùm): `Editor/LevelRogueBuilder.cs` cùng `Editor/LevelRogueParts.cs` (luôn đi đôi), `Editor/LevelRogueCheck.cs` (có hàm `Stage` dùng `LevelDefinition.OutOfFirst`, nên cần `Host/LevelDefinition.cs` mới của ghế C), `Editor/Art/LevelRogueShots.cs`, `Client/Views/Level/LevelLayoutView.cs`, `Tests/EditMode/Level/*` trừ `StageTests.cs`, `Art/Environment/Rogue/*`.
Bản cũ của mọi tệp bị đổi: `.tmp/env-work/stages/before/`.
Tên `Flood` và `Light Cone` giữ nguyên.

## Bộ đồ K01
Chép vào dự án: `python -I tools/blender/stage_unity_export.py K01 <thư mục dự án>` (chạy lại được sau mỗi lần ghế Blender xuất), rồi `EnvKit.Build`. Chỉ cảnh có `K01TiemTapHoa` băm tệp `EnvKit_K01.json`, nên đổi đồ K01 không làm cũ `Level_M1`.

## Cho ghế C
Cửa bắc của phòng nam (z 0) không có cánh, luôn mở. Hộp công tắc cổng 1 tự dời theo chỗ cửa (`StageDoorsView`). Cầu dao: `K01_Breaker`, `K01_Breaker_Lever` (xoay X 0 lên 130 độ là đóng), `K01_Breaker_Lamp`.
NƯỚNG XONG Level_M1 (02:40, 3 lightmaps in 430 s)
NƯỚNG XONG Stage_P01_P02 (02:49, 4 lightmaps in 495 s)
NƯỚNG XONG Stage_P02_P01 (02:58, 4 lightmaps in 511 s)
NƯỚNG XONG Stage_P03 (03:02, 3 lightmaps in 179 s)
NƯỚNG XONG Stage_P04_P02 (03:09, 2 lightmaps in 391 s)
NƯỚNG XONG Stage_P01_P05 (03:17, 4 lightmaps in 405 s)
NƯỚNG XONG PerfHorde (03:19, 2 lightmaps in 79 s)
- 03:46 lead xem ảnh nướng cuối P02_P01, P04_P02, P01_P05: đạt, không chặn. Lỗi nhỏ để 5.1: Stage_P04_P02 safe-front: biển dọc 'PHỞ BÒ TÁI' đè lên biển 'TẠP HÓA CÔ MẬN'.

## Rà ảnh nướng cuối (d2, 27/12 04:00)
Đã xem 51 ảnh của P02_P01, P04_P02, P01_P05 trong `.tmp/shots/stage2/Stage_*`. Không thấy chữ ngược hay mảng cháy trắng.

**Chặn bản 5:** không có.

**Để 5.0.1** (sửa thì phải nướng lại cảnh đó):
- `Stage_P04_P02/safe-front.png`: biển dọc "Phở Bò Tái" che hai chữ đầu của "Tạp Hóa Cô Mận" ngay trên cửa phòng an toàn. Đèn cửa vẫn thấy rõ. Nên sửa trước nhất: không đặt biển dọc trong 3 m quanh biển phòng an toàn.
- `joint-1-north.png` của cả ba cảnh: xe máy đổ sát cửa cuốn, trông như nổi khỏi mặt đất hoặc lún vào chân cửa. Cần nhìn gần trong game.
- `Stage_P02_P01/joint-1.png`: mái hiên đâm xuyên biển "Giặt Ủi Sấy". `Stage_P01_P05/branch-west.png`: mái hiên che chữ giữa của biển "Hớt Tóc Nam".
- `Stage_P01_P05/second.png`: tường bên trái "Vải Vóc Chị Bảy Lụa" có mảng đen mép cứng dưới ban công.

**Bỏ qua:**
- `Stage_P04_P02/branch-west.png`: hàng rào tôn cuối ngõ gần như đen, chỉ còn thấy khung.
- `Stage_P01_P05/fork.png`: mép trái ảnh tối, là tường sát máy ảnh.

**Ảnh không kết luận được** (máy ảnh đặt theo P01 nên quay vào tường hoặc đứng trong nhà): `Stage_P02_P01/{alley-west,cross,fork}.png`, `Stage_P04_P02/alley-west.png`. `alley-west` của P02_P01 tối đen 84%, là góc phòng ốp gạch; lúc chơi thử nên vào xem có đủ sáng khi bật đèn pin không.
**Chưa có ảnh:** đường vào P05 nhìn chính diện, nhánh đông của mọi cảnh, bản nướng mới của `Level_M1` và `PerfHorde`.

## Kiểm tra
- Mã băm ánh sáng của cả 7 cảnh khớp với mã nguồn trong dự án chính lúc 03:39 (tính lại ngoài Unity: `python -I .tmp/env-work/stages/hash.py . .`).
- EditMode ở `rogue-gfx`: 45 ca, 36 đạt, 9 hỏng. Đủ 15 ca `StageTests` đạt. 9 ca hỏng đều là `LevelRogueTests`, vì `StageShots.Prepare` thiếu `LevelRogueBuilder.Build()`; đã sửa ở `next`, `run`, `rogue-gfx`, chưa chạy lại.
- Đường đi: 151–269 m; riêng P03 là 122–125 m.
- Chưa đo: thời gian nạp cảnh, FPS, số lệnh vẽ.
