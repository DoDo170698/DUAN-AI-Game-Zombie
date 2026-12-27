# Đối chiếu "đã duyệt" và "đã làm"

27/12/2026, chụp lúc 13:15. Chỉ đọc mã và báo cáo; không chạy exe, Unity hay test nào. Số đo và số test là của QA hoặc lead, có ghi nguồn.
Mã đối chiếu: `.tmp/ws/next/Assets/GameZombie` (5.3 + nhãn PlayStation). `S/` = `Scripts/` trong đó. GD = `docs/team/roguelite-run/04-game-design.md`. 01 = `docs/team/first-playable/01-requirements.md`.
"Không thấy" = grep mã không ra; tính năng có thể nằm dưới tên khác. Giờ công là **ước lượng của BA**, chưa hỏi ghế làm.

**Ba điều cần biết trước khi báo người dùng**
1. Bản người dùng đang chơi được là **5.1** (`Builds\Windows`, 10:12). Voice chat, tiếng Anh, đổi phím, tay cầm chỉ có trong mã 5.2–5.3, **chưa có trong exe nào đã kiểm**.
2. Lần QA trọn bộ gần nhất là **bản 5**. 5.1 mới kiểm nhóm 1/8; 5.2, 5.3 chưa kiểm trên exe.
3. Chưa có người thật nào chơi thử, chưa ai nghe tiếng, chưa có hai máy thật nối với nhau. Mọi con số cân bằng là 6 bot.

## 1. Bảng theo mốc

### M1 Chơi được đầu tiên
| Hạng mục | Trạng thái | Chỗ |
|---|---|---|
| Vòng chơi, 6 người, 5 bot, bắn, gục, cứu, thắng thua | Xong có kiểm (bản 5: 31/38 AC đạt) | `docs/team/first-playable/05-test-report.md` |
| AC-17 (L-27), AC-20 (L-19) | Xong chưa kiểm: hỏng ở bản 5, đã sửa trong 5.1, chưa đo lại đủ trên exe | cùng báo cáo, `.tmp/handoff/qa.md` |
| AC-25, 27, 28, 29, 38 | Chờ | cùng báo cáo |
| Hiệu năng AC-29: 60 fps, 150 zombie | Hai cảnh đo được (152–156 và 121–130 fps; 1% thấp 79–82 và 59–65). **Cảnh cố thủ chưa có lần đo hợp lệ** (35 xác, cần 38) | `05-test-report.md`, `perf.md` |
| L-12, L-16, L-17 chạy lại; L-14 khựng phút đầu; L-13 còn chói nhẹ | Chưa xong | `qa.md` |
| Đồ họa tả thực, sổ giấy phép, màn ghi công | Xong có kiểm; một số giấy phép chờ xác nhận (M6) | `THIRD_PARTY_ASSETS.md` |

### M2 Co-op mạng
| Hạng mục | Trạng thái | Chỗ |
|---|---|---|
| Phòng, sảnh, tìm phòng LAN, vào giữa trận, bot nhận lại thân, mời ra | Xong có kiểm **trên một máy** (6 tiến trình, 8,4 KB/s mỗi khách) | `S/Net/`, `S/Client/Net/` |
| Hai máy thật, Internet, mạng xấu ngoài đời | Thiếu: chưa thử | - |
| Mời bạn qua Steam, xuyên NAT, mã hóa | Thiếu, chờ App ID | `S/Net/UdpTransport.cs:13` |
| Chủ phòng rời thì trận kết thúc | Đúng thiết kế, là giới hạn cần nói rõ | `docs/team/coop-network/03-architecture.md` |
| Thư viện mạng | Đã đổi có lý do: tự viết UDP, không dùng NGO | coop 03, N12/N13 |

### M3 Roguelite
| Hạng mục | Trạng thái | Chỗ |
|---|---|---|
| Chuyến 4 chặng, phòng an toàn, lưu giữa chặng, Bầu Sô, 3 độ khó, Chuyến Hôm Nay, danh hiệu, ảnh chuyến | Xong; bản 5 có kiểm phần chính, phần của 5.1 mới kiểm nhóm 1 | `S/Sim/Run/`, `qa.md` |
| 15/24 lá thẻ; 4 thử thách mở khóa | 15 xong. 9 lá và 4 thử thách của C09, C10, C11, C16 **đang làm 5.4**. Đủ 8 thử thách như GD 5.1 | `S/Sim/Cards/`, `.tmp/ws/cards-a`, `cards-b` |
| Zombie đặc biệt | 4 loại + trùm xong. Câu Điện, Gánh **đang làm 5.4** | `S/Sim/Specials/`, `.tmp/ws/spec` |
| Mảnh bản đồ | P01–P05 xong, P06 **đang làm 5.5**. P07, P08, P09 thiếu (GD cho phép cắt) | `.tmp/ws/p06` |
| Ghép mảnh | **Lệch**: 4 cặp cố định, GD 2.3 là 22 cặp | `S/Sim/Run/RunPlanner.cs` |
| Dấu đường | 4 loại xong, Kẹt Xe **đang làm 5.5**, Cúp Điện thiếu | `S/Sim/Run/RunContracts.cs:6` |
| Sáu nghề, thẻ nghề | **Thiếu** (GD 5.1); hợp đồng lát 2–4 để ngoài đợt, chưa ai nhận lại | `03-architecture-lat-2-4.md:9` |
| Cân bằng | Đo bằng 6 bot, bản 5.1: Dạo Đêm 69%, Đêm Thường 35,5%, Thức Trắng 8%. Kiểu chơi cẩn thận ở Đêm Thường thắng 31,5%, dưới mốc 35–50% GD 8.2 đặt cho người chơi trung bình; `next.md:130` đã chốt giữ số, chờ người thật | `.tmp/handoff/next.md:130` |

