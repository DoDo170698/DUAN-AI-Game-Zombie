# Handoff: kit bối cảnh (env-kit)
## Trạng thái: XONG phần Blender/Python, CHƯA nhập Unity
- 104 mảnh, 50 vật liệu, 117 texture trong `.tmp/asset-staging/processed/environment` (341 MB). Verify ĐẠT, sổ ĐẠT.
- Mục lục máy đọc: `kit.json` (đường dẫn Unity, cỡ, pivot, slot, đổi màu, va chạm, socket). Ảnh: `processed/previews/environment`.
## Chạy lại (từ gốc dự án, lần lượt)
1. `tools\blender.cmd -b --factory-startup --python tools\blender\env_exr.py`
2. `python -I tools/blender/env_textures.py [surfaces|procedural|swatch|signs|decals|props]`
3. `tools\blender.cmd -b --factory-startup --python-exit-code 1 --python tools\blender\env_kit_build.py [-- lọc_tên]`
4. như trên với `env_kit_verify.py` (ghi `verify.json`, mã 1 khi hỏng)
5. như trên với `env_kit_preview.py -- pieces|scene|materials`, rồi `python -I tools/blender/env_sheet.py`
6. `python -I tools/blender/env_ledger.py`, rồi `python -I tools/check-ledger.py`
## Nhập Unity (chưa kiểm trong Unity)
- FBX: Y lên, mặt trước +Z, scale 1, mét, pivot trong `kit.json`. X đảo so với Blender. LOD theo tên `_LOD0..`.
- Texture vào `Assets/GameZombie/Art/Textures/Surfaces` (decal: `.../Decals`); mesh vào `unityPath`; va chạm vào `Assets/GameZombie/Art/Environment/Collision`.
- MOS là tuyến tính (tắt sRGB): R kim loại, G AO, B mặt nạ vũng nước, A độ nhẵn. Normal OpenGL +Y. URP Lit mặc định đọc AO ở kênh G, kim loại R, nhẵn A: gán MOS cho cả Metallic và Occlusion.
- Tạo vật liệu theo tên slot `M_Env_*` từ `kit.json`; đổi màu bằng `materialSwaps`. Alpha clip 0,5 cho CrateOpen, AirconA. GlowSodium/Warm/Red không có texture.
- Decal dùng URP Decal Projector. UV2 chỉ có ở mảnh kết cấu; đạo cụ dùng APV.
- Mesh hình không kèm collider. Giữ collider của LevelBuilder, hoặc dùng `collision.boxes`.
- Tường một mặt: đặt lưng vào nhau, đầu và góc dùng `Wall_End`. Tầng trên và Water_Tank chỉ để nhìn.
- Cánh cổng pivot ở đáy, còn PF_Gate có tâm ở 1,5 m và cha bị scale: con Visual lệch y = -1,5 và khử scale.
- `Ground_Pattern_4m` lệch hoa văn ở mối nối 4 m: lát diện rộng dùng bản 1p6m.
## Rủi ro
- Cửa cuốn, cửa sổ, cửa xếp, gạch bông gió lõm 4-12 cm sau mặt tường; đỉnh rào bê tông thụt khoảng 17 cm trong hộp va chạm; góc hộp của xe ba gác, xe khách, sạp có chỗ rỗng. Vết đạn có thể lơ lửng. Verify không kiểm phần lõm này.
- Xe khách đơn giản (kính là dải tối); lá tản nhiệt máy lạnh hơi méo.
## Còn thiếu
- Nội thất nhà (A1-A3); vỉa hè, gỗ, cửa cuốn đang là texture sinh bằng script.
- Nâng cấp CC0 đã có trong kho nhưng còn "Chờ duyệt": TPA-056, 051-053, 040, 033, 032. Cần soát nội dung trước khi dùng.

