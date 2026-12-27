# 5.4 ghế quay phim: máy quay điện ảnh (`-gz-camera`), góc nhìn sạch (`-gz-no-hud`), kịch bản phim

MÃ SẴN SÀNG GỘP 13:22 ngày 2026-12-27 (lead đã gộp vào `next` lúc 13:26). **ĐỢT 2 (lead đã gộp vào `next` 13:34): 3 tệp `FilmScript.cs`, `FilmCamera.cs`, `FilmScriptTests.cs`** (thêm đèn phụ `lights` cho từng cảnh để mặt không đen; xóa lịch sử của bộ nâng nét ở mỗi lần cắt cảnh để khung đầu không nhòe). Cây `.tmp/ws/film`, gốc `.tmp/ws/base-53`. Chưa chạy trong exe (chưa có exe).

## 1. Tệp để gộp
Mới (đều có `.meta`):
- `Scripts/Client/Automation/FilmScript.cs`: đọc tệp JSON, chọn cảnh, nội suy (Catmull-Rom qua mốc cách đều hoặc không). Thuần, test được.
- `Scripts/Client/Automation/FilmCamera.cs`: đặt máy quay, bám theo, tránh tường, rung tay, xóa phông, quay chậm, ghi nhật ký.
- `Tests/EditMode/FilmScriptTests.cs`: 12 test.
- `Art/Volumes/VP_Film.asset`: xem mục 4.

Sửa (ghế khác có thể cùng sửa, gộp ba chiều):
| Tệp | Sửa gì |
|---|---|
| `Client/Automation/AutomationOptions.cs` | 4 tham số: `-gz-camera`, `-gz-camera-log`, `-gz-no-hud`, `-gz-no-music` |
| `Client/Automation/MatchSession.cs` | Tạo máy quay sau đèn pin; khi máy quay bay thì HUD, tay súng, theo dõi người khác, màn kết quả không chạy |
| `Client/Automation/PerfHordeSession.cs` | Như trên cho các góc `-gz-view` |
| `Client/Automation/FilmRecorder.cs` | 1 thuộc tính `Seconds` (đồng hồ của phim) |
| `Client/Audio/MatchAudio.cs` | `NoMusic`: hạ kênh nhạc, còn nguyên tiếng khác |
| `Client/Graphics/Flashlight.cs` | `LightEverybody`: đèn của cả sáu người, thay đèn ở mắt |

Không đụng Sim, Host, Net. Không có `-gz-camera` thì `_film` là null và mọi nhánh mới bị bỏ qua.

## 2. Đã kiểm (số thật)
- Biên dịch bằng `csc` của Unity 13:14: Sim, Host, Net, Client, Editor, Tests.EditMode, Tests.PlayMode đều 0 lỗi (2 cảnh báo CS0618 cũ ở Editor).
- Đợt 2 biên dịch lại 13:33: Client, Editor, Tests.EditMode, Tests.PlayMode 0 lỗi.
- `FilmScriptTests` ngoài Unity 13:33: 12 đạt, 0 trượt (`bash .tmp/film54/test/run.sh`). Chúng KHÔNG nằm trong `.tmp/replay-g/Tests/Tests.csproj` (tôi không sửa tệp chung đó), nhưng nằm trong `Tests/EditMode` nên Unity sẽ chạy.
- Bộ test chung trên cây này 13:21 (`NoBoard=1 R=…/film/… bash .tmp/replay-g/run.sh`): 827 đạt, 1 trượt là ca đã biết `RunnerStepsMatchRaisesEventsAndDetachesBrains` (cần GameObject).
- Test chữ và giao diện (`text-keys/run.sh`): 0 trượt ở mọi nhóm, 13:24.

## 3. Cách dùng
    GameZombie.exe -gz-stage 2 -gz-walkthrough -gz-camera tools\film\cameras\<tệp>.json -gz-film <thư mục> -gz-camera-log <tệp>.jsonl
