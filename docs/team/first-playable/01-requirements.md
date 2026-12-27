# Yêu cầu: Lộ trình game và phạm vi M1 (bản chơi được đầu tiên)

Ngày: 2026-12-25. Trạng thái: M1 đã làm xong. Tài liệu này còn dùng làm gốc cho các mã BR, AC, QĐ; vài luật đã đổi ở các bản sau, xem bảng ngay dưới.
Nhãn: **[CHỐT]** có trong `CLAUDE.md` hoặc yêu cầu của người dùng. **[MẶC ĐỊNH]** là đề xuất của BA, dùng cho đến khi người dùng đổi.
Số liệu cân bằng (máu, sát thương, thời gian, mật độ zombie) do game designer đặt trong `04-game-design.md`; ở đây gọi là "giá trị cấu hình".
Tài liệu liên quan: `03-architecture.md` (kiến trúc), `04-game-design.md` (thiết kế game), `04-ui-spec.md` (HUD, menu, cài đặt, ghi công), `06-art-direction.md` (nghệ thuật, nguồn asset), `07-rendering-plan.md` (dựng hình).

**Luật M1 đã được thay (tới bản 5.5)**

| Mã ở đây | Game đang chạy thế nào |
|---|---|
| BR-08, QĐ-04 | Chuyến đi: người chết trở lại ở phòng an toàn kế với 50 máu, mất lá thẻ mới nhất |
| QĐ-05 | Chết giữa chặng thì sau 15 giây chơi tiếp được bằng một bot còn sống |
| BR-09, QĐ-07 | Thêm tiểu liên và mã tấu nhặt trên đường, thay súng chính |
| BR-12, QĐ-08 | Thêm sáu loại zombie đặc biệt và trùm Bầu Sô |
| BR-16 | Trong pha nghỉ vẫn ra được loại zombie đặc biệt mà đội chưa gặp |
| BR-20, AC-13 | Trong trận trùm, đạn nằm gần người đang thiếu chỉ được giữ 6 giây rồi bot lấy; túi cứu thương vẫn nhường |
| BR-22 | Bot vẫn không mở cổng hay gọi xe thay người thật, nhưng trong trận trùm thì tự dụ và tự bật cầu dao khi không ai làm |
| BR-24, AC-22 | Phải hạ Bầu Sô thì xe mới tới, rồi 30 giây lên xe như cũ |
| QĐ-10 | Ba mức khó cho chuyến đi: Dạo Đêm, Đêm Thường, Thức Trắng |
| QĐ-11 | Giao diện và phụ đề tiếng Việt, tiếng Anh; giọng nói tiếng Việt |

Luật mới nằm ở `docs/team/roguelite-run/04-game-design.md`.

## 1. Mục tiêu
- Cả game: bắn zombie co-op góc nhìn thứ nhất, bối cảnh Việt Nam, đồ họa tả thực, đội 6 người (1–6 người thật, còn lại là bot), mỗi lượt 20–30 phút, phát hành trên Steam. **[CHỐT]**
- M1 trả lời hai câu hỏi: (a) bắn zombie cùng 5 bot có vui không; (b) kiến trúc thân/não và chủ phòng có đứng vững không.
- M1 thành công khi mọi AC ở mục 5 đạt và người dùng tự chơi trọn một lượt từ menu đến màn kết quả.

