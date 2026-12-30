# Thiết kế game M3: lượt chơi roguelite "Chuyến Đêm"
Ngày: 2026-12-26. Nền: luật và số của `docs/team/first-playable/04-game-design.md` (gọi là **04-M1**); chỗ nào không nhắc lại thì giữ nguyên.
Cập nhật 27/12/2026 theo bản 5.5, bản cuối về nội dung. Chỗ nào game làm khác bản thiết kế thì ghi số đang chạy ngay tại chỗ, kèm **(5.5)**.
Nhãn: **[ĐO]** lấy từ số đo M1 · **[GĐ]** giả định, phải chơi thử hoặc đo mới tin · **[DUYỆT]** đã chốt theo mặc định ở mục 10, người dùng vẫn đổi được. Mọi số không có nhãn là giá trị khởi điểm. Khóa cấu hình viết camelCase, "nửa góc", mét, giây như 04-M1.

**Số đo M1 dùng làm gốc [ĐO]** (30 seed, 6 bot, `.tmp/qa/out/next/n3.txt`, bản chỉnh 17:09 ngày 26/12):
| Chỉ số | Giá trị | Bài học cho M3 |
|---|---|---|
| Thắng | 57% (17/30); lượt thắng dài 513 s | Hai biến thể sát bên cho 40% và 80%: kết quả rất nhạy, chỉnh từng khóa một |
| Trên đường | 280 s, 29 zombie hạ/phút, **0 trận thua, chưa ai gục** (gục đầu tiên ở giây 407) | Đường đi đang quá hiền; M3 đặt bài toán mới ở đây |
| Cầm cự | 220 s, 94 zombie hạ/phút, 12/13 trận thua ở đây, trung vị 10 s trước khi xe tới | Bốn lần cầm cự dài sẽ mệt và giống nhau; M3 rút còn 60–90 s |
| Đạn súng chính | 56% lúc gọi xe, 1% lúc hết; 5/6 súng cạn | Đạn là đồng hồ thật của trận; phải tiếp đạn giữa chặng |

**Trụ cột M3**
1. **Mỗi đêm một chuyện**: đường, thẻ và zombie đặc biệt đổi cách chơi, không chỉ đổi số.
2. **Tiếng động là vũ khí hai lưỡi**: nói, còi và loa vừa cứu đội vừa gọi bầy.
3. **Sáu người, sáu việc**: mỗi zombie đặc biệt đòi một cách chia việc khác nhau; bot nhận được mọi vai.
4. **Phố đêm Việt Nam đời thường**: xóm trọ, chợ, quán, karaoke. Không dùng tôn giáo, chính trị, thảm họa thật, thương hiệu thật.
## 1. Vòng một lượt
### 1.1 Khung thời gian
Ba chặng và một chặng cuối, nối bằng ba phòng an toàn. Câu chuyện một dòng: chuyến xe cuối rời bến lúc gần sáng, đội phải băng qua khu phố để kịp.
| Đoạn | Nội dung | Bot, s [GĐ] | Đồng hồ trong game |
|---|---|---|---|
| Chặng 1 "Ra Hẻm" | 2 mảnh, 1 cổng, điểm giữ 60 s | 290 | 22:00 |
| Phòng an toàn 1 | Hồi, thẻ, chọn đường | 75 | 23:30 |
| Chặng 2 "Giữa Phố" | 2 mảnh, 1 cổng, điểm giữ 75 s | 305 | 23:45 |
| Phòng an toàn 2 | như trên | 75 | 01:30 |
| Chặng 3 "Sâu Trong Chợ" | 2 mảnh, 1 cổng, điểm giữ 90 s | 320 | 01:45 |
| Phòng an toàn 3 | như trên, báo trước trùm | 75 | 03:45 |
| Chặng cuối "Kịp Chuyến" | Bến xe: đi vào 60 s, trùm khoảng 180 s, lên xe 30 s | 270 | 04:00–05:00 |
| **Tổng** | | **1.410 s = 23,5 phút** | Người thật thêm khoảng 15% [GĐ]: **27 phút** |
### 1.2 Nhịp trong một chặng
| Lúc | Pha | Cảm xúc |
|---|---|---|
| 0–25 s | Cửa phòng an toàn mở, chưa sinh bầy; nghe trước zombie đặc biệt của chặng | Dè chừng |
| Mảnh 1, khoảng 110 s | Tích lũy → bầy 1 → nghỉ; vật phẩm nằm ở nhánh phụ | Tự tin, tham đồ |
| Cổng, 20 s | Tiếng ồn, xin Cao trào như M1 | Dồn ép |
| Mảnh 2, khoảng 95 s | Tích lũy có **bài toán đặc biệt** → bầy 2 | Phải chia việc |
| Điểm giữ 60/75/90 s, thêm giờ cho bầy bị bỏ lại (mục 1.3) | Bật cầu dao mở cửa phòng an toàn, giữ tới khi cửa mở | Cao trào |

Vào phòng rồi thì giữ E 2 s để đóng cửa. Cửa chỉ đóng được khi không còn ai **Khỏe** ở ngoài; người gục ở ngoài bị bỏ lại và tính như chết. Người đóng cửa phải quyết định, đó là chủ ý.
### 1.3 Điểm giữ giữa lượt (thay lịch đợt của 04-M1 mục 5.5)
| Khóa | Chặng 1 | Chặng 2 | Chặng 3 |
|---|---|---|---|
| stageHoldSeconds | 60 s | 75 s | 90 s |
| Đợt thường: giây thứ / số zombie | 5 / 18 | 5 / 20 | 5 / 22 và 35 / 28 |
| Đợt cuối: giây thứ / số zombie | 35 / 34 | 50 / 36 | 65 / 42 |
| stageHoldTrickleRate | 0.4 zombie/s | 0.5 zombie/s | 0.5 zombie/s |
| Tổng, zombie/phút | 76 | 75 | 91 (đội hạ được 94 [ĐO]) |
| `wayZombies`, zombie phải hạ trên đường | 220 | 200 | 210 |

**Bầy bị bỏ lại** (bản 5.1). Chạy qua zombie mà không dọn thì chúng tới điểm giữ. Lúc bật cầu dao hoặc gọi cứu hộ: nợ = `wayZombies` − số đã hạ − số đang đuổi theo đội. Cứ đủ 24 con nợ (`leftBehindWave`) thành một đợt 24 con; các đợt cách nhau 20 s (`leftBehindWaveSeconds`), tới **trước** các đợt của điểm giữ, và cửa mở muộn đi đúng chừng đó. HUD nói rõ "thủ thêm 2:00 vì bầy bị bỏ lại". Chặng cuối dùng 70 con, trận nhanh dùng 100 con (`Boss.wayZombies`); ở đó Bầu Sô tới sau các đợt này. Đội dọn đường không nợ gì.
- Con đang đuổi theo một đội không nợ được trừ vào đợt đầu của điểm giữ, để bầy vừa gọi và đợt đầu không chồng lên nhau. Vào điểm giữ thì phần bầy chưa ra của điều phối bị bỏ.
- Trời mưa (Mưa Lớn) thì chỉ đòi 60% số con, vì zombie nghe đội ít hơn. **[ĐO]** 200 chuyến mỗi kiểu, seed 1–200, bản 5.1: chạy vượt nợ 5–6 đợt mỗi chặng, thắng 14% (trước luật này 39%), lượt thắng dài 1.063 s (trước 704 s). Người cẩn thận nợ 0 đợt ở 96–100% số chặng, thắng 31,5% (trước 22%), qua ba chặng đầu 88,5%. 6 bot thắng 35,5%, qua ba chặng đầu 97%.
### 1.4 Phòng an toàn "Tiệm Tạp Hóa"
Điều phối dừng hẳn, zombie ngoài cửa bị xóa. Không ép giờ khi chơi một mình; từ 2 người thật trở lên thì `safeRoomMaxSeconds` = 90, còn 15 s có chuông.
1. **Hồi**: ai dưới 60 HP lên 60; ai hết túi được 1 túi; túi dùng ngay trong phòng được bù lại lúc rời đi (bản 5.1); đạn dự trữ dưới 85% lên 85% (`safeAmmoShare`).
2. **Người chết quay lại** với 50 HP và một súng đầy 50%, mất 1 thẻ cá nhân mới nhất (giữ thẻ nghề). Lý do: ngồi xem 20 phút là lý do bỏ game. **[DUYỆT]** đổi BR-08.
3. **Thẻ**: mỗi người 1 thẻ cá nhân, cả đội 1 thẻ đội (mục 3).
4. **Chọn đường**: hai tấm bìa trên quầy (mục 1.5). Mỗi người thật một phiếu, 20 s, hòa thì chủ phòng quyết định. Bot không bỏ phiếu; khi tự chơi lấy theo luồng seed `Route`.