Định dạng tệp máy quay: `tools/film/cameras/README.md`. Tệp sai thì game thoát mã 1 và ghi lỗi vào log, không quay phim hỏng.
`-gz-no-hud`: góc nhìn thứ nhất, không HUD, không phụ đề, không tiếng giao diện.

## 4. Xóa phông: `Art/Volumes/VP_Film.asset`
URP bỏ shader xóa phông khỏi exe vì không có volume nào dùng. Tệp này không gắn vào đâu, chỉ có mặt để hai shader toàn màn hình (`BokehDepthOfField`, `GaussianDepthOfField`) được giữ lại. Không thêm từ khóa nào vào shader vật thể. Không muốn thì bỏ tệp này: cảnh có `stop` vẫn quay được, chỉ là nét cả hình (URP tự bỏ qua lượt vẽ, một dòng Log). Thời gian dựng thêm: chưa đo.

## 5. Việc 2: kịch bản quay (xong 14:05, chờ exe)
Không có tệp nào phải gộp vào Unity: tất cả nằm ngoài `Assets/`.
- `tools/film/cameras/*.json`: 16 tệp máy quay, 66 cảnh cho 20 phim nguyên liệu (mỗi cảnh cần dùng có 2–4 góc để chọn). Định dạng, đèn, danh sách cắt: `tools/film/cameras/README.md`.
- `tools/film/shots54.sh [tên…]`: 20 phim, mỗi phim dưới 60 giây; mỗi phim tự xin suất nặng qua `turn.sh`, dừng khi ổ D dưới 12 GB, chờ khi có `.tmp/locks/quiet`, xóa phim thô. `LOOK=1` chỉ lấy nhật ký trận ở tốc độ gấp sáu.
- `tools/film/shoot.py`: thêm `-gz-no-music`, `-gz-camera-log`, chế độ `look`, tự bỏ khi 7 phút chưa tới mốc quay.
- `tools/film/cut.py`: đọc mốc theo cảnh máy quay, biển tráng men có tên zombie (`tools/film/plate.py`), bảng khung theo cảnh kèm độ sáng, tiếng kéo dài qua cảnh sau, danh sách tiếng Anh dựa trên danh sách tiếng Việt.
- `.tmp/trailer/trailer-54.json`, `trailer-54-en.json`: 28 cảnh cắt, 96 phách = 60,0 giây. Điểm vào là số tạm, chọn lại sau khi xem phim thật.

Đã thử: 16 tệp máy quay đọc được (`bash .tmp/film54/test/run.sh EveryShot`, với `Cable`, `Porter` thay bằng loại đã có vì cây của tôi chưa có hai loại này); `cut.py` ghép thử 4 cảnh từ phim cũ có biển tên, chữ, biển số. Góc máy xem trước bằng hình khối trên đúng tọa độ màn (`.tmp/film54/previz.py`, ảnh ở `.tmp/film54/geo/previz-*.jpg`), chưa phải hình thật.

## 6. Điều cần biết
- **Xe cứu hộ không có hình.** `RescueArrived` chỉ có tiếng, chữ và vùng đánh dấu. Phim dùng chiếc xe khách đỗ sẵn ở (-16, 73) có đèn pha rọi vào vùng cứu hộ, sáu người đứng ngược sáng, tiếng xe, rồi tối và hiện biển số 6. Từ bản 5.5 có xe chạy vào thật: `.tmp/handoff/55-bus.md`, phim `xe55`, danh sách `trailer-55*.json`.
- Chữ trên phim lấy theo câu trong game (tên Anh: Helmethead, Taffy Man, Mannequin, Watchman, Live Wire, Shoulder Pole; Bầu Sô giữ nguyên).
- Phim chưa có tên game, chỉ có biển số 6.
- **Chưa biết:** cảnh quay chậm có thể làm tiếng của phim ngắn hơn hình (chưa có exe để đo). `shoot.py` in độ dài hình và tiếng sau mỗi phim, và luôn giữ đủ hình (đệm lặng ở cuối). Nếu lệch thì tôi kéo lại tiếng theo các cảnh chậm ghi trong `camera.jsonl`, không cần dựng exe mới.