## 2. Lộ trình cả game
### M1. Bản chơi được đầu tiên (offline)
- Mục tiêu: một người thật và 5 bot đấu bầy zombie, có thắng và thua.
- Bàn giao: bản build Windows, một màn hoàn chỉnh với lát hình ảnh tả thực đầu tiên, điều phối nhịp độ, HUD, màn ghi công, chế độ tự chơi để test, báo cáo hiệu năng.
- Thứ tự: gray-box chỉ là bước dựng trung gian; các lát đồ họa G1–G7 (`03-architecture.md` mục 7) thuộc M1.
- Phụ thuộc: không có.
### M2. Co-op mạng 2–6 người
- Mục tiêu: 2–6 người chơi chung; vào giữa trận nhận nhân vật từ bot, rời đi thì bot nhận lại.
- Bàn giao: kết quả đo 6 máy khách với 150 zombie, quyết định thư viện mạng, tạo và vào phòng, đồng bộ trọn một lượt M1.
- Phụ thuộc: M1 đạt AC-04, AC-05, AC-06. Phép đo mạng phải xong trước khi chọn thư viện.
### M3. Roguelite
- Mục tiêu: mỗi lượt khác nhau và đủ 20–30 phút.
- Bàn giao: bản đồ ghép theo seed, thẻ nâng cấp, phòng an toàn, zombie đặc biệt, vòng chơi nhiều chặng.
- Phụ thuộc: M1 (điều phối, seed). Làm sau M2 để mọi hệ thống mới được kiểm qua mạng ngay.
### M4. Voice và zombie nghe giọng nói
- Mục tiêu: nói chuyện theo khoảng cách; nói to thì kéo zombie đến.
- Bàn giao: voice chat, mức ồn của giọng nói đưa vào hệ thống tiếng ồn, tắt mic, tắt tiếng từng người, chỉnh ngưỡng mic.
- Phụ thuộc: M2 (mạng), hệ thống tiếng ồn của M1 (BR-14).
### M5. Mở rộng nội dung Việt Nam, âm thanh, đồ họa
- Mục tiêu: nhân chất lượng tả thực đã chốt ở M1 ra toàn bộ nội dung M3, với bản sắc Việt Nam rõ hơn.
- Bàn giao: 6 nhân vật, bộ mảnh bản đồ, vũ khí, zombie, hoạt ảnh, nhạc, hiệu ứng, lời thoại, giao diện hoàn chỉnh.
- Phụ thuộc: M3 (khóa kích thước mảnh bản đồ và danh sách zombie). Định hướng mỹ thuật và quy trình asset lấy từ M1.
### M6. Steam
- Mục tiêu: phát hành Early Access.
- Bàn giao: trang cửa hàng, demo, mời bạn qua Steam, thành tựu, bản Early Access, quy trình vá lỗi.
- Phụ thuộc: M2–M5, tên game, tài khoản Steamworks. Trang cửa hàng cần hình từ M5 và nên mở trước ngày phát hành.

## 3. Phạm vi M1
### Trong phạm vi
1. Vòng chơi: menu (chọn súng chính) → vào trận → thắng hoặc thua → kết quả → chơi lại hoặc về menu; tạm dừng.
2. Người chơi: đi, chạy, nhảy, ngồi, ngắm, bắn, nạp đạn, đổi vũ khí, đẩy lùi zombie, dùng túi cứu thương cho mình hoặc cho đồng đội, tương tác (cứu, nhặt, mở cổng, gọi cứu hộ).
3. Sáu nhân vật sống sót dùng chung một loại thân; 5 bot biết đi theo, bắn, cứu, nhặt và hồi máu.
4. Zombie thường: đứng/lang thang, phát hiện, đuổi, tấn công, chết.
5. Bộ điều phối nhịp độ: quyết định khi nào, ở đâu và bao nhiêu zombie xuất hiện.
6. Một màn dựng sẵn, bối cảnh phố Việt Nam tả thực, có điểm xuất phát, đường đi, 2 cổng cuốn mở bằng công tắc, vật phẩm và điểm cứu hộ.
7. HUD, màn kết quả, màn ghi công, cài đặt tối thiểu (độ nhạy chuột, âm lượng tổng, mức đồ họa, độ sáng, đèn pin, giảm máu, giảm chớp sáng, giảm rung màn hình).
8. Chế độ tự chơi (não bot điều khiển cả 6 nhân vật) và cảnh đo hiệu năng.
9. Hình ảnh tả thực đầu tiên: môi trường, ánh sáng, zombie, đồng đội, súng, hoạt ảnh và hiệu ứng, từ asset miễn phí cho dùng thương mại và AI tạo.
### Ngoài phạm vi M1
- Mạng, phòng chờ, voice (M2, M4). Bản đồ ngẫu nhiên, thẻ nâng cấp, phòng an toàn, zombie đặc biệt, tiến trình lâu dài, lưu game (M3).
- Nhạc và lời thoại chính thức, nhân vật và zombie làm riêng (M5); M1 dùng asset có sẵn và âm thanh tạm đúng giấy phép.
- Steam, ra lệnh cho bot, tùy biến nhân vật. Tay cầm, đổi phím và tiếng Anh cũng ngoài phạm vi M1; đã có từ bản 5.3.

**Luồng chính.** Người chơi chọn súng chính, bấm "Chơi" → 6 nhân vật xuất hiện → đội đi qua màn, zombie đến theo nhịp căng/nghỉ → mở lần lượt 2 cổng cuốn → đến điểm cứu hộ và kích hoạt → cầm cự đến khi cứu hộ tới → vào vùng cứu hộ → màn kết quả.
**Ngoại lệ.** Người chơi gục (chờ cứu), người chơi chết (xem đồng đội), cả đội gục (thua), bỏ trận giữa chừng (về menu, không tính thắng thua).