### M4 Tiếng nói
| Hạng mục | Trạng thái | Chỗ |
|---|---|---|
| Nói theo khoảng cách, zombie nghe, nhấn để nói, ngưỡng, tắt tiếng từng người | Xong chưa kiểm trên exe chính thức. Hai tiến trình với **âm giả**: trung vị 107 ms, 0/1.841 gói mất | `S/Client/Voice/`, `.tmp/handoff/voice-chat.md` |
| Micro thật, hai máy thật, 6 người cùng nói | Thiếu: chưa thử | cùng tệp |
| Khử vọng, lọc ồn, âm lượng từng người, nhớ người đã tắt tiếng | Thiếu | `S/Client/Voice/TeamVoices.cs:93` |
| Bánh xe câu nhanh cho người không có micro | **Thiếu** (GD 4.1) | không thấy |

### M5 Nội dung
| Hạng mục | Trạng thái | Chỗ |
|---|---|---|
| 6 nhân vật, 5 vũ khí, 340 câu thoại, nhạc | Xong; hình có kiểm, **tiếng chưa ai nghe** | `.tmp/handoff/voice.md`, `weapons2.md` |
| Tiếng Anh, đổi phím, tay cầm | Xong chưa kiểm: 182/182 test ngoài Unity; chưa có exe đã kiểm, chưa có người bản xứ đọc | `5.3.md` |
| Tư thế zombie mới | Đang làm 5.4 | `.tmp/ws/poses` |
| 5 hoạt ảnh Mixamo | Thiếu, chờ đăng nhập Adobe | `USER-DOWNLOADS.md` |
| Đồ ngoại hình mở khóa | Thiếu (GD 5.1, trong danh sách được cắt) | không thấy |

### M6 Steam
| Hạng mục | Trạng thái | Chỗ |
|---|---|---|
| Kế hoạch phát hành | Bản nháp | `docs/team/first-playable/09-phat-hanh-steam.md` |
| Trailer 80 giây | Bản nháp: chữ Việt; chưa có mưa, súng tiểu liên, dao, gục và cứu, trùm ở góc nhìn thứ nhất | `.tmp/handoff/trailer.md` |
| Tài khoản, App ID, SteamTransport, thành tựu, demo, ảnh cửa hàng, thử máy sạch, quy trình vá | **Thiếu toàn bộ** | không có mã Steam |

## 2. Danh sách THIẾU, xếp theo mức người chơi nhận ra
Nướng: có phải nướng lại ánh sáng không. ND: có cần người dùng không. Không gồm việc 5.4, 5.5 đang làm.

### Người chơi thấy ngay
| # | Thiếu gì | Yêu cầu ở đâu | Giờ | Nướng | ND |
|---|---|---|---|---|---|
| 1 | Exe có voice chat, tiếng Anh, tay cầm **và đã qua QA** | 01 M4, M5 | dựng ~1, QA 3–4 | Không | Không |
| 2 | Chơi với bạn qua Internet mà không phải mở cổng hay dùng VPN | 01 M2, M6 | 6–10 sau khi có App ID | Không | **Tài khoản Steam** |
| 3 | Bản đồ lặp: chặng 1 luôn P01+P02, chặng 2 luôn P02+P01, nên lượt nào cũng gặp lại hai khu này. Thêm cặp cho chặng 1, 2 | GD 2.3 luật 1 | 3–5 | **Có**, từng cặp mới | Không |
| 4 | Người thật chơi thử: vui không, khó không, đủ 20 phút không. Bot chạy vội xong chuyến trong khoảng 18 phút, dưới mức 20–30 phút | CLAUDE.md, GD 8.3 (3 lượt mỗi lát) | 2–3 của người chơi | Không | **Có** |
| 5 | Sáu nghề: chọn ai cũng như nhau. Cần C09, C10, C16 của 5.4 trước | GD 3.1, 5.1 | 3–4 | Không | Không |
| 6 | Thử voice chat bằng micro thật, trên hai máy | 01 M4 | 1–2, cộng sửa nếu có | Không | **Micro thật, máy thứ hai** |
| 7 | Có người nghe hết tiếng, thoại AI và nhạc | `08-audio-plan.md` | 1–2 | Không | **Có** (tai người) |

