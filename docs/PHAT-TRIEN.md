# Phát triển tiếp

Dành cho người sửa mã hoặc dựng lại game. Chỉ muốn chơi thì xem [cách tải ở README](../README.md#tải-và-cài).

Đọc [CLAUDE.md](../CLAUDE.md) trước khi sửa mã: quyết định đã chốt, quy tắc kiến trúc và danh sách công cụ nằm ở đó.

## Dựng trên máy mới

Cần Windows 10 hoặc 11, ổ trống ít nhất 30 GB.

1. Cài Git, [Git LFS](https://git-lfs.com) và Unity `6000.6.6f1`. Đã có Unity Hub thì mở `unityhub://6000.6.6f1/d20c9ac777da` để cài đúng bản. Bản Windows không cần module nào thêm; bản macOS cần module **Mac Build Support (Mono)**.
2. Tải mã nguồn. Ảnh, âm thanh, mô hình và ánh sáng nướng sẵn nằm trong Git LFS, khoảng 4,7 GB.

   ```
   git lfs install
   git clone https://github.com/DoDo170698/Game-MoDuongMau.git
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
3. Trên GitHub mở **Releases › Draft a new release**, gõ tag mới (ví dụ `v0.7.1`), kéo hai tệp zip và hai phim trong thư mục `Release` vào, bấm **Publish release**.
4. Trong `README.md` và `README.en.md`, sửa số phiên bản, đường dẫn tải, dung lượng và mã SHA-256 (lệnh nén in ra), rồi commit và push.

Tệp zip và phim của bản mới không đưa vào git: Git LFS miễn phí chỉ có 10 GB, và thứ gì đã vào đó thì xóa tệp cũng không lấy lại được chỗ. Trang Releases không tính vào giới hạn đó, mỗi tệp tối đa 2 GB, xóa bản cũ lúc nào cũng được. Đo ngày 31/12/2026: đã dùng khoảng 9 GB, trong đó bản mới nhất cần 5,4 GB, còn 3,5 GB là tệp của các đời trước nằm lại trong lịch sử; muốn lấy lại phần đó phải xóa kho rồi tạo lại. Trước khi thêm nhiều đồ họa mới thì xem mức dùng ở **Settings › Billing and licensing** của tài khoản GitHub.

## Khi cần làm lại đồ họa, âm thanh hoặc phim

Dựng và chơi game không cần phần này.

| Thứ cần có | Lệnh |
|---|---|
| Blender, ffmpeg, 7-Zip, uv bản portable | `python -I tools/get-tools.py` |
| Thư viện Python | `python -m venv .tools/py`, rồi `.tools\py\Scripts\python -m pip install --only-binary=:all: -r tools/requirements.txt` |
| Đồ họa gốc | `git lfs pull --include "SourceArt/**" --exclude ""`, rồi `python -I tools/fetch-assets.py` |
| Giọng nói AI | `python -I tools/audio/voice/fetch.py` (cách cài ghi ở đầu tệp) |
| Ảnh trong README | tải hai phim ở trang Releases vào `Release`, rồi `python -X utf8 -I tools/film/readme_art.py` |

### Thư viện đồ vật, khu Karaoke, nhân vật và zombie

Từng món có gì, của ai, giấy phép nào nằm trong `ASSET_MANIFEST.csv` và `LICENSES.md` ở gốc dự án. Hai tệp này sinh từ sổ, không sửa tay.

| Việc | Lệnh |
|---|---|
| Viết lại hai tệp trên sau khi đổi sổ, hoặc chỉ kiểm | `python -X utf8 -I tools/asset-library.py`, thêm `--check` để chỉ kiểm |
| Thêm hoặc sửa đồ vật trong thư viện `Hq_` | Thêm dòng vào `tools/blender/hq_table.py`, rồi `python -X utf8 -I tools/blender/hq_build.py <tên>` (cần Node; không cần Blender) |
| Khu Karaoke Ngõ Nhỏ: mẫu, chỗ đặt, ảnh bề mặt | `tools/blender/karaoke_*.py`, cách chạy ghi ở đầu `karaoke_build.py` và `karaoke_export.py` |
| Đồ mang và quần áo của sáu nhân vật | `tools\blender\survivor-gear.cmd [tên]` |
| Da, máu, vải và mặt của zombie | `tools/zombie_paint.py`, `tools/zombie_shape.py`, `tools/zombie_special.py` |

Trong Unity, `ProjectBuilder.BuildAll` nhập tất cả rồi dựng lại cảnh. Đồ `Hq_` đặt vào khu cũ không cần nướng sáng lại; sửa nhà karaoke hoặc các tệp trong danh sách băm của `tools/check-light.py` thì phải nướng lại. Cảnh có đuôi `_Dark` là bản mất điện của chặng cùng tên.

## Thư mục

| Thư mục | Nội dung |
|---|---|
| `Assets/GameZombie/Scripts` | Mã nguồn: `Sim` (mô phỏng), `Host`, `Net`, `Client`, `Editor` |
| `Assets/GameZombie/Art`, `Audio`, `UI` | Hình ảnh, âm thanh, giao diện |
| `Assets/GameZombie/Tests` | Bài kiểm chạy trong Unity |
| `docs` | Hướng dẫn chơi, tài liệu thiết kế; `docs/team/handoff` là ghi chú kỹ thuật của từng phần |
| `tools` | Công cụ dựng game, dựng asset, quay phim, tự kiểm |
| `Release` | Ảnh cửa hàng; bản game nén và phim cũng dựng vào đây nhưng chỉ đưa lên trang Releases |
| `SourceArt` | Đồ họa gốc phải đăng nhập mới tải được |

Lệnh clone thường bỏ qua `Release` và `SourceArt` cho nhẹ: trong hai thư mục đó chỉ có tệp chữ nhỏ thay chỗ. Lấy bản thật bằng `git lfs pull --include "Release/**" --exclude ""`.

Tài khoản GitHub miễn phí có 10 GB chứa và 10 GB tải về mỗi tháng cho Git LFS. Mỗi lần clone tốn khoảng 4,7 GB lượt tải, nên một tháng chỉ clone được hai lần.
