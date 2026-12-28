# Phát triển tiếp

Dành cho người sửa mã hoặc dựng lại game. Chỉ muốn chơi thì xem [cách tải ở README](../README.md#tải-và-cài).

Đọc [CLAUDE.md](../CLAUDE.md) trước khi sửa mã: quyết định đã chốt, quy tắc kiến trúc và danh sách công cụ nằm ở đó.

## Dựng trên máy mới

Cần Windows 10 hoặc 11, ổ trống ít nhất 30 GB.

1. Cài Git, [Git LFS](https://git-lfs.com) và Unity `6000.6.6f1`. Đã có Unity Hub thì mở `unityhub://6000.6.6f1/d20c9ac777da` để cài đúng bản. Bản Windows không cần module nào thêm; bản macOS cần module **Mac Build Support (Mono)**.
2. Tải mã nguồn. Ảnh, âm thanh, mô hình và ánh sáng nướng sẵn nằm trong Git LFS, khoảng 3,4 GB.

   ```
   git lfs install
   git clone https://github.com/DoDo170698/DUAN-AI-Game-Zombie.git
   ```

3. Mở dự án: `tools\open-unity.cmd`. Lần đầu Unity nhập lại toàn bộ tệp, đo được 42 phút trên ổ cứng quay; các lần sau nhanh. Unity có thể tự sửa `Assets/Settings/UniversalRenderPipelineGlobalSettings.asset` ở lần mở đầu, thay đổi đó bỏ đi được.
4. Chơi trong Editor: mở cảnh `Assets/GameZombie/Scenes/MainMenu.unity` rồi bấm Play.

Các lệnh trong `tools` tìm Unity ở `D:\PNN-Unity\6000.6.6f1`, rồi ở chỗ mặc định của Unity Hub. Nằm chỗ khác thì đặt biến môi trường `UNITY_EXE` trỏ tới `Unity.exe`.

## Dựng ra bản chơi

Đóng Unity trước khi chạy.

| Bản | Lệnh | Kết quả |
|---|---|---|
| Windows | `tools\full-build.cmd`, chơi thử bằng `tools\play.cmd` | `Builds\Windows\DeadWayOut.exe` |
| Windows, nén để gửi đi | `python -X utf8 -I tools/pack-release.py` | `Release\DeadWayOut-<phiên bản>-Windows.zip` |
| macOS, dựng, ký và nén | `tools\build-mac.cmd` | `Builds\macOS\DeadWayOut.app` và `Release\DeadWayOut-<phiên bản>-macOS.zip` |

`full-build.cmd` dựng lại cả nội dung (cảnh, vật liệu, thẻ) rồi mới ra exe, nên chạy nó trước `build-mac.cmd`.

Bản macOS dựng được ngay trên Windows, một app cho cả Apple Silicon lẫn Intel. Lần dựng đầu mất hơn 2 giờ vì phải biên dịch shader cho Metal, các lần sau khoảng 30 phút. `python -I tools/get-tools.py rcodesign` tải công cụ ký. Chữ ký này không gắn với tài khoản nhà phát triển Apple, nên người chơi phải tự cho phép game ở lần mở đầu. Muốn bỏ bước đó thì cần tài khoản Apple Developer (99 USD mỗi năm) để ký bằng chứng chỉ Developer ID và gửi Apple công chứng.

## Kiểm tra trước khi dựng

| Việc | Lệnh |
|---|---|
| Bài kiểm nhanh | `tools\unity-batch.cmd editmode -runTests -testPlatform EditMode -testResults "%CD%\.tmp\test-results\editmode.xml" -perfTestResults "%CD%\.tmp\test-results\perf-editmode.json"` |
| Cảnh nào phải nướng sáng lại | `python -X utf8 -I tools/check-light.py .` |
| Sổ giấy phép của asset | `python -X utf8 -I tools/check-ledger.py` |

## Đưa bản mới lên trang tải

1. Tăng số phiên bản: Unity, **Project Settings › Player › Version**.
2. Dựng và nén cả hai bản theo bảng ở trên, rồi chơi thử.
3. Trên GitHub mở **Releases › Draft a new release**, gõ tag mới (ví dụ `v0.5.6`), kéo hai tệp zip trong thư mục `Release` vào, bấm **Publish release**.
4. Trong `README.md` và `README.en.md`, sửa số phiên bản, đường dẫn tải, dung lượng và mã SHA-256 (lệnh nén in ra), rồi commit và push.

Tệp zip của bản mới không đưa vào git: hai bản đã nặng khoảng 2,6 GB, trong khi Git LFS miễn phí chỉ có 10 GB. Trang Releases không tính vào giới hạn đó, mỗi tệp tối đa 2 GB.

## Khi cần làm lại đồ họa, âm thanh hoặc phim

Dựng và chơi game không cần phần này.

| Thứ cần có | Lệnh |
|---|---|
| Blender, ffmpeg, 7-Zip, uv bản portable | `python -I tools/get-tools.py` |
| Thư viện Python | `python -m venv .tools/py`, rồi `.tools\py\Scripts\python -m pip install --only-binary=:all: -r tools/requirements.txt` |
| Đồ họa gốc | `git lfs pull --include "SourceArt/**" --exclude ""`, rồi `python -I tools/fetch-assets.py` |
| Giọng nói AI | `python -I tools/audio/voice/fetch.py` (cách cài ghi ở đầu tệp) |
| Ảnh trong README | `python -X utf8 -I tools/film/readme_art.py` |

## Thư mục

| Thư mục | Nội dung |
|---|---|
| `Assets/GameZombie/Scripts` | Mã nguồn: `Sim` (mô phỏng), `Host`, `Net`, `Client`, `Editor` |
| `Assets/GameZombie/Art`, `Audio`, `UI` | Hình ảnh, âm thanh, giao diện |
| `Assets/GameZombie/Tests` | Bài kiểm chạy trong Unity |
| `docs` | Hướng dẫn chơi, tài liệu thiết kế; `docs/team/handoff` là ghi chú kỹ thuật của từng phần |
| `tools` | Công cụ dựng game, dựng asset, quay phim, tự kiểm |
| `Release` | Bản game nén, phim giới thiệu, ảnh cửa hàng |
| `SourceArt` | Đồ họa gốc phải đăng nhập mới tải được |

Lệnh clone thường bỏ qua `Release` và `SourceArt` cho nhẹ: trong hai thư mục đó chỉ có tệp chữ nhỏ thay chỗ. Lấy bản thật bằng `git lfs pull --include "Release/**" --exclude ""`.

Tài khoản GitHub miễn phí có 10 GB chứa và 10 GB tải về mỗi tháng cho Git LFS. Mỗi lần clone tốn khoảng 3,4 GB lượt tải.
