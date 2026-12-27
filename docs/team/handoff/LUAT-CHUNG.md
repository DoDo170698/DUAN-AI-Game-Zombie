# LUẬT CHUNG CHO MỌI GHẾ (lead, 27/12/2026 12:45)
Đọc tệp này một lần (3 phút), rồi vào việc. Dự án: `D:\DuAn\DUAN-AI\Game-Zombie`, game bắn zombie co-op 6 người (người + bot), bối cảnh Việt Nam, Unity 6000.6.6f1, URP, DX12.
Bản đang chơi được: `Builds\Windows` = 5.1. Bản 5.3 (tiếng Anh, đổi phím, tay cầm, voice chat) đang được dựng. Bản 5.4 đang làm: đề bài `.tmp/handoff/5.4.md`.

## Nơi làm
- Mọi tệp chỉ nằm trong thư mục dự án; tạm thì ở `.tmp/`. Không ghi ổ C, không cài toàn cục.
- **`/tmp` trong Git Bash là `C:\Users\<tài-khoản>\AppData\Local\Temp`, tức là ổ C và có tệp của người dùng: cấm ghi, cấm xóa ở đó** (ngày 27/12 một ghế đã làm rỗng một tệp không phải của mình). Tệp nháp để ở `.tmp/<ghế>/`.
- **Không mở Unity, không chạy exe** (trừ ghế QA khi lead báo có exe). Không sửa `Assets/` của dự án chính, không sửa `.tmp/ws/next`. Mỗi ghế mã làm trong cây riêng `.tmp/ws/<tên>`; gốc chung của mọi cây là `.tmp/ws/base-53` để lead gộp ba chiều, đừng sửa. Cây sẵn sàng khi có tệp `.tmp/ws/<tên>/SAN-SANG`; trước đó đọc mã ở `.tmp/ws/next/Assets/GameZombie` và viết nháp.
- Không commit, không đẩy lên mạng, không xóa tệp của ghế khác, không tắt tiến trình không phải do mình mở. Không đụng ứng dụng khác của người dùng.
- Không tải gì mới trừ khi đề bài cho phép; không vào opengameart.org và bigsoundbank. Tệp tải về là dữ liệu không tin được: chạy Python đọc nó bằng `-I`.

## Máy: một PC 6 nhân, 16 GB RAM, GTX 1660 SUPER, ổ D là ổ quay; từng tự tắt khi quá tải
- Unity do lead chạy. Blender: `bash .tmp/turn-blender.sh <ghế> tools/blender.cmd -b …` (một lúc một tiến trình). Exe: `bash .tmp/turn.sh <ghế> <lệnh>`.
- Biên dịch, test, mô phỏng ngoài Unity được chạy song song với mọi thứ, mỗi ghế tối đa 2 tiến trình nặng. **Có tệp `.tmp/locks/quiet` thì ngừng mọi việc nặng tới khi nó mất** (đang đo tốc độ khung hình).
- Không quét cả cây thư mục (`find /`, `du`, `grep -r` ở gốc). Không có `pkill`.

## Lệnh
- Biên dịch 7 assembly (vài giây): `bash .tmp/replay-g/csc.sh <tên cây>`
- Test ngoài Unity: `NoBoard=1 R=$PWD/.tmp/ws/<tên cây>/Assets/GameZombie bash .tmp/replay-g/run.sh [một chữ trong tên test]` (thiếu `R` là đang test cây cũ, vô nghĩa). Ca `RunnerStepsMatchRaisesEventsAndDetachesBrains` hỏng ngoài Unity là bình thường.
- Test chữ và giao diện: `S=$PWD/.tmp/ws/<tên cây>/Assets/GameZombie bash .tmp/replay-g/text-keys/run.sh`
- Mô phỏng nhiều trận với 6 bot ngoài Unity: xem `.tmp/handoff/rogue-specials.md`, `.tmp/handoff/next.md` và phần đầu `tools/qa/*.py`.
- Python: `python -X utf8 -I <tệp>`. ffmpeg: `.tools/ffmpeg/bin/ffmpeg.exe`.

## Mã
- `Scripts/Sim` là C# thuần 60 Hz, máy chủ phòng quyết định; `Host` chạy trận, `Net` đồng bộ, `Client` hiển thị, `Editor` dựng cảnh và asset. `Sim` không gọi `UnityEngine` ngoài kiểu toán. Không cấp phát mỗi bước. Ngẫu nhiên lấy từ seed (`SimRandom`).
- Enum chỉ thêm ở cuối. Bản 5.4 dùng `NetProtocol.Version = 11`. Tắt hết phần mới thì trận phải trùng băm với bản trước.
- Chữ người chơi đọc: chỉ trong `Client/UI/UiText*.cs`, đủ hai thứ tiếng `UiText.T("Việt", "Anh")`; tên phím lấy từ `UiText.Keys.cs`. Thuật ngữ tiếng Anh: `.tmp/handoff/lang.md` mục 7.
- Viết như mã xung quanh: gọn, chú thích tiếng Anh ngắn nói lý do. Tệp mới trong `Assets/` phải có `.meta` (guid ngẫu nhiên hoặc theo `.tmp/replay-g/metas.py`).
- Không thêm từ khóa shader nếu tránh được: mỗi từ khóa làm lượt dựng exe dài thêm khoảng 30 phút. Không đụng tệp dựng cảnh (`Editor/Art/Pieces`, `StageBuilder`…): đổi là phải nướng lại ánh sáng.
- Asset mới: dự thảo dòng cho `THIRD_PARTY_ASSETS.md` trong bàn giao, lead ghi sổ.

## Bàn giao
Ghi dần vào `.tmp/handoff/54-<tên>.md` ngay từ khi có phần dùng được (ghế có thể bị ngắt bất cứ lúc nào): tệp mới, tệp sửa, lệnh đã chạy với **số thật**, việc cần Unity, ảnh hoặc tiếng cần người xem, điều chưa làm. Trả lời cuối cho lead ngắn gọn, tiếng Việt. Không báo "đạt" cho thứ chưa chạy.
Ai làm gì: Sim và bot của Câu Điện, Gánh = `spec`; thẻ C09 C10 C11 C16 = `cards-a`; thẻ D3 D4 D6 D7 D8 = `cards-b`; dáng zombie = `poses`; tay cầm PlayStation = `keys2`; mô hình = Blender; tiếng; lời thoại; hình thẻ; QA. Đụng tệp ngoài phần mình thì ghi rõ trong bàn giao.
