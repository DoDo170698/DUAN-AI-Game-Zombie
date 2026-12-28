# 09 — Chuẩn bị phát hành trên Steam

**27/12/2026.** Viết cho bản 5.5 (exe 0.5.5), bản cuối về nội dung. So với bản 5.3 có thêm: sáu nghề, Bãi Giữ Xe, đường Kẹt Xe, tám cặp cảnh, vòng câu nhanh, chú thích tiếng động, "Báo trước lâu hơn", xe cứu hộ, Câu Điện, Gánh, chín thẻ mới, chữ trên nút cho tay cầm PlayStation. Kết luận QA nằm ở `05-test-report.md`, đọc trước khi dán chữ lên Steam; phần của 5.5: không có lỗi chặn chơi. Bộ tự chơi chạy 11 lượt trên exe, 483 mục đạt, 32 mục trượt; lead đọc từng mục trượt, phần lớn do bộ kiểm chưa theo màn chọn nghề hoặc đo khung ô chữ thay vì chữ. Chưa đăng, chưa tạo tài khoản, chưa gửi gì ra ngoài.

- Mã như [S5] là đường dẫn nguồn, danh sách ở mục 9. Mọi con số của Steam đều tra ngày **27/12/2026**. Steam hay đổi luật: mở lại nguồn trước khi nộp.
- Chỗ nào ghi `[ĐỢI …]` là số hoặc hình phải lấy từ bản 5.5 thật, lúc viết chưa có. `<...>` là chỗ điền sau.

## Tóm tắt

Tên đề xuất: **The Street Has Ears**, tên tiếng Việt **Phố Có Tai** (mục 1). Câu chữ cửa hàng, câu trả lời khảo sát, khai báo AI và kịch bản tải lên đã viết sẵn. Danh sách kiểm trước ngày bán ở **7.4**, thứ tự bấm trên Steam ở **7.3**.

Trong cả tài liệu, mỗi việc ghi một trong hai tên: **Claude** là việc làm được ngay trong dự án; **Người dùng** là việc phải quyết định, ký tên, trả tiền, hoặc cần người thật và máy thật.

Sáu điểm chặn trước khi công khai:

| # | Điểm chặn | Ai gỡ | Mục |
|---|---|---|---|
| 1 | Xong 28/12/2026: tên là **Mở Đường Máu** (tiếng Anh: **Dead Way Out**). Còn lại: tra nhãn hiệu trước khi bán | Người dùng nhờ người tra | 1, 5.2 |
| 2 | Chưa mời bạn bè qua Steam được: nối thẳng bằng địa chỉ IP, không xuyên NAT, chưa mã hóa | Claude, khi có App ID | 5.4 |
| 3 | Lời hứa "không gửi gì ra ngoài" mới kiểm trên máy phát triển, với exe 5.3. Chưa bắt gói trên máy sạch, chưa đo bản 5.5 | Claude | 4 |
| 4 | Giấy phép cần người xác nhận: 5 gói âm thanh, khuôn mặt Rocketbox, giọng AI | Người dùng | 7.1 |
| 5 | Việt Nam: Steam vào chập chờn từ 10/2026, và phát hành game ở đây cần giấy phép | Người dùng và luật sư | 7.1 |
| 6 | Chưa có buổi chơi thử nào với người thật; chưa thử máy sạch, hai máy qua mạng thật, tay cầm thật, micro thật; chưa có người bản ngữ đọc lại tiếng Anh | Người dùng tìm người và máy, Claude sửa theo kết quả | 7.4 |

## 1. Tên game

Tra sơ bộ trên web công khai ngày 27/12/2026: game trên Steam và itch.io, phim trên IMDb và TMDB, nhãn hiệu trên Justia, Trademarkia và uspto.report. **Đây không phải tra nhãn hiệu pháp lý.** "Không thấy" không có nghĩa là "không có": lượt tra nhanh đầu tiên đã bỏ sót tên trùng mà lượt tra kỹ mới thấy. Tên tiếng Việt mới chỉ tra riêng cho Phố Có Tai.