### Nhận ra sau vài lượt
| # | Thiếu gì | Yêu cầu ở đâu | Giờ | Nướng | ND |
|---|---|---|---|---|---|
| 8 | Bánh xe câu nhanh cho người không có micro | GD 4.1 | 2 | Không | Không |
| 9 | Dấu đường Cúp Điện. Lưu ý: `visionRange` chưa có hệ số nên zombie chưa thể "nhìn gần lại" | GD 2.4, 1.5 | 4–6 | **Có**, bản nướng thứ hai cho P02, P04 | Không |
| 10 | Trợ năng: công tắc kéo dài báo trước ×1,5 (nay chỉ có ×1,3 gắn với độ khó Dạo Đêm); chú thích tiếng kèm hướng cho mọi con đặc biệt | GD 8.2 | 2–3 | Không | Không |
| 11 | Đổi thẻ cho bot, 1 lần mỗi phòng an toàn | GD 3.1 | 1–2 | Không | Không |
| 12 | "Tối đa 3 khoảnh khắc" ở màn kết quả | GD 7 | 1,5–2 | Không | Không |
| 13 | Âm lượng từng người, nhớ người đã tắt tiếng | Không có yêu cầu đã duyệt: đề xuất | 1–2 | Không | Không |
| 14 | 5 hoạt ảnh Mixamo | `USER-DOWNLOADS.md` | 1–2 | Không | **Đăng nhập Adobe** |
| 15 | P07, P08, P09 | GD 2.2, nằm trong danh sách "cắt trước" | 5–7 mỗi mảnh | **Có** | Không |
| 16 | Đồ ngoại hình mở khóa | GD 5.1, được cắt | chưa ước | Không | Không |

### Người chơi không thấy, nhưng chặn phát hành
| # | Thiếu gì | Yêu cầu ở đâu | Giờ | Nướng | ND |
|---|---|---|---|---|---|
| 17 | Tên game, tên công ty (đang là `DefaultCompany`), mở Steamworks: 100 USD, chờ 21 ngày, thuế tới 30 ngày. **Đường dài nhất, nên bắt đầu trước** | 09 | 0,5 phần mã | Không | **Có**, tự nhập tiền, thuế, ngân hàng |
| 18 | Tệp lưu nằm cạnh exe (`settings.json`, `profile.json`, `run.json`): hỏng nếu thư mục cài không cho ghi | 09 A2 | 1–2, gồm chuyển tệp cũ | Không | Không |
| 19 | Lời báo ở màn co-op rằng người trong phòng thấy được địa chỉ IP (không thấy trong `S/Client/UI`) | 09 A5 | 0,5 | Không | Không |
| 20 | Đo lại AC-29 cảnh cố thủ; L-12, L-14, L-16, L-17 | 01 AC-29 | 1–2, máy phải rảnh | Không | Không |
| 21 | Xác nhận giấy phép TPA-101, 103, 104, 106, 114; mặt người TPA-086…089; giọng AI TPA-187 | sổ giấy phép, 09 | 1–2 | Không | **Có**, quyết định cuối |
| 22 | Thành tựu, bản demo, ảnh cửa hàng, trailer Anh, gói sạch, thử máy sạch, quy trình vá | 09 | 2–3 riêng thành tựu; còn lại chưa ước | Không | **App ID, máy sạch** |
| 23 | Giấy phép phát hành ở Việt Nam (Nghị định 147) | 09 | ngoài phần mã | Không | **Có** |

**Thứ tự đề nghị sau 5.4 và 5.5:** 1 → 3 → 5 → 18, 19 → 8 → 11, 12 → 10 → 20. Song song: nhờ người dùng làm 17, 6, 7, 4.
**Nên nói rõ là cắt, không im lặng:** 15 (P08, P09) và 16. Mục 9 quyết sau khi có thêm cặp bản đồ.

## 3. Mâu thuẫn giữa tài liệu và mã

### Rủi ro thật, cần xử lý trong mã
| Chỗ | Vấn đề | Việc |
|---|---|---|
| `S/Sim/Run/RunContent.cs:10` | `Version = 1`, phải tăng bằng tay khi đổi mảnh, thẻ hay số. 5.4 và 5.5 đổi cả ba. Quên thì Chuyến Hôm Nay giữa hai bản có thể khác nhau mà vẫn cùng seed | Tăng khi gộp 5.4 và khi gộp 5.5; xem lại các bản trước có lẽ ra phải tăng không |
| `S/Net/NetProtocol.cs:49` | Đang là 10, 5.4 dùng 11 | 5.5 thêm `RoutePiece.P06`, `RouteMark.Jam` thì phải tăng tiếp |