**Chết giữa chặng**: xem đồng đội 15 s rồi được nhận thân một bot còn sống (BR-02 đã có sẵn kỹ thuật); về phòng an toàn thì trả bot, lấy lại nhân vật của mình. **[DUYỆT]** đổi QĐ-05. Không còn bot thì xem tới phòng an toàn.
**Thua**: không còn ai Khỏe (BR-25), kể cả khi còn thời gian. **Thắng**: hạ trùm và có ít nhất một người Khỏe trên xe. **Bỏ dở**: lượt một mình được lưu ở đầu mỗi phòng an toàn (seed, thẻ, máu, đạn), tiếp tục một lần rồi xóa bản lưu. Lượt co-op không lưu ở M3.
### 1.5 Chọn đường
Mỗi tấm bìa ghi rõ: tên mảnh 2, dấu đường, zombie đặc biệt chính, phần thưởng. Hai bìa không bao giờ trùng dấu đường. Rủi ro và phần thưởng đều hiện, không giấu.
| Dấu đường | Đổi gì | Thưởng |
|---|---|---|
| Đường Quen | Không đổi | Thêm 1 hộp đạn |
| Đông Người (5.5) | Bầy lớn +15% số con | Mỗi người thêm 1 lần đổi 3 lá |
| Im Ắng | Bầy lớn −35%; hay có Ông Gác (5.5: nhiều nhất 1 con cùng lúc); mọi tiếng ồn của đội vang xa ×1.3 | 2 túi cứu thương ở mảnh 1 |
| Cúp Điện (có từ 0.7) | Mất đèn đường; zombie nhìn 25 → 15 m, đội dựa vào đèn pin. Chỉ ở chặng 2, 3, trên ba cặp có cảnh tối: P02–P01, P04–P06, P04–P02 | Thẻ đội kế chắc chắn từ Hiếm |
| Mưa Lớn | Bán kính mọi tiếng ồn ×0.6 cho cả hai phía; nước đọng làm Câu Điện phóng xa ×1.5 | Vượt chặng êm hơn |
| Kẹt Xe (5.5) | Thêm 6 xe bỏ lại (ba gác, xe đẩy, xe khách): nhiều góc khuất, chỗ hẹp còn 2,0–2,5 m. Chỉ có ở chặng 2 và 3, 35% số lần chọn đường có một bìa kẹt xe, không bao giờ trên bìa có mưa | Thêm 2 hộp đạn trên xe |
## 2. Ghép màn theo seed
### 2.1 Nguyên tắc: hai ô cố định, không xoay, không gương
Ánh sáng màn được nướng sẵn (04-M1, `07-rendering-plan.md`), nên mảnh không được trôi tự do. Mỗi chặng gồm đúng hai ô ở tọa độ cố định; đổi mảnh trong ô, không đổi vị trí ô.
| Phần | Vùng z (m) | Rộng (m) | Ghi chú |
|---|---|---|---|
| Phòng an toàn nam | −12..0 | 12 | Cùng một mẫu với phòng bắc |
| Ô 1 | 0..60 | 76 | Cổng ở đầu bắc |
| Khớp 1 | 60..68 | 44 | Hành lang ngang, nối cửa lệch nhau, có 2 vách che tầm nhìn |
| Ô 2 | 68..128 | 76 | Có chỗ cho điểm giữ ở 16 m cuối |
| Khớp 2, phòng an toàn bắc | 128..136, 136..148 | 44, 12 | Cầu dao điểm giữ nằm ở khớp 2 |

- Cửa nam/bắc của mỗi mảnh nằm ở một trong ba chỗ: x = −20, 0, +20 m. Khớp nối cửa bất kỳ với cửa bất kỳ, và che đường ghép ánh sáng.
- **Đã làm khác (5.5):** mỗi **cặp** mảnh là một scene nướng sẵn, `Stage_<ô 1>_<ô 2>`, vì bộ đầu dò ánh sáng của Unity chỉ nhận một bộ dữ liệu cho mỗi cảnh. Tám cặp cộng bến xe là chín scene chơi được; bản 0.7 thêm hai cặp có P07. Một scene nặng 23–164 MB, nên bốn cặp mới của 5.5 thêm khoảng 0,1–0,65 GB.
- **Sang chặng**: đóng cửa phòng bắc → màn tối 1 s → bỏ hai ô cũ, nạp hai ô mới, dời mọi người bằng một phép tịnh tiến về phòng nam. Hai phòng giống hệt nên người chơi thấy như chưa rời phòng. NavMesh dựng một lần trong lúc màn tối, sau khi ghép. Không dựng lại trong lúc đánh. Tech lead quyết định cách làm; mục tiêu trải nghiệm: nạp xong dưới 5 s trên GTX 1660 SUPER [GĐ].
### 2.2 Danh sách mảnh
| Mã | Mảnh | Nguồn | Bài toán không gian | Ô |
|---|---|---|---|---|
| P01 | Hẻm Gấp | `Level_M1` A, B1–B3, nhà A1–A3 (sâu 60 m) | Hẹp 4 m, ba nhà ngách | 1, 2 |
| P02 | Sân Chợ | `Level_M1` C, D, D2, E (sâu 58 m) | Rộng rồi thắt lại, hai lối | 1, 2 |
| P03 | Bến Xe | `Level_M1` F | Sân trùm, 4 hướng | Chỉ chặng cuối |
| K01 | Tiệm Tạp Hóa | **Mới**, ghép từ mảng tường, kệ, cửa cuốn có sẵn | Phòng an toàn 12×12 m | Phòng |
| P04 | Xóm Trọ | **Mới, ưu tiên 1**: hai dãy phòng, sân giữa 8 m | Nhiều cửa hai bên, chia đôi đội | 1, 2 |
| P05 | Phố Quán | **Mới, ưu tiên 2**: đường 14 m, vỉa hè, xe đỗ, bàn ghế nhựa | Tầm bắn dài, ít chỗ nấp | 1, 2 |
| P06 | Bãi Giữ Xe | **Có từ 5.5**: các hàng xe máy cao 1,1 m, mái tôn | Mê cung thấp: nhìn được, không đi thẳng được | 1, 2 |
| P07 | Karaoke Ngõ Nhỏ | **Có từ 0.7**: nhà 24×46 m, hành lang 3 m gấp hai lần, 8 phòng thông nhau qua lỗ tường, lối nhân viên và kho chạy song song, loa bật được | Trong nhà, tiếng ồn, neon | 2 |
| P08, P09 | Nhà Lồng Chợ; Công Trình Nhà Ống | **Chưa làm** | Tối, cột đều, hai trục chéo; vật liệu chắn lối, lưới che | 2; 1 |
### 2.3 Luật ghép
1. Lặp mảnh ít nhất có thể (5.5): không đi lại đúng hai mảnh đã đi, không vừa ra khỏi mảnh nào lại vào mảnh đó. Đo được trung bình dưới 1,45 mảnh lặp mỗi chuyến, nhiều nhất 2, và lần sau có cửa, vật cản khác.
2. Không ghép hai mảnh hẹp liền nhau (P01–P07), không ghép hai mảnh rộng liền nhau (P02–P05).
3. Chặng 1 chỉ dùng bốn cặp có dấu * ở dưới, nên luôn đi qua P05; chặng 3 luôn đi qua P02; P06 chỉ có ở chặng 2 và 3 (5.5).
4. Mỗi mảnh khai báo: 3 cửa có thể mở, 4–6 ngách sinh, 8 chỗ vật phẩm, 3 chỗ vật cản, 3 chỗ zombie đặc biệt, đường mốc cho bot. Seed chọn tập con.
5. `LevelValidator` chạy trên **mọi cặp hợp lệ** lúc dựng, không phải lúc chơi: đường đi trọn vẹn, từ ô nào cũng có ít nhất 2 ngách hợp lệ BR-15, đường chính 110–190 m. Cặp hỏng bị loại khỏi danh sách.

