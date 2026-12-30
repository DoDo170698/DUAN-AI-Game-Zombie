# Mở Đường Máu / Dead Way Out

Game bắn zombie co-op góc nhìn thứ nhất, 3D, bối cảnh Việt Nam. Mỗi lượt chơi 20–30 phút,
có yếu tố ngẫu nhiên (roguelite). Nền tảng: Windows và macOS; bản tải nằm ở trang Releases của kho, dự định lên Steam.

## Đã chốt (2026-12-25)

- Tên game: **Mở Đường Máu**, tiếng Anh **Dead Way Out** (người dùng chọn ngày 2026-12-28). Tên tệp là `DeadWayOut`;
  tên kho, thư mục, namespace `GameZombie` và mã định danh `io.github.dodo170698.gamezombie` giữ nguyên.
- **Súng, đạn và trang bị nhặt trên bản đồ**, không chọn súng trước trận (2026-12-28). Ai cũng bắt đầu với súng lục và mã tấu.
- Đội luôn có **6 nhân vật sống sót**. Người thật từ 1 đến 6; chỗ trống do bot điều khiển.
- Người vào giữa trận nhận lại nhân vật từ bot. Người rời đi thì bot nhận lại nhân vật đó.
- Chơi một mình không cần mạng: máy người chơi làm chủ phòng với 5 bot.
- Zombie nghe được giọng nói của người chơi (voice chat theo khoảng cách).
- Đồ họa **tả thực**, hướng tới chất lượng cao nhất trong khả năng (đổi từ low-poly ngày
  2026-12-25). Nguồn asset: miễn phí (giấy phép cho dùng thương mại) và AI tạo. Mỗi asset
  phải được ghi vào sổ giấy phép trước khi đưa vào `Assets/`.
- Engine: Unity 6000.6.6f1, URP, Input System, C#.
- Cấu hình tối thiểu là máy phát triển: GTX 1660 SUPER, 16 GB RAM.
  Mốc hiệu năng: 60 fps với 6 nhân vật và 150 zombie.

## Chưa chốt

- Thư viện mạng. Nghiêng về Netcode for GameObjects 2.x (có sẵn trong Editor), nhưng phải
  đo thử 6 máy khách với 150 zombie trước khi quyết.

## Quy tắc kiến trúc

- **Tách thân và não.** `Survivor` (di chuyển, máu, vũ khí) chỉ nhận lệnh qua một interface
  đầu vào. Não là người thật (input gửi qua mạng) hoặc bot (AI chạy trên máy chủ phòng).
  Đổi não không được đòi sửa thân. Đây là nền của việc 1–6 người chơi linh động.
- **Máy chủ phòng quyết định mọi thứ**: zombie, bot, sát thương, vật phẩm. Máy khách chỉ gửi
  input và hiển thị.
- **Zombie thường không phải vật thể mạng riêng.** Máy chủ phòng mô phỏng và gửi trạng thái
  nén theo lô; máy khách tự chạy hoạt ảnh.
- Gameplay code phải chạy đúng ở cả máy chủ phòng và máy khách ngay từ đầu. Mốc M1 chạy
  offline nhưng là code thật, không bỏ đi: mô phỏng chạy theo kiểu chủ phòng, tách khỏi
  hiển thị và input, để M2 gắn mạng mà không viết lại.
- Mọi thứ ngẫu nhiên dùng seed do máy chủ phòng phát.

## Vị trí tệp (bắt buộc)

- Mọi tệp phát sinh chỉ nằm trong `D:\DuAn\DUAN-AI\Game-Zombie`. Không ghi vào ổ C: không
  cài công cụ toàn cục, không dùng thư mục tạm của hệ thống, không để cache ngoài dự án.
- `.tmp/`: tải về, giải nén, kết quả test. `.cache/`: cache của Unity Package Manager và uv.
  `.tools/`: công cụ nhị phân. Cả ba đều không đưa vào git.
- Asset tải về nằm ở `.tmp/asset-staging/downloads/` (ngoài `Assets/`), tải lại được bằng
  `tools/fetch-assets.py` và `docs/team/first-playable/asset-manifest.json`. Quy trình:
  tải → ghi sổ `THIRD_PARTY_ASSETS.md` ở gốc dự án → xử lý → đưa vào `Assets/GameZombie/Art/`.
- Gói phải đăng nhập mới tải được thì giữ bản gốc trong `SourceArt/` (Git LFS); `fetch-assets.py` tự chép từ
  đó. Ảnh cửa hàng nằm trong `Release/` (Git LFS), zip của game và phim chỉ ở trang Releases. Lệnh clone thường không tải hai
  thư mục này (`.lfsconfig`); lấy bằng `git lfs pull --include "Release/**,SourceArt/**" --exclude ""`.
