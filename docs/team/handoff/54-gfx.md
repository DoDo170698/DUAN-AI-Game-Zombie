# 5.4: phần hình trong trận của Câu Điện, Gánh và Loa Mồi (ghế d1, trước là fpv)

Cây `.tmp/ws/spec`. Đường dẫn mã tính từ `Assets/GameZombie/`. Cập nhật 14:48. **CHƯA mở Unity lần nào.** Ảnh dựng thử ngoài Unity, bằng mã, mô hình và clip thật nhưng bộ vẽ nhỏ của tôi: `D:/DuAn/DUAN-AI/Game-Zombie/.tmp/fpv/special54/look/out/cable.jpg` và `porter.jpg` (hàng = lúc, cột = 2,6 / 8 / 25 m). Bản gốc của mọi tệp đã sửa: `.tmp/fpv/special54/before/`.

## 1. Gộp vào `next`: đã đủ
Đối chiếu lúc 14:47: cả 9 tệp tôi đổi sau `base-spec1+` đã nằm trong `next` (lead gộp 14:45:17), dòng nối thẻ D6 `_props?.ShowDecoy(…)` cũng đã có trong `ZombieRenderer.DrawFrame`. Sau đó tôi không đổi tệp mã nào nữa.

Thay đổi của lần gộp cuối:

| Tệp | Vì sao |
|---|---|
| `Scripts/Editor/Art/ZombieAnimBaker.cs` | Vá đùi và bắp tay của 7 clip mới (mục 1b). Không có nó thì tay Gánh lệch đòn 12 đến 13 cm |
| `Scripts/Client/Views/Zombies/ZombieAnimator.cs` | Đang đứng yên mà gồng thì đòn không còn giật 4 độ trong một khung |
| `Scripts/Client/Views/Specials/ArcMesh.cs`, `CableArcs.cs`, `Art/Shaders/Zombie/GZ_Arc.shader` | Tia mảnh và gãy khúc hơn, thân Câu Điện không còn bị cháy trắng; vệt quét là dải đứng, mờ dần ở hai mép |
| `PorterLoad.cs`, `LooseGoods.cs`, `LooseHelmets.cs` | Thúng rơi thì đổ nghiêng và tràn hàng ra; trạng thái hay sự kiện tới trước đều chỉ đổ một lần (bản cũ có thể rơi hai đòn); thúng bớt văng khi dừng gấp để sát chỗ đạn trúng |
| `Tests/EditMode/CablePorterViewTests.cs` | Chết khi còn đủ hai thúng: 13 món thay cho 3 |

## 1b. Lỗi gốc trong công cụ làm clip (ghế mô hình)
`tools/blender/special_clips.py`, `Rig.solve`: `self.two(limb, H[n], …)` tính đúng góc của đùi và bắp tay nhưng `D[n]` đã gán trước đó, nên hai xương này giữ hướng của hông và vai. Trong Blender gối, khuỷu vẫn đúng chỗ (vị trí riêng), còn `ZombieAnimBaker` chỉ giữ góc xoay. Sửa tận gốc: sau mỗi lời gọi `self.two(…)` thêm `D[n], H[n] = limb[n]`. Không cần xuất lại cho 5.4: bản vá trong `ZombieAnimBaker` lấy góc từ vị trí gối và khuỷu, và vẫn đúng nếu sau này xuất lại.

**Các clip cũ cũng bị, chưa đổi**: Bảo vệ và Kẹo Kéo có gối lệch 17 đến 60 cm, khuỷu 3 đến 36 cm, tức là đùi không vung khi đi. Bật vá cho chúng bằng một chỗ trong `ZombieAnimBaker.Load`:
`source.Motion < ZombieMotion.CableCharge ? null` -> `source.Body == null ? null`.
Tôi đã nướng thử ngoài Unity trên bản sao: không lỗi (`GuardPatrol` đầu lệch 7,5 cm). Đề nghị bật trong cùng lượt nướng của 5.4 rồi xem ảnh Bảo vệ và Kẹo Kéo; không ưng thì trả lại dòng cũ.

## 2. Chép asset (nguồn -> đích)
Gốc nguồn `.tmp/asset-work/special/`. Lấy bản mới nhất, chép cả FBX lẫn texture (bản 2 đã đổi UV). Mới nhất lúc 14:45: `T_Special_Porter_*` 14:39, `T_Special_Cable_*` 14:33, `A_Special_Porter_Empty.fbx` 14:29. Ảnh và số đo trong tệp này dùng đúng các bản đó.