**Mười cặp đang có (0.7)**, theo thứ tự đội đi: P01–P02, P02–P01, P04–P02, P01–P05*, P06–P02, P04–P06, P05–P04*, P05–P01*, P02–P07, P05–P07*. Bảng nằm ở `Sim/Run/RunPairs.cs`; thêm một cặp là thêm một dòng ở đó, dựng và nướng một cảnh, rồi tăng `RunContent.Version`. P04–P06 không được mở màn: 6 bot chỉ qua 81% (195/240), ba cặp mở màn qua 95–100%. P07 chỉ đi sau mảnh rộng (P02, P05). P05–P07 phải mở màn được: cặp mở màn nào cũng có P05, nên từ chặng 2 nó luôn thua các cặp chưa đi mảnh nào và sẽ không bao giờ ra. Trong P07 bầy ít hơn (`Run.houseCrowdScale` = 0,8), vì đội không lùi được: ở chặng 1, chưa có thẻ, 6 bot qua P05–P07 89% (64/72, bằng P05–P04) và P02–P07 93% (67/72); để đủ quân thì chỉ 58% và 53%. Mỗi cặp còn nhân với biến thể bên dưới.
### 2.4 Biến thể rẻ (mỗi mảnh rút 1–2)
| Biến thể | Làm bằng | Tác động chơi | Giá |
|---|---|---|---|
| Hướng cổng, chỗ công tắc | Chọn 1 trong 3 cửa | Đường đi khác 15–30 m | Rất rẻ |
| Vật cản | Bật 1 trong 3 nhóm: xe ba gác, chồng thùng, xe máy đổ | Đổi nút thắt và chỗ nấp | Rẻ |
| Nhà mở/khóa | Cửa cuốn đóng hoặc mở | Nhánh phụ có đồ hay không | Rất rẻ |
| Mưa, sương | Hạt, âm thanh, độ nhám, sương | Như dấu đường Mưa Lớn; sương giảm tầm nhìn cả hai phía còn 18 m | Vừa |
| Giờ | Màu trời, trăng (đang là đèn thời gian thực), hậu kỳ | Chỉ không khí; chặng cuối rạng sáng | Rẻ |
| Cúp điện | Cảnh thứ hai `Stage_<cặp>_Dark`, nướng riêng: trăng, đèn bão, nến, một máy phát mỗi mảnh | Như dấu đường Cúp Điện | **Đắt**: thêm một cảnh cho mỗi cặp; có ba (`Sim/Run/RunBlackout.cs`), cặp mở màn không đáng làm vì không bao giờ gặp lại |

Seed: các luồng mới `Route`, `Layout`, `Cards`, `Specials` tách khỏi luồng cũ, để thêm thẻ không làm đổi bản đồ. Gói Accept gửi seed và phiên bản nội dung; máy khách tự ghép, đối chiếu băm danh sách mảnh.
## 3. Thẻ nâng cấp
### 3.1 Cách nhận
| Lúc | Thẻ cá nhân | Thẻ đội |
|---|---|---|
| Sảnh | 1 trong 2 thẻ nghề của nhân vật (mục 5.1) | – |
| Tủ đồ cạnh cổng, chặng 1, 2, 3 (5.5) | Mỗi người 1 trong 3 lá | Cả đội 1 trong 3 lá |
| Phòng an toàn 1, 2, 3 | Mỗi người 1 trong 3 lá | Cả đội 1 trong 3 lá, bỏ phiếu như chọn đường |
| Cuối lượt mỗi người có (5.5) | Nhiều nhất 7 thẻ | Nhiều nhất 6 thẻ |

- Mọi người chọn cùng lúc, lá của ai người nấy thấy, nhưng ai cũng xem được thẻ đồng đội. Không có hai lá trùng trong một lần; thẻ đã có không ra lại. Mỗi người đổi cả 3 lá được 1 lần mỗi lượt. Tỉ lệ ra hiện ngay trên bàn: Thường 60%, Hiếm 30%, Độc 10%; từ phòng 3 là 45/38/17. Không bán, không liên quan tiền thật.
- **Bot**: chọn sau người thật 2 s bằng bảng điểm: +3 nếu cùng nhóm với thẻ người thật đang có, +2 nếu cùng nhóm với chính nó, −5 nếu thẻ ghi "bot không lấy"; hòa thì theo seed. Bot không tự đổi lá. Mã có sẵn luật tự đổi khi không lá nào hợp nhóm nào (`Roguelite.botRerolls`, `botRerollBelow` = 1) nhưng **mặc định tắt** ở bản 5.5: trên 320 chuyến cùng seed, bật thắng 26.6%, tắt thắng 30.0%; lượt đổi lại thuộc về thân nhân vật, nên sau phòng thứ nhất 91% số thân không còn lượt nào cho người vào giữa trận. **[CHƯA LÀM]** Luật gốc: người thật được đổi thẻ của một bot một lần ở mỗi phòng; cần nút trên bàn thẻ và một lệnh mạng mới. Luật viết thẻ: đổi **hành vi hoặc luật**, có giá khi mạnh, đọc xong trong 5 s, tối đa 18 từ trên mặt thẻ.
### 3.2 Thẻ cá nhân (16)
Nhóm: **Ồn** (kéo bầy), **Im** (lẩn, bắn lén), **Kề** (đứng sát nhau), **Liều** (máu thấp), **Khéo** (dụng cụ). T/H/Đ = Thường/Hiếm/Độc.
| Mã | Tên | Nhóm, độ | Tác dụng | Giá | Bot dùng thế nào |
|---|---|---|---|---|---|
| C01 | Giọng Vàng | Ồn, T | Còi hoặc hét: zombie thường trong 25 m bỏ mục tiêu, đuổi bạn 4 s; hồi 20 s | Bạn thành mục tiêu thật | Dùng khi có người gục cách mình 6–20 m và mình ≥ 60 HP |
| C02 | Bắt Nhịp | Ồn, H | Vừa nói/thổi còi: đồng đội trong 8 m không bị nở tâm trong 3 s | Tiếng nói của bạn vang xa ×1.5 | Thổi còi khi bầy lớn vào tầm 15 m, tối đa mỗi 12 s |
| C03 | Ném Vung | Ồn, T | Giữ F ném vung nồi 15 m, kêu leng keng 3 s, bán kính ồn 25 m; hồi 25 s | Trong 1 s không bắn được | Ném xa đội khi đợt thường vừa sinh |
| C04 | Chân Đất | Im, T | Bước và chạy không gây ồn; phát đầu vào zombie chưa phát hiện bạn gây ×2 | Câu Điện giật bạn ×2; sóng của trùm đánh bạn ×1.5 (5.5: thẻ ghi cả hai) | Luôn có hiệu lực; bot không đổi cách đi |
| C05 | Bịt Nòng | Im, H | Tiếng súng của bạn còn 15 m | `falloffStart` còn một nửa | Bot có thẻ đứng gần mục tiêu hơn 30% |
| C06 | Nín Thở | Im, T | Ngồi yên 2 s: zombie ngoài 4 m bỏ bạn | Có thẻ này thì không thổi còi được | Ngồi khi < 30 HP và không ai gục |
| C07 | Lưng Tựa Lưng | Kề, T | Có đồng đội trong 2 m sau lưng: chặn 1 đòn từ sau, mỗi 6 s | Không có tác dụng khi đứng một mình | Bot bám ở 2 m thay vì 5 m khi cầm cự |
| C08 | Chuyền Băng | Kề, T | Nạp khi cách đồng đội < 3 m: nhanh bằng 60% thời gian | Đồng đội đó mất 5 viên dự trữ | Nạp cạnh người còn > 50% đạn |
| C09 | Đỡ Hộ | Kề, H | Nhận thay nửa sát thương cho người gần nhất trong 5 m; mỗi lần đỡ hồi ngay đòn đẩy | Bạn mất máu thay | Tắt khi bot < 40 HP |
| C10 | Máu Nóng | Liều, H | Dưới 30 HP: bắn trúng đầu không tốn viên đó | Không hồi được quá 60 HP | Bot không lấy |
| C11 | Chưa Xong Đâu | Liều, Đ | Gục vẫn dùng súng chính; mỗi mạng +1.5 s chờ cứu (tối đa 40 s) | Cứu bạn mất 6 s | Bot bắn như thường khi gục |
| C12 | Cứ Để Tôi | Liều, T | Zombie đặc biệt ưu tiên bạn; bạn hạ được thì rơi nửa hộp đạn | Bạn luôn bị nhắm | Chỉ lấy khi ≥ 2 bot có thẻ nhóm Kề |
| C13 | Thợ Khóa | Khéo, T | Công tắc, bộ đàm, cầu dao chỉ cần 0.5 s | Lúc bấm kêu to, bán kính 20 m | Bot có thẻ được giao việc bấm |
| C14 | Năm Viên Cuối | Khéo, H | 5 viên cuối băng **súng chính**: trúng thân tính như trúng đầu | Súng chính chỉ nạp được khi băng rỗng | Bot bắn hết băng rồi mới nạp |
| C15 | Đô-mi-nô | Khéo, T | Zombie bị đẩy xô ngã khựng mọi con nó chạm | Hồi đẩy 1.0 → 1.6 s | Đẩy khi có ≥ 3 con trong 2 m |
| C16 | Đèn Soi | Khéo, H | Ngắm là bật đèn (5.5, không thêm phím). Soi 1.5 s vào zombie đặc biệt: chậm 40% trong 3 s; không áp cho trùm | Bật đèn thì bị thấy từ 40 m | Soi mục tiêu đặc biệt đang bị đội nhắm |

