# 5.4: mô hình và động tác Câu Điện (`Cable`), Gánh (`Porter`)

Ghế Blender, 27/12/2026. Script: `tools/blender/special_54.py`, `special_54_textures.py`, `special_clips_54.py` (dùng chung `special_build.py`, `special_textures.py`, `special_clips.py`).
Đã đọc lại mọi FBX bằng Blender (xương, tư thế nghỉ, trọng số, UV trong 0..1, số tam giác): ĐẠT. Tôi KHÔNG chạy Unity: nhập vào Unity, `ZombieAnimBaker` và hình trong game tôi chưa kiểm.

| Lúc | Trạng thái |
|---|---|
| 13:37 | Bản 1 của cả hai con dùng được: tên tệp, xương, số liệu JSON không đổi nữa |
| 13:52 | Bản 2: lưới và texture của Gánh, đồ gánh, Câu Điện đã thay (mặt nhợt, quần hết bóng, guốc gỗ, đòn tre có mấu, đầu dây đồng). **UV đổi so với bản 1, phải chép lại cả FBX lẫn texture**. |
| 14:55 | **BẢN 3 = BẢN CUỐI cho 5.4, không ghi đè nữa.** So với bản 2 chỉ đổi: `T_Special_Cable_{BC,N,MOS,ID,E}` (14:33: cổ, viền áo ba lỗ), `T_Special_Porter_{BC,N,MOS,ID}` (14:55: mặt nhợt, máu chỉ ở miệng và cằm), `A_Special_Porter_Empty.fbx` (14:29: tay vươn tới). Lưới Câu Điện 13:47, Gánh và đồ gánh 13:41, sáu clip còn lại 13:36 |

## Chép vào đâu (nguồn -> đích, đích tính từ gốc cây Unity)
Nguồn gốc: `.tmp/asset-work/special/`

| Nguồn | Đích |
|---|---|
| `Special_Cable/MS_Special_Cable.fbx` | `Assets/GameZombie/Art/Characters/Zombies/Special_Cable/` |
| `Special_Cable/T_Special_Cable_{BC,N,MOS,ID,E}.png` | cùng thư mục |
| `Special_Porter/MS_Special_Porter.fbx` | `Assets/GameZombie/Art/Characters/Zombies/Special_Porter/` |
| `Special_Porter/T_Special_Porter_{BC,N,MOS,ID}.png` | cùng thư mục |
| `Special_Porter/MS_Special_Porter_{Pole,Basket_Front,Basket_Back,Basket_Front_Broken,Basket_Back_Broken}.fbx` | cùng thư mục |
| `Special_Porter/MS_Special_Porter_Piece_{Shard,Rim,Cabbage,Gourd,Tomato,Bananas}.fbx` | cùng thư mục |
| `Special_Porter/T_Special_Porter_Props_{BC,N,MOS,ID}.png` | cùng thư mục |
| `Clips/A_Special_Cable_{Charge,Discharge,Dying}.fbx` | `Assets/GameZombie/Art/Animations/Zombies/` |
| `Clips/A_Special_Porter_{Carry,Brace,Sweep,Empty}.fbx` | `Assets/GameZombie/Art/Animations/Zombies/` |
| `Special_Cable/special_cable.json`, `Special_Porter/special_porter*.json`, `Clips/special_clips.json` | không chép vào `Assets`, chép số vào `SpecialConfig`, `SpecialZombieArt` |

## Số cho ghế T (Gánh), từ `Special_Porter/special_porter_carry.json`
Hệ Unity, mét, gốc = gốc nhân vật trên mặt đất, +z hướng đi, +x bên phải của nó. Trung bình một chu kỳ `Porter_Carry`.

| | Tâm trúng (x; y; z) | Bán kính | Cách gốc (mặt bằng) | Góc so với hướng đi | Điểm treo |
|---|---|---|---|---|---|
| Thúng trước (Param2 = 0) | 0,756; 0,620; 1,100 | 0,34 | 1,335 | +34,5° | 0,756; 1,340; 1,100 |
| Thúng sau (Param2 = 1) | -0,563; 0,620; -0,784 | 0,34 | 0,965 | -144,3° | -0,563; 1,340; -0,784 |

- Đòn quay +35° quanh trục y (từ +z sang +x). Trung bình hai thúng cách gốc 1,15 m, cao 0,62 m, đúng hợp đồng; lệch trước sau là do nó cúi người, muốn đơn giản thì dùng 1,15 cho cả hai.
- Đòn dài 2,45 m, điểm treo cách điểm tựa vai 1,15 m mỗi bên. Quét một vòng: mép ngoài của thúng tới 1,15 + 0,34 = 1,49 m quanh thân, lưới văng ra ngoài thì tới khoảng 1,9 m.
- Vỡ thúng: tâm nổ = tâm trúng. Khi vỡ một thúng thì đòn vẫn trên vai; vỡ cả hai thì bỏ đòn, đổi sang `Porter_Empty`.