## ĐỒ MỚI LÔ 1 XONG (nhà, 2026-12-26 15:15)
Cỡ là hộp bao X x Y x Z hệ Unity, mặt trước +Z, pivot ở `kit.json`. Verify ĐẠT, sổ ĐẠT. Ảnh: `processed/previews/environment/sheet_6_do_nha.jpg`.
Nhập: chạy lại `python -I tools/blender/env_unity_export.py`. Vật liệu mới: `M_Env_Home` (atlas 2K), `M_Env_TVStatic` (512, có emission 2,5), `M_Env_GlowFlood` (lô 2).
Socket `Light` có ở TV_CRT (ánh xanh nhạt chập chờn) và Altar_Wall (đỏ nhỏ). Script: `env_pieces_home.py`, `env_textures_home.py`.
- `TV_CRT` 1.32x1.42x0.46 m, tam giác 1122/526/270, có va chạm. Ti vi bóng hình trên kệ gỗ thấp, 1,2 x 0,45 x 1,05 m chưa kể ăng ten. Mặt hình là M_Env_TVStatic (phát sáng, nhiễu); đổi khe này sang M_Env_Swatch khi tắt máy. Màn hình hướng +Z
- `Fan_Standing` 0.65x1.26x0.56 m, tam giác 1376/652/432, không va chạm. Quạt cây cao 1,25 m, lồng quạt cúi nhẹ; cánh nằm chung lưới, không quay
- `Wardrobe_Wood` 1.28x2.12x0.93 m, tam giác 1332/412, có va chạm. Tủ gỗ hai cánh 1,2 x 0,55 x 1,95 m, cánh trái (nhìn từ trước) hé khoảng 38 độ, bên trong còn quần áo. Cánh hé nhô ra trước 0,36 m, ngoài va chạm
- `Bed_Wood` 1.71x1.07x2.33 m, tam giác 2540/1008/656, có va chạm. Giường gỗ 1,6 x 2,05 m, đầu giường ở -Z (sau). Chiếu xô lệch, một gối lật, chăn tụt một góc. Va chạm cao 0,48 m
- `Altar_Wall` 0.95x0.91x0.43 m, tam giác 1602/996/242, không va chạm. Bàn thờ treo tường 0,95 x 0,42 m: bát hương, hai đèn đỏ (M_Env_GlowRed), đĩa quả, bình hoa, chén nước. Không ảnh chân dung, không chữ
- `Kitchen_Counter` 2.03x1.12x0.62 m, tam giác 2498/1394/612, có va chạm. Bệ bếp gạch men 2 x 0,6 x 0,8 m (thêm nồi), bếp ga đôi, rổ, chén úp, thớt; hai hộc bên dưới. Lưng sát tường
- `Fridge_Small` 0.78x1.4x0.68 m, tam giác 634/248, có va chạm. Tủ lạnh nhỏ 0,55 x 0,58 x 1,3 m, cửa dưới hé 7 độ, chân ố gỉ; nóc để rổ và hộp giấy
- `Sofa_Wood` 1.81x0.99x0.79 m, tam giác 1716/668, có va chạm. Ghế salon gỗ dài 1,8 x 0,7 x 0,95 m, tựa nan, tay cong; một gối và một khăn vắt
- `Table_Tea` 1.0x0.54x0.5 m, tam giác 928/362/166, không va chạm. Bàn nước gỗ 1 x 0,5 x 0,42 m có bộ ấm chén, gạt tàn, tờ báo; đi cùng Sofa_Wood
- `Calendar_Wall` 0.32x0.52x0.05 m, tam giác 136, không va chạm. Lịch tờ tự vẽ 0,3 x 0,45 m, tờ dưới cong mép
- `Mirror_Small` 0.37x0.5x0.1 m, tam giác 320/128, không va chạm. Gương nhỏ khung nhựa 0,34 x 0,46 m có khay để lược; mặt gương kim loại bóng, ố viền, phản chiếu qua reflection probe
- `Curtain_Door` 1.6x2.12x0.23 m, tam giác 1404/444/120, không va chạm. Rèm vải hoa cho cửa 1,6 x 2,4 m: một nửa buông, một nửa vén buộc. Không va chạm, chừa 0,2 m sát đất và lối đi giữa rộng khoảng 0,8 m
Góc A2 gợi ý: Bed_Wood + Wardrobe_Wood + Fan_Standing một góc; TV_CRT đối diện Sofa_Wood + Table_Tea; Kitchen_Counter + Fridge_Small sát tường gạch; Altar_Wall cao 1,7 m trên tường chính; Calendar_Wall, Mirror_Small rải tường; Curtain_Door ở cửa trong.