C14 với shotgun chỉ tính 2 viên cuối; súng lục không được lợi và không phải trả giá, vì đạn vô hạn làm 6 bot thắng 200/200 trận (đo 2026-12-26, CR-06). C04, C14 không nhân lên trùm. "Bắn trúng đầu" với shotgun nghĩa là ≥ 4 viên bi vào đầu.
### 3.3 Thẻ đội (8)
| Mã | Tên | Độ | Tác dụng | Giá | Bot |
|---|---|---|---|---|---|
| Đ1 | Chung Mâm | T | Dùng túi hồi 40 HP cho mình và 25 HP cho mọi người trong 4 m | Người dùng chỉ hồi 40 thay vì 60 | Tự băng khi ≥ 2 đồng đội trong 4 m bị thương |
| Đ2 | Góp Đạn | T | Hộp đạn: người nhặt 50%, hai người gần nhất mỗi người 35% | Đi lẻ thì chỉ được một nửa | Tới gần trước khi nhặt |
| Đ3 | Mở Vội | T | Cổng mở nhanh gấp đôi | Bầy xin bởi cổng đông thêm 30% | Không đổi |
| Đ4 | Kẻng Báo | H | Báo bầy trước 8 s kèm hướng; nghe thấy zombie đặc biệt xuyên tường 40 m (5.5: game chưa che tiếng theo tường, nên thẻ chỉ kéo dài tầm nghe) | `restMinSeconds` 20 → 12 | Quay về hướng được báo |
| Đ5 | Không Ai Ở Lại | H | Có người gục: cứu còn 2.5 s, cả đội nạp nhanh gấp rưỡi | Thời gian chờ cứu 40 → 25 s | Bỏ bớt bắn, cử thêm 1 bot tới cứu |
| Đ6 | Loa Mồi | H | Mỗi điểm giữ có 1 loa kéo: bật thì hút zombie trong 35 m trong 12 s | Đợt sau đó đông thêm 20% | Bật khi ≥ 25 con đuổi, không đứng trong 6 m quanh loa |
| Đ7 | Mối Quen | T | Mỗi chặng thêm 3 vật phẩm có dấu ở chỗ đang trống (5.5: màn chưa có nhà khóa) | Nhặt một món gọi 4–6 zombie | Bot không nhặt |
| Đ8 | Xả Kho | Đ | 20 s đầu mỗi điểm giữ, bắn không tốn đạn dự trữ | Bớt 2 hộp đạn mỗi chặng | Bắn hết cỡ trong 20 s |
### 3.4 Lối chơi do phối hợp tạo ra
| Lối chơi | Thẻ | Chơi khác thế nào | Điểm yếu |
|---|---|---|---|
| Dàn Đồng Ca | C01, C02, C03, Đ6 | Một người gọi bầy, năm người đứng góc bắn | Ông Gác, dấu đường Im Ắng |
| Đi Nhẹ | C04, C05, C06, + Mưa Lớn | Bỏ qua zombie lang thang, vào điểm giữ còn nhiều đạn | Điểm giữ không trốn được |
| Vòng Tròn | C07, C08, C09, Đ1, Đ2 | Cả đội sát nhau, gần như không hụt đạn | Câu Điện và Gánh phá đội hình |
| Bờ Vực | C10, C11, Đ5 | Cố tình ở máu thấp, có người cứu kèm | Một cú sẩy là mất hai người |
| Đồ Nghề | C13, C14, C15, C16 | Người bấm cầu dao và mở điểm yếu, hợp đánh trùm | Yếu trước bầy đông |

Trần chung chống cộng dồn: thời gian cứu ≥ 2 s, nạp ≥ 50% gốc, hồi đẩy ≥ 0.6 s, sát thương mỗi viên ≤ 3× gốc sau mọi thẻ (chưa kể hệ số đầu).
## 4. Tiếng nói và tiếng ồn
### 4.1 Luật
Máy khách chỉ gửi **mức** nói (2 bit) trong gói input; chủ phòng phát `NoiseEvent` loại `Voice` mỗi 0.5 s. Âm thanh micro không đi vào mô phỏng, nên phát lại cùng input vẫn ra cùng kết quả.
| Mức | Bán kính ồn | Ai cũng làm được không cần micro |
|---|---|---|
| Im | 0 | – |
| Nói nhỏ | 8 m | Vòng câu nhanh, giữ phím Q (5.5) |
| Nói thường | 16 m | – |
| Hét | 28 m | Phím T: thổi còi, 28 m, hồi 3 s |

Luật công bằng: mọi cơ chế "cần nói" đều làm được bằng còi, không cần micro. Có chỉnh ngưỡng, bấm-để-nói, và chỉ báo mức ồn trên HUD. Micro tắt không bị phạt.

**Vòng câu nhanh (5.5):** Đi thôi, Đợi đã, Theo tôi, Cẩn thận, Cần băng gạc, Cảm ơn, Xin lỗi, Im nào. Người trong 16 m nghe, zombie trong 8 m cũng nghe; mỗi người nghỉ 2 s giữa hai câu, chủ phòng đếm. Bot trong 16 m làm theo ba câu:
- **Theo tôi**: tụ lại quanh người gọi 10 s.
- **Đợi đã**: giữ chỗ 10 s, hoặc tới khi có người nói "Đi thôi".
- **Cần băng gạc**: người gọi dưới 60 HP thì bot gần nhất còn túi tới băng.

