# 55-dense: làm dày cảnh phố

Cây làm việc: `.tmp/ws/dense` (chỉ có `Scripts` và `Tests`, chép từ `next55` lúc 16:1x ngày 27/12). Không đụng `next55`, `Assets/` chính. CHƯA chạy trong Unity: mọi ảnh dưới đây là ảnh chụp thật của game có vẽ chồng phần mới bằng bộ xem trước ngoài Unity, ánh sáng trên đồ mới chỉ gần đúng.

## Cách gộp (4 việc)
1. Chép `.tmp/ws/dense/Assets/GameZombie/Scripts/Editor/LevelDress*.cs` kèm `.meta` (8 tệp `.cs`, gồm `LevelDressRooms.cs`; chép CẢ bộ cùng lúc, `LevelDressWalls` nay là lớp `partial` hai tệp).
2. `StageBuilder.cs`: MỘT dòng ngay sau `LevelJamBuilder.Add(...)`: `LevelDress.Add(root, plan, rogue.transform, path);`
3. `Art/EnvAssetImport.cs`: 4 chỗ (đã sửa trong cây, `diff` là thấy): `sky ? 4096 : 2048` hai lần, `DressGround` được aniso 8, `T_Env_DressPaper_BC` vào danh sách cutout. Tệp này không nằm trong băm ánh sáng.
4. Chép 8 ảnh từ `.tmp/dense/art/` vào `Assets/GameZombie/Art/Textures/Surfaces/`: `T_Env_DressGround_{BC,N,MOS}.png`, `T_Env_DressPaper_{BC,N,MOS}.png`, `T_Env_DressWindow_BC.png` là mới (Unity tự tạo `.meta`); `T_Env_NightSky_BC.png` (4096x2048) ghi đè ảnh cũ, giữ `.meta` cũ. Chép `.tmp/dense/tex_{dress,paper,window,sky}.py` vào `tools/art/` cho sổ giấy phép.

Công tắc: biến môi trường `GZ_DRESS=overhead,walls,ground,rooms,far` (chọn phần) hoặc `none` (tắt hết). Không đặt = bật hết. Lỗi ở phần nào chỉ ghi `LogError` phần đó; thiếu ảnh nào thì chỉ thiếu vật liệu đó, không làm hỏng bước dựng. Mỗi chặng ghi một dòng log `LevelDress <chặng>: ... meshes, ... triangles, ... pieces`.

## Vì sao không phải nướng lại
- Không tệp nào trong băm ánh sáng bị sửa. `python -X utf8 -I .tmp/next55/light_current55.py . .tmp/ws/dense` (17:28, sau khi có mục 4): 7 cảnh đã nướng CÒN MỚI, 4 cảnh mới PHẢI NƯỚNG như trước, không có tệp mã nào lệch.
- Mọi thứ nằm dưới `Level/Dress` (không dưới `Environment`), dựng lại mỗi lần; không collider, cờ tĩnh = 0, `ReceiveGI.LightProbes`, không đổ bóng. Băm `Plan` chỉ đọc collider dưới `Collision`. NavMesh lấy từ collider nên không đổi.
- Trời mới giữ độ sáng trung bình từng hàng điểm ảnh gần bằng trời cũ (lệch 1-3/255, sát chân trời 8/255), nên probe đã nướng vẫn khớp.

