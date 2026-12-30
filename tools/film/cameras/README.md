# Máy quay điện ảnh: tệp trong thư mục này và danh sách cắt

    LOOK=1 bash tools/film/shots55.sh                  12 cảnh đầu, nhỏ và nhanh; duyệt ở .tmp/film/look-<tên>/stills_1.jpg (ba khung mỗi cảnh máy)
    bash tools/film/shots55.sh                         quay thật 12 cảnh đầu, đủ dựng phim; FIRST=99 quay hết danh sách
    bash tools/film/shots55.sh hem the-en hud-trum     chỉ các cảnh này; cảnh không có số chỉ quay khi gọi tên
    WANT=0.7.0 bash tools/film/shots55.sh dien ganh karaoke hem nghe the bat baixe giong sung-hem cuu bomxang non keo nom thebai duong mua ketxe cupdien trum xe55
                                                       đủ cảnh cho phim 0.7 (khoảng 1 giờ trên máy phát triển); bản tiếng Anh thêm the-en duong-en giong-en nghe-en thebai-en
    SCOUT="13 15 20" bash tools/film/shots55.sh hem    không quay: mỗi hạt giống một dòng, việc gì xảy ra lúc nào
    python -X utf8 -I tools/film/cut.py tools/film/trailer.json plan               chưa dựng: cảnh cắt nào lấy phim nào, chỗ nào không khớp
    python -X utf8 -I tools/film/cut.py tools/film/trailer.json look check         dựng thử từ các cảnh nhỏ
    python -X utf8 -I tools/film/cut.py tools/film/trailer.json check              dựng thật ra .tmp/trailer; bản tiếng Anh: trailer-en.json
    python -X utf8 -I tools/film/cut.py store tools/film/store.json                ảnh cửa hàng 1920x1080

Mỗi cảnh tự xin suất nặng (`.tmp/turn.sh film`). Cảnh đã có, cùng bản dựng và cùng tùy chọn, thì bỏ qua. Khung thô bị xóa ngay sau khi nén.
Quay xong, xem `.tmp/film/<tên>/film.shots_1.jpg`: mỗi hàng là một cảnh máy, có tên, giây bắt đầu và kết thúc, độ sáng, phần cháy trắng và phần đen.

## Tệp máy quay (`-gz-camera <tệp>`)
Đơn vị mét, x đông, y lên, z bắc (mọi màn đi về bắc). Trường bỏ trống là mức thường. Sai chính tả ở giá trị thì game thoát mã 1 và ghi lý do vào log; tên trường sai thì bị bỏ qua.

| Gốc | |
|---|---|
| `from` | Mốc bắt đầu quay (giây của trận hoặc sự kiện). Trước mốc này trận chạy nhanh gấp sáu và không quay. Chỉ có `from`, không có `shots`: quay bằng mắt người chơi từ mốc đó |
| `shots` | Các cảnh |
| `hands` | Bấm phím thay người chơi khi quay bằng mắt (có `from`, không có `shots`): `[{"at": "7", "hold": 2.2, "keys": ["Q"], "mouse": [-300, 300]}]`. `at` như ở `at` của cảnh, `hold` giây giữ, `mouse` điểm chuột rê (phải, lên) khi phím đang giữ |
| `lights` | Đèn phụ cho mọi cảnh không có đèn riêng |
| `lamps`, `lampShadows` | Độ mạnh đèn súng của sáu người (bỏ trống = 1); số đèn đổ bóng (bỏ trống = cả sáu, âm = không) |

| Cảnh | |
|---|---|
| `at` | Lúc cảnh đến lượt, nhiều mốc cách nhau bằng dấu gạch đứng. `"12.5"` giây của phim; `"BossArrived+1"`; `"SpecialSpawned:Speaker#2+1.5"` (loại, lần thứ mấy, cộng giây); `"team<9"` khi đội cách chỗ đặt máy dưới 9 m (chỉ khi `on` trống). Trống = ngay |
| `on`, `aim` | Máy đi theo ai, nhìn ai (`aim` trống = như `on`): `team`, `front`, `player:0`…`5`, `special`, `special:Guard`, `boss`, `horde`, `downed`, `event`. Trống = tọa độ của màn |
| `turn` | Hướng của trục khi có `on`. Trống = trục của màn; `face` = +z là phía trước người đó (đội: hướng đang đi); `team` = +z về phía đội |
| `keys` | Các mốc của đường máy, nội suy trơn. Cảnh dài tới mốc cuối; cảnh đứng yên cần mốc thứ hai chỉ có `t` |
| `lag` | Giây máy đi chậm hơn chủ thể (0,35). Người đi 4 m/s thì ở gần máy hơn số đã ghi 4 x `lag` mét |
| `swing` | Độ được xoay quanh chủ thể để tìm phía không bị tường che, tìm một lần lúc vào cảnh |
| `shake` | Rung tay: 1 = tay vững, 1,5 = chạy, 0 = trên chân máy |
| `stop` | Khẩu độ (1,8–4): xóa phông. Bỏ trống = nét cả hình |
| `slow` | 0,5 = chậm một nửa (vẫn đủ 60 hình mỗi giây) |
| `loop` | Chạy khi không có cảnh nào khác, luân phiên |
| `now`, `again`, `late`, `ease` | Cắt ngang cảnh đang chạy; lần nào tới mốc cũng quay lại; giây chịu chờ cảnh trước (2); máy đứng yên ở đầu và cuối đường |