Có người gục, trùm tới hoặc cửa phòng an toàn mở thì bot bỏ lời gọi. Bot không tự nói câu nhanh và không đáp bằng lời.
### 4.2 Vì sao nên nói trong game chứ không ngoài game
**Hô mục tiêu**: bấm phím đánh dấu (chuột giữa) vào zombie. Có nói hoặc thổi còi trong 1 s quanh lúc bấm thì dấu tồn tại 6 s, thấy xuyên tường và **mọi bot trong 16 m đổi sang bắn nó**; im lặng mà bấm thì 2.5 s và bot chỉ cộng 15 điểm mục tiêu. Đây là cách chỉ huy bot bằng miệng.
| Lúc | Nên | Vì sao |
|---|---|---|
| Đi giữa hai bầy, nghe tiếng còi Ông Gác | Im, ngồi | Tránh gọi thêm 12 con |
| Zombie lang thang chưa thấy đội | Nói nhỏ | 8 m chưa tới tai chúng |
| Đồng đội gục ngoài tầm | Hét | Kéo bầy khỏi người gục |
| Điểm giữ | Nói thoải mái | Súng đã vang 45 m, nói không thêm rủi ro |
| Trùm | Một người hét, năm người im | Trùm đi về phía tiếng to nhất |

Rủi ro không chặn được: đội nói qua phần mềm ngoài. Không phạt; "Hô mục tiêu" là phần thưởng để họ tự chọn nói trong game.
## 5. Tiến trình giữa các lượt
### 5.1 Mở theo chiều rộng
Không có chỉ số vĩnh viễn, không mua bằng tiền. Người mới và người chơi 100 giờ mạnh như nhau, chỉ khác số lựa chọn.
| Thứ mở | Lúc đầu | Cách mở |
|---|---|---|
| Thẻ | 11 trong 24 lá (chốt ở `07-ly-do-quay-lai.md` mục 3) | 13 lá còn lại: mỗi lá một thử thách, bảng ở 07 |
| Nghề (6), có từ 5.5 | Đủ cả 6, mỗi nghề 1 thẻ nghề | Thẻ nghề thứ hai: thắng 1 chuyến với nghề đó, kiểu đêm nào cũng được, kể cả Chuyến Hôm Nay; Trận nhanh không tính |
| Dấu đường | Đủ 6 loại (0.7 thêm Cúp Điện) | Không khóa loại nào |
| Độ khó Thức Trắng | Khóa | Thắng Đêm Thường 1 lần |
| Đồ ngoại hình | Màu áo gốc | Chưa làm |

Thẻ nghề là thẻ có sẵn trong 24 lá, không phải thẻ mới. Nghề khớp 6 mẫu người đã có:
| Nghề (mẫu) | Thẻ nghề 1 | Thẻ nghề 2 | Nghề (mẫu) | Thẻ nghề 1 | Thẻ nghề 2 |
|---|---|---|---|---|---|
| Bác sĩ (`Doctor`) | C09 | C10 | Tiểu thương (`Vendor`) | C01 | C03 |
| Y tá (`Nurse`) | C06 | C07 | Thợ máy (`Mechanic`) | C13 | C14 |
| Bảo vệ (`Guard`) | C12 | C16 | Công nhân (`Worker`) | C15 | C08 |

Người thật được dùng thẻ nghề kể cả khi lá đó còn khóa trong bộ thẻ chung.
### 5.2 Chuyến Hôm Nay
Seed = băm (ngày theo giờ Việt Nam, phiên bản nội dung); cùng bản đồ, cùng dãy thẻ, cùng nghề, độ khó Đêm Thường. Một lượt tính điểm mỗi ngày, sau đó tập không giới hạn, chỉ với chuyến của ngày hôm nay (luật chốt ở `07-ly-do-quay-lai.md`). Không có chuỗi ngày, không phạt nghỉ.
Điểm = 1.000 × chặng đã qua + 200 × số người lên xe + 50 × zombie đặc biệt bị hạ đúng cách + 2 × giây còn dư so với 30 phút (chỉ khi thắng) − 50 × lần gục. M3 lưu bảng điểm tại máy; bảng chung để M6.
### 5.3 Chỉ số để khoe
Màn kết quả có một **danh hiệu** cho mỗi người, chọn theo chỉ số lệch nhất so với đội, không ai trùng: "Giọng Vàng" (kéo nhiều zombie nhất), "Người Gác Cửa" (vào phòng cuối cùng nhiều nhất), "Chưa Xong Đâu" (hạ khi gục), "Nói Nhỏ Thôi" (ít gây ồn nhất). Bản tóm tắt một ảnh: đường đã đi, thẻ, 6 người, giờ tới bến, mã seed để thách bạn.
## 6. Zombie đặc biệt
### 6.1 Cách dựng chung
Đính chính nguồn: thân zombie hiện có là 4 mẫu **Microsoft Rocketbox (MIT, phải ghi công)** trong `Art/Characters/Zombies/`; Quaternius CC0 chỉ cung cấp hoạt ảnh. Các con dưới đây dựng từ bốn thân này.
- Phụ kiện **gộp vào lưới thân** và gắn trọng số vào một xương, rồi nướng qua `ZombieAnimBaker`; không vẽ phụ kiện như vật rời. Mỗi loại thêm 1 thân, tối đa 4 loại trên màn cùng lúc để giữ trần 110 lệnh vẽ của bầy [GĐ, phải đo]. Cùng luật đọc: **dáng nhận ra ở 25 m**, **tiếng nhận ra ở 40 m** trước khi thấy, điểm yếu sáng hơn thân. Mỗi loại có tiếng riêng, không dùng chung với zombie thường.
- Luật dạy chung: **đẩy để mở điểm yếu**. Lần đầu mỗi loại xuất hiện trong lượt, nó ra một mình trong pha Tích lũy hoặc pha Nghỉ, không kèm bầy trong 20 s. Bot chỉ bắt tay xử lý sau khi thấy nó 6 s (`botSpecialReaction`), để người chơi kịp gặp trước.
### 6.2 Sáu loại
| Loại | Bài toán đội hình | Hình và tiếng | Cách khắc chế | Bot phản ứng |
|---|---|---|---|---|
| **Nón Bảo Hiểm** | Bắn đầu mất tác dụng; cần **người đẩy + người bắn** | Mũ xe máy sáng màu; tiếng thở vọng trong mũ | Đẩy là rơi mũ, sau đó 1 phát đầu. Hoặc kiên nhẫn bắn thân | Không nhắm đầu khi còn mũ; bot gần nhất đẩy, bot khác chờ 0.5 s rồi bắn đầu |
| **Kẹo Kéo** | Con phải giết nằm **sau** đám đông | Đeo loa kéo, đèn màu nháy; nhạc rè nghe từ 50 m | Bắn loa: rít chói, choáng mọi zombie trong 6 m 3 s. Bắn thân thì nó chỉ chết | Bot súng trường nhắm loa trước khi có đường bắn; shotgun giữ bầy |
| **Câu Điện** | Đội đứng **sát nhau bị phạt** | Quấn dây cáp, tia lửa; tiếng rè điện, đèn quanh nó chập chờn | Giãn ra > 3.5 m; bắn khi nó dừng nạp; đẩy ngắt được đòn | Nghe tiếng nạp: các bot tản ra slot bán kính 5 m, tạm bỏ C07 |
| **Gánh** | Phá **nút thắt**: giữ cửa không còn an toàn | Đòn gánh hai thúng, dáng ngang 3 m; tiếng đòn tre kẽo kẹt | Hai người chia nhau bắn hai thúng; vỡ cả hai thì mất đòn quét | Đội chia hai nhóm theo thúng gần hơn; lùi khi cách < 4 m |
| **Ma-nơ-canh** | Cần **người canh mắt** trong khi người khác đánh | Lẫn giữa ma-nơ-canh thật ở tiệm vải; lúc đi kêu lạch cạch khớp nhựa | Có người nhìn thì nó đứng im và rất cứng; đẩy làm nứt vỏ, mềm 3 s | Bot gần nhất chạy tới đẩy, còn lại đánh tiếp; quá 25 s chưa nứt vỏ thì bắn lúc nó đang đi. Hết người thật thì một bot nhận vai canh, không rời mắt |
| **Ông Gác** | **Im lặng hay ra tay ngay** | Áo bảo vệ, đèn pin quét; tiếng dép và chùm chìa khóa | Đi vòng, ngồi, không nói; hoặc hạ trước khi thổi còi xong; đẩy/khựng ngắt còi | Bot ngừng bắn zombie chưa đuổi trong 30 m quanh nó, trừ khi người thật bắn trước |
### 6.3 Số liệu
| Khóa | Nón Bảo Hiểm | Kẹo Kéo | Câu Điện | Gánh | Ma-nơ-canh | Ông Gác |
|---|---|---|---|---|---|---|
| Máu, HP | 200 | 350, loa 120 | 300 | 900, mỗi thúng 200 | 260 | 220 |
| Tốc độ đuổi, m/s | 4.4 | 3.2, giữ cách 12–18 m | 3.6 | 2.6 | 5.2 khi không ai nhìn | 1.4 tuần, 4.8 đuổi |
| Đòn chính | Như zombie thường, 10 HP | Quầng 12 m: zombie trong quầng không bị khựng | Phóng 15 HP, tầm 10 m, nhảy sang người cách < 3.5 m | Quét quanh 2.6 m: 15 HP, hất 3 m | Vồ 25 HP | Còi gọi 12 zombie, 2 hướng |
| Báo trước đòn, s | 0.45 | – | 1.2 | 0.7 | 0.5, có tiếng khớp gãy | 1.5 |
| Nhịp đòn, s | 1.5 | – | 5 | 4 | 2 | Một lần mỗi 25 s |
| Luật riêng | Còn mũ: đạn vào đầu 0 HP | Loa nổ thì mất quầng | Chết phóng lần cuối 3 m, báo 0.6 s | Còn thúng: trúng thân ×0.5; không bị đẩy | Bị nhìn: trúng ×0.15; nứt vỏ ×1.5; đi lại sau 0.4 s không ai nhìn | Nghe `Voice` ×1.5; đèn thấy 20 m |
| Giá điều phối, điểm | 1 | 3 | 3 | 4 | 3 | 3 |
| Tối đa cùng lúc | 6 | 1 | 1 (2 từ chặng 3) | 1 | 2 | 1 (5.5) |

