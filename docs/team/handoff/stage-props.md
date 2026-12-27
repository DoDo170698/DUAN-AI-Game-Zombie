STAGE PROPS K01 SẴN SÀNG

Nhóm 1 (Tiệm Tạp Hóa), 26/12/2026. Người nhận: d2. Nhóm 2 (P04, P05) ghi thêm ở cuối tệp khi xong.

## Tệp
- `D:\DuAn\DUAN-AI\Game-Zombie\.tmp\asset-work\stage\k01\`: `MS_Env_K01_*.fbx` (38 tệp), `T_Env_K01_{BC,N,MOS}.png` 2K, `k01.json` (tam giác, vật liệu, khung bao, `localPosition` của từng phần, hộp va chạm; hệ Unity).
- Ảnh cùng thư mục cha: `preview_K01_corner.png`, `preview_K01_interact.png` (Blender, không phải Unity).

## Ghép phần
Mỗi món gồm tệp thân và các phần đuôi `_Goods`, `_Glass`, `_Light`, `_Leaf`... Đặt mọi phần cùng gốc, trừ phần có `localPosition` khác 0 (cần gạt, đèn báo, cánh quạt).

## Vật liệu (6)
| Tên | Thiết lập |
|---|---|
| `M_Env_K01` | MỚI. Lit, BC sRGB, N kiểu OpenGL, MOS như bộ kit (R kim loại, G AO, A độ nhẵn) |
| `M_Env_K01Glow` | MỚI. BC làm cả Base và Emission map, cường độ khoảng 3, GI Baked. Bảng tên và vách trong tủ mát. Cúp điện thì đổi sang `M_Env_K01` |
| `M_Env_GlassClear` | MỚI. Lit trong suốt, màu (0,8 0,9 0,9), alpha 0,1, độ nhẵn 0,95, không đổ bóng, không nướng |
| `M_Env_Swatch`, `M_Env_MetalGrey`, `M_Env_GlowRed` | có sẵn |

## Nướng sáng
- Phần có `lightmapUV: true` có UV2 riêng, đã kiểm không chồng nhau.
- `_Goods`, `_Glass`, `_Light`, cánh cửa, dây gói và món nhỏ KHÔNG có UV2: dùng Light Probe, tắt Contribute GI. Hàng quá nhiều mặt nhỏ, nướng lightmap chỉ tốn chỗ.
- Đèn gợi ý: điểm trắng lạnh trước tủ mát (cao 1,2 m, tầm 2,5 m), điểm đỏ trong `MS_Env_Shrine` (cao 0,32 m, tầm 2 m).

## Cần biết
- Gốc kệ và tủ mát là GIỮA CHÂN (khớp `p.Obstacle`): lưng kệ ở -0,4 m, lưng tủ ở -0,35 m.
- Cửa cuốn: cánh trượt lên 2,4 m sẽ chui qua trần 3 m. Đề nghị co `_Leaf` theo Y về mép trên (gốc cha ở 2,4 m, scale Y 1 về 0,05), nhìn như cuốn vào hộp. Dây xích ở phía trong phòng (-Z).
- Thùng đạn: đặt hộp đạn của game ở y = 0,20, rộng tối đa 0,3 m.
- Biển chọn đường: mặt chữ ngả sau 12 độ, rộng 0,52, cao 0,36, chân mặt ở y = 0; chừa hai góc trên cho băng keo.
- `_Lever` quay quanh trục X tại gốc: 0 độ là lên (ngắt), khoảng 130 độ là xuống (đóng). Dấu của góc phải thử trong Unity.
- `Shelf_Wall_B_Goods` chỉ có 2 mức LOD, mức 1 là tấm phẳng: chuyển từ khoảng 12 m trở lên.
- Bàn thờ: `MS_Env_Shrine` sẵn có, theo điều kiện lead đã chốt.

## Danh sách K01 (ngân sách phòng 60.000)
| Món | Tam giác theo LOD | Gốc | Ghi chú |
|---|---|---|---|
| `K01_Shelf_Wall_A` | thân 974/606; _Goods 4496/2468/662 | giữa chân; lưng ở -0,4 m | Kệ sắt treo tường 4 x 0,8 x 2,4 m; hàng là tệp riêng, đặt cùng gốc |
| `K01_Shelf_Wall_B` | thân 974/606; _Goods 1438/310 | giữa chân; lưng ở -0,4 m | Kệ sắt treo tường 4 x 0,8 x 2,4 m; hàng là tệp riêng, đặt cùng gốc |
| `K01_Shelf_Island` | thân 196; _Goods 1416/1016/258 | giữa chân | Kệ thấp hai mặt 2 x 0,8 x 1,3 m, nhìn qua được |
| `K01_Cooler` | thân 520/240; _Light 6; _Goods 4340/1172/308; _Glass 2 | giữa chân; lưng ở -0,35 m | Tủ mát 0,8 x 0,7 x 1,9 m. _Light là mặt phát sáng (bảng tên và vách trong); tắt điện thì đổi vật liệu sang M_Env_K01 |
| `K01_Counter` | thân 548/228; _Goods 1042/618/124; _Glass 4 | giữa chân; mặt trước (khách) là +Z | Tủ kính quầy 2 x 1 x 0,8 m, hai cái ghép cạnh nhau khít; mặt trên phẳng ở 0,80 |
| `K01_RollerDoor` | _Frame 260/188; _Leaf 636/324/12; _Chain 1880/248/104 | giữa chân cửa, tâm bề dày | Lối cửa 2,0 x 2,4 m, dày 0,14 m. _Leaf trượt lên 2,4 m; ray và hộp cuốn đứng yên. Dây xích ở phía trong phòng (-Z) |
| `K01_RouteSign` | thân 18 | giữa chân | Bìa đứng 0,52 x 0,36 m ngả sau 12 độ, mặt trước để trống và phẳng cho chữ của giao diện; mặt chữ bắt đầu từ y = 0, z = 0 |
| `K01_Breaker` | thân 262/102; _Lever 156; _Lamp 56 | lưng trên tường, tâm trục cần gạt; đặt cao 1,2 m | _Lever quay quanh trục X tại gốc của nó: 0 độ là hướng lên (ngắt), +130 độ là gạt xuống (đóng). _Lamp là vật liệu riêng để đổi màu |
| `K01_Medicine` | thân 164 | giữa lưng, trên mặt tường; tâm tủ, đặt cao 1,5 m | Tủ thuốc treo tường 0,46 x 0,16 x 0,58 m |
| `K01_AmmoCarton` | thân 126 | giữa đáy; hộp đạn của game đặt ở y = 0,20 (mặt lót), rộng tối đa 0,3 m | Thùng mì mở nắp 0,46 x 0,3 x 0,34, bên trong lót gói mì, chừa chỗ cho hộp đạn 0,3 m |
| `K01_Sachets_A` | thân 106 | móc treo ở đỉnh; dây rủ xuống 2 m, nhìn được hai mặt |  |
| `K01_Sachets_B` | thân 106 | móc treo ở đỉnh; dây rủ xuống 2 m, nhìn được hai mặt |  |
| `K01_Sachets_C` | thân 106 | móc treo ở đỉnh; dây rủ xuống 2 m, nhìn được hai mặt |  |
| `K01_Sachets_D` | thân 106 | móc treo ở đỉnh; dây rủ xuống 2 m, nhìn được hai mặt |  |
| `K01_Sachet_Rail` | thân 594/162 | giữa thanh treo; đặt cao 2,3 đến 2,5 m | Thanh sắt 1,2 m treo sẵn chín dây gói dài ngắn khác nhau, một lần vẽ |
| `K01_Scale` | thân 442/250/156 | giữa đáy | Cân đồng hồ 10 kg, 0,3 x 0,28 x 0,42 m |
| `K01_Hammock` | thân 800/418/236 | giữa đáy | Võng xếp khung sắt 2,1 x 0,75 x 1,05 m. Chừa lối đi 1,6 m bên cạnh; không nên cho va chạm |
| `K01_PriceBoard` | thân 58 | giữa lưng, trên mặt tường; đặt cao 1,6 m | Bảng giá phấn 0,6 x 0,8 m |
| `K01_Card_NoCredit` | thân 16 | giữa lưng, trên mặt tường hoặc cạnh kệ | Bìa viết tay 0,42 x 0,25 m treo dây |
| `K01_Card_TakeFree` | thân 16 | giữa lưng, trên mặt tường hoặc cạnh kệ | Bìa viết tay 0,42 x 0,25 m treo dây |
| `K01_Fan_Wall` | thân 1058/474/322; _Blades 104 | giữa đế, trên mặt tường; đặt cao 2,1 m | Quạt treo tường; _Blades quay quanh trục Z của nó |
| `K01_CalendarBloc` | thân 44 | giữa lưng, trên mặt tường; đặt cao 1,7 m | Lịch bloc 0,24 x 0,34 m trên tấm bìa đỏ; tháng Mười, ngày 26 |
| `K01_Clock` | thân 188 | tâm, trên mặt tường; đặt cao 2,2 m | Đồng hồ treo tường 0,32 m, kim chết ở 10 giờ hơn |
| `K01_Rice_Open` | thân 1054/668/402 | giữa đáy | Ba bao mở miệng (gạo, đậu, nếp) có lon sữa đong gạo và bìa giá, 1,35 x 0,5 x 0,6 m |
| `K01_Cartons` | thân 70 | giữa đáy | Chồng thùng mì 1,1 x 0,4 x 1,05 m, đặt góc phòng |

Tổng một bản mỗi món: 24382 tam giác LOD0.

## Dòng sổ giấy phép (nháp, bảng "Tự làm"; chưa ghi vào sổ)
| Tệp | Nguồn | Ngày | Ghi chú |
|---|---|---|---|
| `MS_Env_K01_*.fbx` | `tools/blender/stage_lib.py`, `stage_k01.py` | 2026-12-26 | Tự dựng, không dùng lưới bên thứ ba |
| `T_Env_K01_{BC,N,MOS}.png` | `tools/blender/stage_textures.py` (chữ vẽ bằng font TPA-117, TPA-118) | 2026-12-26 | Không có ảnh do AI sinh; script do Claude viết |

## Chưa kiểm
Chưa mở trong Unity, chưa đo draw call. Tên hàng tự bịa, chưa tra cứu nhãn hiệu đã đăng ký.

# STAGE PROPS STREET (P04 + P05) SẴN SÀNG

- Thư mục `D:\DuAn\DUAN-AI\Game-Zombie\.tmp\asset-work\stage\street\`: `MS_Env_St_*.fbx` (36 tệp), `T_Env_Street_{BC,N,MOS}.png` 2K, `street.json`. Chép vào dự án: `python -I tools/blender/stage_unity_export.py Street`.
- Hai mảnh dùng chung một bộ và một atlas. Nhãn do họa sĩ vẽ (`.tmp/handoff/street-labels.md`).
- Vật liệu mới: `M_Env_Street`, `M_Env_StreetGlow` (hộp đèn bia). Còn lại có sẵn: Swatch, Home, TileWhite, TinGrey, MetalGreen, GlassDark, GlowWarm, GlowSodium, và `GlassClear` của K01.
- Khớp chỗ cũ: `St_HuTieu_Cart` thay `Stall` ở P05 (va chạm 2,4 x 1,2 x 1,2; mái tới 2,15 m chỉ để nhìn); `St_Wash_Basin` thay `Barrier 1` ở P04 (quay 90 độ); hai bàn nằm trong khung `FoldingTable`.
- `St_HuTieu_Cart`: UV2 chỉ lấp 14 % vì nan hoa và khung; nên để Light Probe thay vì nướng.
- Xe máy: ba màu cùng lưới với `Motorbike_Street`. Đậu chéo thì xoay 60 đến 70 độ, cách 0,62 m. Mỗi chiếc 4.762 tam giác ở LOD0.
- `_Ember` (bếp than, bếp nướng) là phần rời: tắt lửa thì ẩn. Đèn gợi ý: điểm cam tầm 1,5 m.
- `St_Stencil_Ads`: tốt hơn là làm decal với `street\masks\stencil_ads.png`.
- Mặt chữ của biển treo tường nằm trên +Z; gốc ở lưng.
- Ảnh: `preview_P04.png`, `preview_P05.png` ở thư mục cha (Blender).

| Món | Tam giác theo LOD | Gốc | Ghi chú |
|---|---|---|---|
| `St_HuTieu_Cart` | thân 4712/2174/754; _Food 1808/548/264; _Glass 6; _Lamp 28 | giữa chân; mặt bán hàng (biển) là +Z | Xe hủ tiếu 2,4 x 1,2 m, thân cao 1,2 m, tủ kính và mái tôn tới 2,15 m; thay Stall của P05. _Lamp là đèn tuýp nhỏ dưới mái |
| `St_Table_Beer` | thân 1004/450/254 | giữa đáy | Bàn nhựa thấp 0,75 x 0,62 x 0,5 m: chai bia, chén ốc, thực đơn ép nhựa; chai đổ một chai |
| `St_Table_HuTieu` | thân 936/510/108 | giữa đáy | Bàn nhựa xanh cùng cỡ: ba tô hủ tiếu bỏ dở, ống đũa, hũ sa tế |
| `St_Grill` | thân 1426/916/340; _Ember 260/140 | giữa đáy | Bếp nướng than 1,0 x 0,36 x 0,85 m có xiên và chân gà. _Ember là than đỏ (M_Env_GlowSodium), tắt bếp thì ẩn |
| `St_Beer_Crates` | thân 1280/288/216 | giữa đáy | Chồng ba két bia 0,46 x 0,36 x 0,82 m, két trên cùng còn vỏ chai |
| `St_Beer_Crates_Wide` | thân 2648/776/584 | giữa đáy | Tường két bia 1,35 x 0,36 x 0,82 m, che được khi ngồi |
| `St_Menu_Board` | thân 156 | giữa đáy | Bảng thực đơn chữ A 0,62 x 0,6 x 1,05 m, đứng trên vỉa hè |
| `St_Sign_Quan` | thân 198 | giữa lưng, trên mặt tường; đặt cao từ 2,7 m | Biển quán 2,4 x 0,6 m khung sắt |
| `St_Sign_Bia` | thân 200/72; _Light 4 | giữa lưng, trên mặt tường; đặt cao từ 2,6 m | Hộp đèn bia vẫy hai mặt 0,7 m, vuông góc với tường. _Light là hai mặt phát sáng (M_Env_StreetGlow) |
| `St_Parasol` | thân 440/300/210 | giữa đáy | Dù quảng cáo tám múi, tán 2,5 m, cao 2,5 m, chân bê tông; không va chạm phần tán |
| `St_Motorbike_Blue` | thân 4762/2164/790 | giữa đáy | Motorbike_Street sơn xanh dương, để hàng xe đậu không giống nhau; đầu xe hướng +X. Đậu chéo: xoay 60 đến 70 độ, cách nhau 0,62 m |
| `St_Motorbike_Black` | thân 4762/2164/790 | giữa đáy | Motorbike_Street sơn đen, để hàng xe đậu không giống nhau; đầu xe hướng +X. Đậu chéo: xoay 60 đến 70 độ, cách nhau 0,62 m |
| `St_Motorbike_White` | thân 4762/2164/790 | giữa đáy | Motorbike_Street sơn trắng, để hàng xe đậu không giống nhau; đầu xe hướng +X. Đậu chéo: xoay 60 đến 70 độ, cách nhau 0,62 m |
| `St_Wash_Basin` | thân 894/472/270 | giữa chân; mặt trước +Z | Bể nước giặt chung 3 x 0,6 m, thành cao 0,8 m, vòi tới 1,2 m, ốp gạch men trắng; thay Barrier 1 của P04 (quay 90 độ). Hộp va chạm 1,2 m |
| `St_Coal_Stove` | thân 1278/564/320; _Ember 12 | giữa đáy | Bếp than tổ ong 0,34 m với ấm nhôm, ba viên than bên cạnh, kẹp than. _Ember là miệng lò đỏ (M_Env_GlowSodium) |
| `St_Bicycle` | thân 2730/1510/682 | giữa đáy; đầu xe hướng +X | Xe đạp đòn dông cũ có giỏ và baga, 1,75 x 0,55 x 1,05 m, dựng chân chống nghiêng 6 độ. Không nên cho va chạm |
| `St_Drying_Rack` | thân 1052/404/152 | giữa đáy | Giàn phơi inox xếp 1,5 x 0,6 x 1,45 m có móc áo và đồ phơi. Vải nhìn được hai mặt; không va chạm |
| `St_Meter_Row` | thân 974/314/220 | giữa lưng, trên mặt tường; đặt cao 1,75 m | Dãy sáu công tơ điện của sáu phòng, bảng gỗ 1,9 x 0,55 m |
| `St_Room_1` | thân 12 | giữa lưng, trên mặt tường; đặt cao 2,05 m cạnh cửa hoặc trên cửa | Biển số phòng 0,24 x 0,16 m |
| `St_Room_2` | thân 12 | giữa lưng, trên mặt tường; đặt cao 2,05 m cạnh cửa hoặc trên cửa |  |
| `St_Room_3` | thân 12 | giữa lưng, trên mặt tường; đặt cao 2,05 m cạnh cửa hoặc trên cửa |  |
| `St_Room_4` | thân 12 | giữa lưng, trên mặt tường; đặt cao 2,05 m cạnh cửa hoặc trên cửa |  |
| `St_Room_5` | thân 12 | giữa lưng, trên mặt tường; đặt cao 2,05 m cạnh cửa hoặc trên cửa |  |
| `St_Room_6` | thân 12 | giữa lưng, trên mặt tường; đặt cao 2,05 m cạnh cửa hoặc trên cửa |  |
| `St_Sign_Tro` | thân 46 | giữa lưng, trên mặt tường; đặt cao từ 2,5 m | Biển cho thuê phòng 1,2 x 0,6 m |
| `St_Rules_Tro` | thân 12 | giữa lưng, trên mặt tường; đặt cao 1,6 m | Nội quy nhà trọ 0,45 x 0,6 m |
| `St_Stencil_Ads` | thân 2 | giữa lưng, trên mặt tường; đặt cao 1,4 m | Mảng quảng cáo khoan cắt phun tường 0,9 x 0,68 m; nên dùng làm decal với masks/stencil_ads.png |
| `St_Room_Door` | thân 266/124 | chân bản lề; cánh mở áp vào tường, mặt trong quay ra +Z, cánh trải về +X của Blender | Cánh cửa sắt phòng trọ 0,8 x 2,35 x 0,04 m, đặt hai bên lối 1,6 m, mở ép sát tường; không va chạm |
| `St_Window_Grille` | thân 2194/1474 | giữa cửa sổ, trên mặt tường; đặt tâm cao 1,55 m | Song hoa sắt 1,3 x 1,2 m trước cửa lá sách khép: chỉ để nhìn, dán lên tường phòng trọ |
| `St_Slippers` | thân 480 | giữa đáy | Bốn đôi dép trước cửa phòng, 0,9 x 0,5 m; không va chạm |

Tổng một bản mỗi món: 39404 tam giác LOD0.

Dòng sổ (nháp): `MS_Env_St_*.fbx` từ `tools/blender/stage_street.py`, tự dựng; `T_Env_Street_*.png` từ `tools/blender/stage_street_textures.py` và `tools/art/street_labels.py`, chữ vẽ bằng font TPA-117, TPA-118, TPA-119 (TPA-119 còn "Chờ duyệt" trong sổ), không có ảnh do AI sinh.

Đã kiểm (K01 và Street): đọc ngược 74 FBX khớp tam giác, khung bao, vật liệu; UV2 không chồng; dựng ảnh có ẩn mặt sau, không thấy mặt ngược. Chưa kiểm trong Unity.
