ROGUE LEVEL SẴN SÀNG GỘP
Mã đủ, biên dịch sạch (Editor, TestsEdit, TestsPlay, csc ngoài Unity, 21:25). `ProjectBuilder.BuildAll` tự dựng hết: đã thêm một dòng `LevelRogueBuilder.Build();` ngay sau `LevelBuilder.Build();`. Không còn thiếu gì. Bản sáng nướng được giữ ("Kept the baked environment").
**Phải có trước khi dựng:** thư mục `Art/Characters/Zombies/Special_Mannequin/` với `T_Special_Mannequin_{BC,N,MOS}.png` (đã để sẵn; nếu ghế d1 cũng có thì lấy bản của d1, cùng tên là được).

## Tệp mới (trong `Assets/GameZombie/`, kèm `.meta`)
- `Scripts/Editor/LevelRogueBuilder.cs`, `LevelRogueCheck.cs`, `Art/LevelRogueShots.cs`; `Scripts/Client/Views/Level/{LevelLayoutView,CabinetView}.cs`; `Tests/EditMode/Level/LevelRogueTests.cs` (6 test, RT-10). Sửa: `Scripts/Editor/ProjectBuilder.cs` (1 dòng), `Art/KeyArt.cs` (bỏ qua mô hình `Special_*`).
- `Art/Environment/Rogue/`: `MS_Env_RogueLocker_{Body,DoorL,DoorR,Lamp}.fbx`, `T_Env_RogueLocker_{BC,N,MOS}.png`, `MS_Env_Mannequin_{A..D}.fbx`. Vật liệu tự sinh: `M_Env_RogueLocker`, `M_Env_Mannequin`.
- Dự án chính đã có: `tools/blender/rogue_props.py`, `rogue_textures.py`; sổ giấy phép đã sửa sẵn (TPA-084 thêm nơi đặt, 2 dòng tự làm), check-ledger 0 lỗi. Đừng chép `Scenes/*` từ rogue-gfx, để bản dựng tự sinh.

## Đã nhìn thấy (`.tmp/shots/rogue1`, 34 ảnh, Unity 21:20)
Tủ đóng / chờ / mở ở hai cổng, cỡ 15 m; 3 nhóm vật cản; 8 ma-nơ-canh (số 0 ảnh bị sạp che); 8 chỗ vật phẩm đều nằm trên mặt bàn, ghế, sạp. Đường đi dài thêm 4,9 / 6,6 / 7,1 m.
## CHƯA nhìn thấy, CHƯA chạy
- Bốn chỗ sửa sau lượt đó: đèn tủ (dùng vật liệu đèn xanh, giảm hắt lên tường), ma-nơ-canh 1 dời khỏi thùng giấy, xích lô nhóm 1 dời 0,8 m vì chừa chưa đủ 1,6 m, bộ kiểm nay bỏ qua cánh cổng đóng (trước đó báo sai "không có đường" sau cổng 1).
- `LevelRogueTests` chưa chạy lần nào: chạy EditMode sau khi dựng. Lỗi bố cục in ra `Rogue problem ...` trong log, không làm hỏng bản dựng.
- Hoạt ảnh mở cửa trong trận thật, FPS và số lệnh vẽ.
Chụp lại: `-executeMethod GameZombie.Editor.LevelRogueShots.Capture`, biến `GZ_SHOTS`.

## Cần biết
- Tượng dùng URP Lit cùng texture, vì `GZ_ZombieLit` đọc xương từ buffer nên không vẽ được lưới tĩnh. Cần đặt cạnh con sống so màu.
- Lỗi có sẵn: `M_Env_Interact` mất phát sáng (cờ GI `None` làm URP xóa `_EMISSION`), nên vạch ở công tắc cổng không sáng. Tệp nguồn thuộc băm nướng, chưa sửa.