"Bị nhìn" xét bằng `VisibilityCheck` hiện có, 10 lần/s, thêm 8° lề để bù trễ mạng. Còn người thật sống thì chỉ mắt người thật giữ được Ma-nơ-canh; hết người thật thì mắt bot mới tính. Người gục cũng tính.
### 6.4 Điều phối cho ra lúc nào
Ngân sách tính theo chặng, chia đều cho các pha Tích lũy và điểm giữ; pha Nghỉ chỉ cho ra loại đội chưa gặp, để người chạy thẳng tới bộ đàm cũng gặp được; loại đã gặp thì không (BR-16). Con đặc biệt tính vào trần 150.
| | Chặng 1 | Chặng 2 | Chặng 3 | Chặng cuối |
|---|---|---|---|---|
| Điểm đặc biệt | 6 | 12 | 18 | 6, chỉ trước trùm |
| Loại được ra | Nón Bảo Hiểm + 1 loại theo seed | Thêm 2 loại | Đủ, theo bìa đường | Kẹo Kéo, Câu Điện (ôn bài trước trùm) |
| Số con lớn cùng lúc (trừ Nón) | 1 | 2 | 3 | 2 |
 Không ra con lớn khi có ≥ 2 người gục, hoặc trong 15 s sau khi có người gục.
- Cặp cấm: Gánh + Câu Điện trong mảnh hẹp (P01, P07), vì không có chỗ tản. Bản 5.5 cấm ở `P01` và trận nhanh, bản 0.7 thêm `P07` (`SpecialDirector.IsNarrow`). Trận nhanh có 5 đêm theo seed: 2 đêm có Câu Điện, 2 đêm có Gánh. Cặp ưa thích từ chặng 3: Kẹo Kéo + Gánh, Ma-nơ-canh + Cúp Điện. Ông Gác và Ma-nơ-canh đặt sẵn lúc ghép màn, không sinh giữa bầy.
### 6.5 Trùm: Bầu Sô
Ông bầu hội chợ kéo dàn ba loa thùng, mù, đi theo tiếng động. Gộp những bài đã học: loa (Kẹo Kéo), điện (Câu Điện), công tắc (cổng), tiếng nói (Ông Gác). Không có cơ chế nào chưa dạy.
**Sân**: P03, thêm 3 cầu dao cách nhau ≥ 14 m, mỗi cầu dao điều khiển một vòng đèn sân khấu bán kính 5 m. Giữ E 2 s: vòng có điện 10 s, hồi 20 s; ba vòng chung một cầu chì nên mỗi 30 s chỉ bật được một vòng, và vòng vừa dùng nghỉ thêm 15 s. Người đứng trong vòng có điện không bị giật và không dính sóng trầm.
**Vòng đánh**: một người gây ồn dụ trùm vào vòng → một người bấm → loa chập, trùm khựng **8 s**, một thùng loa hở → bốn người bắn → sau hai, ba lần khựng thì vỡ loa, sang pha kế.
| Khóa | Pha 1 | Pha 2 | Pha 3 |
|---|---|---|---|
| Máu loa của pha | 2.000 HP | 2.000 HP | 2.000 HP |
| Tốc độ, m/s | 2.8 | 3.2 | 3.8 |
| Sóng trầm: hình quạt 90°, tầm 8 m, 20 HP, hất 4 m | báo 0.7 s, mỗi 7 s | mỗi 6 s | hai sóng liền, cách 0.6 s |
| Điệp khúc: gọi bầy, khi hắn nghe đủ 6 người | 36 con mỗi 40 s | 45 con mỗi 35 s | 54 con mỗi 30 s, kèm 1 Nón Bảo Hiểm |
| Thay đổi sân | – | Tắt đèn đường, chỉ còn vòng đèn | Một cầu dao cháy, còn hai |