## 4. Quy tắc nghiệp vụ M1
### Đội và quyền điều khiển
- BR-01 **[CHỐT]** Mỗi trận bắt đầu với đúng 6 nhân vật. M1: một người thật, 5 bot.
- BR-02 **[CHỐT]** Thân chỉ nhận lệnh qua interface đầu vào. Mỗi nhân vật có đúng một não tại một thời điểm; đổi não giữ nguyên vị trí, máu, trạng thái, vũ khí, đạn và vật phẩm.
- BR-03 **[CHỐT]** Chỉ phần logic chủ phòng được đổi trạng thái trận: zombie, bot, máu, sát thương, vật phẩm, thắng/thua. Phần người chơi gửi input; phần hiển thị chỉ đọc.
- BR-04 **[CHỐT]** Mọi ngẫu nhiên ảnh hưởng gameplay lấy từ seed của trận. Seed được ghi vào log khi bắt đầu.
### Máu, gục, cứu
- BR-05 **[MẶC ĐỊNH]** Trạng thái: Khỏe → Gục → Chết. Hết máu thì gục, không chết ngay. Người gục không di chuyển; vẫn bắn được súng lục.
- BR-06 **[MẶC ĐỊNH]** Người gục mất dần thời gian chờ cứu; hết thời gian thì chết. Zombie đánh người gục làm thời gian này giảm nhanh hơn. Đang được cứu thì thời gian dừng hẳn, kể cả khi người gục bị đánh.
- BR-07 **[MẶC ĐỊNH]** Người đang khỏe đứng gần, giữ nút tương tác đủ thời gian thì cứu được. Mỗi người gục chỉ có một người cứu. Buông nút, rời xa hoặc người cứu bị gục thì hủy và tiến độ về 0. Người được cứu dậy với một phần máu.
- BR-08 **[MẶC ĐỊNH]** Người chết không trở lại trong trận. Nếu là người thật thì chuyển sang xem đồng đội còn sống; trận tiếp tục.
### Chiến đấu
- BR-09 **[MẶC ĐỊNH]** Ba vũ khí: súng lục (đạn dự trữ vô hạn), súng trường và shotgun (đạn dự trữ có hạn). Mỗi người mang súng lục và một súng chính. Người thật chọn súng chính ở menu; súng của bot theo cấu hình.
- BR-10 Hết băng thì không bắn được cho đến khi nạp xong. Đổi vũ khí khi đang nạp thì hủy nạp, không mất đạn.
- BR-11 **[MẶC ĐỊNH]** Đạn trúng đầu gây sát thương cao hơn trúng thân. Đạn không gây sát thương cho đồng đội.
### Zombie và nhịp độ
- BR-12 **[MẶC ĐỊNH]** Một loại zombie thường, có biến thể về tốc độ và hình dáng, không có kỹ năng riêng.
- BR-13 Zombie phát hiện người sống bằng mắt (trong tầm, không bị che) hoặc bằng tiếng ồn. Mất dấu thì đến vị trí biết cuối cùng, không tự biết vị trí mới. Riêng bầy do bộ điều phối sinh được biết **một lần**, lúc sinh, một vị trí của đội; sau đó theo đúng quy tắc trên.
- BR-14 Tiếng súng phát ra sự kiện tiếng ồn có vị trí và bán kính. M4 thêm giọng nói vào cùng hệ thống này, nên nguồn ồn không được viết cứng là súng.
- BR-15 Zombie chỉ sinh tại điểm mà không người sống nào trong 6 nhân vật nhìn thấy (ngoài khung nhìn, hoặc bị vật cản che hoàn toàn), cách mọi người sống ít nhất một khoảng cấu hình và có đường đi tới đội. Không có điểm hợp lệ thì hoãn sinh, không nới quy tắc. **Ngoại lệ:** zombie lang thang đặt sẵn lúc chuẩn bị trận, trước khi người chơi điều khiển được, không cần có đường đi tới đội (có thể ở sau cổng cuốn đang đóng); vẫn phải ngoài tầm nhìn và đủ khoảng cách tối thiểu.
- BR-16 Bộ điều phối luân phiên: tăng dần → cao trào → nghỉ. Độ căng tính theo tình trạng đội (mất máu, có người gục, zombie ở gần). Trong pha nghỉ không sinh bầy mới, **trừ** khi đang cầm cự chờ cứu hộ.
- BR-17 Số zombie sống cùng lúc không vượt trần cấu hình. Trần M1 không quá 150.
### Bot
- BR-18 Thứ tự ưu tiên của bot: tự vệ trước zombie áp sát → cứu đồng đội → bắn zombie nhìn thấy → hồi máu → nhặt đồ → đi theo đội.
- BR-19 Bot chịu cùng luật với người thật: phải nhìn thấy mới bắn, có đạn, có nạp đạn, có độ trễ phản ứng, có sai số ngắm.
- BR-20 **[MẶC ĐỊNH]** Bot dùng vật phẩm: nhặt đạn khi thiếu, dùng túi cứu thương khi máu thấp. Nếu người thật cũng đang thiếu và ở gần thì bot nhường.
- BR-21 Bot tụt lại quá xa hoặc kẹt thì tìm đường lại. Quá thời gian cấu hình vẫn kẹt thì đưa về gần đội, tại điểm người thật không nhìn thấy.
- BR-22 **[MẶC ĐỊNH]** Bot không tự bấm công tắc cổng hay kích hoạt cứu hộ khi người thật còn sống, kể cả đang gục. Khi người thật đã chết hoặc trong chế độ tự chơi, bot tự đi mở cổng, đến điểm cứu hộ và kích hoạt.
### Vật phẩm, thắng, thua
- BR-23 Có hai vật phẩm: túi cứu thương và hộp đạn, đặt sẵn trên màn. Mỗi vật phẩm chỉ một người nhặt được; hai người cùng nhặt thì chủ phòng cho yêu cầu đến trước.
- BR-24 **[MẶC ĐỊNH]** Thắng: cứu hộ đã tới và ít nhất một người đang khỏe ở trong vùng cứu hộ khi vùng đóng. Vùng mở 30 giây sau khi cứu hộ tới; đóng sớm khi mọi người chưa chết đều ở trong vùng và ít nhất một người khỏe, liên tục đủ thời gian cấu hình. Người gục trong vùng khi đóng được tính là được cứu. Người ngoài vùng hoặc đang gục ngoài vùng được ghi là bị bỏ lại.
- BR-25 **[MẶC ĐỊNH]** Thua: không còn ai trong 6 người ở trạng thái Khỏe, hoặc vùng cứu hộ đóng mà bên trong không có ai khỏe.
- BR-26 Thắng và thua xảy ra cùng một nhịp mô phỏng thì tính thua. Kết quả chỉ chốt một lần và không đổi sau đó.
- BR-27 Tạm dừng dừng toàn bộ mô phỏng. Chỉ có ở trận offline; M2 quyết định lại.
- BR-28 **[MẶC ĐỊNH]** Màn có 2 cổng cuốn chặn đường đi. Người khỏe đứng gần giữ nút ở công tắc đủ thời gian thì cổng bắt đầu mở; buông sớm thì hủy. Cổng mở dần, phát tiếng ồn, chỉ qua được khi mở xong và không đóng lại. Bấm lại khi đang mở hoặc đã mở không có tác dụng. Mở cổng có thể gọi pha cao trào nhưng không phá pha nghỉ (BR-16).
- BR-29 **[MẶC ĐỊNH]** Đẩy lùi: tác động lên số zombie giới hạn ở gần phía trước, đẩy lùi, làm khựng và ngắt đòn đánh; không gây sát thương, không ngắt nạp đạn, có hồi chiêu.
- BR-30 **[MẶC ĐỊNH]** Túi cứu thương: người khỏe giữ nút đủ thời gian để hồi máu cho mình, hoặc cho đồng đội khỏe đang bị thương ở gần, bằng túi của mình. Buông sớm hoặc đồng đội rời xa thì hủy, không mất túi; bị đánh không hủy. Không vượt máu tối đa. Thiếu ít máu hơn mức cấu hình thì không dùng được. Túi không cứu được người gục.
### Hình ảnh và giấy phép
- BR-31 Bản build có asset bắt buộc ghi công (ví dụ CC BY) phải có màn ghi công, mở được từ menu. Mỗi asset hiện nguyên văn cột "Dòng ghi công" của sổ `THIRD_PARTY_ASSETS.md`.
- BR-32 Asset chưa có dòng trong sổ `THIRD_PARTY_ASSETS.md` (mẫu ở `06-art-direction.md` mục 6) thì không được vào `Assets/`. Kho git phải **riêng tư** khi có asset cấm phát lại tệp gốc (Fab, Asset Store, Mixamo, Sonniss).
- BR-33 Mức đồ họa, đèn pin, tùy chọn giảm máu và hai công tắc trợ năng "giảm chớp sáng", "giảm rung màn hình" (mặc định tắt) chỉ đổi hiển thị; không đổi số zombie, sát thương, luật nhìn thấy, luật nghe, luật sinh hay độ giật nòng.

