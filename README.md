# Game-Zombie (tên tạm)

Game bắn zombie co-op góc nhìn thứ nhất, bối cảnh Việt Nam, cho PC Windows. Đội luôn có 6 người sống sót: 1–6 người chơi thật, chỗ trống do bot điều khiển. Mỗi chuyến đi 4 chặng, khoảng 20–30 phút, đường đi và thẻ bài mỗi lần một khác. Zombie nghe được tiếng động và giọng nói qua micro.

Bản hiện tại: **0.5.5**.

## Chơi ngay, không cần Unity

1. Mở [`Release/GameZombie-0.5.5-Windows.zip`](Release/GameZombie-0.5.5-Windows.zip) trên trang GitHub của kho này và bấm nút tải xuống.
2. Giải nén, chạy `GameZombie.exe`.

Cần Windows 10 hoặc 11 bản 64-bit, DirectX 12, tối thiểu GTX 1660 SUPER và 16 GB RAM. Windows có thể hỏi lại vì tệp chưa ký số. Cách chơi: [tiếng Việt](docs/HUONG-DAN-CHOI.md) · [English](docs/HOW-TO-PLAY.md).

Phim giới thiệu và ảnh cửa hàng cũng nằm trong [`Release`](Release).

## Phát triển tiếp trên máy mới

1. Cài Git, [Git LFS](https://git-lfs.com) và Unity `6000.6.6f1`. Đã có Unity Hub thì mở `unityhub://6000.6.6f1/d20c9ac777da` để cài đúng bản. Không cần thêm module nào.
2. Tải mã nguồn. Ảnh, âm thanh, mô hình và ánh sáng nướng sẵn nằm trong Git LFS, khoảng 3,4 GB. Nên để trống ít nhất 30 GB cho bộ nhớ đệm của Unity và bản dựng.

   ```
   git lfs install
   git clone https://github.com/DoDo170698/DUAN-AI-Game-Zombie.git
   ```

3. Mở dự án: `tools\open-unity.cmd`. Lần đầu Unity nhập lại toàn bộ tệp, đo được 42 phút trên ổ cứng quay; các lần sau nhanh. Unity có thể tự sửa `Assets/Settings/UniversalRenderPipelineGlobalSettings.asset` ở lần mở đầu, thay đổi đó bỏ đi được. Để chơi trong Editor, mở cảnh `Assets/GameZombie/Scenes/MainMenu.unity` rồi bấm Play.
4. Dựng ra exe: đóng Unity, chạy `tools\full-build.cmd`, rồi chơi bằng `tools\play.cmd`. Exe nằm ở `Builds\Windows`, thư mục này không có trong git.

Các lệnh trong `tools` tìm Unity ở `D:\PNN-Unity\6000.6.6f1`, rồi ở chỗ mặc định của Unity Hub. Nằm chỗ khác thì đặt biến môi trường `UNITY_EXE` trỏ tới `Unity.exe`.

Đọc [CLAUDE.md](CLAUDE.md) trước khi sửa mã: quyết định đã chốt, quy tắc kiến trúc và danh sách công cụ nằm ở đó.

### Kiểm tra trước khi dựng

| Việc | Lệnh |
|---|---|
| Bài kiểm nhanh | `tools\unity-batch.cmd editmode -runTests -testPlatform EditMode -testResults "%CD%\.tmp\test-results\editmode.xml" -perfTestResults "%CD%\.tmp\test-results\perf-editmode.json"` |
| Cảnh nào phải nướng sáng lại | `python -X utf8 -I tools/check-light.py .` |
| Sổ giấy phép của asset | `python -X utf8 -I tools/check-ledger.py` |

### Khi cần làm lại đồ họa, âm thanh hoặc phim

Dựng và chơi game không cần phần này.

| Thứ cần có | Lệnh |
|---|---|
| Blender, ffmpeg, 7-Zip, uv bản portable | `python -I tools/get-tools.py` |
| Thư viện Python | `python -m venv .tools/py`, rồi `.tools\py\Scripts\python -m pip install --only-binary=:all: -r tools/requirements.txt` |
| Đồ họa gốc | `git lfs pull --include "SourceArt/**" --exclude ""`, rồi `python -I tools/fetch-assets.py` |
| Giọng nói AI | `python -I tools/audio/voice/fetch.py` (cách cài ghi ở đầu tệp) |
| Đóng gói bản mới vào `Release` | `python -X utf8 -I tools/pack-release.py` |

## Thư mục

| Thư mục | Nội dung |
|---|---|
| `Assets/GameZombie/Scripts` | Mã nguồn: `Sim` (mô phỏng), `Host`, `Net`, `Client`, `Editor` |
| `Assets/GameZombie/Art`, `Audio`, `UI` | Hình ảnh, âm thanh, giao diện |
| `Assets/GameZombie/Tests` | Bài kiểm chạy trong Unity |
| `docs` | Hướng dẫn chơi, tài liệu thiết kế; `docs/team/handoff` là ghi chú kỹ thuật của từng phần |
| `tools` | Công cụ dựng game, dựng asset, quay phim, tự kiểm |
| `Release` | Bản exe nén, phim giới thiệu, ảnh cửa hàng |
| `SourceArt` | Đồ họa gốc phải đăng nhập mới tải được |

Lệnh clone thường bỏ qua `Release` và `SourceArt` cho nhẹ: trong hai thư mục đó chỉ có tệp chữ nhỏ thay chỗ. Lấy bản thật bằng `git lfs pull --include "Release/**" --exclude ""`.

Tài khoản GitHub miễn phí có 10 GB chứa và 10 GB tải về mỗi tháng cho Git LFS. Mỗi lần clone tốn khoảng 3,4 GB lượt tải.

## Giấy phép

Nguồn và giấy phép của từng asset ghi trong [THIRD_PARTY_ASSETS.md](THIRD_PARTY_ASSETS.md). Kho này nên để riêng tư: một số giấy phép còn chờ xác nhận, và asset đặt trong `Assets/GameZombie/Restricted` không được phân phối lại.