## Có gì
1. **Trên đầu** (`LevelDressWires.cs`): bó dây dọc hai bên hẻm và băng qua đường, hộp nối, cuộn dây thừa, dây xuống công tơ, dây phơi, đồ phơi lan can, bạt, dây bóng đèn. Tất cả cao hơn 2,6 m, trừ cột và dây áp sát tường.
2. **Dọc tường** (`LevelDressWalls.cs`): 19 cụm theo hạt giống của từng đoạn, hai cụm giống nhau không đứng gần nhau: xe máy dựng hàng 1-4 chiếc, xe đạp, quán trà dọn hàng, vá xe, hớt tóc, chậu cây và thùng xốp trồng rau, kệ bình nước 20 lít với bình ga, gạch và bao xi măng, bao rác, bàn thờ ông Địa, két bia, thùng xốp/carton, chậu giặt, ghế bê tông, tre và thang dựng tường, chồng ghế nhựa. Trên tường: tờ dán và chữ phun "khoan cắt bê tông" (số 0000 ..., không có thật), áp phích, số nhà, biển tên hẻm, ống nước, ống nước máy lạnh.
3. **Mặt đường** (`LevelDressGround.cs`): vũng nước tối và bóng (độ nhẵn 0,93) ưu tiên trước biển hiệu và đèn, miếng vá nhựa, vạch sơn mòn, "CHẬM", rãnh thoát nước có nắp bê tông, nắp cống, vệt nước từ ống máy lạnh, vết dầu, vệt bánh xe, rác và lá dồn vào chân tường, đất bẩn sát chân tường.
5. **Phía xa** (`LevelDressFar.cs` + trời): khoảng 30% căn nhà có phòng sáng sau cửa sổ (16 kiểu: rèm, đèn thả, tivi, bàn thờ, quần áo phơi, và hai bóng người đứng im), ăng-ten và chảo trên mái; trời mới có mây mỏng, quầng sáng thành phố, sao lẻ, nhà cao tầng xa có cửa sổ và đèn đỏ.
4. **Trong nhà** (`LevelDressRooms.cs`, công tắc `rooms`): mọi phòng và nhà (không đụng tiệm tạp hóa = phòng an toàn). Tường ốp gạch là bếp: kệ bát đĩa chai lọ, chảo treo, nồi, xô, bình nước, bao gạo, bệ bếp ga (chỉ nơi chưa có bệ bếp). Tường vữa là phòng ở: quần áo treo đinh và dép, bàn học, tủ với tivi (một nửa số tivi còn chạy nhiễu, tự phát sáng), quạt cây, kệ dép, chiếu và chăn gối, ảnh gia đình, đồng hồ, lịch, kệ sách, công tắc và dây điện nổi. Mỗi nhà chỉ một tivi, một quạt, một bếp, một đồng hồ. KHÔNG thêm `Light`: `CableArcs` và `BarkVoices` tìm mọi `Light` trong cảnh.
- Xe máy, xe đạp, ghế nhựa, thùng xốp do phần này đặt dùng bản sao vật liệu phủ bụi (`M_Env_<tên>_Dust<phần trăm>`, độ sáng x0,55-0,8, bớt bóng); vật liệu gốc và đồ cũ không đổi. Bảng hệ số: `LevelDress.Shades`.
- Chữ "CHẬM" mòn hơn, quay đúng chiều đi; vạch qua đường xếp đúng chiều. Cần chép lại `T_Env_DressGround_{BC,N,MOS}.png` (vẽ lại 17:18).

## Số (tính bằng bộ xem trước ngoài Unity, chưa phải số đo)
| Chặng | Ô lưới | Đồ bộ mẫu | Tam giác lưới gộp |
|---|---|---|---|
| P01_P02 | 237 | 941 | 344 nghìn |
| P02_P01 | 242 | 1040 | 366 nghìn |
| P04_P02 | 245 | 1166 | 360 nghìn |
| P01_P05 | 230 | 1011 | 302 nghìn |

- Khung nặng nhất trong 27 góc nhìn (chưa trừ phần bị che): `fork` của P02_P01, 86 ô + 25 loại lưới/vật liệu, khoảng 111 lệnh vẽ; nhiều tam giác nhất là `joint-1` của P02_P01, 265 nghìn (LOD0).
- Dưới 2,6 m: đồ dọc tường nhô tối đa 0,449 m, trong nhà 0,406 m, cột điện 0,422 m; đồ mặt đất cao tối đa 1,7 cm. Collider mới: 0.
- Texture thêm khoảng 23 MB VRAM (mặt đất, giấy, cửa sổ, trời 4096x2048), ước tính theo BC7 có mip.
- Đồ nhỏ ẩn sau 32 m, giấy và mặt đất 60 m, bó dây chính luôn hiện. Không bóng đổ, không từ khóa shader mới.

## Việc cần soát trong Unity
- Log: mỗi chặng một dòng `LevelDress <chặng>: ...`; có `LogError` nào bắt đầu bằng `LevelDress` là một phần không dựng được.
- Ảnh: vũng nước có quá đen hoặc quá sáng; cửa sổ và tivi có quá chói (sửa ở `LevelDress.Look`, `_EmissionColor` 1,25); đồ có lơ lửng hoặc xuyên tường.
- GPU: đo trên/tắt bằng hai lần dựng (`GZ_DRESS=none`), vì phần này là hình trong cảnh, không bật tắt lúc chạy.
- Ruồi của `StreetLife` tìm theo tên `Trash_Bag`, nên có thể bay cả quanh bao rác mới; gợn mưa chỉ có ở vũng nước cũ, chưa có ở vũng mới.