**HUD tối thiểu:** máu, đạn trong băng/dự trữ, vũ khí, tâm ngắm, báo trúng, hướng bị đánh, tên và trạng thái 5 đồng đội, vị trí người gục, số túi cứu thương, tiến độ thao tác giữ nút (cứu, băng bó, mở cổng, gọi cứu hộ), mục tiêu hiện tại, thời gian chờ cứu hộ. **Màn kết quả:** thắng/thua, thời gian, số zombie hạ, số lần gục và cứu của từng người, seed.

## 5. Tiêu chí nghiệm thu M1
Cách kiểm: **T** = test tự động, **S** = chạy tự chơi và đọc log, **M** = chơi tay trên bản build.

| Mã | Tiêu chí | BR | Cách |
|---|---|---|---|
| AC-01 | Khi trận bắt đầu có đúng 6 nhân vật, 1 do người thật và 5 do bot điều khiển; không ai xuất hiện chồng nhau hoặc ngoài vùng đi được. | 01 | T |
| AC-02 | Từ menu vào trận, tới kết quả, chơi lại 5 lần liên tiếp: lần nào cũng đủ 6 người, máu, đạn, zombie và thống kê về giá trị ban đầu. | 01 | T, M |
| AC-03 | Người chơi thực hiện được mọi thao tác ở mục 3.2 bằng bàn phím và chuột, gồm mở cổng và dùng túi cứu thương cho mình, cho đồng đội. Khi tạm dừng hoặc ở menu, input không tác động vào trận. | 27 | M |
| AC-04 | Đổi não người ↔ bot giữa trận, kể cả khi đang gục hoặc đang nạp đạn: vị trí, máu, trạng thái, vũ khí, đạn, vật phẩm không đổi; não mới điều khiển được trong 1 giây. | 02 | T |
| AC-05 | Mã của thân không tham chiếu lớp người chơi, lớp bot hay Input System. Kiểm bằng ranh giới assembly hoặc tìm mã. | 02 | T |
| AC-06 | Không mã hiển thị hoặc input nào ghi trực tiếp máu, đạn, vật phẩm, zombie hay kết quả; yêu cầu không hợp lệ (bắn khi hết băng, nhặt từ xa, cứu người đang khỏe) bị từ chối và trạng thái không đổi. | 03 | T, rà mã |
| AC-07 | Cùng seed và cấu hình cho cùng chuỗi quyết định ngẫu nhiên của bộ điều phối khi đầu vào giả lập giống nhau; seed khác cho chuỗi khác. | 04 | T |
| AC-08 | Hết máu thì gục; hết thời gian chờ cứu thì chết; người chết không trở lại. Sát thương lên người chết không có tác dụng. | 05, 06, 08 | T |
| AC-09 | Cứu đủ thời gian thì người gục đứng dậy. Buông nút, rời xa hoặc người cứu gục thì tiến độ về 0. Người thứ hai không cứu chồng được. Trong lúc được cứu, người gục bị đánh thì thời gian chờ cứu không giảm. | 06, 07 | T |
| AC-10 | Có người gục, đường đi thông và không có zombie áp sát: trong 20 lần thử, ít nhất 19 lần một bot bắt đầu cứu trước khi người gục chết. | 18 | S |
| AC-11 | Zombie trong tầm bắn và tầm nhìn không bị che: bot nổ súng trong 2 giây ở ít nhất 95% trong 100 lần thử. | 18, 19 | T |
| AC-12 | Zombie sau tường kín: bot không bắn trong 10 giây. Bot hết băng thì nạp trước khi bắn tiếp. | 19 | T |
| AC-13 | Bot máu thấp có túi cứu thương thì dùng khi không có zombie áp sát; bot thiếu đạn thì nhặt hộp đạn gần đó; người thật cũng thiếu và ở gần thì bot nhường. | 20 | T |
| AC-14 | Người thật đi hết màn: không bot nào ở quá khoảng cách cấu hình liên tục hơn 15 giây, trừ khi đang gục hoặc đang cứu. | 21 | S |
| AC-15 | Ba vũ khí bắn, nạp, hết đạn đúng BR-09 và BR-10. Trúng đầu gây sát thương cao hơn trúng thân. Bắn đồng đội không mất máu. Vào trận, người thật có đúng súng chính đã chọn ở menu. | 09–11 | T |
| AC-16 | Zombie ngoài tầm nhìn nhưng trong bán kính tiếng ồn thì đi đến nguồn ồn; ngoài bán kính thì không phản ứng. Nguồn ồn giả lập không phải súng cho kết quả như vậy. Zombie của bầy mới sinh đi tới vị trí đội lúc sinh; đội rời đi mà không bị thấy hay nghe thì zombie không biết vị trí mới. | 13, 14 | T |
| AC-17 | Trong 1.000 lần sinh liên tiếp: 0 lần vi phạm tầm nhìn hoặc khoảng cách tối thiểu với bất kỳ người sống nào. Zombie sinh trong trận đều có đường đi tới đội lúc sinh; zombie lang thang đặt sẵn đầu trận được miễn riêng điều kiện này. Khi mọi điểm đều bị nhìn thấy: 0 zombie được sinh. | 15 | T, S |
| AC-18 | Log một trận tự chơi có đủ ba pha tăng dần, cao trào, nghỉ; không có bầy mới trong pha nghỉ, trừ lúc chờ cứu hộ. | 16 | S |
| AC-19 | Số zombie sống không bao giờ vượt trần cấu hình. | 17 | S |
| AC-20 | Trong một trận tự chơi, không zombie đang đuổi nào đứng yên hơn 10 giây khi vẫn có đường đi tới mục tiêu. Không tính zombie đang chờ lượt đánh, chen quanh mục tiêu. | 13 | S |
| AC-21 | Hai người nhặt cùng một vật phẩm trong một nhịp: đúng một người nhận. | 23 | T |
| AC-22 | Kích hoạt cứu hộ, cầm cự, ít nhất một người khỏe trong vùng khi đóng: hiện Thắng. Kích hoạt lần hai không đặt lại thời gian. Vùng đóng sau 30 giây; đóng sớm khi đủ điều kiện BR-24; còn người chưa chết ở ngoài vùng thì không đóng sớm. | 24 | T, M |
| AC-23 | Cả 6 người gục hoặc chết: hiện Thua trong 2 giây. Vùng đóng mà không ai khỏe bên trong: hiện Thua. Hai điều kiện cùng nhịp: Thua. | 25, 26 | T |
| AC-24 | Người thật chết khi còn bot khỏe: chuyển sang xem đồng đội trong 3 giây, bot tiếp tục và có thể thắng. | 08, 22 | T, M |
| AC-25 | HUD hiển thị đủ các mục ở cuối mục 4 và cập nhật trong 0,2 giây sau khi trạng thái đổi. Đọc được ở 1920×1080. Đặc tả và danh sách kiểm: `04-ui-spec.md` mục 3 và 7. | – | M |
| AC-26 | Màn kết quả hiện đúng số liệu so với log của trận. Bố cục: `04-ui-spec.md` mục 4.4. | – | S, M |
| AC-27 | Tự chơi 5 phút × 3 seed: 0 exception, 0 dòng Error trong log. Trận kết thúc sớm thì tự chạy trận mới cho đủ thời gian. | – | S |
| AC-28 | Tự chơi 30 phút trên bản build, đo hai chỉ số ở phút 5 và phút 30: (a) bộ nhớ cấp phát được quản lý (managed heap đang dùng), (b) tổng bộ nhớ của tiến trình. Mỗi chỉ số ở phút 30 không cao hơn phút 5 quá 10%. | – | S |
| AC-29 | Hiệu năng theo mục 5.1, mức đồ họa Cao: trung bình ≥ 60 fps và 1% khung hình chậm nhất ≥ 45 fps ở **cả ba** góc đo. | 17 | S |
| AC-30 | Dự án biên dịch không có `error CS`; build Windows x64 mở được và chơi được trên máy phát triển khi Unity Editor đang đóng. | – | T, M |
| AC-31 | Với từng cổng: chưa mở xong thì không người nào qua được; giữ đủ thời gian thì mở, buông sớm hoặc đứng xa thì không; bấm lại không đặt lại tiến trình; mở xong thì cả đội đi qua được và cổng không đóng lại. Đang mở thì phát tiếng ồn. | 28 | T, M |
| AC-32 | Người thật còn sống, kể cả đang gục: bot không bấm công tắc cổng hay bộ đàm trong 60 giây dù đứng cạnh. Chế độ tự chơi: bot mở cả 2 cổng và kích hoạt cứu hộ nếu đội còn người khỏe. | 22, 28 | T, S |
| AC-33 | Đẩy trúng zombie đang vung tay: zombie lùi, khựng, đòn đó không gây sát thương và máu zombie không đổi. Không vượt số mục tiêu cấu hình; đẩy lại trong lúc hồi chiêu không có tác dụng; đang nạp thì vẫn nạp tiếp. | 29 | T |
| AC-34 | Dùng túi cho mình và cho đồng đội: đủ thời gian thì hồi máu, không vượt tối đa, trừ đúng một túi của người dùng. Buông sớm, không có túi, thiếu ít máu hơn mức cấu hình, hoặc mục tiêu đang gục: máu và số túi không đổi. | 30 | T |
| AC-35 | Màn ghi công mở được từ menu và quay lại được. Mọi asset trong bản build mà sổ `THIRD_PARTY_ASSETS.md` ghi bắt buộc ghi công đều hiện đúng nguyên văn dòng ghi công, đủ dấu, không bị cắt; thiếu một dòng là không đạt. Bố cục: `04-ui-spec.md` mục 4.5. | 31, 32 | T, M |
| AC-36 | Mọi tệp asset của bên thứ ba hoặc AI tạo trong `Assets/` đều có dòng trong sổ với trạng thái "Được dùng". Kho git từ xa, nếu có, ở chế độ riêng tư. | 32 | Rà sổ |
| AC-37 | Cùng seed và đầu vào giả lập, đổi mức đồ họa, bật/tắt đèn pin, giảm máu, giảm chớp sáng hoặc giảm rung màn hình: chuỗi sự kiện mô phỏng không đổi. | 33 | T |
| AC-38 | Đi hết màn trên bản build: không còn khối gray-box, vật liệu lỗi hoặc nhân vật khối hộp trong tầm nhìn; ảnh góc cảnh mẫu (lát G4) đã được gửi cho người dùng xem; phản hồi, nếu có, đã xử lý hoặc ghi lại. Việc chờ phản hồi không chặn lát G5. | – | M |
### 5.1 Cách đo hiệu năng (AC-29)
- Máy: GTX 1660 SUPER, 16 GB RAM. Bản build Windows không phải Development, tắt VSync và giới hạn fps, đóng Unity Editor.
- Hình: mức đồ họa **Cao**, xuất 1920×1080, dựng ở khoảng 1651×929 (render scale 0,86; trước bản 5.1 là 0,77) rồi nâng lên bằng STP. Báo cáo ghi `qualityTier` và `renderScale`.
- Ba góc đo: `horde-close` (cảnh `PerfHorde`), `market-wide` và `holdout` (màn `Level_M1`). Trước lát G7, góc chưa có nội dung ghi "chưa đo"; AC-29 chỉ đạt khi đủ cả ba.
- Cảnh đo: 6 nhân vật do bot điều khiển đang bắn, luôn giữ đủ 150 zombie sống đang đuổi; có lúc dưới 150 thì phép đo không hợp lệ. Zombie chết được bù ngay; cảnh đo được miễn BR-15.
- Bỏ 10 giây đầu, đo 60 giây, chạy 3 lần cho mỗi góc, lấy lần thấp nhất. Ghi fps trung bình, 1% chậm nhất, thời gian CPU và GPU vào `.tmp/`.
- Mốc 60 fps là **[CHỐT]**; ngưỡng 45 fps cho 1% chậm nhất là **[MẶC ĐỊNH]**. Không đạt thì ghi số đo thật và nút thắt, không hạ số zombie để cho đạt. Hạ render scale hoặc mức đồ họa mặc định thì phải ghi rõ và báo người dùng.