| Nguồn | Đích |
|---|---|
| `Special_Cable/MS_Special_Cable.fbx`, `T_Special_Cable_{BC,N,MOS,ID,E}.png` | `Assets/GameZombie/Art/Characters/Zombies/Special_Cable/` |
| `Special_Porter/MS_Special_Porter.fbx`, `T_Special_Porter_{BC,N,MOS,ID}.png` | `Assets/GameZombie/Art/Characters/Zombies/Special_Porter/` |
| `Special_Porter/MS_Special_Porter_{Pole,Basket_Front,Basket_Back,Basket_Front_Broken,Basket_Back_Broken}.fbx` | cùng thư mục |
| `Special_Porter/MS_Special_Porter_Piece_{Shard,Rim,Cabbage,Gourd,Tomato,Bananas}.fbx` | cùng thư mục |
| `Special_Porter/T_Special_Porter_Props_{BC,N,MOS,ID}.png` | cùng thư mục |
| `Clips/A_Special_Cable_{Charge,Discharge,Dying}.fbx` | `Assets/GameZombie/Art/Animations/Zombies/` |
| `Clips/A_Special_Porter_{Carry,Brace,Sweep,Empty}.fbx` | `Assets/GameZombie/Art/Animations/Zombies/` |

Tệp `.json` không chép. Không cần `.meta`: Unity tự tạo, thiết lập nhập do `ZombieAssetImport` đặt theo tên và thư mục (có giữ kênh alpha của `T_Special_Cable_ID`). Thiếu tệp nào thì `ZombieArtBuilder.Build` báo lỗi có tên tệp.

## 3. Chạy trong Unity (theo thứ tự)
1. Dựng hình và chụp, một lệnh (cần card màn hình, không `-nographics`; hàm tự gọi `ZombieArtBuilder.Build`, có nướng lại hoạt ảnh zombie, không đụng ánh sáng và không lưu cảnh):
   `Unity.exe -batchmode -quit -projectPath . -executeMethod GameZombie.Editor.SpecialShots.Capture -logFile Logs\special54.log`
   Trong Editor: menu `GameZombie/Pictures of the Cable Thief and the Porter`. Biến môi trường `GZ_SHOTS` đổi thư mục, `GZ_STAGE` đổi màn (mặc định `Stage_P01_P02`).
   Ra `.tmp/shots/special54/`: 54 ảnh (18 lúc x 2,6 / 8 / 25 m) và ba tờ gộp. **Xem trước ba tờ này**: `sheet-cable.jpg` (đuổi, nạp sớm, nạp cuối, phóng, giật lúc chết, vụ phóng, bản giảm chớp sáng), `sheet-porter.jpg` (gánh đi, gồng, quét đầu, quét cuối, vỡ một thúng, 2 giây sau, vỡ hai thúng, chết), `sheet-decoy.jpg` (sẵn sàng, đang kêu, hết pin). Log mỗi ảnh có số vật, số điểm sáng, ms mỗi khung.
   Khói, bụi, tia lửa là hạt nên chỉ thấy trong game, không có trong ảnh.
2. Test EditMode: `CablePorterViewTests` (mới), `SpecialZombieViewTests`, `ZombieHeadwearTests`.
3. Trong game: `-gz-special cable`, `-gz-special porter`.

## 4. Người chơi thấy gì
**Câu Điện** (xanh lạnh (0,36; 0,64; 1), cùng màu viền màn hình khi bị giật)
- Đi: thỉnh thoảng một tia nhỏ ở đầu dây; đầu dây, móc, công tơ sáng yếu. Đèn đường trong 9 m tối đi rồi sáng lại, tối đa 1,8 lần/giây.
- Nạp 1,2 s: tia quanh hai tay dày dần từ 1 lên 8 nhánh, nối hai đầu dây, có đèn thật sáng dần. Bị đẩy thì tắt trong 0,4 s.
- Phóng: mỗi `ShockArc` là một tia gãy khúc nhảy theo mắt xích, có nhánh phụ, tắt dần 0,35 s, không chớp lại.
- Chết: vòng báo 3 m trên đất trong 0,6 s, viền ngoài đứng yên, vành trong bò ra tới viền đúng lúc phóng; rồi vụ phóng tỏa ra 3 m.
- "Giảm chớp sáng": không chập chờn, tia mờ hơn, đèn đường chỉ tối đi một lần rồi giữ nguyên.

**Gánh**: đòn bám `Spine2`, tay phải nắm đòn, lúc gồng nắm cả hai tay và khuỵu gối; hai thúng đung đưa như con lắc theo nhịp bước, văng ra lúc quét. Vỡ từng thúng theo `Param2`: thúng rách còn treo hai quai, 6 hoặc 4 món văng ra rồi nằm lại 28 giây; đòn nghiêng về phía còn thúng. Vỡ cả hai: đòn và hai thúng rách rơi xuống, đổ nghiêng, chuyển sang `Porter_Empty`. Chết khi còn thúng: thúng đổ, hàng tràn ra đất. Tối đa 22 món trên đất, 2 bộ gánh cùng lúc. Quét: dải mờ ấm theo hai thúng và một vòng bụi.

**Loa Mồi**: loa của Kẹo Kéo dựng đứng trên hai bánh nhỏ, lưng quay vào tường gần nhất. `Ready`: một đèn xanh lá đứng yên; `Playing`: dàn đèn theo nhịp, thùng nhún, vòng sóng trên đất; `Spent`: tắt hết.

## 5. Số đo (ngoài Unity, bằng mã thật)
**Trên clip và mô hình thật**, nướng bằng chính `ZombieAnimBaker` của `spec` (`bash .tmp/fpv/special54/look/go.sh prepare|bake|build|draw check`), 14:46: nướng không lỗi.