| Mốc trong `keys` | |
|---|---|
| `t` | Giây tính từ đầu cảnh, tăng dần |
| `pos`, `look` | `[x, y, z]` chỗ đặt máy, chỗ nhìn. Từ mốc thứ hai bỏ trống = như mốc trước |
| `fov` | Góc mở theo chiều cao (40). 28–34 như ống dài, 46–50 như ống rộng |
| `aside` | `[-1..1, -1..1]` chủ thể nằm ở đâu trong hình. `focus`: mét tới chỗ nét. `roll`: độ nghiêng |

Đèn: `pos` bắt buộc, `look` trống = chỗ máy nhìn. Có `"camera": true` thì tính từ máy (phải, lên, trước). `strength` = độ sáng ở chỗ nó rọi tới; đèn súng của đồng đội là 0,7. `angle` độ (60), `colour` `"FFC68A"` (trống = xanh xám của đêm), `shadow`.

Máy tự dừng trước tường và đồ vật trên đường từ chủ thể tới nó. Máy đặt theo tọa độ màn thì không: xem trước bằng `python -X utf8 .tmp/film54/previz.py tools/film/cameras/<tệp>.json`.

## Danh sách cắt (`cut.py`)
Chung: `out`, `parts` (tên thư mục mảnh dùng chung), `bpm`, `game` (dB tiếng game), `length` `[ít nhất, nhiều nhất]` giây, `thumb` (phách lấy ảnh bìa), `films` (tên trong danh sách → tên cảnh quay, hoặc nhiều tên: lấy cảnh đầu tiên đang có), `takes` (thư mục chứa cảnh quay, thường là `.tmp/film`).

| Cảnh cắt | |
|---|---|
| `film`, `in` | Cảnh quay và điểm vào: giây, hoặc mốc `"shot:hem-qua+0.4"`, `"BossArrived+1"` (đọc `camera.jsonl`, không có thì `film.jsonl`) |
| `or` | Cảnh thay khi thiếu phim hoặc thiếu mốc, thử lần lượt. Mỗi mục chỉ ghi phần khác, cả `text` và `signs` |
| `beats` | Độ dài theo phách; 96 BPM thì một phách 0,625 giây |
| `pictures` | Thay cho `film`: ảnh giao diện do `tour` chụp, chia đều thời gian: `["nghe/R-01-jobs.png", ...]` |
| `speed`, `zoom` `[đầu, cuối]`, `centre`, `grade` | Tốc độ, thu vào, tâm thu, bộ lọc màu của ffmpeg |
| `gamma` | Nâng sáng. Bỏ trống = tự đo: cảnh nào tối hơn mức điện thoại đọc được thì được nâng, nhiều nhất 1,5; `1` = giữ nguyên |
| `shade` | Dải tối dần ở mép dưới (số âm: mép trên), cao bấy nhiêu điểm, để chữ đọc được trên hình giao diện |
| `flash`, `fade_in`, `fade_out` | Lóe hai hình ở phách, sáng dần, tối dần |
| `gain`, `tail` | dB tiếng của cảnh; giây tiếng còn chạy dưới cảnh sau |
| `text` | `say`, `side` left/centre/right, `y`, `size`, `at`, `for`, `small`, `colour` |
| `signs` | Biển tráng men (`plate.py`): `name`, `line`, `side`, `y`, `size`, `at` (âm = treo sẵn) |
| `plate` | Biển số 6 cuối phim: cỡ px, `y`, `text` |
| `same`, `goes_on` | Cố ý dùng lại một góc máy; chữ còn đọc tiếp ở cảnh sau. Không ghi thì `plan` báo |

`plan` và `check` báo: thiếu phim, hai cảnh cắt trùng góc hoặc trùng giây, cảnh tràn sang cảnh máy sau, chữ ra ngoài khung, đè nhau, dưới 34 px hoặc hiện ngắn hơn thời gian đọc, khung quá tối trên điện thoại, hai cảnh cắt trông giống nhau, cảnh quay từ hai bản dựng khác nhau.

Nhạc: `file` (tên trong `Audio/Music`, hoặc đường dẫn đủ của một tiếng bất kỳ), `at`, `from`, `beats`, `gain`, `fade_in`, `fade_out`. Tệp trong `Audio/Voice` là lời: ai nói thì nhạc tự hạ xuống.
Danh sách dựa trên danh sách khác: `base`, `out`, `takes`, `films` thay thế, `cuts` (số thứ tự cảnh, đếm từ 0 → cảnh thay vào, phải cùng số phách). Bản tiếng Anh thêm `words` (chữ Việt → chữ Anh); thiếu chữ nào thì báo lỗi.

## Ảnh cửa hàng (`store.json`)
`out` và `pictures`: `name`, `take`, `at` (giây hoặc mốc), `or` (chỗ khác khi thiếu), `pick`. `hud` và `shows` chỉ để người đọc. Quanh mốc lấy 12 khung trong 1,2 giây, giữ khung nét nhất: `<tên>.jpg`, và `<tên>.choices.jpg` có đánh số; muốn khung khác thì ghi số vào `pick` rồi chạy lại với tên ảnh ở cuối lệnh. Ảnh có HUD lấy từ cảnh quay bằng mắt (`hud-hem`, `hud-trum`, `giong`, `the`, `duong`), ảnh không HUD từ máy bay.