## 6. Quyết định còn mở, giả định, rủi ro
| Mã | Câu hỏi | Mặc định đề xuất |
|---|---|---|
| QĐ-02 | Điều kiện thắng? | **[MẶC ĐỊNH]** Đến điểm cứu hộ, kích hoạt, cầm cự, vào vùng (BR-24). |
| QĐ-03 | Độ dài một trận M1? | **[MẶC ĐỊNH]** Mục tiêu 8–12 phút; 20–30 phút áp dụng từ M3. |
| QĐ-04 | Có hồi sinh không? | **[MẶC ĐỊNH]** Chỉ cứu khi gục; chết là hết trận với nhân vật đó. |
| QĐ-05 | Người thật chết có nhận thân của bot không? | **[MẶC ĐỊNH]** Không, chỉ xem. Kỹ thuật đã sẵn nhờ BR-02, có thể bật sau khi chơi thử. |
| QĐ-06 | Bot có dùng vật phẩm không? | **[MẶC ĐỊNH]** Có, túi cứu thương và đạn, nhường người thật. |
| QĐ-07 | Số loại vũ khí? | **[MẶC ĐỊNH]** 3: súng lục, súng trường, shotgun. |
| QĐ-08 | Số loại zombie? | **[MẶC ĐỊNH]** 1 loại thường có biến thể; zombie đặc biệt để M3. |
| QĐ-09 | Bắn trúng đồng đội? | **[MẶC ĐỊNH]** Không gây sát thương ở M1. |
| QĐ-10 | Mức độ khó? | **[MẶC ĐỊNH]** Một mức, chỉnh qua tệp cấu hình. |
| QĐ-11 | Ngôn ngữ giao diện? | **[MẶC ĐỊNH]** Tiếng Việt; chuỗi để tập trung một chỗ. Tiếng Việt và tiếng Anh từ 5.3; giọng nói tiếng Việt. |
| QĐ-12 | Thời điểm và thời tiết? | **[MẶC ĐỊNH]** Đêm sau mưa. |
| QĐ-13 | Đèn pin có ảnh hưởng gameplay không? | **[MẶC ĐỊNH]** Không, chỉ là hiển thị; zombie và luật sinh không biết tới nó. |
| QĐ-14 | Mức máu me? | **[MẶC ĐỊNH]** Có máu và vết thương, không cắt rời chi, kèm tùy chọn giảm máu. |