## Số cho ghế đồ họa
- **Lắp gánh**: đòn gốc ở điểm tựa vai, +z về thúng trước. Từng khung hình có sẵn trong `special_porter_carry.json`, khóa `poleByFrame` (`shoulder` tính từ gốc nhân vật, `poleYaw` độ quanh y); hoặc bám xương: `Bip01 Spine2`, vị trí ở tư thế nghỉ 0,122; 1,505; -0,045 (toạ độ trong xương = bindpose của xương * vị trí này). Tay phải của ba clip `Carry`, `Brace`, `Sweep` nắm đúng vào đòn ở quỹ đạo `poleByFrame`.
- Thúng: gốc ở điểm treo, thả xuống -y; điểm treo trong hệ của đòn: trước 0; -0,073; 1,15, sau 0; -0,073; -1,15. Tâm thúng dưới điểm treo 0,72 m. Đung đưa như con lắc 0,72 m, chu kỳ khoảng 1,7 s; lúc quét văng ra ngoài khoảng 35°.
- Vỡ: thay `Basket_Front` bằng `Basket_Front_Broken` (còn treo hai quai, hai quai đứt), bắn mảnh từ tâm thúng: trước = Shard, Rim, Cabbage, Gourd, Tomato, Tomato; sau = Shard, Rim, Bananas, Bananas.
- Đòn, thúng, mảnh: 1 vật liệu chung `T_Special_Porter_Props_*`, 3 LOD.
- **Điểm neo Câu Điện** (`special_cable.json`, khóa `anchors`): `wireTipL`, `wireTipR` (đầu tia ở hai tay), `hookTip` (Spine2), `chest` (Spine2), `mouth` (Head), `meter` (Spine).

| Lưới | Tam giác LOD0/1/2/3 | Phụ kiện trong đó |
|---|---|---|
| `MS_Special_Cable` (thân gốc Male_Adult_01) | 16751 / 9506 / 3031 / 1008 | 9352 / 3545 / 860 / 309 |
| `MS_Special_Porter` (thân gốc Female_Adult_05) | 11976 / 7415 / 2583 / 845 | 3688 / 1416 / 384 / 146 |
| `..._Pole` | 1696 / 402 / 66 | |
| `..._Basket_Front`, `_Broken` | 5624 / 2382 / 680, vỡ 1508 / 684 / 310 | |
| `..._Basket_Back`, `_Broken` | 5372 / 2392 / 672, vỡ 1288 / 614 / 290 | |
| `..._Piece_*` | 144 đến 714 / 72 đến 286 / 12 đến 60 | |

## Động tác (30 khung/giây, 23 xương Bip01, tại chỗ)
| Tệp `A_Special_` | Giây | Lặp | Mốc |
|---|---|---|---|
| `Cable_Charge` | 1,2 | không | dang tay xong ở 0,45 s, run mạnh dần tới hết; giữ khung cuối nếu còn chờ |
| `Cable_Discharge` | 0,6 | không | nối thẳng từ khung cuối của `Charge`; hai tay giật tới ở 0,10 s, phóng tia ở đó, về dáng đứng ở 0,6 s |
| `Cable_Dying` | 0,6 | không | cong lưng, nhón chân, giật; hết clip thì phóng 3 m rồi ngã bằng clip chết thường |
| `Porter_Carry` | 0,467 | có | một chu kỳ hai bước, bàn chân 2,6 m/s; nhún 4,7 cm, hai lần mỗi chu kỳ |
| `Porter_Brace` | 0,7 | không | hạ người, vặn đòn từ 35° về 5° (lấy đà ngược 30°) ở 0,42 s, rồi run |
| `Porter_Sweep` | 1,2 | không | nối từ khung cuối `Brace`; clip TỰ xoay thân 360° sang phải trong 0,03 đến 0,63 s, đừng xoay gốc thêm; đòn đi từ 5° tới 395° |
| `Porter_Empty` | 0,467 | có | hết thúng: cùng nhịp chân, hai tay vươn tới, bỏ đòn |

