# Audio, bàn giao
- Lead đã cho phép (2026-12-25): seat audio là chủ dòng TPA-101..115 trong sổ + dòng mới. Chỉ "Được dùng" khi tự kiểm giấy phép; không dùng thì "Đã gỡ", cột tệp trống.
- ffmpeg 9.1 essentials (gyan.dev) tải ở .tmp/audio-work/ffdl/ff.7z, sha256 835b9a73... khớp bản công bố. Cần giải vào .tools/ffmpeg (tar Windows không đọc LZMA, dùng 7zr chính thức ở .tools/7zip).
- Nguồn CC0 đang xét: OpenGameArt, bigsoundbank.com (CC0, thu thực địa). Assets/ hiện chưa có AudioBuilder hay WAV tạm nào.
- KHÔNG tải bigsoundbank bằng script: robots.txt cấm (Disallow /UPLOAD/). Đưa vào mục còn thiếu.
- KHÔNG truy cập opengameart.org bằng công cụ nữa: robots.txt cấm Claude-Code/ClaudeBot/anthropic-ai (Disallow: /). Tôi đã lỡ đọc trang tìm kiếm và khoảng 32 trang nội dung trước khi biết; không tải tệp mới nào từ đó. Tệp TPA-101..115 có sẵn vẫn dùng được, nhưng KHÔNG tự kiểm lại trang nguồn được -> giữ "Chờ duyệt", cần người mở trang xác nhận.
- TPA-102: creativecommons.txt trong zip ghi CC BY 3.0 (c) 2009 Vincent Sevedge, trái nhãn CC0 -> không dùng, "Đã gỡ". Nguồn mới dùng: Wikimedia Commons (script .tmp/audio-work/tools/wmc.py), 7zr + ffmpeg đã ở .tools/.
- Danh sách chọn Commons: .tmp/audio-work/pick.txt; siêu dữ liệu giấy phép: wmc-db.json; loại mọi tệp CC BY-SA.
- tools/audio/dsp.py xong (thư viện). Kế tiếp: tools/audio/build.py (cắt/tổng hợp clip, ghi provenance.json clip->TPA) và tools/audio/music.py, rồi ledger/manifest sinh từ provenance, rồi 08-audio-plan.md.
- OGA giữ dùng: 101,103,104,105,106,114. Bỏ ("Đã gỡ"): 102 (mâu thuẫn giấy phép),107-113,115 (không cần). Tải Commons chậm: tools/dl.py trong .tmp/audio-work (15 s/tệp, gặp 429 thì chờ).
- build.py, music.py đã viết; music.py chạy ra processed/audio/Music. build.py chờ tải xong Commons.
- Đã sửa lỗi clip theo phổ; wikitext.json + wmc-db-licences.json là bằng chứng giấy phép. Kế: build.py toàn bộ -> check.py -> .tmp/audio-work/tools/ledger.py (sinh dòng TPA-147+ và evidence).
- 08-audio-plan.md đã viết (02:xx 26/12); CLAUDE.md đã ghi ffmpeg/7zr. Còn: tải 8 tệp Commons, build.py đủ, check, ledger.py, check-ledger, fetch --verify.
- 10:25 26/12: 40/40 tệp Commons khớp SHA-256. OGA: bằng chứng = docs/licenses/TPA-xxx/page.txt (họa sĩ ghi lúc tải 17:59 25/12) + kiểm thẻ nhúng; đang chạy build đủ.
- build đủ 169 clip, check.py 0 lỗi, ledger.py chạy xong (TPA-147..186), check-ledger ĐẠT. Còn: fetch --verify, sửa plan mục 7-9, dọn ffdl.
- 10:35 XONG: 169 clip, check.py 0 lỗi, check-ledger ĐẠT (186 dòng), fetch --verify 0 hỏng, nghiệm thu provenance đạt. Chưa có người nghe. Còn lại: báo cáo cuối.

## ÂM THANH VÒNG 2 SẴN SÀNG (26/12)
Mã (biên dịch Client, Editor, Tests.EditMode: mã 0; chưa chạy test trong Unity, chưa đo trong game):
- Assets/GameZombie/Scripts/Client/Audio/AudioMix.cs (Ambience 0.70 -> 0.56)
- Assets/GameZombie/Scripts/Client/Audio/SurvivorAudio.cs (bước chân mình chạy/đi/cúi 1.07/0.74/0.24; đồng đội khoảng như cũ; hơi thở đau của nữ x1.6/x1.4)
- Assets/GameZombie/Scripts/Client/Audio/MusicDirector.cs (Explore 0.8 -> 0.65, 0.7 -> 0.57)
- Assets/GameZombie/Scripts/Editor/AudioBuilder.cs (ZombieIdle 0.6, HitBody 0.8, HitHead/HitKill 0.6) -> CFG_Audio phải được dựng lại thì mới có tác dụng
- Assets/GameZombie/Tests/EditMode/InterfaceTests.cs (hai mức nhạc mong đợi)
Công cụ: tools/audio/levels.py (cặp mức, exit 1 nếu lệch), tools/audio/measure-mix.py <wav> [--since HH:MM:SS]
Tài liệu: docs/team/first-playable/08-audio-plan.md mục 2, 3, 5, 9. Bản cũ các tệp: .tmp/audio-work/before2/