**Quyền quyết định:** ngày 2026-12-25 người dùng yêu cầu đội tự quyết mọi việc không liên quan đến bảo mật và không hỏi lại (người điều phối chuyển lời). Vì vậy mọi QĐ ở trên, gồm QĐ-12 đến QĐ-14, là **mặc định đã áp dụng, người dùng đổi sau được**.

**Tình trạng ngày 2026-12-25**
- Tên game vẫn là tên tạm.
- Blender bản portable đã được người dùng đồng ý và đã cài trong `.tools/blender`.
- 23 asset Sketchfab (CC BY 4.0, TPA-123 đến TPA-145 trong sổ) đã tải bằng phiên người dùng đăng nhập.
- Chưa có hoạt ảnh Mixamo vì chưa đăng nhập Adobe; tạm thay bằng bộ hoạt ảnh CC0 của Quaternius (TPA-146).

**Giả định:** điều khiển bằng bàn phím và chuột; font hỗ trợ đủ dấu tiếng Việt; tài nguyên M1 là asset miễn phí cho dùng thương mại hoặc AI tạo; báo trước mỗi lô tải lớn hơn 1 GB.
### Rủi ro
- 150 zombie tìm đường và diễn hoạt có thể quá tải CPU. Dựng cảnh đo sớm, trước khi làm xong nội dung.
- Bot quá giỏi làm người chơi thừa, quá kém gây bực. Cần chơi thử; chỉ số bot phải nằm trong cấu hình.
- Tách chủ phòng/máy khách mà chưa có mạng dễ bị vi phạm âm thầm. AC-05 và AC-06 là chốt chặn.
- AC-07 chỉ yêu cầu chuỗi quyết định giống nhau, không yêu cầu cả trận diễn ra giống hệt.
- 60 fps ở mức Cao với đồ họa tả thực mới là dự kiến, chưa đo. Lát G2 là cổng quyết định kỹ thuật vẽ zombie.
- Asset miễn phí và AI không đều chất lượng; giấy phép có thể sai do người đăng. Sổ giấy phép là chốt chặn; ảnh G4 giúp phát hiện sớm chỗ không đồng nhất.

