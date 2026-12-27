# Mô hình zombie đặc biệt, M3 lát 1 (ghế c)

Nơi để: `.tmp/asset-work/special/Special_<Tên>/`. Script: `tools/blender/special_build.py`, `tools/blender/special_textures.py`.
Cùng 23 xương `Bip01` và tư thế nghỉ với thân gốc, 4 LOD, 1 vật liệu, atlas 2K. Đã đọc lại FBX bằng Blender. CHƯA kiểm trong Unity, CHƯA thử với hoạt ảnh nướng.

| Con | Thân gốc | Tam giác LOD0/1/2/3 | Phụ kiện | Tệp |
|---|---|---|---|---|
| Helmet | Male_Adult_05 | 9438/6727/2412/795 | 1602/728/214/96 | `MS_Special_Helmet`, `_Bare`, `_Drop` (tĩnh, 3 LOD) |
| Speaker | Male_Adult_01 | 9546/7074/2643/833 | 2106/1074/444/134 | `MS_Special_Speaker`, `_Broken` |
| Mannequin | Female_Adult_01 | 6700/4602/1917/743 | 1622/762/234/72 | `MS_Special_Mannequin`, 4 tượng `MS_Env_Mannequin_A/B/C/D` (2 LOD, 2900/900) |

## Cho ghế đồ họa
- Texture như zombie: BC (alpha = cắt tóc), N OpenGL, MOS, ID (R da, G vải, B thứ tự máu). Phụ kiện: R = G = 0. Biến thể và mũ rơi dùng chung atlas của con đó.
- `GZ_ZombieLit` đặt cứng `metallic = 0`: tay kéo, khóa, lưới micro sẽ mờ hơn ảnh duyệt. Đọc `maps.r` nếu muốn kim loại.
- `T_Special_Speaker_E` (sRGB, 4 màu theo khối): đèn viền, vòng loa, màn hình; màng loa sáng rất nhẹ. Shader hiện chưa đọc. Ảnh duyệt dùng cường độ 1,6; nháy bằng cách nhân theo thời gian.
- `T_Special_Mannequin_ID` có thêm kênh A = thứ tự mở vết nứt, cùng nghĩa với kênh máu: 1 mở trước, 0 không bao giờ. Gợi ý `open = p > 0 ? smoothstep(1 - p - 0.03, 1 - p + 0.03, id.a) : 0`; màu thịt khoảng `#4A0A0C` đến `#8F1D1A`, độ nhẵn 0,75. Ảnh duyệt dùng p khoảng 0,8. PHẢI nhập texture có alpha, không nén kiểu bỏ alpha.
- Lúc p = 0 chỉ có vài vết nứt tối sẵn trong BC, giống hệt trên tượng thật.
- Tượng A..D ứng với `Pose` 0..3. Góc xoay từng xương ở `special_mannequin.json` (khóa `pose`: trục thế giới Blender, Z lên, mặt trước -Y, áp dụng theo thứ tự). Tượng không có chân đế: có đế thì lộ con sống.

## Cho ghế mô phỏng
- `special_speaker.json`, khóa `speakerHit`: tâm loa ở tư thế nghỉ, độ lệch từ `Bip01 Spine2`, bán kính 0,33 m, nửa cạnh thùng.

## Dòng sổ giấy phép dự thảo
- TPA-083 Male_Adult_05 (Microsoft Rocketbox, MIT): thêm đích `Assets/GameZombie/Art/Characters/Zombies/Special_Helmet/**`. Thay đổi: vẽ lại áo khoác; mũ 3/4, kính vỡ, quai, mũ trùm và hình vẽ tự dựng.
- TPA-082 Male_Adult_01 (Microsoft Rocketbox, MIT): thêm đích `.../Special_Speaker/**`. Thay đổi: vẽ lại áo sơ mi hoa; loa kéo, dây đeo, micro tự dựng.
- TPA-084 Female_Adult_01 (Microsoft Rocketbox, MIT): thêm đích `.../Special_Mannequin/**` và nơi đặt `MS_Env_Mannequin_*`. Thay đổi: bỏ đầu và tóc gốc, nắn tay chân thành nhựa, vẽ lại quần áo; đầu trơn, khớp, khăn gấm, thẻ giá tự dựng.
- Phông chữ thẻ giá "120K": Be Vietnam Pro (OFL), đã có trong bộ phông của dự án.
- Không tải gì mới. Không logo, không thương hiệu.

SPECIAL MODELS SẴN SÀNG
