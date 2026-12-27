# G6c: đồ đội đầu + dáng chạy của zombie (bản sao `.tmp/ws/chars`, gốc so sánh: G6b đã gộp 16:28)

## Tệp cần gộp (dưới `Assets/GameZombie/`, kèm `.meta`)
- Mới: `Scripts/Client/Views/Zombies/ZombieHeadwear.cs`, `Scripts/Editor/Art/ZombieHeadwearBuilder.cs`, `Tests/EditMode/ZombieHeadwearTests.cs`, cả thư mục `Art/Characters/Zombies/Headwear/` (16 FBX, 3 PNG, `M_Zombie_Headwear.mat`).
- Sửa: `Scripts/Client/Views/Zombies/{ZombieAnimationAsset,ZombieAnimator,ZombieRenderer}.cs`, `Scripts/Editor/Art/{ZombieAnimBaker,ZombieArtBuilder}.cs`, `Art/Shaders/Zombie/GZ_ZombieLit.shader` (đã lấy dòng chớp khi trúng đạn mới của dự án chính, chỉ thêm độ lệch UV).
- Dữ liệu nướng: 4 tệp `Art/Characters/Zombies/*/ZA_*.asset`. Phải đi cùng `ZombieAnimationAsset.cs` vì thứ tự clip đổi.
- Sửa thêm: `Scripts/Client/Graphics/Flashlight.cs` (sửa lại sau khi gộp 18:38: bản đó cháy trắng tường ở gần; lấy bản 18:43 trong `.tmp/ws/chars`).
- KHÔNG gộp: `Tests/PlayMode/*Pictures.cs`, cảnh, ánh sáng, `Art/Environment`.

## Sổ và dựng lại
- Sổ: hai dòng `Zombies/Headwear/*` đã có trong sổ chính, không phải chép. Kiểm lại dòng TPA-146 có `SM_Survivor.asset` (xem G6b.md).
- `BuildAll` tự ghi lại vật liệu và lưới đồ đội trong ZA; tự nướng lại xương nếu số clip không khớp. Cảnh không đổi, không phải nướng sáng.

## Cách chạy
- Zombie thường: nón lá 12%, mũ tai bèo 10%, khẩu trang 12%, mũ bảo hiểm 0% (`ZombieHeadwear.cs`, `Shares`). Lưới và 3 màu mũ còn trong ZA cho con đặc biệt: đặt `Body.Headwear = HelmetRed/Blue/Black`. Chỉ nhập tệp mũ đỏ; xanh và đen dùng lệch UV.
- Năm dáng chạy chọn theo hash id: hai tay duỗi 15%, tay buông 15%, gù 25%, một tay với 20%, lảo đảo 25%. Nhịp theo tốc độ thật và bề ngang ±5% của từng con.
- Bảng xương 4 thân: 1,95 MB trước, 2,35 MB sau.

## Kiểm
- Nướng xương: 0 lỗi, đầu lệch lớn nhất của ba dáng mới 0,076 m (giới hạn 0,10).
- Đèn pin, số mới: cường độ = (d - 0,3)² x (0,45 sát tường đến 0,95 ở xa), d = khoảng cách tới tường, tối đa 13 m, nên cao nhất 153 (bản cũ 420); mặt zombie: 1,3 x d², thấp nhất 2,5. Tầm 25 m, góc 58/14 độ giữ nguyên. Bản gần gấp đôi số này vẫn cháy trắng ở 1,5 m và 8 m (ảnh 18:42); số mới CHƯA có ảnh.
- `InterfaceFlowTests` để lại `"flashlight": false` trong `.tmp/settings.json` (cả dự án chính): mở game trong Editor sẽ tắt đèn pin. Nên xóa tệp đó, và test nên trả lại tệp cũ.
- Biên dịch 0 lỗi. Ảnh đồ đội đầu và dáng chạy: 4/4 lượt chụp chạy xong. EditMode đã chạy trong bản sao chỉ 1 test (`ZombieHeadwearTests`), đạt; bộ đầy đủ CHƯA chạy, lead chạy ở dự án chính.
- Giá của đồ đội đầu: 67 món, 26 lô, 0 byte cấp phát; CPU 8,72 so với 8,75 ms và 10,56 so với 11,40 ms (hai lượt, nhiễu). GPU không đo được trong Editor, phải đo bằng exe.
G6c SẴN SÀNG GỘP