## 7. Việc người dùng cần tự làm ở các mốc sau
| Mốc | Việc |
|---|---|
| M1 | Chơi thử bản build và nhận xét cảm giác bắn, độ khó, độ hữu ích của bot. Báo nếu muốn đổi QĐ nào ở mục 6. Xem ảnh góc cảnh mẫu G4, phản hồi nếu muốn đổi (không chặn G5). Tùy chọn: đăng nhập Adobe để lấy hoạt ảnh Mixamo (`06-art-direction.md` mục 5b). Giữ kho git riêng tư. |
| M2 | Chuẩn bị ít nhất 2 máy (tốt nhất 6 máy hoặc 6 người, khác mạng Internet) để thử. Duyệt thư viện mạng sau khi có số đo. Tạo tài khoản dịch vụ relay nếu giải pháp được chọn cần. |
| M4 | Có micro và ít nhất 2 người để thử voice. Tạo tài khoản dịch vụ voice nếu giải pháp được chọn cần. |
| M5 | Duyệt hình ảnh nội dung mới. Tạo tài khoản và trả phí dịch vụ tạo model, âm thanh nếu dùng; kiểm tra quyền thương mại. Tìm người lồng tiếng nếu cần. Dọn thêm chỗ trên ổ D. |
| M6 | Chốt tên game và kiểm tra trùng tên. Đăng ký Steamworks: xác minh danh tính, khai thuế, tài khoản ngân hàng, trả phí đăng ký ứng dụng. Trả lời khảo sát nội dung, gồm phần khai báo dùng AI. Hỏi người có chuyên môn trước khi bật DRM cho bản có asset CC BY. Đặt giá, duyệt trang và bấm phát hành. |

Steam có thời gian chờ bắt buộc giữa đăng ký, mở trang và phát hành; kiểm tra quy định hiện hành khi bắt đầu M5 để không trễ M6. Mật khẩu, thông tin thuế và ngân hàng do người dùng tự nhập, không đưa vào dự án.