| # | Tên quốc tế / tên Việt | Thứ gần nhất tìm thấy | Đánh giá |
|---|---|---|---|
| 1 | **The Street Has Ears / Phố Có Tai** | Không thấy trùng. Gần nhất: [The Walls Have Ears](https://juliaheinrich.itch.io/the-walls-have-ears), game giáo dục | **Chọn** |
| 2 | Shutters Down / Kéo Cửa Cuốn | Không thấy game trùng. Có một [phim ngắn](https://www.imdb.com/title/tt6004040/) và nhãn hiệu truyền hình [SHUT IT DOWN](https://uspto.report/TM/86975061) | Dự phòng: ngắn, rõ trên ảnh bìa nhỏ |
| 3 | The Bus Won't Wait / Xe Không Chờ Ai | Không thấy trùng. Đã có game xe buýt và zombie, ví dụ [ROUTE](https://store.steampowered.com/app/4892120/ROUTE/) | Dùng được |
| 4 | Hush Alley / Hẻm Nín Thở | Không thấy trùng. Rất nhiều tác phẩm tên [Hush](https://en.wikipedia.org/wiki/Hush) | Dùng được, khó tìm kiếm |
| 5 | Market Street Blackout / Phố Chợ Mất Điện | Không thấy trùng. Nhiều tác phẩm tên [Blackout](https://en.wikipedia.org/wiki/The_Blackout_%282019_film%29) | Dài, khó tìm kiếm |
| 6 | Don't Wake the Street / Đừng Đánh Thức Cả Phố | [DON'T WAKE THE NIGHT](https://store.steampowered.com/app/1431180/DONT_WAKE_THE_NIGHT/) | Dễ nhầm |
| 7 | Last Night Market / Chợ Đêm Cuối | [The Night Market](https://store.steampowered.com/app/2402860/The_Night_Market) (18+) và [The Last Night](https://store.steampowered.com/app/612400) | Dễ nhầm |
| 8 | Loud Street / Phố Ồn | Album [Loud Street](https://www.allmusic.com/album/loud-street-mw0002729379) và game [LOUD: My Road to Fame](https://store.steampowered.com/app/1838290/) | Nghe như game âm nhạc |

**Chọn số 1 vì:**
- Tên nói đúng luật chơi: xác sống nghe thấy bạn, kể cả qua micro.
- Câu tục ngữ có ở cả hai thứ tiếng ("tai vách mạch rừng", "walls have ears"), toàn từ dễ đọc.
- Tra kỹ không thấy game, phim hay nhãn hiệu trùng.

**Điểm yếu và cách xử lý:**
- 19 ký tự. Logo phải xếp hai dòng để còn đọc được ở cỡ 120×45 [S8].
- Bỏ dấu thành "Pho Co Tai" thì dễ đọc thành "phở có tái". Luôn viết đủ dấu; tên exe, thư mục và hashtag dùng tiếng Anh.
- Trên Steam, tên gốc là tiếng Anh, tên tiếng Việt điền ở ô tên bản địa hóa [S2]. Qua lượt duyệt trước phát hành thì không đổi tên được nữa [S1].
- Game gần nhất về chủ đề là [Military Conflict: Vietnam](https://store.steampowered.com/app/1012110), có chế độ zombie cho 6 người. Ảnh và chữ phải cho thấy phố ngày nay, không dính chiến tranh.

**Đã loại sau khi tra:** Last Bus Out / Chuyến Xe Cuối (ba game cùng tên: [1](https://profilgateb.itch.io/the-last-bus-out), [2](https://latebusgames.itch.io/last-bus-out), [3](https://dhravan2008-star.itch.io/last-bus-out)); Six Seats Left / Còn Sáu Chỗ ([game 2023](https://altrix-studios.itch.io/six-seats-left)); Six at the Gate ([game cùng tên](https://launchwaygames.com/six-at-the-gate)); Dead End Alley / Hẻm Cụt ([đơn nhãn hiệu DEAD END cho game](https://uspto.report/TM/88131789)); Keep It Down ([phim cùng tên](https://www.imdb.com/title/tt16439116)); Khuya (gần nhãn hiệu [KUYA](https://markinton.com/trademark/kuya-90639273) đã đăng ký cho game, và phiên âm trùng [một từ tục tiếng Nga](https://en.wiktionary.org/wiki/%D1%85%D1%83%D0%B9)).

## 2. Trang cửa hàng

### 2.1 Mô tả ngắn

Steam chỉ nói "vài trăm ký tự", chữ trơn, không nhắc thời điểm phát hành [S3]. Con số 300 lấy từ bên thứ ba [T1], nên cả hai bản đều giữ dưới 300.

**Tiếng Anh (298 ký tự)**

The dead follow noise, and this street is never quiet. A first-person co-op zombie roguelite for 1 to 6 players: one night to cross a Vietnamese neighborhood and catch the last bus. Six jobs, 24 cards with a catch, bots in empty seats. Turn on your mic: friends nearby hear you, and so do the dead.

**Tiếng Việt (297 ký tự)**

Xác sống lần theo tiếng động, mà phố này chẳng bao giờ yên. Game bắn zombie co-op góc nhìn thứ nhất, 1–6 người: một đêm băng qua khu phố Việt Nam cho kịp chuyến xe cuối. Sáu nghề, 24 lá thẻ, lá nào cũng có giá. Thiếu người thì BOT chơi thay. Bật micro: đồng đội ở gần nghe bạn, xác sống cũng nghe.

### 2.2 Mô tả dài, tiếng Anh

**THE STREET IS LISTENING**
The power is out and the shutters are down. The last bus leaves tonight. The dead follow noise, and everything you need to do to get out makes noise.

**NOISE IS THE RULE**
- Hold a switch to open a gate, and the whole street turns your way.
- Gunfire carries. Crouch-walking makes no sound at all. Blow your whistle to pull the dead away from a friend.
- Optional: turn on your microphone. The louder you speak, the farther away they hear you.

**TALK TO YOUR TEAM, IF YOU DARE**
- Voice chat fades with distance. Friends next to you hear you clearly, friends down the street barely. So do the dead.
- If you die, you talk over the radio, and the dead can't hear that.
- It is off until you turn it on, and you can mute anyone.
- No microphone? Hold a key and pick one of eight phrases. Your character says it out loud, nearby bots act on three of them, and the dead close to you hear it too.

**SIX SURVIVORS, HOWEVER MANY FRIENDS**
- There are always six survivors. Bots play whoever is missing.
- Play alone and offline with five bots, or with up to five friends.
- Join in the middle of a run and you take over a bot. Leave, and a bot takes over for you.

**PICK A JOB**
- Worker, nurse, doctor, guard, vendor or mechanic. Each job is one of the six survivors and comes with a card of its own. You keep that card even if you die.
- Win a run in a job to unlock its second card.

**FOUR STAGES, THEN THE BUS**
- Go from safe room to safe room: a crooked alley, a market yard, a row of rented rooms, a street of food stalls, a bike parking lot, and finally the bus station. Each stage before the station joins two of these places, in one of eight ways.
- Vote on one of two roads. Each sign says what gets harder and what you earn. One may lead through heavy rain, where the dead hear less and so do you. Another may be jammed with abandoned vehicles: tight gaps, blind corners, extra ammo.
- Cover, supplies and special zombies change from run to run. You may find a homemade submachine gun or a machete on the way.
- If you die, you can play on as a surviving bot. You return at the next safe room, minus your newest card.
- Beat the boss and the last bus pulls up at the gate. You have 30 seconds to get your team into the rescue zone.

**PICK YOUR NIGHT**
- Three difficulty levels for the four-stage run: Night Stroll, Regular Night and All-Nighter. The last one unlocks after your first win on Regular Night.
- Daily Run: solo with five bots, the same run and the same job for everyone that day, one scored attempt. Scores stay on your PC.
- Quick Match: a single map with the boss at the end.
- The results recall up to three moments of your run, and you can save the whole run as a picture on your PC.

**EVERY CARD HAS A PRICE**
- 24 upgrade cards, for you or for the whole team. Each one takes something away and says what.
- You start with 11. The other 13 unlock through challenges.

**KNOW WHAT YOU ARE SHOOTING**
- The Helmethead shrugs off headshots until someone shoves the helmet off.
- The Taffy Man drags a loudspeaker you can hear from far away. Shoot it and the dead around him are stunned.
- The Mannequin stands still while someone is watching it.
- The Watchman sweeps his flashlight. Sneak around him, or stop him before he blows his whistle.
- The Live Wire is wrapped in stolen power cable. He stops, charges up and lets go, and the current jumps from one of you to the next. Spread out, or shove him before he fires.
- The Shoulder Pole is a street vendor with a basket on each end of her bamboo pole. One sweep throws back everyone near her. Break both baskets to stop it.
- Bầu Sô, the showman, is blind and hunts by sound. Lure him into a ring of lights, throw the breaker, then shoot his speakers.

**PLAY IT YOUR WAY**
- Keyboard and mouse, with keys you can change, or a gamepad.
- Longer warnings before the big attacks. Captions with an arrow for the sounds of special zombies and the boss. Subtitles that name the speaker. Less gore, fewer flashes, less screen shake. None of it costs you points or unlocks.
- No permanent stat upgrades, no currency, no in-game purchases.

**GOOD TO KNOW**
- Menus and subtitles are in English and Vietnamese. The characters speak Vietnamese only, with computer-generated voices. Shop signs and the hand-drawn map are in Vietnamese.
- Gamepad support is partial. You can play a whole run with a gamepad, but you need a keyboard to type your name or the address of a room.
- Co-op works over your local network or directly by IP address. The connection is not encrypted, and the host and the players who join can see each other's IP address. Play with people you know. If the host leaves, the match ends for everyone.
- Voice chat is optional and off by default. Turn on the microphone, then a separate switch that lets your team hear you. In a room, your voice goes through the host's PC to the players who can hear you. It is not encrypted, and the game does not record it. With the switch off, only a loudness level goes to the host. When you play alone, no sound leaves your PC.

### 2.3 Mô tả dài, tiếng Việt

**CẢ PHỐ ĐANG NGHE**
Mất điện, cửa cuốn đã kéo kín. Chuyến xe cuối chạy đêm nay. Xác sống lần theo tiếng động, mà việc gì phải làm để thoát ra cũng gây tiếng động.

**ỒN LÀ LỘ**
- Giữ công tắc để mở cổng, và cả con phố quay về phía bạn.
- Tiếng súng vang rất xa. Đi lom khom thì không ra tiếng. Thổi còi để kéo xác sống ra khỏi đồng đội.
- Tùy chọn: bật micro. Bạn nói càng to, xác sống ở càng xa càng nghe thấy.

**NÓI VỚI NHAU, NẾU DÁM**
- Thoại theo khoảng cách: đứng gần nghe rõ, đứng xa chỉ nghe loáng thoáng. Xác sống cũng nghe y như vậy.
- Chết rồi thì nói qua bộ đàm, xác sống không nghe được.
- Mặc định tắt. Tắt tiếng được từng người.
- Không có micro? Giữ một phím rồi chọn một trong tám câu nhanh. Nhân vật nói thành tiếng, BOT ở gần làm theo ba câu trong đó, và xác sống ở sát bên cũng nghe.

**LUÔN ĐỦ SÁU NGƯỜI**
- Đội luôn có sáu người sống sót. Thiếu ai thì BOT chơi thay người đó.
- Chơi một mình với năm BOT, không cần mạng, hoặc rủ tối đa năm người bạn.
- Vào giữa chuyến thì nhận lại nhân vật từ BOT. Rời đi thì BOT chơi tiếp.

**CHỌN NGHỀ**
- Công nhân, y tá, bác sĩ, bảo vệ, tiểu thương, thợ máy. Mỗi nghề là một trong sáu người sống sót và có sẵn một lá thẻ riêng. Chết cũng không mất lá đó.
- Thắng một chuyến bằng nghề nào thì mở lá thứ hai của nghề đó.

**BỐN CHẶNG RỒI TỚI CHUYẾN XE**
- Đi từ phòng an toàn này tới phòng an toàn kia: hẻm gấp khúc, sân chợ, xóm trọ, phố quán, bãi giữ xe, cuối cùng là bến xe. Mỗi chặng trước bến xe ghép hai nơi trong số đó, có tám cách ghép.
- Cả đội bỏ phiếu chọn một trong hai đường. Tấm bìa ghi rõ khó hơn chỗ nào và được gì. Có khi một đường đi giữa mưa lớn: xác sống khó nghe thấy bạn, bạn cũng khó nghe thấy chúng. Có khi đường kẹt cứng xe bỏ lại: lối hẹp, nhiều góc khuất, bù lại có thêm đạn.
- Vật cản, đồ nhặt và zombie đặc biệt đổi theo từng chuyến. Dọc đường có thể nhặt được tiểu liên tự chế hoặc mã tấu.
- Chết giữa chặng thì chơi tiếp bằng một BOT còn sống. Tới phòng an toàn kế, bạn trở lại nhưng mất lá thẻ mới nhất.
- Hạ trùm xong thì chuyến xe cuối chạy vào cổng. Cả đội có 30 giây để vào vùng cứu hộ.

**CHỌN KIỂU ĐÊM**
- Chuyến bốn chặng có ba mức khó: Dạo Đêm, Đêm Thường, Thức Trắng. Thức Trắng mở sau lần đầu thắng Đêm Thường.
- Chuyến Hôm Nay: chơi một mình với năm BOT, cả ngày hôm đó ai cũng gặp cùng một chuyến, cùng một nghề, chỉ một lượt tính điểm. Bảng điểm nằm trên máy bạn.
- Trận nhanh: chỉ một màn, trùm chờ ở cuối.
- Màn kết quả kể lại tối đa ba khoảnh khắc của chuyến, và bạn lưu được cả chuyến thành một tấm ảnh trên máy.

**LÁ NÀO CŨNG CÓ CÁI GIÁ**
- 24 lá nâng cấp, cho riêng bạn hoặc cho cả đội. Lá nào cũng lấy đi một thứ, và ghi rõ là thứ gì.
- Lúc đầu có 11 lá. Mười ba lá còn lại mở bằng thử thách.

**BIẾT MÌNH ĐANG BẮN AI**
- Nón Bảo Hiểm: bắn đầu không ăn thua cho tới khi có người đẩy rơi mũ.
- Kẹo Kéo: kéo theo dàn loa nghe từ xa. Bắn vỡ loa thì cả bầy quanh nó choáng.
- Ma-nơ-canh: có người nhìn thì nó đứng im.
- Ông Gác: quét đèn pin. Đi vòng qua, hoặc chặn hắn trước khi còi kịp thổi.
- Câu Điện: quấn đầy dây điện câu trộm. Hắn đứng lại nạp điện rồi phóng, dòng điện nhảy từ người này sang người đứng gần. Tản ra, hoặc đẩy hắn trước khi hắn kịp phóng.
- Gánh: người bán hàng rong, hai thúng ở hai đầu đòn tre. Quét một vòng là hất văng người đứng gần. Bắn vỡ cả hai thúng thì hết quét.
- Bầu Sô: mù, săn theo tiếng ồn. Dụ hắn vào vòng đèn, bật cầu dao, rồi bắn vào loa.

**CHƠI KIỂU CỦA BẠN**
- Bàn phím và chuột, phím đổi được, hoặc tay cầm.
- Cho đòn lớn báo trước lâu hơn. Chú thích tiếng của zombie đặc biệt và trùm, có mũi tên chỉ hướng. Phụ đề ghi tên người nói. Giảm máu, giảm chớp sáng, giảm rung màn hình. Bật mục nào cũng không bị trừ điểm hay khóa phần thưởng.
- Không nâng chỉ số vĩnh viễn, không tiền tệ, không mua bán trong game.

**CẦN BIẾT**
- Giao diện và phụ đề có tiếng Việt và tiếng Anh. Nhân vật chỉ nói tiếng Việt, giọng do máy tạo.
- Tay cầm hỗ trợ một phần: chơi trọn một chuyến được, nhưng gõ tên và gõ địa chỉ phòng thì phải có bàn phím.
- Chơi cùng bạn qua mạng nội bộ hoặc nối thẳng bằng địa chỉ IP. Kết nối chưa mã hóa; chủ phòng và người vào phòng có thể thấy địa chỉ IP của nhau. Chỉ chơi với người quen. Chủ phòng thoát thì trận kết thúc với cả phòng.
- Thoại với đồng đội là tùy chọn, mặc định tắt. Bật micro, rồi bật thêm công tắc riêng cho đồng đội nghe được bạn. Khi ở trong phòng, tiếng bạn đi qua máy chủ phòng tới những người nghe được bạn, chưa mã hóa; game không ghi âm. Không bật công tắc thì chỉ mức to nhỏ tới chủ phòng. Chơi một mình thì không có tiếng nào rời máy.

### 2.4 Thẻ, ngôn ngữ, ô tính năng

Tối thiểu 5 thẻ, Steam khuyên điền đủ 20. Năm thẻ đầu mô tả game, vài bộ lọc chỉ ưu tiên 15 thẻ đầu [S4]. Theo thứ tự:

Zombies, Co-op, FPS, Action Roguelike, PvE, Survival Horror, First-Person, Shooter, Team-Based, Horror, Roguelite, Survival, Atmospheric, Realistic, Dark, Replay Value, Gore, Violent, Multiplayer, Singleplayer.

- Không dùng Procedural Generation: bản đồ dựng tay rồi xáo theo seed. Thẻ Blood và Mature đã bị Steam gỡ từ 5/2026 [T2].
- Chỉ thêm Online Co-Op (thay Dark) khi mời bạn qua Steam đã chạy được.
- Ô tính năng tick bây giờ: một người chơi, co-op mạng nội bộ. Chưa tick: co-op qua mạng, đám mây, thành tích. Vẫn đừng tick "Captions available": Steam phân biệt nó với phụ đề [S5], mà "Chú thích tiếng động" của game chỉ có zombie đặc biệt, trùm và tiếng hú gọi bầy.
- Khai trợ năng (Accessibility) là phần riêng, tự chọn [S36]. Đề nghị tick: Adjustable Difficulty, Camera Comfort, Stereo Sound, Playable without Quick Time Events. Chưa tick: Save Anytime (chỉ lưu ở phòng an toàn), Custom Volume Controls (chưa có âm lượng nhạc riêng), Captioning, Adjustable Text Size, Subtitle Options, Contrast, và các mục chơi chỉ bằng chuột hay chỉ bằng bàn phím. Color Alternatives chờ người mù màu thử. Tên ô có thể khác, đọc lại khi đăng nhập.
- Tay cầm: khai **hỗ trợ một phần** trong Controller Support Wizard [S5]. Chưa khai đầy đủ, vì tên người chơi và địa chỉ phòng còn phải gõ bằng bàn phím (cách gỡ: 5.1, nhóm C). Nút trên màn hình đổi theo tay cầm đang cầm, Xbox hoặc PlayStation; qua Steam Input thì tay cầm PlayStation được nhận như Xbox. Khai sau khi đã thử cả hai loại thật (B7, B8).
- Ngôn ngữ: tiếng Việt tick cả giao diện, giọng nói và phụ đề; tiếng Anh tick giao diện và phụ đề, **không** tick giọng nói. Steam kiểm từng ô có thật trong bản dựng [S5]. Tên và chữ trên trang phải có bản tiếng Anh [S5].
- Tên tiếng Anh trên trang phải trùng với chữ trong game: Helmethead, Taffy Man, Mannequin, Watchman, Live Wire, Shoulder Pole, Bầu Sô; Worker, Nurse, Doctor, Guard, Vendor, Mechanic; Crooked Alley, Market Yard, Boarding Row, Food Street, Bike Parking, Bus Station; Familiar Road, Crowded, Dead Quiet, Heavy Rain, Traffic Jam; Night Stroll, Regular Night, All-Nighter; Daily Run, Quick Match. Không dùng "Candyman" cho Kẹo Kéo (tên phim).

### 2.5 Cấu hình

| Dòng | Tối thiểu (EN) | Căn cứ |
|---|---|---|
| OS | Windows 10 64-bit | Máy đo |
| Processor | Intel Core i5-11400F or equivalent | Máy đo |
| Memory | 16 GB RAM | Máy đo. Riêng tiến trình game từng dùng nhiều nhất 2,10 GB (bản 3); bản 5.5: chưa đo riêng cho bản 5.5 |
| Graphics | GeForce GTX 1660 SUPER 6 GB or equivalent | Máy đo |
| DirectX | Version 12 | Bản dựng chỉ có Direct3D 12 |
| Storage | 3 GB available space | Bản 5.3 nặng 1.486 MB. Bản 5.5 thêm bốn cảnh đã nướng sáng: 1.984 MB. Nặng hơn 2,5 GB thì nâng dòng này lên |
| Notes | SSD recommended. Microphone and gamepad optional. | Lời khuyên chung: game nạp cả cảnh trước mỗi chặng, nhưng chưa ai đo thời gian nạp trên hai loại ổ. Micro mặc định tắt; tay cầm hỗ trợ một phần |

- **Mức đề nghị: để trống.** Steam chỉ bắt buộc mức tối thiểu [S5], và mới đo trên đúng một máy. Nên đo thêm một máy yếu hơn với 8 GB RAM: đạt thì lấy máy đó làm mức tối thiểu và đưa GTX 1660 SUPER lên mức đề nghị.
- **Không hứa số khung hình.** Bản 5 ở mức Cao, 1920×1080, 6 bot và 150 zombie đo được trung bình 152–156 fps (1 % thấp 79–82) và 121–130 fps (1 % thấp 59–65) ở hai góc máy. Góc thứ ba chưa hợp lệ nên tiêu chí AC-29 còn chờ (`05-test-report.md`). Bản 5.5 có thêm bốn cảnh, xe cứu hộ và phố dày hơn (dây điện, xe máy, quán dọn hàng, vũng nước): mức High 1920x1080 với 150 zombie, thấp nhất trong 3 lượt: phố chợ 129 fps (1 % thấp 78), bầy áp sát 139 (114), thủ bến 169 (111).
- **Không ghi số phút mỗi chuyến.** Đến nay chỉ đo bằng bot, chưa đo với người chơi thật.

### 2.6 Tám ảnh chụp

Luật: chỉ cảnh chơi thật, không ghép chữ, không đưa màn menu trừ khi nó là nét riêng của game; ít nhất 5 ảnh, từ 1920×1080, tỉ lệ 16:9 [S8]. Game có máu me thì phải có ít nhất 5 ảnh gắn nhãn hợp mọi lứa tuổi [S5]; ảnh loại này không được có máu hay bạo lực [S8], tức là không ai đang bắn.

| # | Cảnh | Lấy từ | Mọi lứa tuổi |
|---|---|---|---|
| 1 | Cả đội đứng chờ ở cổng cửa cuốn trong hẻm, bầy còn ở xa | Chặng 1, lúc `gateActivated` | Có |
| 2 | Bầu Sô kéo dàn loa bước vào vòng đèn ở bến xe | Chặng 4, trước `bossPhase:2` | Có, nếu không thấy máu |
| 3 | Sân chợ ban đêm dưới mái tôn, đèn pin quét qua sạp | Chặng 3 (luôn đi qua Sân Chợ) | Có |
| 4 | Chọn thẻ, đọc được dải "cái giá" | Chặng 1, trước `cardPicked` | Có |
| 5 | Phòng an toàn, hai tấm bìa chọn đường trên quầy | Chặng 2, sau `safeDoorOpened` | Có |
| 6 | Kẹo Kéo kéo loa giữa chợ | Chặng 3 với `-gz-special speaker`, trước `specialCountered:Speaker` | Không |
| 7 | Bầy tràn qua cổng, lửa đầu nòng | Chặng 1, sau `hordeSpawned` | Không |
| 8 | Chuyến xe cuối chạy vào cổng, đèn pha rọi sân bến, cả đội ở vùng cứu hộ | Chặng 4, sau `bossPhase:killed` | Có, nếu không thấy máu |

Chụp thêm để thay khi đẹp hơn: Bãi Giữ Xe với hàng xe máy (thay 3), Kẹt Xe với xe khách bỏ lại chắn đường (thay 1), phố mưa (thay 3), Câu Điện đang nạp điện và Gánh đang gồng (thay 6). Màn chọn nghề chỉ thêm khi đã đủ năm ảnh cảnh chơi. Đừng xếp ảnh chém bằng mã tấu vào nhóm hợp mọi lứa tuổi.

- **Cách nhanh, sẵn cho 5.5:** `bash tools/film/shots55.sh hud-hem hud-baixe hud-trum` quay ba cảnh qua mắt người chơi, có HUD; `python -X utf8 -I tools/film/cut.py store <danh sách>.json` chọn khung nét nhất quanh từng lúc. Cách dùng ghi ở đầu hai tệp. Chưa chạy trên exe 5.5.
- **Tự quay từng chặng:** quay bằng mắt người chơi, có HUD, rồi cắt khung. Giây của từng sự kiện nằm trong `film.jsonl`:

```
tools\film.cmd p1 -gz-stage 1 -gz-seed 1 -gz-log .tmp\film\p1\film.jsonl
tools\film.cmd p2 -gz-stage 2 -gz-seed 1 -gz-log .tmp\film\p2\film.jsonl
tools\film.cmd p3 -gz-stage 3 -gz-road ketxe -gz-seed 1 -gz-log .tmp\film\p3\film.jsonl
tools\film.cmd p4 -gz-stage 4 -gz-seed 3 -gz-log .tmp\film\p4\film.jsonl
.tools\ffmpeg\bin\ffmpeg.exe -ss <giây> -i .tmp\film\p1\film.mp4 -frames:v 1 .tmp\release\shots\01.png
```

- Hạt giống 1 cho: chặng 1 Hẻm Gấp + Phố Quán, chặng 2 Bãi Giữ Xe + Sân Chợ, chặng 3 kẹt xe Hẻm Gấp + Sân Chợ. Muốn nơi khác thì tra bằng `python -X utf8 -I .tmp/film55/plans.py 60`; hạt giống ghi trong tài liệu cũ hơn 5.5 ra bản đồ khác. Đây là kết quả tính, chưa quay thử.
- Đừng lấy khung hình của phim trailer quay bằng `-gz-camera`: máy quay bay, người chơi không thấy góc đó.
- Chụp hai bộ: tiếng Việt và tiếng Anh. Bộ tiếng Anh chạy game với `-gz-language en`; Steam nhận ảnh riêng cho từng ngôn ngữ [S8].
- Ảnh và phim của bản 5.5: phim 72,5 giây tiếng Việt và tiếng Anh ở .tmp/trailer/trailer-55.mp4 và trailer-55-en.mp4, ảnh cửa hàng ở .tmp/store.

### 2.7 Điểm nổi bật

Tám dòng dùng cho thông báo mở trang, thư gửi báo chí, hoặc đặt lên đầu mô tả dài. Dòng nào tách riêng ra cũng hiểu được.

**Tiếng Anh**

- **Always six survivors.** Play with 1 to 6 people. Bots fill the rest, and friends can join or leave mid-run.
- **The dead hunt by sound.** Gunfire, footsteps, your whistle and, if you allow it, your real voice.
- **Six jobs and 24 cards, each with a price.** No currency, no permanent stat upgrades.
- **Five neighborhoods joined in eight ways, then the bus station.** Vote on the road: a crowd, dead silence, heavy rain or a traffic jam.
- **Six special zombies, each with a trick to beat it,** and a blind showman who follows your noise.
- **Eight quick phrases for players without a microphone.** Bots act on three of them. The dead hear them too.
- **Three difficulty levels, a Daily Run and a Quick Match.**
- **Menus and subtitles in English and Vietnamese,** keys you can change, gamepad support, longer warnings and captions for special zombies.

**Tiếng Việt**

- **Luôn đủ sáu người sống sót.** Từ 1 đến 6 người thật, BOT chơi chỗ còn lại, bạn bè vào ra giữa chuyến đều được.
- **Xác sống săn theo tiếng động.** Tiếng súng, tiếng chân, tiếng còi, và cả giọng thật của bạn nếu bạn cho phép.
- **Sáu nghề và 24 lá thẻ, lá nào cũng có giá.** Không tiền tệ, không nâng chỉ số vĩnh viễn.
- **Năm khu phố, tám cách ghép, rồi tới bến xe.** Cả đội bỏ phiếu chọn đường: đông người, im ắng, mưa lớn hay kẹt xe.
- **Sáu loại zombie đặc biệt, mỗi loại một mẹo để hạ,** và một ông bầu mù đi theo tiếng ồn của bạn.
- **Tám câu nhanh cho người không có micro.** BOT làm theo ba câu. Xác sống cũng nghe.
- **Ba mức khó, Chuyến Hôm Nay và Trận nhanh.**
- **Giao diện và phụ đề tiếng Việt, tiếng Anh;** phím đổi được, chơi được bằng tay cầm, có báo trước lâu hơn và chú thích tiếng zombie đặc biệt.

## 3. Khảo sát nội dung và khai báo AI

Khảo sát có ba phần: chung, nội dung người lớn, AI tạo sinh [S6]. Phải làm xong trước khi nộp duyệt. Nội dung người lớn nằm trong tệp game thì phải khai, kể cả khi người chơi không gặp. Sau khi duyệt, vài câu chỉ sửa được qua Steam Support [S6]. Thiếu khảo sát thì game không hiện ở Đức [S7]. Câu hỏi chính xác chỉ thấy khi đã đăng nhập.

### 3.1 Trả lời soạn sẵn

| Chủ đề | Trả lời | Căn cứ |
|---|---|---|
| Bạo lực | Có, thường xuyên: bắn, đẩy, chém zombie hình người. Zombie giật điện và quét ngã nhân vật | Lối chơi chính |
| Máu me | Có: máu bắn, vết thương trên xác. Không cắt rời chi | QĐ-14; soi lại cảnh chém bằng mã tấu trên bản sẽ nộp |
| Người bị hại | Nhân vật sống sót gục và chết vì zombie. Không bắn trúng đồng đội | Lối chơi |
| Kinh dị | Có: bối cảnh tối, xác sống, trùm rượt đuổi | Lối chơi |
| Từ tục | Không thấy | Quét 496 câu thoại và phụ đề tiếng Anh bằng danh sách từ ngày 27/12/2026: 0 |
| Rượu, thuốc lá, ma túy | Có bia làm nền, không ai uống hay hút: quán bia, két bia dọc phố (nhãn "Bến Đò" tự đặt), gạt tàn trên bàn, đầu lọc thuốc lá trong đám rác. Một câu thoại nhắc đi nhậu: "Ngon! Em nợ chầu nhậu!", phụ đề Anh "Sweet! Beers are on me!". Không có ma túy | Chữ và đồ vật trong script vẽ (`tools/art`, `tools/blender`); câu thoại `VO_S6_Thanks_01` |
| Người chơi với nhau | Có chơi mạng, thấy tên do người khác gõ, nghe tám câu nhanh soạn sẵn. Có thoại trực tiếp giữa người trong phòng: mặc định tắt, tắt tiếng được từng người, chủ phòng mời ra được, không lọc lời nói, không có người kiểm duyệt. Không chat chữ | `Scripts/Net` |
| Tình dục, cờ bạc, hộp quà trả tiền, mua bán, nội dung người chơi tự tạo | Không | Không có trong game. Trên tường có tờ dán quảng cáo xổ số, chỉ là hình |

**Mô tả nội dung người lớn, tiếng Anh:** The game contains frequent violence against human-like zombies, with blood and visible wounds. The human survivors can be attacked, given electric shocks, downed and killed by zombies. Blood can be reduced in the options.

**Tiếng Việt:** Game có cảnh bạo lực thường xuyên với xác sống hình người, có máu và vết thương. Nhân vật sống sót có thể bị zombie tấn công, giật điện, đánh gục và giết chết. Có tùy chọn giảm máu.

### 3.2 Khai báo AI

Steam hỏi về AI tạo ra nội dung mà người chơi thấy hoặc nghe: hình, tiếng, cốt truyện, bản dịch. Công cụ giúp làm nhanh hơn không phải trọng tâm [S6]. Game này chỉ thuộc loại **tạo sẵn (Pre-Generated)**, không có loại **tạo lúc chạy (Live-Generated)**.

| Thứ | Cách làm (theo `THIRD_PARTY_ASSETS.md`) | Loại |
|---|---|---|
| 496 câu thoại tiếng Việt | Supertonic 3, 9 giọng có sẵn, chạy trên máy phát triển; lời do Claude viết (TPA-187) | Tạo sẵn |
| Chữ trong game và trang cửa hàng này, bản tiếng Anh của giao diện và 496 dòng phụ đề | Viết và dịch cùng Claude | Tạo sẵn |
| Nhạc và một phần hiệu ứng âm thanh | Script do Claude viết tự tổng hợp, không dùng mẫu thu | Tạo sẵn |
| Một phần mô hình, kết cấu, biển hiệu, hình thẻ, chân dung, biểu tượng, hiệu ứng | Script do Claude viết, dựng từ mô hình trong sổ giấy phép hoặc vẽ bằng mã | Tạo sẵn |
| Ảnh do AI vẽ | Không có | – |
| Mã nguồn | Viết cùng Claude | Công cụ làm nhanh, không phải trọng tâm câu hỏi |
| BOT, zombie, micro | Luật viết sẵn; micro đo độ to và, khi người chơi cho phép, chuyển tiếng tới người trong phòng; không nhận lời nói | Không phải AI tạo sinh |

**Khai báo, tiếng Anh:** Pre-generated content only. Voices: 496 Vietnamese lines were generated before release with a text-to-speech model (Supertonic 3) using its built-in voices; we did not clone anyone's voice. Text: the dialogue, menus and this store page were written with the help of an AI assistant, which also translated the menus and subtitles into English. Sound and art: the music, some sound effects, and some models, textures, icons and interface art were made by scripts written with an AI assistant. The game's code was also written with an AI assistant. No image generator was used. Nothing is generated while the game is running.

**Tiếng Việt:** Chỉ có nội dung tạo sẵn. Giọng nói: 496 câu tiếng Việt do máy đọc tạo ra trước khi phát hành (Supertonic 3, giọng có sẵn của mô hình); chúng tôi không nhái giọng của ai. Chữ: lời thoại, menu và trang cửa hàng này viết cùng trợ lý AI; bản tiếng Anh của menu và phụ đề cũng do trợ lý AI dịch. Âm thanh và hình: nhạc, một số hiệu ứng âm thanh, một số mô hình, kết cấu, biểu tượng và hình giao diện do script viết cùng trợ lý AI tạo ra. Mã của game cũng viết cùng trợ lý AI. Không dùng AI vẽ ảnh. Không có gì được tạo trong lúc chơi.

Sửa lại khai báo nếu sau này ảnh bìa, ngôn ngữ mới hoặc giọng mới có dùng AI. Con số 496 là số câu trong `tools/audio/voice/lines.json`; bản sau thêm câu thì sửa lại.

### 3.3 Xếp loại tuổi

Trên Steam không phải tự nộp hồ sơ cho từng tổ chức: khảo sát nội dung sinh ra mức tuổi cho nhiều vùng, hiện trên trang khi phát hành. Có giấy xếp loại chính thức thì điền thêm ở mục Ratings [S6]. Không làm khảo sát thì game bị ẩn ở Đức [S7].

Mức dưới đây là **dự đoán**, để chọn ảnh bìa và lời quảng cáo cho đúng; mức thật do khảo sát hoặc cơ quan xếp loại quyết định.

| Nơi | Dự đoán | Vì sao |
|---|---|---|
| Châu Âu, PEGI | 16, có thể 18 | 16 là bạo lực trông như ngoài đời; 18 là bạo lực thô bạo, giết chóc vô cớ hoặc nhằm vào người không tự vệ được [R1]. Luật từ 6/2026, thoại không tắt tiếng được và cũng không có kiểm duyệt thì lên 18 [R1], không trúng game này: tắt tiếng được từng người |
| Mỹ, ESRB | M (từ 17 tuổi) | Bạo lực mạnh, có máu [R2]. Có thêm dòng "Users Interact" vì có thoại và tên tự gõ |
| Đức, USK | 16 hoặc 18 | Đoán theo hai mức trên, chưa đọc tiêu chí của USK |
| Việt Nam | 18+ | Game đối kháng mức 16+ không được có hình ảnh bạo lực; vũ khí cận cảnh và nhân vật mô phỏng người thật thuộc mức 18+ [L2] |

- **Việt Nam:** doanh nghiệp phát hành tự xếp loại và ghi vào hồ sơ xin phép, cơ quan nhà nước thẩm định lại. Dấu tuổi phải hiện liên tục trên màn hình chơi và trong quảng cáo. Xếp sai thì phải sửa trong 15 ngày, không sửa thì phải ngừng phát hành [L2].
- **Game chưa có dấu tuổi trên màn hình.** Claude thêm khi người dùng quyết định phát hành ở Việt Nam.
- "Giảm máu" không làm hạ mức tuổi: nơi xếp loại nhìn cả nội dung có trong game, không nhìn riêng tùy chọn. Đây là hiểu biết chung, chưa có nguồn riêng.
- Đừng nhắm quảng cáo vào người dưới 18 tuổi.

## 4. Quyền riêng tư

| Dữ liệu | Bản hiện tại | Rời khỏi máy? |
|---|---|---|
| Tiếng từ micro | Mặc định tắt. Khi bật: giữ 1 giây trong bộ nhớ để đo độ to, không ghi tệp | Chỉ khi bật thêm "Đồng đội nghe được tiếng mình" và trong phòng có người khác: tới chủ phòng, rồi tới người nghe được, chưa mã hóa. Không bật thì chỉ một mức to nhỏ tới chủ phòng |
| Tên đã gõ, địa chỉ IP, nghề và thẻ đã chọn, thao tác điều khiển, câu nhanh | Gói UDP thẳng giữa các máy, cổng 27015, chưa mã hóa | Có. Tên hiện với cả phòng và trong danh sách phòng của mạng nội bộ; chủ phòng và người vào phòng thấy IP của nhau |
| Cài đặt, hồ sơ, chuyến đang lưu, điểm, ảnh chuyến đi | Tệp cạnh exe; chỗ đó không ghi được thì ở `AppData\LocalLow` | Không. Chép cả thư mục game cho người khác thì các tệp này đi theo |
| Nhật ký, báo cáo sập | Tệp trên máy | Không tự gửi |
| Thống kê phần cứng của Unity | Đã tắt từ 5.3: `submitAnalytics: 0`, mọi mục trong `UnityConnectSettings.asset` đều tắt; mã game không gọi lệnh mạng nào ngoài UDP của phòng | Chưa thấy. Exe 5.3, 27/12/2026: 13 lần mở để chơi một mình, đọc bảng cổng mạng của Windows 5 lần mỗi giây, tổng 4.074 lần: 0 cổng. Mở màn Chơi cùng bạn thì chỉ có cổng UDP để dò phòng. Còn thiếu: bắt gói trên máy sạch, đo lại bản 5.5. Gói `com.unity.modules.unityanalytics` vẫn nằm trong `Packages/manifest.json` (việc A4) |

**Trong game.** Màn Micro tự đổi câu theo công tắc: `MicPrivacy`, `MicPrivacyCoop` khi tắt; `MicPrivacyTeam`, `MicPrivacyTeamLine` khi bật, có nói đường truyền chưa mã hóa. Màn **Chơi cùng bạn** đã có một dòng dưới danh sách phòng: "Chủ phòng và người vào phòng thấy được địa chỉ IP của nhau." Dòng đó chưa nói kết nối chưa mã hóa và chỉ nên chơi với người quen, cần thêm (việc A5):
- VI: Kết nối trực tiếp, chưa mã hóa. Chủ phòng và người vào phòng thấy được địa chỉ IP của nhau. Chỉ chơi với người quen.
- EN: Direct connection, not encrypted. The host and whoever joins can see each other's IP address. Only play with people you know.

**Trên trang cửa hàng.** Mục "GOOD TO KNOW / CẦN BIẾT" ở 2.2 và 2.3 đã có. Bản đầy đủ dưới đây đặt vào mục EULA (App Admin > Installation > EULA). Steam dặn không dán cả EULA vào ô Legal Lines [S5].

- EN: The game has no accounts and we run no servers. Settings, your profile, saved runs, pictures and logs stay on your PC. The microphone is off by default. When you turn it on, the game measures loudness in memory and never saves sound. A separate switch, also off by default, lets your team hear you: while other people are in your room, your voice goes through the host's PC to the players who can hear you. In co-op, your PC connects directly to the host's PC without encryption. The host and the players who join can see each other's IP address. The game sends your name, your job and card, your controls, a loudness level if the microphone is on, and your voice if you turned that switch on. We collect no usage data.
- VI: Game không có tài khoản và chúng tôi không có máy chủ nào. Cài đặt, hồ sơ, chuyến đang lưu, ảnh và nhật ký nằm trên máy bạn. Micro mặc định tắt. Khi bạn bật, game đo độ to trong bộ nhớ và không lưu âm thanh. Một công tắc riêng, cũng mặc định tắt, cho đồng đội nghe được bạn: khi trong phòng có người khác, tiếng bạn đi qua máy chủ phòng tới những người nghe được bạn. Khi chơi cùng bạn, máy bạn nối thẳng tới máy chủ phòng, chưa mã hóa. Chủ phòng và người vào phòng có thể thấy địa chỉ IP của nhau. Game gửi tên, nghề và thẻ của bạn, thao tác điều khiển, mức to nhỏ nếu bật micro, và tiếng nói nếu bạn bật công tắc đó. Chúng tôi không thu thập dữ liệu sử dụng.

Câu cuối của hai bản chỉ được đăng sau khi xong việc A4. Khi chuyển sang mạng của Steam (5.4), sửa mọi câu về mã hóa và địa chỉ IP. Muốn thu số liệu chơi từ xa thì người dùng phải quyết riêng; hiện không có và không thêm.

## 5. Việc kỹ thuật trước khi công khai

### 5.1 Xếp theo mức chặn

**A. Chặn mọi bản đưa ra ngoài, kể cả bản thử kín**

| Mã | Việc | Ai | Tình trạng |
|---|---|---|---|
| A1 | Đặt `companyName`, `productName` và tên exe cuối cùng (5.2) | Claude, khi người dùng chốt tên | Chưa |
| A2 | Đưa hẳn bản lưu ra khỏi thư mục cài, chép giữ bản cũ (5.2) | Claude, cùng lúc với A1 | Một phần: từ 5.5 game tự chuyển chỗ lưu khi thư mục game không cho ghi |
| A3 | Bản dựng sạch, không lọt tệp nội bộ (5.3) | Claude | Chưa |
| A4 | Đo lưu lượng mạng của exe trên máy sạch, đặt `Analytics.deviceStatsEnabled = false` [U3]. Còn gửi thì gỡ module `com.unity.modules.unityanalytics` | Claude, cần một máy sạch | Một phần: đã tắt `submitAnalytics` và các dịch vụ Unity từ 5.3; exe 5.3 chơi một mình không mở cổng mạng nào (mục 4). Còn máy sạch và bản 5.5 |
| A5 | Màn Chơi cùng bạn nói rõ kết nối chưa mã hóa, chỉ chơi với người quen (mục 4) | Claude | Một phần: đã có dòng về địa chỉ IP |
| A6 | Giấy phép: xác nhận việc 4–6 ở mục 7.1, hoặc thay các tài sản đó | Người dùng xác nhận, Claude thay | Chưa |

**B. Chặn bản chơi thử công khai và truy cập sớm**

| Mã | Việc | Ai | Tình trạng |
|---|---|---|---|
| B1 | Mời bạn qua Steam và xuyên NAT (5.4) | Claude, cần App ID | Chưa |
| B2 | QA trên đúng bản sẽ nộp: các tiêu chí còn chờ trong `05-test-report.md` (lúc viết là AC-25, 27, 28, 29, 38) và phần mới của 5.5 (nghề, Bãi Giữ Xe, Kẹt Xe, câu nhanh, chú thích tiếng động, xe cứu hộ, Câu Điện, Gánh, chín thẻ mới), kể cả dung lượng, bộ nhớ, máu me của mã tấu | Claude | không có lỗi chặn chơi. Bộ tự chơi chạy 11 lượt trên exe, 483 mục đạt, 32 mục trượt; lead đọc từng mục trượt, phần lớn do bộ kiểm chưa theo màn chọn nghề hoặc đo khung ô chữ thay vì chữ |
| B3 | Cài qua Steam trên máy sạch, chơi ít nhất 5 phút trong 7 ngày trước khi nộp [S5] | Người dùng | Chưa |
| B4 | Phòng 2 và 6 máy thật qua Internet | Người dùng tìm máy, Claude sửa lỗi | Chưa: mới thử nhiều tiến trình trên một máy |
| B5 | Một người chơi nói tiếng Anh đọc lại 24 thẻ, 496 dòng phụ đề và trang cửa hàng này | Người dùng tìm người, Claude sửa chữ | Chưa |
| B6 | Soát bằng mắt biển hiệu và nhãn hàng trong cảnh, kể cả bốn cảnh mới và phố dày hơn của 5.5 | Claude soát trước, người dùng xem lại | Một phần. Ngày 27/12 đã đọc chữ trong mã giao diện và trong mọi script vẽ biển hiệu, bao bì, tờ dán: tên và số điện thoại đều tự đặt, không thấy nhãn hiệu lớn. Nên đổi một tên: mì gói "Lúa Mới" trùng tên một loại rượu của Halico. Chưa nhìn trong cảnh, nhất là đồ lấy từ Sketchfab và Poly Haven. Màn Credits có AKM, M4, Remington Model 31 vì phải ghi tên gốc của mô hình |
| B7 | Thử tay cầm thật (kể cả rút và cắm lại) và nói bằng micro thật giữa hai máy tính | Người dùng | Chưa: tay cầm chỉ có ca kiểm với tay cầm ảo, thoại chỉ đo bằng tiếng tổng hợp giữa hai tiến trình trên một máy |
| B8 | Thử tay cầm PlayStation thật, cắm dây và Bluetooth: chữ trên nút phải đổi theo | Người dùng | Chưa: mới có ca kiểm với tay cầm ảo |
| B9 | Chơi thử với người thật: ít nhất sáu người chưa từng thấy game, mỗi người một chuyến, ghi lại chỗ họ không hiểu | Người dùng tìm người, Claude sửa | Chưa: độ khó mới đo bằng bot |

**C. Nên có, đều do Claude làm:** lưu đám mây, nút mở thư mục nhật ký, thành tích, bàn phím ảo của Steam cho ô tên và ô địa chỉ (`ShowFloatingGamepadTextInput` [S34]). Có bàn phím ảo thì tay cầm không cần bàn phím thật nữa; Steam Deck và Steam Machine đòi điều này [S35]. Ký exe (5.5) là việc của người dùng vì phải mua chứng chỉ.

### 5.2 Tên công ty, tên game và bản lưu

**Hiện nay:** `settings.json`, `profile.json`, `run.json`, `run-daily.json` và thư mục `Anh` nằm cạnh exe. Từ 5.5, thư mục đó không cho ghi thì `SaveFolder` (`Client/Profile/SaveFolder.cs`) chuyển sang `Application.persistentDataPath`, tức `%USERPROFILE%\AppData\LocalLow\<Công ty>\<Game>` [U1], và chép tệp cũ theo. `companyName`, `productName` quyết định tên thư mục đó, chỗ của `Player.log` [U2] và báo cáo sập.

Trước khi bán vẫn phải đổi mặc định sang `persistentDataPath`: nhiều người dùng chung một máy Windows sẽ đè bản lưu của nhau, và gỡ game trên Steam có thể xóa luôn thư mục cài. Làm một lần, theo thứ tự:

1. Đặt hai tên bằng chữ không dấu, theo tên tiếng Anh. Đổi tên exe ở `PlayerBuilder.cs:12`, `tools\play.cmd:7`, `tools\run-build.cmd:17`. Thư mục `_Data` phải trùng tên exe [S5].
2. Cho `SaveFolder.Choose` chọn `persistentDataPath` trước, cạnh exe là chỗ dự phòng. Thêm một tham số (ví dụ `-gz-save <thư mục>`) để bản thử trong nhà vẫn ghi trên ổ D.
3. **Giữ bản lưu cũ:** `SaveFolder.TakeAlong` đã chép tệp nào thư mục mới chưa có, bản gốc để nguyên. Dùng lại nó cho chiều mới.
4. `run.json` gắn với phiên bản nội dung game, nên bản mới bỏ chuyến đang dở. Màn menu đã báo điều này; cài đặt, hồ sơ và thẻ đã mở vẫn giữ.
5. Kiểm bốn trường hợp: có tệp cũ, không có tệp cũ, tệp hỏng, thư mục mới đã có tệp.
6. Sau bản công khai đầu tiên không đổi hai tên này nữa: đổi là sang thư mục trống. Buộc phải đổi thì viết thêm bước chép từ thư mục cũ.

### 5.3 Depot và tệp tải lên

- Một depot là đủ. Để nguyên [All languages], [All OSes], [All Architectures] vì chỉ có một bản Windows [S13], [S14]. Bản chơi thử và Playtest là App ID riêng, có depot riêng [S28], [S29].
- **Phải có:** `Licenses\`, `D3D12\`, toàn bộ `<TenExe>_Data\`. Màn Credits và `Licenses\` là điều kiện dùng 106 tài sản bên thứ ba, trong đó 48 theo CC BY.
- **Không được đưa lên:** các mẫu `FileExclusion` trong kịch bản dưới đây, gồm tệp gỡ lỗi của Unity, bản lưu, tệp tạm và `steam_appid.txt`.
- Bản nộp dựng ra thư mục riêng `Builds\Steam` (thêm khoảng 1,5 GB trên ổ D). Đừng tải lên từ `Builds\Windows`: nơi đó dùng để chơi thử nên có thể lẫn bản lưu.

Kịch bản, đặt ở `tools\steam\app_build.vdf` khi có App ID (cú pháp theo [S13], chưa chạy thử):

```
"AppBuild"
{
	"AppID" "<APPID>"
	"Desc" "<ten ban dung>"
	"Preview" "1"
	"ContentRoot" "..\..\Builds\Steam\"
	"BuildOutput" "..\..\.tmp\steam-build\"
	"Depots"
	{
		"<DEPOTID>"
		{
			"FileMapping"
			{
				"LocalPath" "*"
				"DepotPath" "."
				"Recursive" "1"
			}
			"FileExclusion" "<TenExe>_BackUpThisFolder*"
			"FileExclusion" "*_DoNotShip*"
			"FileExclusion" "*.pdb"
			"FileExclusion" "*.tmp"
			"FileExclusion" "settings.json"
			"FileExclusion" "run.json"
			"FileExclusion" "run-daily.json"
			"FileExclusion" "profile.json"
			"FileExclusion" "profile.bad.json"
			"FileExclusion" "Anh\*"
			"FileExclusion" "*.bak.json"
			"FileExclusion" "steam_appid.txt"
		}
	}
}
```

Không viết tắt thành `run*.json`: mẫu đó có thể loại nhầm `RuntimeInitializeOnLoads.json` của Unity. **Người dùng** chạy, với SDK giải nén vào `.tools\steamworks_sdk`:

```
cd /d D:\DuAn\DUAN-AI\Game-Zombie\.tools\steamworks_sdk\sdk\tools\ContentBuilder\builder
steamcmd.exe +login <tai_khoan_build> +run_app_build D:\DuAn\DUAN-AI\Game-Zombie\tools\steam\app_build.vdf +quit
```

1. Gõ mật khẩu và mã Steam Guard khi được hỏi, đừng viết mật khẩu vào lệnh. Các lần sau không cần gõ lại [S13].
2. Lần đầu để `"Preview" "1"`: không tải gì lên, chỉ ghi danh sách tệp vào `.tmp\steam-build`. Đọc danh sách, chắc chắn không có tệp cấm.
3. Đổi thành `"0"` và chạy lại. Vào SteamPipe > Builds, đặt bản mới vào nhánh thử, cài và chơi, rồi mới đặt vào nhánh `default`. Nhánh này chỉ đặt được bằng tay trên web [S13], và là nhánh Steam duyệt [S5].
4. Dùng một tài khoản riêng cho việc tải lên, chỉ có quyền "Edit App Metadata" và "Publish App Changes To Steam" [S13].

### 5.4 Mời bạn bè và xuyên NAT

Bản này chỉ thấy phòng trong mạng nội bộ, hoặc phải gõ địa chỉ IP qua VPN hay mở cổng. Cần hai phần của Steam:

| Phần | Dùng để | Nguồn |
|---|---|---|
| `ISteamMatchmaking` (lobby) | Tạo phòng, mời qua lớp phủ Steam, vào bằng `+connect_lobby <id>` | [S17] |
| `ISteamNetworkingSockets` (P2P) qua Steam Datagram Relay | Nối hai máy sau NAT không cần mở cổng. Lưu lượng được mã hóa, IP không lộ | [S16], [S18] |

- Mã đã tách sẵn: thêm một `SteamTransport` theo `ITransport` (`Scripts/Net/Transport.cs:12`), luật chơi không phải sửa. Giữ đường UDP cho mạng nội bộ và để thử.
- Không dùng `ISteamNetworking` cũ, Steam đã khuyên bỏ [S16]. Relay chỉ dành cho game phân phối trên Steam [S18], nên cần App ID thật.
- Thư viện C#: [Steamworks.NET](https://github.com/rlabrecque/Steamworks.NET), giấy phép MIT. Ghi sổ trước khi đưa vào `Packages/`.
- Máy thử phải vào được Steam (xem việc 7 ở mục 7.1).

### 5.5 Ký exe, nhật ký lỗi, đám mây, DRM

- **Ký exe:** không thấy Steam bắt buộc, nên không chặn. Dịch vụ ký của Microsoft chưa nhận tổ chức hay cá nhân ở Việt Nam [M1]. Nếu gửi bản thử ngoài Steam mà Windows cảnh báo thì mới tính mua chứng chỉ OV (chưa tra giá).
- **Nhật ký lỗi:** dịch vụ thu lỗi của Steam sắp ngừng và chỉ nhận chương trình Windows 32-bit [S20], không dùng được. Làm cục bộ: nút "Mở thư mục nhật ký", người chơi tự gửi `Player.log`. Sửa hai hướng dẫn (`HUONG-DAN-CHOI.md`, `HOW-TO-PLAY.md`) đang chỉ tới `Logs\play.log`.
- **Đám mây:** Auto-Cloud không cần viết mã, chỉ cần khai gốc `WinAppDataLocalLow` và hạn mức [S15]. Đồng bộ `profile.json`, `run.json`, `run-daily.json`. Không đồng bộ `settings.json`, vì Steam khuyên tránh thiết lập riêng của từng máy [S15]. Làm sau A2.
- **DRM:** không bật lớp bọc DRM của Steam. Giấy phép CC BY cấm áp biện pháp kỹ thuật hạn chế quyền của người nhận [C1], và Steam tự nói lớp bọc này dễ gỡ [S19].

## 6. Ảnh bìa, ảnh chụp, trailer

| Ảnh | Cỡ (px) | Ghi chú | Nguồn |
|---|---|---|---|
| Header Capsule | 920×430 | | [S8] |
| Small Capsule | 462×174 | Steam tự thu còn 184×69 và 120×45: gần như chỉ để tên game | [S8] |
| Main Capsule | 1232×706 | | [S8] |
| Vertical Capsule | 748×896 | | [S8] |
| Library Capsule | 600×900 | Phải có logo | [S9], [S11] |
| Library Header | 920×430 | Phải có logo | [S9] |
| Library Hero | 3840×1240 | Không có chữ nào. Phần quan trọng nằm trong ô giữa 860×380 | [S9] |
| Library Logo | rộng 1280 và/hoặc cao 720 | PNG nền trong, chỉ tên game | [S9] |
| Shortcut Icon | 256×256 hoặc 512×512 | ICO hoặc PNG, lấy từ `T_AppIcon_1024.png` | [S10] |
| App Icon | 184×184 | JPG | [S10] |
| Ảnh chụp | từ 1920×1080, 16:9 | Ít nhất 5, chuẩn bị 8 (mục 2.6) | [S8] |
| Page Background | 1438×810 | Không bắt buộc | [S8] |

**Luật ảnh bìa** [S11]: chỉ hình của game, tên game và phụ đề chính thức. Không điểm số, giải thưởng, giảm giá hay lời kêu gọi. Hình hợp mức PG-13: không máu me. Chữ thêm vào chỉ được dùng ở ảnh thay tạm, tối đa 14 ngày.

**Trailer** [S12]:
- Tối đa 1920×1080, 30/29,97 hoặc 60/59,94 fps, từ 5.000 Kbps, `.mp4`, `.mov` hoặc `.wmv`. Steam khuyên H.264 20 Mbps, AAC stereo 192 Kbps, tiếng 44 hoặc 48 kHz.
- Phải có ít nhất một trailer cảnh chơi thật, và nó đứng đầu [S5]. Bản gốc (Base) là bản tiếng Anh.
- Ảnh đại diện 1920×1080 phải là một khung hình trong chính video. Steam tự ghép đoạn 6 giây từ video đầu tiên, nên tránh cảnh đen kéo dài.
- Trailer mới dài 60 giây, 28 cảnh, có hai danh sách cắt: tiếng Việt `.tmp/trailer/trailer-55.json`, tiếng Anh `.tmp/trailer/trailer-55-en.json` (làm bản gốc). Quay bằng `bash tools/film/shots55.sh` trên exe 5.5, cắt bằng `python -X utf8 -I tools/film/cut.py <danh sách>.json check`. Tình trạng: phim 72,5 giây tiếng Việt và tiếng Anh ở .tmp/trailer/trailer-55.mp4 và trailer-55-en.mp4, ảnh cửa hàng ở .tmp/store.
- Phần lớn cảnh do máy quay bay (`-gz-camera`) quay, không phải góc nhìn người chơi. Muốn chắc là trailer đầu tiên được tính là cảnh chơi thật thì đặt trước nó một trailer toàn mắt người chơi.

## 7. Ai làm gì

### 7.1 Chỉ người dùng làm được

1. **Chốt tên**, rồi nhờ luật sư tra nhãn hiệu nhóm 9 và 41 ở [Mỹ](https://tmsearch.uspto.gov), [WIPO](https://branddb.wipo.int) và Cục Sở hữu trí tuệ.
2. **Mở tài khoản Steamworks:** ký hợp đồng, khai ngân hàng, thuế, xác minh danh tính. Tên pháp lý phải trùng tên tài khoản ngân hàng, gõ không dấu. Kiểm tra thuế có thể mất tới 30 ngày [S21], [S23].
3. **Trả phí 100 USD cho mỗi game**, không hoàn lại, được trừ lại sau khi doanh thu điều chỉnh đạt 1.000 USD [S22]. Sau khi trả phải chờ 21 ngày mới phát hành được [S21].
4. **Mở 5 trang âm thanh**, xác nhận còn ghi CC0, chụp màn hình lưu lại (trang này không cho công cụ AI truy cập): [TPA-101](https://opengameart.org/content/the-free-firearm-sound-library), [TPA-103](https://opengameart.org/content/shotgun-reload-sound-effects), [TPA-104](https://opengameart.org/content/gun-reload-sounds), [TPA-106](https://opengameart.org/content/hungry-ghoul), [TPA-114](https://opengameart.org/content/fantozzis-footsteps-grasssand-stone).
5. **Khuôn mặt Rocketbox (TPA-086 đến 089):** cả sáu nhân vật dùng thân này. Giấy phép MIT không nói về quyền hình ảnh của người mẫu, và mặt đã được che, biến đổi. Chấp nhận, hay để Claude thay đầu?
6. **Giọng AI (TPA-187):** Supertonic 3 không công bố dữ liệu huấn luyện. Chấp nhận rủi ro, hay thu người đọc thật rồi thay tệp cùng tên trong `Audio/Voice/`?
7. **Việt Nam, cần luật sư:** theo bản tóm tắt Nghị định 147/2024/NĐ-CP, game phát hành ở đây cần giấy chứng nhận và giấy xác nhận do doanh nghiệp theo luật Việt Nam xin [L1], kèm phân loại tuổi (3.3) [L2]. Báo chí ngày 22/12/2026 ghi Steam nộp thuế nhưng game vẫn phải xin phép [L4]. Steam vào chập chờn từ 2/10/2026 [L3]; từ máy này `store.steampowered.com` không mở được (tên miền trả về 127.0.0.1), nên cần một máy và đường mạng vào được Steam để thử.
8. **Quyết định bán hàng:** giá, có bán ở Việt Nam ngay không, chơi thử hay truy cập sớm trước. Đề nghị bán một lần, không mua bán trong game, đúng như mô tả đang hứa. Giá ở Việt Nam đã gồm VAT 10 % từ 4/1/2027 [S26]. Thu nhập từ Mỹ có thể bị khấu trừ tới 30 % nếu không có hiệp định thuế [S23].
9. **Gói Unity:** bản Personal chỉ dành cho doanh thu và vốn dưới 200.000 USD trong 12 tháng gần nhất [U4].
10. **Đọc và ký** khảo sát nội dung, khai báo AI. Đặt một cách liên hệ hỗ trợ (email, điện thoại hoặc trang web), là mục bắt buộc [S5].
11. **Máy và người thử:** một máy sạch, một máy yếu hơn, sáu người chơi qua Internet, một tay cầm thật, micro thật, một người chơi nói tiếng Anh.
12. **Bấm nút** đăng trang và phát hành (7.3).

### 7.2 Claude làm được khi có tên

- Đổi tên, đổi chỗ lưu kèm ca kiểm, dựng bản sạch (A1–A3). Việc A4, A5 làm được ngay, không cần chờ tên.
- Logo hai dòng và toàn bộ ảnh ở mục 6 đúng cỡ, 8 ảnh chụp, trailer chữ tiếng Anh.
- Sửa chữ tiếng Anh theo góp ý của người đọc lại (B5).
- `SteamTransport`, lobby, lời mời (cần thêm App ID).
- Tệp VDF, danh sách tệp để kiểm trước khi người dùng chạy lệnh tải lên.
- Dấu tuổi trên màn hình, nếu phát hành ở Việt Nam (3.3).
- Sáu câu trả lời cho trang truy cập sớm, theo tình trạng thật của game lúc đó.

### 7.3 Làm theo thứ tự này khi đã có tài khoản và tên

- [ ] 1. **Người dùng:** trả phí, tạo App ID, đưa App ID và Depot ID cho Claude. Chỉ người trả phí mới kích hoạt được suất tạo game [S22]. Không đưa mật khẩu hay mã Steam Guard cho ai, kể cả Claude.
- [ ] 2. **Claude:** xong nhóm A, giao bộ ảnh, trailer và tệp VDF đã điền số.
- [ ] 3. **Người dùng:** General Application Settings: tên gốc The Street Has Ears, tên tiếng Việt Phố Có Tai [S2].
- [ ] 4. **Người dùng:** Edit Store Page: dán 2.1 đến 2.5, tải ảnh và trailer (mục 6), điền liên hệ hỗ trợ.
- [ ] 5. **Người dùng:** Content Survey: trả lời theo mục 3. Installation > EULA: dán bản quyền riêng tư ở mục 4.
- [ ] 6. **Người dùng:** bấm "Mark as ready for review" cho trang cửa hàng. Được duyệt thì đăng trang sắp ra mắt [S24].
- [ ] 7. **Người dùng:** Installation: đặt tên thư mục cài và một lệnh khởi chạy trỏ tới `<TenExe>.exe`. SteamPipe > Depots: dùng depot có sẵn, thêm vào gói Developer Comp và gói bán. Bấm Publish để lưu [S5], [S13].
- [ ] 8. **Người dùng:** chạy lệnh ở 5.3, lần đầu ở chế độ Preview, rồi tải thật và đặt bản dựng vào nhánh `default`.
- [ ] 9. **Người dùng:** bấm Play trong Steam trên máy sạch, chơi ít nhất 5 phút. Báo thiếu thư viện thì chọn thêm ở Common Redistributables [S5]. Sau đó nộp duyệt bản dựng.
- [ ] 10. **Người dùng:** tới ngày phát hành thì tự bấm "Release App". Steam không tự phát hành thay [S24].

Bản chơi thử và Playtest có App ID riêng: làm lại bước 7 đến 9 cho từng App ID [S28], [S29].

### 7.4 Danh sách kiểm trước phát hành

Đánh dấu xong hết bảng này rồi mới bấm "Release App". Cột cuối là tình trạng ngày 27/12/2026.

| | Việc | Ai làm | Tình trạng |
|---|---|---|---|
| **Quyết định và giấy tờ** | | | |
| 1 | Chốt tên game, tra nhãn hiệu | Người dùng, luật sư | Có tên đề xuất, chưa tra pháp lý |
| 2 | Tài khoản Steamworks: hợp đồng, ngân hàng, thuế, phí 100 USD | Người dùng | Chưa |
| 3 | Giá, nơi bán, chơi thử hay truy cập sớm | Người dùng | Chưa |
| 4 | Giấy phép phát hành ở Việt Nam, hoặc quyết định chưa bán ở đây | Người dùng, luật sư | Chưa |
| 5 | Năm trang âm thanh còn ghi CC0 (TPA-101, 103, 104, 106, 114) | Người dùng | Chưa |
| 6 | Quyền dùng khuôn mặt Rocketbox (TPA-086 đến 089) | Người dùng | Chưa |
| 7 | Chấp nhận giọng AI (TPA-187) hoặc thu giọng thật | Người dùng | Chưa |
| 8 | Ký khảo sát nội dung, khai báo AI, xếp loại tuổi (mục 3) | Người dùng | Câu trả lời đã soạn |
| **Bản dựng** | | | |
| 9 | Tên công ty, tên game, tên exe, chỗ lưu (A1, A2) | Claude | Chờ việc 1 |
| 10 | Đo exe có gửi gì ra mạng không (A4) | Claude | Một phần: bản 5.3 chơi một mình không mở cổng nào; còn máy sạch và bản 5.5 |
| 11 | Cảnh báo chưa mã hóa ở màn Chơi cùng bạn (A5) | Claude | Một phần |
| 12 | QA đủ trên đúng bản sẽ nộp (B2) | Claude | không có lỗi chặn chơi. Bộ tự chơi chạy 11 lượt trên exe, 483 mục đạt, 32 mục trượt; lead đọc từng mục trượt, phần lớn do bộ kiểm chưa theo màn chọn nghề hoặc đo khung ô chữ thay vì chữ |
| 13 | Mời bạn qua Steam, xuyên NAT, mã hóa (B1) | Claude | Chờ App ID |
| 14 | Bản dựng sạch và tệp VDF (A3, 5.3) | Claude | Chờ việc 1 và App ID |
| 15 | Tải bản dựng lên, đặt vào nhánh `default` | Người dùng | Chưa |
| **Thử với người và máy thật** | | | |
| 16 | Ít nhất sáu người chưa biết game chơi thử (B9) | Người dùng | Chưa |
| 17 | Hai máy, rồi sáu máy, qua Internet (B4) | Người dùng | Chưa |
| 18 | Micro thật, tay cầm Xbox và PlayStation thật (B7, B8) | Người dùng | Chưa |
| 19 | Máy sạch chưa từng cài gì của game (B3) | Người dùng | Chưa |
| 20 | Người bản ngữ đọc lại tiếng Anh (B5) | Người dùng | Chưa |
| 21 | Nghe bằng tai thật: nhạc, 496 câu thoại, tiếng mới của 5.5 | Người dùng | Chưa: mới có máy nghe lại. Trong 96 câu nhanh, máy nghe đúng 81 câu; 15 câu lệch vần, phần lớn vì là tiếng địa phương |
| **Trang cửa hàng** | | | |
| 22 | Chữ hai thứ tiếng (2.1 đến 2.7) | Claude | Đã soạn theo 5.5 |
| 23 | Ảnh bìa, logo, biểu tượng đủ cỡ (mục 6) | Claude | Chờ việc 1 |
| 24 | Tám ảnh chụp, trailer | Claude | phim 72,5 giây tiếng Việt và tiếng Anh ở .tmp/trailer/trailer-55.mp4 và trailer-55-en.mp4, ảnh cửa hàng ở .tmp/store |
| 25 | Dán chữ, tải ảnh, đặt liên hệ hỗ trợ, nộp duyệt | Người dùng | Chưa |
| **Giữ an toàn** | | | |
| 26 | Có bản sao của cả dự án ngoài ổ D: kho git chưa có commit nào | Người dùng cho phép, Claude làm | Chưa |

## 8. Mốc đề nghị

1. **T0 = ngày trả phí**, nên trong tháng 1/2027: 21 ngày chờ và tối đa 30 ngày kiểm tra thuế chạy song song [S21].
2. **Tháng 1:** chốt tên, xong nhóm A, QA bản sẽ nộp, vẽ ảnh bìa.
3. **Nộp trang cửa hàng** trước ngày muốn đăng ít nhất 7 ngày làm việc [S25]; duyệt thường mất 3–5 ngày làm việc [S24].
4. **Tháng 2–3: mở trang sắp ra mắt.** Bắt buộc có ít nhất 2 tuần trước khi phát hành [S25]; mở sớm để gom danh sách ước.
5. **Tháng 3–4: Steam Playtest** bằng khóa cho người quen [S29], để thử lời mời và mạng thật.
6. **25/4** (giờ Mỹ): hạn đăng ký Next Fest tháng 6 [S30]. Đợt tháng 2/2027 đã bị hủy [S32].
7. **10/5** nếu muốn vào đợt xem trước cho báo chí, muộn nhất **24/5:** nộp bản chơi thử để duyệt [S30].
8. **14–21/6: Next Fest**, mở bản chơi thử. Mỗi game chỉ dự một lần, chưa đạt nhóm B thì dời sang tháng 10/2027 [S30].
9. **Sau 8/7** (hết Summer Sale [S31]): truy cập sớm, nếu xong nhóm B và bản chơi thử không lộ lỗi chặn. Next Fest chỉ nhận game phát hành sau 21/6 [S30]. Trong 2 tuần trước ngày phát hành không đổi ngày được nữa [S33].
10. Không hẹn ngày bản đầy đủ: trang truy cập sớm không được hứa cụ thể về tương lai [S27].

## 9. Nguồn và điều chưa xác minh

### Chưa xác minh

- Tình trạng pháp lý của tên. Các trang `store.steampowered.com`, IMDb, uspto.report, allmusic và markinton ở mục 1 không mở được bằng công cụ, thông tin lấy từ kết quả tìm kiếm: hãy mở bằng trình duyệt để xem lại.
- Câu hỏi thật trong khảo sát, tên đúng của các ô tính năng và của 20 thẻ: phải đăng nhập mới thấy. Thẻ nào không có trong danh sách của Steam thì bỏ.
- Giới hạn 300 ký tự của mô tả ngắn (chỉ có nguồn bên thứ ba).
- Mức tuổi ở 3.3 là dự đoán. Tiêu chí của USK chưa đọc.
- Game thuộc nhóm nào theo Nghị định 147 và cần giấy tờ gì. Mới đọc bản tóm tắt, chưa đọc văn bản gốc.
- Exe có gửi gì ra mạng không trên máy sạch và trên bản 5.5. Trên máy phát triển, bản 5.3 chơi một mình không mở cổng mạng nào; mới đọc bảng cổng, chưa bắt gói.
- Máy yếu hơn GTX 1660 SUPER; thời gian nạp trên ổ cứng và SSD; tốc độ, dung lượng và mức máu me của bản sẽ nộp.
- Tay cầm thật, micro thật, thoại giữa hai máy tính khác nhau, chữ tiếng Anh dưới mắt người bản xứ.
- Ranh giới giữa "một phần" và "đầy đủ" trong Controller Support Wizard: tài liệu công khai không ghi, phải đăng nhập mới thấy.
- Biển hiệu và nhãn hàng khi nhìn trong cảnh. Chữ trong script vẽ đã đọc hết (5.1, B6), đồ tải về thì chưa.
- Giọng đọc: chưa có người nghe. Máy nghe lại 96 câu nhanh thì 15 câu lệch vần.
- Kịch bản tải lên, lệnh quay phim và lệnh cắt ảnh viết theo tài liệu và mã, chưa chạy trên bản 5.5.

### Nguồn (tất cả tra ngày 27/12/2026)

- Cửa hàng: [S1] trang cửa hàng · [S2] bản địa hóa · [S3] mô tả · [S4] thẻ · [S5] quy trình duyệt · [S6] khảo sát nội dung · [S7] Đức · [S36] trợ năng
- Hình và video: [S8] ảnh cửa hàng, ảnh chụp · [S9] ảnh thư viện · [S10] biểu tượng · [S11] luật ảnh bìa · [S12] trailer
- Kỹ thuật: [S13] tải lên · [S14] depot · [S15] đám mây · [S16] mạng · [S17] lobby · [S18] Datagram Relay · [S19] DRM · [S20] báo lỗi · [S34] bàn phím ảo · [S35] Steam Deck, Steam Machine
- Tài khoản, tiền: [S21] mở tài khoản · [S22] phí · [S23] hỏi đáp · [S26] VAT theo nước
- Phát hành: [S24] phát hành · [S25] sắp ra mắt · [S27] truy cập sớm · [S28] bản chơi thử · [S29] Playtest · [S30] Next Fest tháng 6 · [S31] lịch sự kiện và đợt giảm giá · [S32] Next Fest tháng 2 bị hủy · [S33] ngày phát hành
- Khác: [U1], [U2], [U3], [U4] Unity · [C1] CC BY 4.0 · [M1] ký mã của Microsoft · [L1], [L2] Nghị định 147 · [L3], [L4] báo chí · [R1] PEGI · [R2] ESRB · [T1], [T2] bên thứ ba

[S1]: https://partner.steamgames.com/doc/store/page
[S2]: https://partner.steamgames.com/doc/store/localization
[S3]: https://partner.steamgames.com/doc/store/page/description
[S4]: https://partner.steamgames.com/doc/store/tags
[S5]: https://partner.steamgames.com/doc/store/review_process
[S6]: https://partner.steamgames.com/doc/gettingstarted/contentsurvey
[S7]: https://partner.steamgames.com/doc/gettingstarted/contentsurvey/germany
[S8]: https://partner.steamgames.com/doc/store/assets/standard
[S9]: https://partner.steamgames.com/doc/store/assets/libraryassets
[S10]: https://partner.steamgames.com/doc/store/assets/community
[S11]: https://partner.steamgames.com/doc/store/assets/rules
[S12]: https://partner.steamgames.com/doc/store/trailer
[S13]: https://partner.steamgames.com/doc/sdk/uploading
[S14]: https://partner.steamgames.com/doc/store/application/depots
[S15]: https://partner.steamgames.com/doc/features/cloud
[S16]: https://partner.steamgames.com/doc/features/multiplayer/networking
[S17]: https://partner.steamgames.com/doc/features/multiplayer/matchmaking
[S18]: https://partner.steamgames.com/doc/features/multiplayer/steamdatagramrelay
[S19]: https://partner.steamgames.com/doc/features/drm
[S20]: https://partner.steamgames.com/doc/features/error_reporting
[S21]: https://partner.steamgames.com/doc/gettingstarted/onboarding
[S22]: https://partner.steamgames.com/doc/gettingstarted/appfee
[S23]: https://partner.steamgames.com/doc/gettingstarted/faq
[S24]: https://partner.steamgames.com/doc/store/releasing
[S25]: https://partner.steamgames.com/doc/store/coming_soon
[S26]: https://partner.steamgames.com/doc/finance/taxfaq
[S27]: https://partner.steamgames.com/doc/store/earlyaccess
[S28]: https://partner.steamgames.com/doc/store/application/demos
[S29]: https://partner.steamgames.com/doc/features/playtest
[S30]: https://partner.steamgames.com/doc/marketing/upcoming_events/nextfest/june_2027
[S31]: https://partner.steamgames.com/doc/marketing/upcoming_events
[S32]: https://partner.steamgames.com/doc/marketing/upcoming_events/nextfest/feb_2027
[S33]: https://partner.steamgames.com/doc/store/release_dates
[S34]: https://partner.steamgames.com/doc/api/ISteamUtils
[S35]: https://partner.steamgames.com/doc/steamhardware/compat
[S36]: https://partner.steamgames.com/doc/accessibility_features
[U1]: https://docs.unity.com/en-us/engine/6000.6/script-reference/unityengine/application/persistentdatapath
[U2]: https://docs.unity.com/en-us/engine/6000.6/manual/get-started/project-configuration/log-files
[U3]: https://docs.unity3d.com/2023.2/Documentation/ScriptReference/Analytics.Analytics-deviceStatsEnabled.html
[U4]: https://unity.com/products/unity-personal
[C1]: https://creativecommons.org/licenses/by/4.0/legalcode.en
[M1]: https://learn.microsoft.com/en-us/azure/artifact-signing/quickstart
[L1]: https://hethongphapluat.com/nghi-dinh-147-2024-nd-cp-quan-ly-cung-cap-su-dung-dich-vu-internet-va-thong-tin-tren-mang/dieu-37
[L2]: https://hethongphapluat.com/nghi-dinh-147-2024-nd-cp-quan-ly-cung-cap-su-dung-dich-vu-internet-va-thong-tin-tren-mang/dieu-38
[L3]: https://www.invenglobal.com/articles/26798/steam-effectively-blocked-in-vietnam-issues-extend-to-downloads-and-updates
[L4]: https://vietnamnet.vn/steam-dong-thue-nhung-van-phai-xin-phep-neu-phat-hanh-game-tai-viet-nam-2587416.html
[R1]: https://pegi.info/what-do-the-labels-mean
[R2]: https://www.esrb.org/ratings-guide/
[T1]: https://www.steampageanalyzer.com/blog/steam-short-description-guide
[T2]: https://gamingonlinux.com/2026/05/valve-make-adjustments-to-steam-tags-and-they-settled-the-vampire-survivor-like-argument-with-bullet-heaven
