# Trùm Bầu Sô, xe loa, Ông Gác (ghế c)

Nguồn: `.tmp/asset-work/special/`. Script: `tools/blender/special_boss.py`, `special_cart.py`, `special_boss_textures.py`, `special_clips.py` (dùng chung `special_build.py`).
Đã đọc lại mọi FBX bằng Blender. CHƯA kiểm trong Unity, CHƯA nướng qua `ZombieAnimBaker`.
Ảnh tổng: `preview_Showman_tong.jpg`, `preview_Guard_tong.jpg`; đủ 6 động tác: `_bake/Clips_sheet.jpg`.

- XONG Bầu Sô (thân, xe, 3 loa nguyên và vỡ, 4 động tác)
- XONG Ông Gác (thân, bản cầm còi, 2 động tác)

## Tệp và đích
| Nguồn | Đích |
|---|---|
| `Special_Showman/*` | `Assets/GameZombie/Art/Characters/Zombies/Special_Showman/` |
| `Special_Guard/*` | `Assets/GameZombie/Art/Characters/Zombies/Special_Guard/` |
| `Clips/A_Special_*.fbx` | `Assets/GameZombie/Art/Animations/Zombies/` |

| Lưới | Tam giác theo LOD |
|---|---|
| `MS_Special_Showman` (thân gốc Male_Adult_05) | 14582 / 8328 / 3057 / 864 |
| `..._Cart_Base` | 4056 / 2802 / 966 |
| `..._Cart_Wheel` (dùng 4 lần, gốc ở trục) | 416 / 300 / 80 |
| `..._Cart_Speaker_A`, `_A_Broken` (loa dưới) | 1502 / 946 / 325, vỡ 1573 / 914 / 323 |
| `..._Cart_Speaker_B`, `_B_Broken` (loa giữa) | 1374 / 890 / 371, vỡ 1605 / 954 / 417 |
| `..._Cart_Speaker_C`, `_C_Broken` (loa trên) | 1358 / 850 / 289, vỡ 1429 / 818 / 287 |
| Cả xe (sàn, 4 bánh, 3 loa nguyên) | 9954 / 6688 / 2271 |
| `MS_Special_Guard` (Male_Adult_05) | 9314 / 6813 / 2604 / 827 |
| `MS_Special_Guard_Whistle` (còi ở tay phải, không ở ngực) | 9204 / 6783 / 2586 / 827 |

## Lắp trùm và xe
- Thân phóng 1,35. Xe và loa đã đúng cỡ thật, KHÔNG phóng. Mỗi mảnh 1 vật liệu, chung atlas `T_Special_Showman_Cart_*`: 8 vật vẽ cho xe, 1 cho thân.
- Gốc xe = gốc trùm trừ 2,05 m theo hướng tới. Bám theo gốc trùm, đừng bám theo xương tay (tay rung). Hai nắm tay khớp càng xe trong `Haul`; `Stomp` và `Short` dùng cùng điểm nắm. Khi rẽ, cho xe quay quanh gốc trùm.
- Bánh: bán kính 0,30 m, quay quanh trục x; góc = quãng đường / 0,30.
- Mọi số nằm ở `special_showman_cart.json`, khóa `layout` (hệ trục Unity, mét, gốc xe trên mặt đất, +z là hướng tới):

| Loa | Vị trí gốc | Tâm hộp trúng, từ gốc loa | Nửa cạnh | Tâm lỗ vỡ (hệ xe) |
|---|---|---|---|---|
| C (vỡ 1) | 0; 2,405; 0,10 | 0; 0,31; 0 | 0,49; 0,31; 0,32 | 0,211; 2,715; 0,44 |
| B (vỡ 2) | 0; 1,62; 0,12 | 0; 0,39; 0 | 0,62; 0,39; 0,37 | 0,156; 2,01; 0,51 |
| A (vỡ 3) | 0; 0,665; 0,14 | 0; 0,475; 0 | 0,78; 0,475; 0,42 | -0,356; 1,14; 0,58 |

- `effects`: tâm từng màng loa, đỉnh vòm (cao 3,91 m), máy phát, đầu dây kéo lê. `hitch`: xương tay, độ lệch và hướng càng.
- Sau `Dying`, trùm nằm giữa hai càng và xe đứng yên.