- Asset từ Fab, Asset Store, Mixamo, Sonniss và tệp dẫn xuất chỉ nằm trong
  `Assets/GameZombie/Restricted/`. Khi thư mục này đã vào lịch sử git thì kho phải để
  riêng tư. Bản build phải có màn ghi công sinh từ sổ giấy phép.
- Mở Unity bằng `tools\open-unity.cmd` để cache nằm trong dự án.
- Ổ D còn ít chỗ (khoảng 33 GB lúc tạo dự án). Báo trước khi thêm thứ gì lớn hơn 1 GB.

## Công cụ

- Kho: `https://github.com/DoDo170698/Game-MoDuongMau` (công khai, đổi tên ngày 2026-12-29), nhánh `main`, tệp lớn qua Git LFS.
- Máy mới: làm theo `docs/PHAT-TRIEN.md` (README là trang giới thiệu cho người chơi). Unity nằm chỗ khác thì đặt biến môi trường `UNITY_EXE`. Blender, ffmpeg, 7-Zip và
  uv bản portable tải bằng `python -I tools/get-tools.py`, đúng phiên bản và mã băm ghi bên dưới.
- Trước khi dựng, `python -X utf8 -I tools/check-light.py .` cho biết cảnh nào phải nướng sáng lại.
- Unity Editor: `D:\PNN-Unity\6000.6.6f1\Editor\Unity.exe`.
- MCP for Unity v10.3.0, gói `com.coplaydev.unity-mcp` ghim theo tag trong
  `Packages/manifest.json`. Chạy server bằng `tools\start-mcp-server.cmd`
  (`http://127.0.0.1:8080/mcp`), rồi trong Unity chọn `Window > MCP for Unity` và bấm
  `Start Session`.
- Dựng game từ mã nguồn ra exe bằng một lệnh: `tools\full-build.cmd` (đóng Unity trước; log ở
  `Logs\full-content.log` và `Logs\full-player.log`; exe ở `Builds\Windows`). Lần đầu mất hơn 1 giờ vì
  nướng sáng và biên dịch shader, các lần sau nhanh hơn nhiều nhờ cache. Chơi bản đã dựng:
  `tools\play.cmd`.
- Bản macOS dựng ngay trên Windows sau `full-build.cmd`: `tools\build-mac.cmd` (app ở `Builds\macOS`, zip ở `Release`).
  Cần module Mac Build Support (Mono); trên máy phát triển module nằm ở `.tools\unity-mac` (2,2 GB), nối vào thư mục
  Unity bằng junction `Editor\Data\PlaybackEngines\MacStandaloneSupport`. Sửa bất cứ tệp nào trong app sau khi dựng thì
  phải ký lại, nếu không macOS báo app hỏng; `tools/pack-mac.py` lo việc ký bằng `rcodesign`
  (`python -I tools/get-tools.py rcodesign`).
- Bản tải cho người chơi là Release `v<phiên bản>` trên GitHub. Zip của bản mới không đưa vào git (Git LFS miễn phí chỉ có
  10 GB); các bước ra bản mới ghi ở `docs/PHAT-TRIEN.md`.
- Kiểm tra biên dịch khi Editor đang đóng: chạy `Unity.exe -batchmode -quit -projectPath .
  -logFile Logs\compile.log` với biến môi trường từ `tools\_env.cmd`, rồi tìm `error CS`
  trong log. Không chạy được khi Editor đang mở dự án.
- Blender 4.5.18 LTS bản portable ở `.tools\blender` (880 MB, tải từ download.blender.org, đã
  đối chiếu SHA-256). Chạy bằng `tools\blender.cmd [tham số]`: thiết lập nằm trong
  `.tools\blender\portable`, tệp tạm trong `.tmp\sys`, không tự chạy script nhúng trong `.blend`.
- ffmpeg 9.1 essentials bản portable ở `.tools\ffmpeg` (223 MB, tải từ gyan.dev) và `7zr` 26.06 ở
  `.tools\7zip` (tải từ GitHub ip7z/7zip); cả hai đã đối chiếu SHA-256 công bố. Dựng lại âm thanh:
  `python -I tools/audio/build.py`, `music.py`, rồi `check.py` (đầu ra ở `.tmp`).
- 13 skill trong `.claude/skills` lấy từ awesome-gamedev-agent-skills. Nguồn, phiên bản và
  các chỗ đã sửa ghi ở `.claude/third-party/awesome-gamedev-agent-skills/SOURCE.md`.
- Chỉ commit khi được yêu cầu.