- Ngoài lúc khựng, đạn vào loa chỉ tính ×0.03 và loa không vỡ được; lúc khựng tính ×0.65. Một lần khựng lấy nhiều nhất 60% một loa, nên không ai nhảy qua pha nào: mỗi pha cần ít nhất hai lần dụ (đo 2026-12-27 với 6 bot: 2,0 / 2,0 / 2,3 lần). Hỏa lực thật của 6 bot là 450 HP/s, không phải 250.
- Điệp khúc theo tai: hắn mù nên chỉ đếm người còn đứng mà hắn nghe thấy trong 30 s qua. Đủ 6 người thì đủ bầy, 5 người ×0.65, 4 người ×0.45, ít hơn ×0.25. Ở cuối chuyến đi bầy ×1.04 (`runChorusScale`; trước bản 5.5 là ×1.11) vì đội mang gấp đôi số thẻ so với trận nhanh. **[ĐO]** bản 5.5, 320 chuyến Đêm Thường, 6 bot: đội tới được chặng cuối thắng 43.5% (38–49%), hạ trùm mất trung vị 171 s. 96% số trận thua ở chặng cuối trước khi chỉnh nằm ở loa thứ ba, nên số này là núm chỉnh độ khó của cả chuyến: bớt 1% bầy là thêm khoảng 2 điểm tỉ lệ thắng.
- Đạn: gọi cứu hộ thì ai còn dưới 70% được nạp tới 70% (`callAmmoShare`; phòng an toàn tới 85%); mỗi loa vỡ rơi hai nửa hộp. Trong trận trùm, đạn nằm gần người chơi thiếu đạn chỉ được giữ 6 s rồi bot lấy; túi cứu thương vẫn nhường không giới hạn.
- Chọn hướng: điểm ồn = bán kính ồn ÷ khoảng cách, mỗi người chỉ tính tiếng to nhất trong 3.5 s (cộng dồn thì một loạt đạn luôn thắng người dụ); hét ×1.5, súng ×0.5. Không có tiếng nào trong 6 s thì đuổi người gần nhất. Trùm không vào vòng đèn quá 45 s thì vòng gần nó nhất tự nháy và HUD chỉ rõ. Quá 240 s: bầy gọi thêm 25% mỗi 30 s. Không có đồng hồ thua cứng. Hạ trùm: nhạc tắt, mọi zombie choáng 5 s, xe vào bến, 30 s lên xe như 04-M1. Từ 5.5 có chiếc xe thật: cổng sắt mở trước 7 s, xe chạy vào và đỗ ngay ở cổng, cách tâm vùng cứu hộ 14 m. Chỗ phải đứng vẫn là vùng cứu hộ trong sân, không phải cạnh xe.
- **Bot**: chia vai theo bảng đội: dụ (≥ 60 HP, thổi còi mỗi 3 s, đứng sau vòng đèn), bấm (C13 nếu có), bắn (còn lại). Người thật làm vai nào thì bot bỏ vai đó. Mọi vai phải chạy được khi 6 bot tự chơi.
### 6.6 Cần thêm gì để dựng
| Con | Blender | Hoạt ảnh, tư thế | Hiệu ứng, âm thanh | Mã mô phỏng mới |
|---|---|---|---|---|
| Nón Bảo Hiểm | Mũ (tự dựng, 1 khối), mũ rơi | Dùng bộ có sẵn | Tiếng thở vọng, tiếng "cốp" | Vùng trúng có giáp, sự kiện rơi mũ |
| Kẹo Kéo | Loa hộp đeo lưng, đèn nháy | Dáng gù có sẵn | Nhạc rè tự soạn, tiếng hú rít | Điểm yếu, quầng, giữ khoảng cách |
| Câu Điện | Dây cáp quấn, từ `Cable_*` | Tư thế nạp 1.2 s | Tia điện, đèn chập chờn, tiếng rè | Đòn nhảy chuỗi |
| Gánh | Đòn tre + 2 thúng từ `Basket_*` | Tư thế gánh, đòn quét | Kẽo kẹt, vỡ thúng | Hai điểm yếu, **hất người chơi** |
| Ma-nơ-canh | Thân đổi vật liệu nhựa; 3 tượng thật cùng dáng | 4 tư thế đứng yên | Khớp nhựa, nứt vỏ | Đi khi không ai nhìn |
| Ông Gác | Mũ, chùm chìa khóa, đèn pin | Đi tuần, đưa còi lên miệng | Còi, dép, chìa khóa; quầng đèn | Tuần tra, gọi bầy |
| Bầu Sô | Thân phóng 1.35 lần, xe 3 loa, áo kim tuyến | Kéo xe, dậm sóng, khựng | Nhạc 3 lớp mất dần theo loa vỡ | Theo tiếng, pha, vòng điện |

Mọi nhạc của Kẹo Kéo và Bầu Sô phải tự soạn hoặc AI tạo, ghi sổ giấy phép; không dùng bài hát có thật.
## 7. Khoảnh khắc đáng quay clip
Không cảnh nào được dàn dựng; mỗi cái là hệ quả của các luật ở trên.
1. **Hét cứu bạn**: đồng đội gục giữa 20 con, một người hét, cả bầy quay đầu đuổi theo người đó (Voice + C01).
2. **Đừng chớp mắt**: hai người đi lùi canh hai Ma-nơ-canh thì bầy lớn ập tới sau lưng.
3. **Một câu lỡ lời**: đội đang nín thở cạnh Ông Gác, có người cười vào micro; tiếng còi vang lên.
4. **Đóng cửa hay chờ**: người cuối chạy về phòng an toàn, người giữ cửa đếm giây.
5. **Rít loa**: một phát trúng loa Kẹo Kéo làm 25 con khựng cùng lúc ngay trước điểm giữ.
6. **Gục vẫn bắn**: người gục có C11 hạ liên tiếp để tự kéo dài thời gian tới khi được cứu.
7. **Bay khỏi cửa**: Gánh quét cả ba người giữ nút thắt văng ra giữa sân. Hỗ trợ clip (có từ 5.5, `Client/Profile/MomentLog.cs`): màn kết quả và ảnh chuyến đi kể tối đa 3 khoảnh khắc: phút nào, việc gì, ai làm. Bảy loại được ghi: hạ trùm; cứu liền từ 2 người, cách nhau tới 20 s; kéo từ 6 con khỏi người gục; vỡ loa làm khựng từ 8 con; hạ từ 3 con khi đang gục; Gánh quét ngã từ 3 người; người cuối lọt qua cửa trong 5 s trước khi cửa đóng. Thoát game rồi chơi tiếp thì mất khoảnh khắc của các chặng trước. Phát lại bằng seed và input để sau [P2].
## 8. Cân bằng
### 8.1 Độ khó theo chặng
Dùng lại `difficultyCurve` của 04-M1, đọc theo **phút hiệu dụng**: `phút = stageStartMinute + stageMinuteRate × phút trong chặng`.
| Khóa | Chặng 1 | Chặng 2 | Chặng 3 | Chặng cuối |
|---|---|---|---|---|
| stageStartMinute (5.5) | 4 | 2 | 3 | 5 |
| stageMinuteRate | 0.8 | 0.8 | 0.9 | 0.8 |
| hordeSize lúc vào → lúc 5 phút (5.5, tính từ đường cong) | 32 → 47 | 24 → 40 | 28 → 45 | 36 → bầy theo trùm |
| Hộp đạn / túi cứu thương trên chặng | 5 / 2 | 5 / 3 | 6 / 3 | 4 / 2 |
| Trần zombie sống (5.5) | 100 | 110 | 120 | 90 + trùm |

Không tăng máu zombie theo chặng: số phát để hạ giữ nguyên như đã học. Độ khó đến từ số con, bài toán đặc biệt và thẻ có giá.
### 8.2 Độ khó người chơi chọn
| | Dạo Đêm | Đêm Thường | Thức Trắng |
|---|---|---|---|
| Số con mỗi bầy, mỗi đợt | ×0.8 | ×1 | ×1.1 |
| Điểm đặc biệt | ×0.6 | ×1 | ×1.4 |
| Trần zombie sống (`aliveScale`, 5.5) | ×1 | ×1 | ×1.15 |
| Thời gian báo trước của đòn đặc biệt | ×1.3 | ×1 | ×1 |
| Zombie phải hạ trên đường (`wayZombies`, mục 1.3) | ×0.8 | ×1 | ×1.1 |
| Bầy của trùm (`chorusScale`) | ×0.98 | ×1 | ×1.2 |
| Đạn tiếp ở phòng an toàn | tới 100% | tới 85% | tới 50% |
| **Mục tiêu thắng, người chơi trung bình** | 60–75% | 35–50% | 10–20% |
| **Mục tiêu thắng, 6 bot** | 50–70%, trần 80% | 20–40% | 0–15% |
| **[ĐO]** bản 5.5, 6 bot (khoảng tin cậy 95%) | 71% (64–78) | 39% (34–44) | 9% (6–12) |

Trợ năng tách khỏi độ khó, đủ từ 5.5: "Báo trước lâu hơn" (×1.5, từ chặng sau, trong phòng thì theo chủ phòng), "Giảm chớp sáng", "Chú thích tiếng động" có mũi tên chỉ hướng cho mọi zombie đặc biệt và trùm. Bật các mục này không bị trừ điểm. **[ĐO]** Đêm Thường, 6 bot, cùng 160 seed: bật "Báo trước lâu hơn" thắng 102/160 (64%), tắt thắng 59/160 (37%); phần thêm nằm hết ở trận trùm. Mục tiêu sống sót từng đoạn ở Đêm Thường: 95% → 85% → 75% → 65%, tích bằng **39%**. Theo số người thật: vẫn ×1 cho 1–6 người, tới khi M2 có số đo thật.
### 8.3 Kiểm bằng tự chơi
| Mã | Chỉ số, Đêm Thường, 6 bot | Đạt khi |
|---|---|---|
| CR-01 | Tỉ lệ thắng cả lượt | 20–40% |
| CR-02 | Lượt thắng dài | 1.260–1.620 s |
| CR-03 | Thua theo đoạn: chặng 1 / 2 / 3 / cuối | Mỗi đoạn ≤ 45% tổng số trận thua; chặng 1 ≤ 15% |
| CR-04 | Người gục **trên đường** (M1: 0) | 2–6 mỗi chặng từ chặng 2 |
| CR-05 | Đạn dự trữ khi vào phòng an toàn | 15–45% trung bình đội |
| CR-06 | Thắng khi có từng thẻ so với không có | Chênh ≤ 15 điểm %; lệch hơn thì sửa thẻ |
| CR-07 | Đội không nhận thẻ so với có thẻ | Có thẻ hơn 10–25 điểm % |
| CR-08 | Thời gian từ lúc zombie đặc biệt vào tầm tới lúc chết | Trung vị 6–20 s; không con nào sống > 90 s |
| CR-09 | Cặp mảnh hỏng, bot kẹt, `NoValidPoint` > 10 s | 0 / ≤ 2 lần đưa về mỗi chặng / < 15% |
| CR-10 | Cùng seed hai lần | Trùng bản đồ, thẻ, đặc biệt, kết quả (6 bot) |