| Việc | Kết quả |
|---|---|
| Tay phải cách đòn | 0 đến 2 mm ở mọi lúc (trước khi vá: 92 đến 128 mm); test cho phép 100 |
| Thúng trước, sau cách tâm trúng của luật (cầu 34 cm) | đi 11 và 18 cm, gồng 8 và 15, đứng 14 và 20, vừa dừng 13 và 32, vừa quét xong 30 và 22, vừa đi lại 29 và 39 |
| Đầu khi hết thúng cách tâm trúng | 7,6 cm |

**Trên bộ xương giả** (`.tmp/fpv/special54/light`), 14:45: 54 kiểm tra đạt, 0 hỏng.

| Việc | Kết quả |
|---|---|
| Thúng đung đưa khi đi | tới 9,9 cm; như nhau ở 24, 60, 144 khung/giây |
| Quét | 385 đến 386 độ, thúng văng thêm 0,41 đến 0,42 m |
| Vật trên đất | 6 sau thúng trước, 13 sau cả hai, 13 khi chết với đủ thúng, 0 sau nửa phút, không bao giờ quá 22 |
| Số đỉnh của tia | đi 8, nạp đầy 404, sáu mắt xích 848, vòng báo 864, nhiều nhất 1568 trên 2400 |
| Chớp trong một giây bất kỳ | ánh sáng của nó tối đa 1, đèn đường tối đa 3; "giảm chớp sáng": tối đa 1 |
| Cấp phát | 40 byte trong 600 khung |
| Tất cả cùng lúc tệ nhất | 0,23 ms CPU, 10 lệnh vẽ mỗi khung (ngoài thân zombie; máy đang bận việc khác) |

Không thêm từ khóa shader. Một shader mới `GameZombie/Arc` (cộng sáng, không biến thể).

## 6. Tệp
- **Mới** (đều có `.meta`): `Art/Shaders/Zombie/GZ_Arc.shader`; `Scripts/Client/Views/Specials/{SpecialLayout,ArcMesh,CableArcs,PorterArt,LooseGoods,PorterLoad,DecoySpeaker}.cs`; `Scripts/Editor/Art/SpecialShots.cs`; `Tests/EditMode/CablePorterViewTests.cs`.
- **Sửa**: `Scripts/Client/Views/Zombies/{ZombieAnimationAsset,ZombieAnimator,ZombieRenderer}.cs`; `Scripts/Client/Views/Specials/{LooseHelmets,SpecialProps,SpecialZombieArt}.cs`; `Scripts/Client/Vfx/{CombatVfx,SpecialVfx}.cs`; `Scripts/Editor/Art/{ZombieAnimBaker,ZombieSpecialBuilder,ZombieAssetImport}.cs`.
- Sau lượt Unity, các tệp dựng ra (`ZA_*.asset`, `SpecialZombieArt.asset`, vật liệu, lưới, `Animations_Baked.txt`) đổi và phải đi cùng mã: `ZombieMotion` có 7 giá trị mới trước `Count`, bản nướng cũ không dùng được.

## 7. Sổ giấy phép
Tôi không tải gì. Dòng cho hai thân: đã dự thảo trong `54-models.md` (TPA-082, TPA-085). Loa Mồi dùng lại loa và texture xe loa của Kẹo Kéo, không thêm nguồn.

## 8. Lệnh đã chạy (14:44 đến 14:46)
- `bash .tmp/replay-g/csc.sh spec`: cả 7 assembly 0 lỗi (2 cảnh báo cũ ở Editor).
- `bash .tmp/replay-g/text-keys/run.sh` trên `spec`: 183 đạt, 0 hỏng. `bash .tmp/fpv/react/go.sh 20`: 64 đạt, 0 hỏng.
- `git merge-file` vào `next` với gốc `base-spec1+`: 9 tệp, 0 xung đột.
- Từ 13:54 tới 14:01 tôi đã biên dịch trong lúc có khóa `quiet` mà không biết (đã báo lead): số FPS đo trong khoảng đó có thể bị nhiễu.

## 9. Chưa kiểm, cần để ý
- Chưa chạy trong Unity: 11 test trong `CablePorterViewTests`, `SpecialShots.Capture`, khói và bụi (hạt), bóng đổ, fps với 150 zombie.
- Màu và độ sáng của tia trong ảnh thử tính theo công thức bloom, phơi sáng của dự án nhưng do bộ vẽ của tôi; ảnh Unity mới là chuẩn. Chỉnh ở `CableArcs.cs` (`Glow`, độ rộng) và `GZ_Arc.shader`.
- Trong vài phần mười giây sau khi Gánh dừng hoặc đi lại, thúng nhìn thấy lệch tới 39 cm so với tâm trúng: bắn vào mép ngoài có thể trượt. Muốn sát hơn nữa thì hạ `Jerk` trong `PorterLoad.cs` (0,35), đổi lại thúng ít đung đưa.
- `Cable_Charge`: đầu lệch 8,5 cm (mức cho phép 10), bàn chân trượt 28 cm trong 0,3 s đầu, trông như phanh lại.