## ĐỒ MỚI LÔ 2 XONG (bến xe, 2026-12-26 15:19)
Kit giờ có 126 mảnh. Verify ĐẠT, sổ ĐẠT. Ảnh: `processed/previews/environment/sheet_7_ben_xe.jpg`. Script: `env_pieces_station.py`.
Socket `Light`: Floodlight_Tripod (đèn spot trắng lạnh, chiếu +Z, chúc nhẹ xuống), Shelter_Waiting (bóng hỏng, có thể để tắt).
- `Bench_Waiting` 2.19 x 0.82 x 0.59 m, tam giác 1828/754/302, có va chạm. Dãy bốn ghế chờ tôn dập nối dài 2,2 x 0,6 x 0,85 m; một ghế đã mất tựa. Mặt ghế M_Env_MetalBlue
- `Luggage_Set` 1.96 x 0.91 x 1.4 m, tam giác 1526/822, không va chạm. Hành lý bỏ lại, rải 2 x 1,4 m, cao 0,75 m: hai vali, balo, hai túi dứa sọc, quần áo vung ra. Không va chạm
- `Ticket_Booth` 2.16 x 2.52 x 1.91 m, tam giác 1910/558/378, có va chạm. Quầy vé tôn 2 x 1,5 x 2,5 m, cửa kính tối có khe đưa vé, bảng giờ chạy, giấy HẾT VÉ; mái đua tới 2 x 1,9 m. Cửa sau đóng
- `Shelter_Waiting` 6.1 x 2.93 x 2.28 m, tam giác 2618/580/352, có va chạm. Mái chờ khung sắt 6 x 2,2 m, cao 2,55 đến 2,9 m, lợp tôn, lưng có vách thấp. Va chạm: bốn cột và vách lưng; mái chỉ để nhìn. Ghế Bench_Waiting đặt riêng ở z = -0,3 m, x = ±1,5 m
- `Sandbag_Wall_2m` 2.08 x 1.05 x 1.0 m, tam giác 3556/1516/596, có va chạm. Tường bao cát 2 x 0,65 x 1,05 m, nối dài được; đủ cao để núp khi ngồi
- `Floodlight_Tripod` 1.45 x 2.19 x 0.94 m, tam giác 956/526/208, có va chạm. Đèn pha công trường hai đầu trên chân ba, cao 2,15 m, chân xòe bán kính 0,6 m. Mặt đèn là M_Env_GlowFlood; đổi khe này sang M_Env_Swatch khi mất điện. Va chạm chỉ ở trụ giữa
- `Generator_Portable` 1.18 x 0.59 x 0.7 m, tam giác 1088/452/280, có va chạm. Máy phát điện xách tay 0,75 x 0,55 x 0,6 m, khung ống, không nhãn; đi cùng Floodlight_Tripod
- `Clothesline` 3.33 x 1.95 x 0.5 m, tam giác 1768/592/236, không va chạm. Dây phơi 3 m giữa hai cọc sắt cao 1,95 m, có áo, quần, khăn, ga. Vải nhìn được hai mặt; không va chạm
- `Barricade_Furniture` 3.11 x 1.76 x 1.43 m, tam giác 1740/800, có va chạm. Chướng ngại 3,2 x 1,2 x 1,75 m dựng từ tủ đổ, bàn lật, ghế, xe đẩy hàng, ván đóng ngang; hai mặt nhìn được. Va chạm hai khối: cao 1,2 m, phần tủ cao 1,7 m
Chạy lại toàn bộ: thêm `python -I tools/blender/env_textures_home.py` trước bước 3 (ghi `.tmp/env-work/home.json` mà bước 3 cần).
