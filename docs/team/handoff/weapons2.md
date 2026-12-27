# Hai vũ khí nhặt được: `Weapon_Smg` (tiểu liên tự chế) và `Weapon_Machete` (mã tấu)

Người làm: ghế c. Tự dựng và tự vẽ toàn bộ: không mô hình ngoài, không ảnh chụp, không chữ, không nhãn hiệu.
**Chưa mở trong Unity.** Vị trí tay góc nhìn thứ nhất dưới đây là số của ghế góc nhìn thứ nhất, đã thử bằng công cụ ngoài Unity. `BodyRight`, `BodyLeft` là số tôi tính từ hình khối, chưa thử.

## Tệp

Thư mục `.tmp/asset-work/weapons2/Weapon_Smg/` và `.tmp/asset-work/weapons2/Weapon_Machete/`, mỗi thư mục:
`MS_Weapon_<X>.fbx`, `MS_Weapon_<X>.json` (số tam giác, trục, điểm, khung), `T_Weapon_<X>_{BC,N,MOS}.png` (2048).
Đích: `Assets/GameZombie/Art/Weapons/Weapon_<X>/`, cùng tên và cùng thiết lập nhập như ba súng cũ, chỉ khác cỡ texture 2048.
MOS: R kim loại, G AO, B trống, A độ bóng. N kiểu OpenGL. Vật liệu `M_Weapon_<X>`.

| | LOD0 | LOD1 | LOD2 | LOD3 | Bộ phận |
|---|---|---|---|---|---|
| Smg | 12.760 | 5.900 | 2.558 | 1.182 | Body, Magazine, Bolt, Trigger |
| Machete | 4.822 | 1.968 | 786 | 294 | Body |

LOD0 cho góc nhìn tay, LOD1 trở đi cho súng trên thân và nằm dưới đất. Mỗi khẩu một vật liệu.

Dựng lại: `bash .tmp/asset-work/weapons2/run.sh btf Smg` (b nướng, t vẽ, f xuất). Mã: `tools/blender/weapons2_build.py`, `tools/blender/weapons2_textures.py`.

## Phải thêm trong mã (tôi không sửa)

- `WeaponId` hiện là `Pistol, Rifle, Shotgun`. Thêm `Smg, Machete` **ở cuối** (kiểu byte, đi qua mạng).
- `WeaponArtBuilder.Describe` có nhánh `default` là súng ngắn: chưa thêm nhánh thì vũ khí mới sẽ ra súng ngắn, không báo lỗi.
- Ghế đồ họa G1 đang đổi vật liệu súng sang shader `GZ_HandheldLit` (xem `.tmp/handoff/boss-gfx.md`): hai vũ khí này dùng chung cách đó.
- Mã tấu không có đạn, vỏ đạn, lửa nòng, ngắm. `WeaponArtBuilder.Socket` ném lỗi khi thiếu `Socket_Muzzle/Eject/Sight/Front`, nên tôi đặt sẵn bốn điểm này trên lưỡi để không vỡ; mã bắn phải bỏ qua lửa nòng và vỏ đạn cho nó.

## Tiểu liên, trục Unity (+X phải, +Y lên, +Z theo nòng, gốc giữa báng cầm)

- Khối: dài khoảng 0,62 m, nòng tới z 0,338, báng tì vai tới z -0,286. Tay kéo khóa nòng ở **bên trái**, cửa hất vỏ bên phải.
- `Slide = "Bolt"`, `SlideTravel = 0.075f` (lùi theo -Z; tay kéo chạy trong rãnh từ z 0,118 về 0,043). Không có búa. `TriggerDegrees` khoảng -14, cùng chiều súng ngắn.
- Trục: Magazine (0, 0.058, 0.131), Bolt (0, 0.078, 0.09), Trigger (0, 0.040, 0.064). Băng đạn rút xuống và hơi ra trước (nghiêng 5 độ).
- Điểm: Muzzle (0, 0.078, 0.338); Eject (0.0195, 0.084, 0.100) hướng (1, 0.45, 0); Sight (0, 0.1145, -0.058); Front (0, 0.1145, 0.297); Grip_L (0, 0.041, 0.225).

Giá trị khởi đầu cho `Spec`:

```csharp
Name = "Smg", Slide = "Bolt", SlideTravel = 0.075f, TriggerDegrees = -14f,
SightDistance = 0.42f, HipFieldOfView = 44f, AimFieldOfView = 33f,
Hip = new Vector3(0.24f, -0.17f, 0.38f), HipEuler = new Vector3(0f, -4f, 4f),
Right = Behind(20f, 8f, new Vector3(0.013f, -0.012f, -0.014f)), IndexCurl = new Vector3(30f, 42f, 24f),   // tính ra, chưa nhìn ảnh
RightThumb = new[] { new Vector3(-0.36f, 0.1f, 0.93f), new Vector3(0.05f, -0.2f, 1f), new Vector3(0.3f, -0.4f, 0.87f) },
Left = new Hold(new Vector3(-0.004f, 0.038f, 0.225f), new Vector3(0.22f, 0.975f, 0f), new Vector3(0.56f, -0.30f, 0.77f)),
LeftToElbow = new Vector3(-0.3f, -0.78f, -0.55f), AimLeftShift = new Vector3(0f, -0.012f, 0f),
Magazine = new Hold(new Vector3(-0.012f, -0.060f, 0.142f), Vector3.right, new Vector3(0f, 0.25f, 0.97f)),
MagazineOut = new Vector3(-0.08f, -0.40f, -0.04f),
BodyRight = new Hold(new Vector3(0.015f, -0.004f, -0.008f), new Vector3(-0.99f, 0f, -0.12f), new Vector3(-0.12f, -0.1f, 0.99f)),
BodyLeft = new Hold(new Vector3(-0.015f, 0.046f, 0.235f), new Vector3(0.7f, 0.72f, 0f), new Vector3(0.6f, -0.45f, 0.66f)),
```