Cách chạy: 30 seed cho mỗi thay đổi. **Giới hạn của phép đo**: quanh 40% thắng, 30 lượt chỉ đúng trong khoảng ±18 điểm %, nên chỉ phát hiện lệch lớn. So hai cấu hình phải dùng **cùng 30 seed**; chốt lát dùng 100 seed (±10 điểm). CR-06 gộp từ mọi lần chạy, chỉ kết luận khi thẻ xuất hiện ≥ 60 lượt; bot chọn thẻ có thiên lệch nên phải có thêm lượt ép thẻ ngẫu nhiên. Bot không đo được: vui, căng, đọc được dáng zombie, tác dụng của micro. Mỗi lát cần 3 lượt người thật; hỏi "Có muốn chơi thêm lượt nữa ngay không?" (đạt khi ≥ 4/5) và "Kể lại một chuyện vừa xảy ra" (đạt khi 2/3 người kể được).
Sự kiện log thêm: `stageStarted/Ended`, `routeChosen`, `cardOffered/Picked`, `specialSpawned/Countered/Killed` (cách hạ), `voiceNoise`, `targetCalled`, `bossPhase`, `safeRoomClosed` (ai ở ngoài), `runEnded`.
## 9. Cắt lát dựng
Cỡ việc: S/M/L so với nhau, không phải ngày công. Lát nào xong cũng có bản chơi được từ menu tới kết quả.
| Lát | Người chơi thấy gì mới | Mã | Blender | Âm thanh | Đồ họa |
|---|---|---|---|---|---|
| **1. Đêm nào cũng khác** | Trên **`Level_M1` nguyên vẹn**: 10 thẻ, Nón Bảo Hiểm, Ma-nơ-canh, Kẹo Kéo, vật phẩm và vật cản theo seed | M: khung thẻ, khung zombie đặc biệt, vai bot | S: mũ, loa, tượng | S: 3 bộ tiếng | S: vật liệu nhựa, đèn loa |
| 2. Chuyến đi | Tách P01, P02, P03; phòng an toàn; 3 chặng + bến xe cầm cự kiểu M1; người chết quay lại; đủ khung 20–25 phút | L: ghép ô, chuyển chặng, lưu lượt | S: K01 | S: nhạc phòng an toàn | M: nướng từng mảnh, khớp nối |
| 3. Tiếng nói có nghĩa | Còi, đánh dấu, micro → ồn, Ông Gác, thẻ nhóm Ồn/Im | M; micro chờ M2/M4, còi thì không | S | M: còi, câu nhanh | S: đèn pin Ông Gác |
| 4. Trùm Bầu Sô | Chặng cuối thật, vòng điện, 3 pha | L | M: trùm, xe loa | L: nhạc 3 lớp | M: đèn sân khấu |
| 5. Phố rộng hơn | P04, P05; chọn đường; Đường Quen, Đông Người, Im Ắng, Mưa Lớn | M | M | S: mưa | L: 2 mảnh, mưa |
| 6. Đội hình bị phá | Câu Điện, Gánh; đủ 24 thẻ; độ khó 3 mức | M: hất người, chuỗi điện | M | M | M: tia điện |
| 7. Lý do quay lại | Mở khóa, Chuyến Hôm Nay, danh hiệu, P06, P07, Cúp Điện, Kẹt Xe | M | M | S | L: bản nướng thứ hai |

**Lát 1 chi tiết** (nhiều khác biệt nhất, không đụng tới ghép màn):
- Thẻ: C01 (dùng phím còi tối giản), C07, C08, C12, C13, C14, C15, Đ1, Đ2, Đ5. Nhận ở menu (1 lá) và ở tủ đồ cạnh cổng 1, cổng 2 sau khi cổng mở (mỗi nơi 1 lá cá nhân, 1 lá đội). Bảng chọn không dừng trận: giữ Tab, bấm 1/2/3; không chọn trong 30 s thì giữ lại để chọn sau.
- Đặc biệt: 10 điểm cho cả trận; Ma-nơ-canh đặt sẵn ở sạp vải sân chợ. Vì có thẻ, dự kiến tỉ lệ thắng của bot vượt 57%; mục tiêu sau chỉnh: 45–60% trên 30 seed, trận dài 480–600 s.
- Đạt khi: ba lượt liên tiếp của một người chơi có ba bộ thẻ và ba tổ hợp đặc biệt khác nhau; người chơi gọi tên được 3 con sau 2 lượt mà không cần đọc hướng dẫn; bot khắc chế từng con ở ≥ 90% trong 50 lần thử; vẫn ≥ 60 fps theo AC-29.

**Tình trạng ở bản 5.5, bản cuối về nội dung:** xong lát 1–6. Lát 7 xong phần mở khóa, Chuyến Hôm Nay, danh hiệu, nghề, P06 và Kẹt Xe. Cắt hẳn: P07–P09, Cúp Điện, đồ ngoại hình (P07 có lại ở bản 0.7).

**Bắt buộc**: lát 1–4. **Cắt trước nếu thiếu sức**, theo thứ tự: P08, P09, Cúp Điện, P07, C03, C16, đồ ngoại hình, lưu lượt giữa chừng. **Không cắt**: bot hiểu mọi cơ chế, còi thay micro, giá phải trả trên thẻ mạnh.
## 10. Rủi ro và việc cần quyết
| Rủi ro | Mức | Cách giảm |
|---|---|---|
| Ghép màn đã nướng sáng: lệch sáng ở chỗ nối, thời gian nướng (lần đầu của M1 hơn 1 giờ), dung lượng | Cao | Hai ô cố định, khớp che đường nối; lát 2 thử **một cặp** P01–P02 trước khi làm hàng loạt; cổng quyết định ở đó |
| Bot không xử lý được cơ chế mới, làm người chơi bực | Cao | Vai trò ở bảng đội; tiêu chí 90% ở mỗi lát; con nào bot không qua thì chưa cho ra |
| 24 thẻ × 6 người tạo tổ hợp phá game | Vừa | Trần cộng dồn 3.4; CR-06, CR-07 |
| Trễ mạng làm Ma-nơ-canh "đi khi đang bị nhìn" | Vừa | Lề 8° và 0.4 s; đo ở 150 ms trước khi giữ con này cho co-op |
| Thân đặc biệt làm vượt trần lệnh vẽ | Vừa | Gộp phụ kiện, tối đa 4 loại cùng lúc, đo ở lát 1 |

**Đã chốt theo mặc định** (lead, 2026-12-26; người dùng chưa xem, vẫn đổi được): **QR-01** người chết quay lại ở phòng an toàn, mất 1 thẻ (đổi BR-08). **QR-02** nhận thân bot sau 15 s khi chết giữa chặng (đổi QĐ-05). **QR-03** dựng lát 1 trước M2, dù lộ trình ghi M3 làm sau M2: mọi thứ nằm trong Sim, thêm trường vào gói mạng sau. **QR-04** thêm khoảng 0,7 GB dữ liệu sáng, chia theo lát.