## Bộ sửa 18:35 (sau khi soát ảnh thật của Stage_P06_P02 và danh sách của lead, QA)
Chỉ đổi hình, không đổi collider. Đã biên dịch sạch (18:35, 0 lỗi) và dựng thử cả 9 chặng bằng bộ xem trước: 0 phần hỏng. CHƯA chạy trong Unity.

**Chép lại 5 tệp** từ `.tmp/ws/dense/Assets/GameZombie/Scripts/Editor/`: `LevelDress.cs`, `LevelDressGround.cs`, `LevelDressSite.cs`, `LevelDressWalls.cs`, `LevelDressWires.cs` (3 tệp kia không đổi; hai sửa tay của lead về điểm đứng ban đầu và lan can đã có sẵn trong cây này).
**Ảnh** đi theo dòng `.tmp/dense/art/` có sẵn trong `files.txt`: `T_Env_DressPaper_{BC,N,MOS}` vẽ lại; `T_Env_Puddle_{BC,N,MOS}` là bản mới của ảnh vũng nước CŨ của bộ mẫu (cùng tên, cùng 4 ô, giữ `.meta`; bản gốc ở `.tmp/dense/bak-1820/`). Vũng nước cũ ở mọi cảnh, kể cả `Level_M1`, cũng đổi theo.
**Thêm một dòng vào `files.txt`**: `.tmp/dense/tex_puddle.py -> tools/art/`, và dòng `T_Env_Puddle_*` trong sổ giấy phép đổi tên tệp vẽ từ `env_textures.py` sang `tex_puddle.py` (vẫn là ảnh tự vẽ).

1. Rác như hoa giấy: túi giảm độ bão hòa 58%, lá 28%; rác giữa đường còn 1 cụm mỗi 85 m²; phần lớn thành vệt dài dọc chân tường, cách tường 0,6-0,95 m.
2. Vũng nước như bóng đen: dùng vật liệu và ảnh vũng nước của bộ mẫu, nên lúc chơi có mặt gương của `StreetLife` như vũng cũ; viền ẩm mềm, mặt nước gần phẳng nên bắt đèn từ đầu dò phản xạ; bớt 30% số vũng và không nằm sát vũng khác.
3. Vỏ xe đè chữ sơn: bộ vá xe và hớt tóc khai cao 2,2 m, nên không treo lên biển, chữ sơn, và chữ cũng không sơn sau lưng chúng (đúng dòng QA đề nghị). Vỏ xe, gương, ống nước không treo lên đoạn tường có cửa sổ, cửa đi hay cửa cuốn. Số nhà và tờ dán không dán lên lá sách của cửa.
4. Rãnh nước như vỉa đường đua: bê tông tối 24%, song sắt ngả nâu xám, thêm vệt bùn trên từng nắp.
5. L-47: dây phơi và đồ phơi chỉ dùng ban công của chính bức tường đang dựng.
6. `Stage_P04_P02` quanh (-5; 27,8): ghế đỏ là của phần này; chỗ đó nay để trống bán kính 0,6 m, thêm mọi `HoldoutPoints` 0,4 m.
7. Cuộn dây cáp không treo trước biển hiệu.

Bỏ ra ngoài: nén đỉnh lưới xuống 24 byte. Cách này cần ghi thẳng bộ đệm đỉnh, không thử được ngoài Unity. Đề nghị cho `Generated/*_Dress.asset` vào `.gitignore`, vì dựng lại được bằng một lệnh.

## Bốn tệp sửa thêm 18:43 (không bắt buộc, chép cả bốn cùng lúc)
`LevelDress.cs`, `LevelDressSite.cs`, `LevelDressFar.cs`, `LevelDressWalls.cs`. Chỉ đổi hình, không đổi collider. Biên dịch 7/7 sạch, dựng thử 4 chặng 0 phần hỏng; phần đọc decal chỉ mới biên dịch, vì bộ xem trước không có decal.
1. `LevelDressFar`: ô cửa bộ mẫu thắp sẵn (`M_Env_WindowWarm`, `M_Env_WindowCold`) nay có hình căn phòng cùng màu ánh sáng đặt trước ô kính 8 mm, không có bóng người. Vật liệu cũ giữ nguyên nên ánh sáng đã nướng không đổi.
2. `LevelDressWalls.Fix`: chữ sơn, áp phích, số nhà, biển hẻm ghi vào `wall.Blocks` với loại `Words`; thứ đặt sau (tờ dán, biển, ống nước) phải tránh. `LevelDress.Taken` đọc thêm các `DecalProjector` tên `DecalStencil` của bộ mẫu, từ độ cao 1,36 m trở lên.