### Tài liệu cần sửa
| Tệp, mục | Đang viết | Thực tế | Loại |
|---|---|---|---|
| `CLAUDE.md` "Chưa chốt" | Thư viện mạng nghiêng về NGO, chờ đo | Đã chốt UDP tự viết, thêm Steam Sockets sau | Cũ. Người dùng hoặc lead sửa |
| 01, đầu tệp | "Bản nháp" | Đã dùng làm chuẩn nghiệm thu | Cũ |
| 01, "Ngoài phạm vi" | Không tay cầm, đổi phím, nhiều ngôn ngữ | 5.3 có cả ba | Chỉ đúng cho M1; ghi rõ |
| 01, QĐ-04, 05, 07, 08, 10, 11; BR-08, 09, 12, 16, 20, 22, 24; AC-13, 14, 22 | Luật của M1 | M3 đổi hoặc thêm ngoại lệ: người chết trở lại ở phòng an toàn, nhận thân bot sau 15 giây, 5 vũ khí, zombie đặc biệt, 3 độ khó, thắng bằng hạ trùm | Đổi có lý do. Thêm bảng "bị thay ở M3" thay vì sửa từng dòng |
| GD 2.1 | Hai ô nạp rời, ghép tự do | Một scene nướng cho mỗi cặp, vì ánh sáng probe chỉ nhận một bộ | Đổi có lý do (`03-architecture-lat-2-4.md:145`) |
| GD 2.3 | 22 cặp; không lặp mảnh trong một lượt | 4 cặp; P01, P02 lặp | **Lệch, chưa thấy ai ghi lý do** |
| GD 3.1 | 4 thẻ cá nhân + 3 thẻ đội | Tối đa 7 lá mỗi người | Cần xác nhận rồi sửa |
| GD 1.5 | Im Ắng luôn có 2 Ông Gác | Tối đa 1: `quietGuards = 2` nhưng bị `Guard.maxAlive` chặn | Đã quyết (`.tmp/handoff/next.md:89`); sửa GD |
| GD 5.1 | 16 lá mở sẵn, gồm C02, C05 | 11 mở; khóa C02, C03, C05, C14 | Tài liệu 07 đã thay; ghi lại vào GD |
| GD 8.2, 07 mục 1 | Thức Trắng ×1,2 | 1,1 | Đổi khi cân bằng |
| GD 8.2 và 07, so với `5.4.md:36` | Mục tiêu 6 bot 50–70 / 20–40 / 0–15% | 60–75 / 30–45 / 5–15% | **Hai chuẩn khác nhau.** Đề nghị lấy `5.4.md`; kết quả 5.1 đạt cả hai |
| coop 03, đầu tệp và mục 8 | "Chưa chạy trong Unity"; đuổi người chưa làm | Đã chạy; đã có nút "Mời ra" | Cũ |
| 09 | `submitAnalytics: 1`; 5.1 chưa đo; chưa có tiếng Anh | Đã là 0; 5.1 đo nhóm 1; tiếng Anh có trong 5.3 | Cũ |
| `docs/team/first-playable/05-test-report.md` | Kết luận cho bản 5 | Đã có 5.1, đang tới 5.4 | Cập nhật khi có QA cho 5.3 |
| `roguelite-run/`, `coop-network/` | Không có 01 và 05 riêng | Tiêu chí M2–M4 rải trong hợp đồng và tệp bàn giao | Thiếu truy vết. Gom thành một bảng, 1–2 giờ |
| `.tmp/handoff/bao-cao-cuoi.md`, "Chưa làm" | Thiếu nhiều mục | Cần thêm: 4 cặp bản đồ, nghề, bánh xe câu nhanh, khoảnh khắc, đổi thẻ bot, trợ năng, thành tựu, demo, chỗ lưu, chủ phòng rời là hết trận | **Sửa trước khi báo người dùng** |

## 4. Độ chắc
- Thấy trực tiếp trong mã: số thẻ, mảnh, dấu đường, cặp bản đồ, phiên bản, chỗ lưu, `DefaultCompany`, `submitAnalytics: 0`.
- Chỉ dựa vào grep không ra: mục 5, 8, 10, 11, 12, 16, 19. Hỏi ghế làm một câu trước khi nói chắc với người dùng.
- Thời gian nướng mỗi cặp có hai số: khoảng 16 phút (hợp đồng lát 2–4, ước) và 2–5 phút (`5.3.md`). Lấy số đo khi nướng P06.