- LỖI GỐC của bộ giải tay chân (ghế đồ họa tìm ra): `Rig.solve` trong `tools/blender/special_clips.py` không lấy lại góc đã giải cho đùi và bắp tay, nên clip nhìn đúng trong Blender nhưng game chỉ giữ góc xoay thì tay lệch đòn, gối không khuỵu. Mã đã vá lúc 14:47, chỉ có tác dụng cho các lần xuất SAU. Mười ba clip hiện có (7 clip này, `Guard_*` 2, `Showman_*` 4) xuất bằng mã cũ và dựa vào bản vá trong `ZombieAnimBaker`; vị trí khớp không đổi nên mọi số cho ghế T giữ nguyên. Nón Bảo Hiểm, Loa, Ma-nơ-canh dùng bộ dáng chung, không dính lỗi này. Kiểm bằng cách dựng lại dáng chỉ từ góc xoay, mọi khung của cả 13 clip (`_bake/kiem_va.py`, 15:07): mã cũ lệch nhiều nhất 60,4 cm ở gối (`Showman_Stomp`), 41,8 cm ở tay (`Porter_Sweep`); mã đã vá 0,0 cm ở mọi clip.
- CẢNH BÁO cho `ZombieAnimBaker` (như clip của trùm): `Kind.Loop` và `Kind.Attack` kéo thẳng lưng, giãn thân, tay sẽ rời đòn. Bốn clip `Porter_*` và ba clip `Cable_*` cần kiểu "Free", riêng `Porter_Carry`, `Porter_Empty` có lặp.
- Câu Điện đuổi 3,6 m/s: dùng bộ chạy chung, không làm clip riêng.

## Ảnh duyệt (`.tmp/asset-work/special/`)
`preview_{Cable,Porter}_gan.jpg` (trước, bên, sau, cận mặt), `preview_{Cable,Porter}_25m.jpg` (cỡ thật ở 25 m ban đêm, cạnh một zombie thường), `preview_{Cable,Porter}_dong-tac.jpg` (6 lúc của từng clip), `preview_{Cable,Porter}_LOD.jpg` (LOD0 tới LOD3 từ trái sang). Ảnh dựng lúc 15:07 tới 15:11 bằng bộ giải đã vá, tức là dáng mà bản nướng đã vá phải cho ra: nếu trong Unity gối thẳng hơn hoặc tay rời đòn thì lỗi ở phần nướng.

## Texture
- BC (alpha = cắt tóc), N OpenGL, MOS (kim loại, AO, 0, độ nhẵn), ID (R da, G vải, B thứ tự máu). Kích cỡ 2K. Đồ rời của Gánh: ID có R = G = 0.
- `T_Special_Cable_E` (sRGB): đầu dây `d9f7ff`, vết cháy `58c8ff`, mắt, viền kính công tơ. Ảnh duyệt nhân 3. Gợi ý: nền 0,4, tăng dần tới 1 trong 1,2 s nạp, chớp khi phóng, tắt sau khi chết.
- `T_Special_Cable_ID` kênh A: 1 = đầu dây và móc, 0,5 = vết cháy, mắt, mặt công tơ, 0 = còn lại. Phải nhập ID có alpha.

## Dòng sổ giấy phép dự thảo
- TPA-082 Male_Adult_01 (Microsoft Rocketbox, MIT): thêm đích `Assets/GameZombie/Art/Characters/Zombies/Special_Cable/**`. Thay đổi: áo thun thành may ô, bỏ cổ và tay áo, nắm tay; vẽ lại da, áo, quần; tóc dựng, dây điện, sào móc, công tơ, chùm đồng tự dựng.
- TPA-085 Female_Adult_05 (Microsoft Rocketbox, MIT): thêm đích `.../Special_Porter/**`. Thay đổi: nới áo thành áo bà ba, quần ống rộng, nắm tay; vẽ lại quần áo, da; nón lá, khăn rằn, guốc tự dựng. Riêng `MS_/T_Special_Porter_{Pole,Basket,Piece,Props}*` tự dựng hoàn toàn, không có nguồn ngoài.
- `A_Special_Cable_*`, `A_Special_Porter_*`: tạo bằng mã trong dự án, không dùng dữ liệu chuyển động bên ngoài.
- Không tải gì mới. Không logo, không thương hiệu, không chữ (mặt công tơ chỉ có dãy số và vạch).

## Lệnh đã chạy (qua `bash .tmp/turn-blender.sh models ...`) và kết quả
| Lệnh | Kết quả |
|---|---|
| `special_54.py -- finish Cable` 13:47 | ĐẠT, 16751 / 9506 / 3031 / 1008 tam giác |
| `special_54.py -- finish Porter` 13:41, `finish Props` 13:42 | ĐẠT, số ở bảng tam giác |
| `special_clips_54.py -- export` 13:36, `export Porter_Empty` 14:29 | 7/7 clip ĐẠT: đủ 23 xương, đọc lại lệch dưới 2 mm, vòng lặp khít 0,0 mm, tầm với tối đa 0,975 |
| `kiem_va.py` 15:07 | 13/13 clip ĐẠT với bộ giải đã vá |
| `special_54_textures.py Cable` 14:33, `Porter` 14:55, `Props` 13:41 | 2048 x 2048, độ nhẵn quần của Gánh trung vị 0,30 |

Dựng lại từ đầu: `special_54.py -- bake X`, `special_54_textures.py X`, `special_54.py -- finish X` với X là `Cable`, `Porter`, `Props`; rồi `special_clips_54.py -- export`.