- **Còn thiếu, người nối phải điền:** `KickScale`, `KickPitch`, `SteadyDegrees`, `ReloadShift`, `BodyIndexCurl`. Để trống thì súng không giật và ngón trỏ trên thân duỗi thẳng.
- Tay trái ôm ốp gỗ giữa hai đai siết: z từ 0,18 đến 0,275. Đừng đẩy ra ngoài khoảng này, ngón sẽ xuyên đai. Ốc hai đai nhô ra bên trái ở y 0,073–0,097.
- Đầu ngón trỏ chạm cò ở (0, 0.018, 0.068).
- Độ giật là việc của người cân bằng; hình khối hợp nhịp nhanh, giật nhỏ hơn súng trường.

## Mã tấu, trục Unity (+Z theo lưỡi, gốc giữa cán, lưỡi bén quay xuống -Y)

- Cán z từ -0,092 đến 0,052 (bán kính 0,013 ngang, 0,017 dọc, quấn vải thêm 0,002), chắn tay z 0,068–0,076, mũi z 0,480. Dây đỏ thòng dưới đốc cán tới z -0,112.
- Chỉ tay phải, nắm kiểu búa: lòng bàn tay quay sang trái, từ cổ tay tới khớp ngón cùng phía với lưỡi bén, ngón cái về phía lưỡi.
- Tay trái để trống, bỏ `Hold` trái và băng đạn: `Hands()` hiện đòi đủ hai tay, cần nhánh riêng.

```csharp
Name = "Machete",
Right = new Hold(new Vector3(0.015f, 0.024f, -0.008f), Vector3.left, new Vector3(0f, -0.94f, 0.34f)),
IndexCurl = new Vector3(36f, 48f, 50f),
RightThumb = new[] { new Vector3(-0.55f, -0.35f, 0.75f), new Vector3(-0.45f, -0.85f, 0.25f), new Vector3(-0.1f, -0.98f, -0.1f) },
Hip = new Vector3(0.22f, -0.20f, 0.42f), HipEuler = new Vector3(-55f, -20f, 12f),   // mũi chếch lên; hạ mũi xuống thì lưỡi lấn 9-12 % ô giữa màn hình
HipFieldOfView = 44f, AimFieldOfView = 44f, SightDistance = 0.4f,
```

- Chém ngang: xoay quanh Z của vũ khí **-90 độ thì lưỡi bén đi trước khi chém phải sang trái** (lòng bàn tay ngửa), **+90 độ khi chém trái sang phải** (lòng bàn tay úp).
- Vệt chém: `Socket_TrailA` (0, -0.0215, 0.10) đến `Socket_TrailB` (0, -0.029, 0.470). `Socket_Edge` (0, -0.0385, 0.30) là chỗ chạm để đặt máu. `Socket_Tip` (0, -0.018, 0.480).

## Sổ giấy phép (dòng nháp, người tích hợp ghi)

| Tệp | Nguồn | Ghi chú |
|---|---|---|
| Assets/GameZombie/Art/Weapons/Weapon_Smg/* | `tools/blender/weapons2_build.py`, `weapons2_textures.py` | Tự làm; không tài sản bên thứ ba; script do Claude viết |
| Assets/GameZombie/Art/Weapons/Weapon_Machete/* | như trên | như trên |

## Đã kiểm / chưa kiểm

- Đã đọc lại hai FBX đã xuất: tên, số tam giác, trục, khung và điểm khớp JSON, 0 lỗi; đều trong hạn mức LOD.
- Đã xem ảnh dựng ba góc (`preview_<X>_{right,left,eye}.png`), chỉ vẽ một mặt như Unity.
- Chưa xem gần LOD1–LOD3. Chưa thử tay trên thân, `ReloadShift`, hoạt ảnh, nòng cháy, vỏ đạn, ngắm trong Unity.

## Texture cuối, 27/12 07:15. MÃ TẤU XONG, TIỂU LIÊN XONG

- Sáu ảnh `T_Weapon_{Machete,Smg}_{BC,N,MOS}.png` đã đè vào `.tmp/ws/next/Assets/GameZombie/Art/Weapons/Weapon_{Machete,Smg}/`: cùng tên, 2048, không đụng FBX, UV, `.meta`. Dự án chính chưa có hai thư mục này, tôi không ghi vào đó.
- Mã tấu: thép xám có vệt mài dọc, mép lưỡi sáng, gỉ 6,5 % và máu khô 3,8 % diện tích lưỡi. Kim loại 0,88, riêng đường mép 0,5 để bắt sáng từ mọi phía.
- Tiểu liên: thép đen lên khoảng 0,12 (tuyến tính, phần nhìn thấy) và bớt kim loại còn khoảng 0,3–0,4, vì kim loại cao trong hẻm tối chỉ phản chiếu nền tối. Cạnh mòn sáng; đỉnh đầu ruồi có chấm sơn nhạt.
- So sánh: `.tmp/asset-work/weapons2/compare.jpg`. Ảnh cũ: `.tmp/asset-work/weapons2/before/`. **Chưa nhìn trong Unity.**