## Điểm neo trên thân
Khóa `anchors` trong `special_showman.json` và `special_guard.json`: tên xương, vị trí ở tư thế nghỉ, độ lệch từ xương, hướng. Chưa nhân tỉ lệ thân.
- Trùm: `cartGripL/R` (Bip01 L/R Hand), `mouth` (Bip01 Head), `harnessRing` (Bip01 Spine2).
- Ông Gác: `torchLens` (Bip01 L Hand), `whistleInHand` (Bip01 R Hand), `whistleOnChest` (Bip01 Spine2), `mouth` (Bip01 Head), `keys` (Bip01 Pelvis).

## Động tác (30 khung/giây, 23 xương Bip01, tại chỗ)
| Tệp `A_Special_` | Giây | Lặp | Mốc |
|---|---|---|---|
| `Showman_Haul` | 0,8 | có | tốc độ bàn chân 1,81 m/s ở cỡ thân, tức 2,44 m/s sau khi phóng 1,35 |
| `Showman_Stomp` | 1,4 | không | chân chạm đất ở 0,70 s, phát sóng ở đó |
| `Showman_Short` | 1,5 | có | giật điện, lặp suốt 8 s khựng |
| `Showman_Dying` | 2,8 | không | quỵ 0,6 s, ngẩng 1,05–1,5 s, ngã chạm đất 2,3 s; giữ khung cuối |
| `Guard_Patrol` | 2,13 | có | 1,16 m/s; đèn quét ±32°, một vòng quét mỗi hai chu kỳ bước |
| `Guard_Whistle` | 2,2 | không | còi tới miệng 0,7 s, thổi 1,05–1,5 s, hạ tay tới 2,15 s |

- CẢNH BÁO cho người thêm vào `ZombieAnimBaker`: `Kind.Loop` và `Kind.Attack` kéo thẳng lưng và giãn thân cho đầu lên độ cao trúng đạn. Với trùm (đầu ở 1,36–1,42 m khi kéo) tay sẽ rời càng xe. Bốn clip trùm cần kiểu "Free nhưng có lặp". `Guard_Patrol` nếu dùng `Loop` sẽ bớt còng.
- Đổi sang `MS_Special_Guard_Whistle` lúc bắt đầu `Guard_Whistle`, đổi lại khi xong hoặc bị ngắt.

## Texture
- BC (alpha = cắt tóc), N OpenGL, MOS (kim loại, AO, 0, độ nhẵn), ID (R da, G vải, B thứ tự máu), E sRGB. Phải nhập ID có alpha.
- ID kênh A của trùm và xe: 0 = sáng đều, 0,5 = nhóm nháy 1, 1 = nhóm nháy 2. Trong E của xe còn có vòng loa và màng loa ở nhóm 0.
- ID kênh A của Ông Gác: 1 = mặt kính đèn (nhân E để bật tắt), 0,5 = vỏ đèn, 0 = còn lại.
- KHÁC `Special_Mannequin`, nơi kênh A là thứ tự vết nứt: shader phải phân biệt theo vật liệu.
- E dùng 4 màu khối: ff2d6f, 18d8ff, ffd21f, 46ff5a; gọng kính trùm phát sáng vàng nhẹ. Ảnh duyệt nhân 1,6 cho thân và 5 cho xe.
- Sửa lỗi ở `special-models.md`: E của `Special_Speaker` có 5 màu, không phải 4.

## Dòng sổ giấy phép dự thảo
- TPA-083 Male_Adult_05 (Microsoft Rocketbox, MIT): thêm đích `.../Zombies/Special_Showman/**`, `.../Zombies/Special_Guard/**`. Thay đổi: nắn bụng, gầy, gù, nắm tay; vẽ lại quần áo; mũ, kính, micro, dây đèn, đèn pin, còi, chìa khóa, dép tự dựng. Riêng `MS_/T_Special_Showman_Cart*` tự dựng hoàn toàn, không có nguồn ngoài.
- `A_Special_*.fbx`: tạo bằng mã trong dự án, không dùng dữ liệu chuyển động bên ngoài; bộ xương và tư thế nghỉ của Rocketbox (MIT, TPA-083).
- Chữ "BẢO VỆ" trên băng tay: phông đậm của dự án, Be Vietnam Pro (OFL). Huy hiệu mũ là chìa khóa; không quân hàm, không quốc huy, không thương hiệu.

BOSS MODELS SẴN SÀNG
