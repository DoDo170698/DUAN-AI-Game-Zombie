# Định hướng nghệ thuật và nguồn asset

Ngày kiểm tra nguồn: 2026-12-25. Thay cho hướng low-poly trước đây. Phục vụ màn thử ở `04-game-design.md` mục 10.

**Mức kiểm chứng giấy phép**, dùng trong mọi bảng:
- **[Đ]** đã đọc tại trang nguồn hôm nay (hoặc nhãn giấy phép do API của nguồn trả về).
- **[G]** chỉ đọc gián tiếp qua báo, diễn đàn hoặc trích đoạn tìm kiếm. Phải đọc lại bản gốc trước khi dùng.
- **[C]** chưa kiểm chứng. Chưa được đưa vào dự án.

Đây là ghi chú của người làm art, không phải tư vấn pháp lý.
## 1. Định hướng
### 1.1 Trụ cột
1. **Phố thật, đêm thật.** Hẻm hẹp, nhà ống, cửa cuốn, dây điện rối, cục nóng máy lạnh, ghế nhựa đỏ. Người Việt nhìn là nhận ra ngay, không phải "châu Á chung chung".
2. **Ánh sáng dẫn đường.** Nền tối, từng vũng sáng có chủ đích. Mục tiêu và lối đi nằm trong vùng sáng; ngách sinh zombie nằm ở vùng tối.
3. **Bẩn, ẩm, có người vừa ở đây.** Vệt nước, rỉ sét, rêu chân tường, sạp còn hàng, tivi còn sáng.
4. **Đọc được trước, đẹp sau.** Bóng zombie phải tách khỏi nền ở 25 m khi có sương.

**Tính nguyên bản:** không dùng asset trích từ game khác, không mô phỏng nhân vật, zombie đặc biệt hay giao diện của game có sẵn. Biển hiệu, nhãn hàng, biển số, số điện thoại đều tự đặt.
### 1.2 Bảng màu
| Vai trò | Mã | Dùng cho |
|---|---|---|
| Nền đêm | `#0E1418`, `#1C262B` | Trời, bóng đổ, sương xa |
| Tường vôi cũ | `#B8A67A`, `#7E9A8F`, `#8C8578` | Vàng vôi, xanh ngọc bạc màu, xi măng |
| Đèn cao áp | `#FFA64D` | Đèn đường, nguồn sáng chính của hẻm |
| Huỳnh quang | `#CFE8DC` | Trong nhà, sạp chợ, hơi ngả xanh |
| Neon | `#E0457B`, `#2FB7C4` | Biển hiệu, tối đa 2 màu mỗi khung nhìn |
| Rỉ và máu khô | `#6B3A24`, `#4A1512` | Cửa cuốn, vết máu |
| Dành riêng: tương tác | `#7CFF9B` | Công tắc, vật phẩm, vùng cứu hộ. Không dùng cho trang trí |
| Dành riêng: nguy hiểm | `#FF3B30` | Đồng đội gục, cảnh báo. Biển đỏ và ghế nhựa phải tối hơn màu này |
### 1.3 Ánh sáng và không khí theo vùng
| Vùng | Không khí |
|---|---|
| A sân xuất phát, B hẻm | Một đèn cao áp mỗi 12–15 m, mặt đường ẩm, sương thấp |
| A1–A3 nhà bên | Một đèn huỳnh quang nhấp nháy, bàn thờ sáng đỏ |
| C sân chợ | Nhiều bóng treo dưới bạt, bóng cột dài, điểm nhấn neon |
| D nhà xuyên | Tối nhất màn. Dựa vào đèn pin và ánh sáng lọt cửa |
| F bến xe | Đèn pha lạnh, sương dày hơn, trời nhìn rõ. Đọc như "đích đến" |

Trời đêm nên hơi sáng hơn thực tế để không thành mảng đen. Ngân sách đèn đổ bóng động do ghế graphics chốt sau khi đo.
### 1.4 Mức chi tiết mục tiêu
Số khởi điểm, phải đo lại trên GTX 1660 SUPER với 150 zombie ở 60 fps.

| Loại | Tam giác LOD0 | Texture | Ghi chú |
|---|---|---|---|
| Súng góc nhìn thứ nhất | 15–30k | 2K | Thứ người chơi nhìn nhiều nhất; ưu tiên chất lượng ở đây |
| Tay góc nhìn thứ nhất | 8–12k | 2K | |
| Nhân vật sống sót | 8–20k | 2K thân + 2K đầu | |
| Zombie | 8–16k; LOD1 4k; LOD2 1,5k; LOD3 dưới 500 | 2K gần, 1K khi đông | Chung 2–3 bộ xương để gộp vẽ |
| Đồ vật | 0,5–5k | 1K–2K | |
| Mô-đun nhà | 0,2–2k mỗi mảnh | Vật liệu lát 2K, 512 px/m | Chi tiết nhờ decal, không nhờ texture riêng |

- Không có Blender, nên giảm lưới phải làm trong Unity (LOD tự sinh khi import, ghế engineer xác nhận). Hạn chế chọn model trên 60k.
- "Chất lượng cao nhất có thể" ở dự án này đến từ **ánh sáng, vật liệu, decal và hậu kỳ**. Asset miễn phí không đồng đều; ánh sáng tối và chung một tông màu sẽ che bớt chênh lệch.
## 2. Nguồn asset theo hạng mục
### 2.1 Quy tắc chung của từng nền tảng
| Nguồn | Giấy phép | Thương mại | Ghi công | Cấm phát lại tệp gốc | Tài khoản |
|---|---|---|---|---|---|
| [Poly Haven](https://polyhaven.com/license) | CC0 [Đ] | Có | Không | Không cấm | Không |
| [ambientCG](https://docs.ambientcg.com/license/) | CC0 [Đ] | Có | Không | Không cấm | Không |
| [Sketchfab](https://sketchfab.com) | Từng model; nhãn đọc qua API [Đ] | CC BY: [có](https://creativecommons.org/licenses/by/4.0/) | **Bắt buộc**, kèm link và nêu thay đổi | Không cấm nếu ghi công | **Có** (tải trả về 401 khi không đăng nhập) |
| [Fab, Standard License](https://www.fab.com/eula) | [Đ] | Có, mọi engine | Không | **Cấm** | **Có** (Epic) |
| [Unity Asset Store](https://unity.com/legal/as-terms) | EULA chuẩn [Đ] | Có, khi nhúng trong game | Không | **Cấm**; cấm dùng để huấn luyện AI | **Có** (Unity) |
| [Mixamo](https://community.adobe.com/questions-696/mixamo-faq-licensing-royalties-ownership-eula-and-tos-589400) | Bài FAQ của Adobe trên diễn đàn [Đ]; trang helpx chặn đọc tự động | Có | Không | **Cấm** phát tệp nhân vật/hoạt ảnh gốc | **Có** (Adobe) |
| [Microsoft Rocketbox](https://github.com/microsoft/Microsoft-Rocketbox) | MIT [Đ] | Có | Giữ thông báo bản quyền | Không cấm | Không |
| [100STYLE](https://www.ianxmason.com/100style/) | CC BY 4.0 [Đ] | Có | **Bắt buộc** | Không cấm | Không |
| [Sonniss GDC](https://sonniss.com/gdc-bundle-license/) | Riêng [Đ] | Có | Không | **Cấm** phát lại dưới dạng âm thanh rời; cấm huấn luyện AI | Không |
| [Freesound](https://freesound.org/help/faq/) | Từng âm: CC0, BY, BY-NC [Đ] | Tùy âm; **tránh BY-NC** | Tùy âm | Tùy âm | **Có** |
| [OpenGameArt](https://opengameart.org) | Từng mục; đã lọc CC0 [Đ] | Có | Không với CC0 | Không cấm | Không |
| [Google Fonts](https://github.com/google/fonts) | OFL, đọc từ `METADATA.pb` [Đ] | Có | Kèm tệp `OFL.txt` | Không bán font riêng lẻ | Không |

**Ba bẫy giấy phép cần nhớ**
1. **Kho git công khai = phát lại tệp gốc.** Asset từ Fab, Asset Store, Mixamo, Sonniss chỉ được để trong kho riêng tư.
2. **CC BY cấm thêm biện pháp kỹ thuật hạn chế quyền của người nhận.** Trước khi bật DRM của Steam cho bản có asset CC BY, cần hỏi người có chuyên môn.
3. **Người đăng Sketchfab có thể không có quyền với model.** Kết quả tìm "zombie" lẫn nhiều model trích từ game khác nhưng gắn nhãn CC BY. Chỉ lấy model có dấu vết tự làm và ghi lại bằng chứng vào sổ.
### 2.2 Zombie có xương
Cột chất lượng là đánh giá từ ảnh xem trước, chưa mở tệp. ID Sketchfab ghép vào `https://sketchfab.com/3d-models/<id>`.

| Model | ID / nơi lấy | Tam giác | Hoạt ảnh | Dung lượng | Đánh giá |
|---|---|---|---|---|---|
| Zombie (Rigged & Animated), aidenstudios | `131688807ad444609ed9b2ed572dc4aa` | 19,5k | 3 (đứng, đi, đánh) | 43 MB | **Chọn chính.** Có blendshape đổi mặt và thân, hợp tạo biến thể |
| Zombie Hazmat, LxNazarov | `49b3b4307f6a4d2386fdb02354158d04` | 15,5k | 4, gốc Mixamo | 24 MB | **Chọn.** Dáng khác hẳn, đọc tốt từ xa |
| Zombie Walk Test, oscar_creativo | `165fd9342c364216bfdd8c2f1102223c` | 32,9k | 1 | 7 MB | Tốt; người mặc quần, cần giảm lưới |
| Zombie, pxltiger | `73ef58af341e46afba1da53366ed79cf`; có cả trên [Asset Store](https://assetstore.unity.com/packages/3d/characters/humanoids/zombie-30232) | 4,8k | 10 | 8 MB | Trung bình. Nhẹ, hợp zombie tầm xa |
| Zzzombie, LxNazarov | `11288a13467a4993bba16a3805c17d8e` | 16k | 0 | 53 MB | Đẹp nhưng API báo không có hoạt ảnh; có thể cần gắn xương |
| Rocketbox biến đổi | Mục 2.3 | 7,8k | Dùng chung | 80–110 MB | Thường dân nhiễm bệnh: đổi màu da, thêm máu bằng vật liệu |

- Tất cả zombie Sketchfab ở trên là **CC BY**. Thiếu trầm trọng: **zombie mặc đồ thường dân Việt Nam**. Xem mục 4.
- **Loại:** các kết quả trích từ game có sẵn (ví dụ model mang tên game ngay trong tiêu đề).
- Chợ [CGTrader](https://www.cgtrader.com) và [TurboSquid](https://www.turbosquid.com): kết quả tìm thấy gần như đều trả phí, khoảng 5–175 USD [G]. Đây là phương án mua dự phòng.
### 2.3 Nhân vật sống sót và tay góc nhìn thứ nhất
| Nguồn | Giấy phép | Nội dung | Đánh giá |
|---|---|---|---|
| Microsoft Rocketbox | MIT [Đ] | Hơn 110 người, FBX có xương và bản biểu cảm mặt. Đã đo `Male_Adult_05`: 7.836 tam giác, 80 xương, texture TGA 2K | **Nguồn tự động tốt nhất.** Đồng bộ, đủ nghề nghiệp. Yếu: chất lượng game đời cũ, đa số nét Âu Mỹ, quy trình specular nên phải chuyển vật liệu |
| [MakeHuman / MPFB](https://static.makehumancommunity.org/about/license.html) | Asset lõi CC0 [Đ]; quy định nhân vật xuất ra [C] | Tạo người theo chủng tộc, tuổi | Có thể tạo nét Việt. MPFB cần Blender; quần áo phải tự lo |
| [Mixamo](https://www.mixamo.com) | Mục 2.1 | Nhân vật và gắn xương tự động | Dùng gắn xương; nhân vật có sẵn quen mặt, tránh dùng làm nhân vật chính |
| FP arms, bumstrum | CC BY [Đ], `06ee1407117d4e5ab343becb4ee44bb6` | 9,9k, 4K, có xương, 82 MB | **Chọn.** Găng hở ngón, tay áo tối; hợp tả thực |
| First Person arms, bumstrum | CC BY [Đ], `e3c42c05b22944e5839deb8e003f0987` | 7k, 17 MB | Bản nhẹ thay thế |
| M4 – FPS Weapon Animations Pack, barcodegames | CC BY [Đ], `662fc74dda2646cfb48fc610705768ef` | Tay + súng, 14,8k; rút, bắn, nạp, nạp khi hết, cất; 14 MB | **Chọn để có hoạt ảnh tay sớm.** API báo 0 texture, phải tự làm vật liệu |

**Không chọn** các bộ tay của 1Matzh và ccransh: tác giả ghi đã ghép model của nhiều người khác, nên phải truy từng nguồn.
### 2.4 Hoạt ảnh
| Nguồn | Giấy phép | Có gì | Thiếu gì |
|---|---|---|---|
| 100STYLE, bản FBX của [orangeduck](https://github.com/orangeduck/100style-retarget) | Chuyển động CC BY [Đ] | Kiểu Zombie, LimpLeft, DragLeftLeg, Rushed: đi, chạy, đứng, ngang | Không có đánh, trúng đạn, chết, ngón tay |
| Rocketbox | MIT [Đ] | 471 tệp FBX: đi, chạy, đi bị thương, đi say, ngồi | Không thấy tên tệp nào về bắn, đánh, chết |
| Mixamo | Mục 2.1 | Người bắn, nạp, gục, chết; zombie đánh, chết [G] | Cần đăng nhập, tải tay từng clip |
| [Quaternius Universal Animation Library](https://quaternius.itch.io/universal-animation-library) | CC0 [Đ] | Bản miễn phí 45 clip, khoảng 15 MB; bộ đầy đủ có súng và chết | Trang không liệt kê clip nào nằm trong bản miễn phí; phong cách game, không phải mocap |
| [Rokoko](https://www.rokoko.com/mocap/free-mocap-assets) | Cho thương mại [G] | Đi, chạy, đời thường | Không tìm thấy bộ zombie miễn phí |
| CMU mocap | Bản gốc [G], máy chủ không phản hồi hôm nay | Kho lớn | **Bản FBX ở 4TU là CC BY-NC [G]: không dùng** |
| Bandai Namco dataset | CC BY-NC [G] | – | **Không dùng** |

**Bẫy của 100STYLE bản FBX:** mỗi tệp kèm lưới nhân vật "Geno", chỉ cho **nghiên cứu phi thương mại**. Tôi đã mở `Zombie_ID.fbx` và xác nhận có lưới bên trong. `tools/fetch-assets.py` đã bỏ lưới này trước khi ghi xuống đĩa (tệp `*_nomesh.fbx`); không tải lại bản gốc bằng cách khác.
### 2.5 Súng
| Súng | Lựa chọn | Giấy phép | Tam giác | Dung lượng |
|---|---|---|---|---|
| Súng lục | Poly Haven `service_pistol` | CC0 [Đ] | 27,5k | 12 MB, tự động |
| Súng trường | AKM, armoredwave `fe8b79ae8a8142fb9ba706912c6b9df8` | CC BY [Đ] | 19,6k | 20 MB |
| Shotgun | Shotgun in 3 types, Black_vizual `d95413fcdc9844aa9a09c413dfa4b293` | CC BY [Đ] | 18,9k, có xương, có hoạt ảnh nạp | 159 MB |
| Shotgun dự phòng | haoliu95 `eea11de7e9d24b6683962b8388c319eb` | CC BY [Đ] | 17,5k, 4K | 129 MB |

- `service_pistol` là súng lục cổ, băng đạn trông ngắn trong khi thiết kế là 15 viên. Dùng cho lát đầu, thay sau.
- Trong game đặt tên súng hư cấu, xóa logo và chữ khắc của hãng.
- Bộ hoạt ảnh súng trường khớp M4, không khớp AKM. Chọn một trong hai: dùng luôn M4, hoặc chỉnh lại tay trái cho AKM.
- Asset Store: [Weapons Pack – Free](https://assetstore.unity.com/packages/3d/props/weapons/weapons-pack-free-259025), 7 MB, hỗ trợ URP [Đ] nhưng gắn thẻ low-poly nên không hợp.
### 2.6 Phố Việt Nam
**Phát hiện giá trị nhất:** tác giả Sketchfab [`ngdkh`](https://sketchfab.com/ngdkh) đăng nhiều đồ Việt Nam tự làm, đều **CC BY [Đ]**, nhẹ, cùng phong cách.

| Món | ID | Tam giác | MB | Dùng ở |
|---|---|---|---|---|
| ModularKit Vietnam (tường vàng/trắng, cửa, vỉa hè, nắp cống, mái tôn) | `40c57d9e7d944ee5a0524f0677349c04` | 24k cả bộ | 25 | A, B, D |
| Vietnamese House in 2000s (nội thất) | `582936c8eac641a885343e91766e71b1` | 8,5k | 11 | A1–A3 |
| Vietnamese Meat Market stall | `0cd04f3c727347d9899b52b9b88be871` | 3,7k | 4 | C |
| Vietnamese Vegetable Market | `a3c935d758624c8f866bc27776f86712` | 6,7k | 2 | C |
| BanhMi Cart | `f45b8dfd3a874779ac18323399a10258` | 7,1k | 3 | B2, C |
| Air conditioner pack (kèm cửa sổ cũ) | `3b930497c77f47269847e75b9ee85b20` | 1,5k | 3 | Mặt tiền |
| Laundry Clothesline | `6f13cc3c463f43888fb5db634cc603aa` | 8,7k | 5 | B |
| Vietnam Electric Pole | `838358343f2a4a7e82cff10326207902` | 1,8k | 46 | B, F |
| Vietnamese altar | `5d65b1d0919c4394808727f461773c11` | 1,9k | 4 | A1–A3 |
| Trash Bins / Fences / Outdoor umbrella | `41adbcf80c4e4bcebc99e29b9c4a2f6f` / `8e4d9e0ad9224158a79a3ef0a76b3b31` / `258d0f6f96274a06b806e6f0ca399a8c` | 7k / 2k / 0,8k | 4 / 5 / 3 | C, E, F |

Nguồn khác:
- **Ghế nhựa đỏ**, trangiahung159: `f07bfecbffa648c3b61227760901942b`, 1,5k, 1 MB, CC BY [Đ]. Cùng tác giả có [Saigon Sidewalk](https://saigonsidewalk.itch.io/) với nón lá miễn phí, giấy phép [C].
- **Cửa cuốn**: Poly Haven `rollershutter_door` và 3 cửa sổ cuốn, khoảng 1,1k mỗi món, CC0. Rất hợp cho Cổng 1 và 2.
- **Dây điện**: Poly Haven `modular_electricity_poles` (200k cả bộ, cột gỗ kiểu Tây nên chỉ lấy sứ và dây), `modular_electric_cables` (42k).
- **Xe máy**: Old Scooter `5e9b5072b2224ba982366490ad5f31d9`, 1,8k, 17 MB, CC BY, dáng xe Ý cổ. Honda Super Cub `9ce554228fc746c89f6d02b995f43c41` đúng chất Việt nhưng 334k tam giác và là kiểu dáng của hãng: phải giảm lưới, xóa logo.
- **Xe buýt**: Abandoned Old Bus `7acca98c959a4740b5aa8a42647dfc58`, 111k, 129 MB, CC BY. Dáng Mỹ; phải giảm lưới.
- **Chỉ để tham khảo**: Vietnam's Old Town `c1251dd5edfb4f73ab6ac98ca3e3a188`, 2,2 triệu tam giác, có cờ và khẩu hiệu.
- **Polygon World – Vietnam**: miễn phí nhưng phong cách khối đơn giản, không hợp.
### 2.7 Đồ vật, vật liệu, bầu trời, hiệu ứng
| Hạng mục | Nguồn | Đánh giá |
|---|---|---|
| Đồ vật | Poly Haven: 522 model CC0, FBX/glTF kèm texture 1K–8K | **Xuất sắc**, quét thật. Nhiều món 10–40k nên cần LOD |
| Vật liệu PBR | Poly Haven: 878 bộ; ambientCG: có thêm decal vệt chảy (43) và vạch đường (72) | **Xuất sắc** |
| Quét thật | [Quixel Megascans trên Fab](https://www.fab.com): báo chí đưa tin miễn phí trở lại từ 11/2026 ([80.lv](https://80.lv/articles/entire-quixel-megascans-library-now-available-for-free/), [Digital Production](https://digitalproduction.com/2026/11/13/quixel-megascans-free-again)) [G] | **Đỉnh nhất về mặt đất, tường, mảnh vỡ.** Thư viện từng đổi qua lại giữa miễn phí và trả phí: thêm sớm và lưu bằng chứng giấy phép |
| Bầu trời HDRI | Poly Haven: 1.006 ảnh CC0 | **Xuất sắc.** HDRI phố đêm dùng cho phản chiếu, không làm nền nhìn thấy vì lộ kiến trúc châu Âu |
| Lửa, khói | [Unity VFX flipbooks](https://unity.com/blog/engine-platform/free-vfx-image-sequences-flipbooks) CC0 [Đ] | Tốt, mô phỏng thật |
| Hiệu ứng mẫu | [Unity Particle Pack](https://assetstore.unity.com/packages/vfx/particles/particle-pack-127325), 160 MB, URP Unity 6 [Đ] | Tốt, cần tài khoản |
| Máu, lửa nòng | OpenGameArt CC0 | **Yếu**, mang tính 2D. Nên tự sinh bằng script |
| Textures.com, ShareTextures, cgbookcase, 3dtextures.me, Kenney | [C] | Trang còn sống, chưa đọc được giấy phép. Không cần tới ở đợt đầu |
| freepbr.com | [Đ] | **Không dùng**: bản miễn phí cấm thương mại |
### 2.8 Âm thanh
| Nguồn | Nội dung | Đánh giá |
|---|---|---|
| [The Free Firearm Sound Library](https://opengameart.org/content/the-free-firearm-sound-library), CC0 [Đ] | 194 MB, có bản thu súng trường | **Nguồn súng chính, tự động tải được** |
| Sonniss GDC [2026](https://gdc.sonniss.com/) (7,47 GB, 5 phần) và [2015–2024](https://sonniss.com/gameaudiogdc/) (9–48 GB mỗi năm) | Môi trường, va chạm, quái vật | **Chất lượng chuyên nghiệp nhất.** Máy chủ trả 403 cho lệnh tự động: tải bằng trình duyệt |
| OpenGameArt CC0 [Đ] | Tiếng rên, gầm, mưa, kim loại, bước chân | Trung bình, đủ cho lát đầu |
| Freesound | Đường phố Việt Nam: chợ, xe máy, ve, chó sủa | Đúng địa phương nhất; lọc CC0 hoặc BY |
| [Pixabay](https://pixabay.com/service/license-summary/) | Cho dùng, không cần ghi công, cấm phát lại đứng riêng [Đ] | Dự phòng |
| Zapsplat | [C], trang chặn đọc tự động | Bỏ qua |
### 2.9 Font đủ dấu tiếng Việt
Tất cả là OFL và có bộ ký tự `vietnamese` khai báo trong `METADATA.pb` [Đ].

| Vai trò | Font |
|---|---|
| Giao diện, phụ đề | **Be Vietnam Pro** |
| Số đạn, HUD | **Barlow Condensed** hoặc Roboto Condensed |
| Tiêu đề, biển hiệu | Anton, Oswald, Bungee, Saira Condensed |

Phải kiểm hiển thị thật với chuỗi: `ẮẰẲẴẶ ẾỀỂỄỆ ỐỒỔỖỘ ỨỪỬỮỰ ỲỴỶỸ Đđ`.
### 2.10 Ghi chú nhập vào Unity/URP
- **Poly Haven texture:** lấy `nor_gl`, vì Unity dùng chiều OpenGL. Tệp `arm` chứa AO/Rough/Metal ở R/G/B, còn URP Lit cần Metallic ở R và Smoothness ở A: phải viết script đóng gói lại, đảo rough thành smooth.
- **Poly Haven FBX:** normal và rough là EXR; đặt đúng kiểu Normal map và tắt sRGB cho rough.
- **Rocketbox:** xương 3ds Max Biped (`Bip01`), đặt Humanoid. Dùng URP Lit chế độ Specular hoặc đổi sang metallic. Chuyển TGA sang PNG trước khi đưa vào `Assets/` để nhẹ kho.
- **Sketchfab:** chọn tải **glTF/GLB**, vì tệp gốc có thể là `.blend` và máy không có Blender. Cần thêm gói `com.unity.cloud.gltfast`; ghế engineer quyết định.
## 3. Tạo bằng AI
### 3.1 Chạy tại máy (GTX 1660 SUPER, 6 GB)
| Công cụ | VRAM theo tác giả | Giấy phép | Kết luận |
|---|---|---|---|
| [TripoSR](https://github.com/VAST-AI-Research/TripoSR) | Khoảng 6 GB | MIT [Đ] | Chạy sát trần; chất lượng thấp, chỉ hợp khối tham khảo |
| [Stable Fast 3D](https://github.com/Stability-AI/stable-fast-3d) | Khoảng 6 GB; Windows còn thử nghiệm | Miễn phí nếu doanh thu dưới 1 triệu USD/năm, phải đăng ký khi dùng thương mại [Đ] | **Đáng thử nhất tại máy** cho đồ vật nhỏ |
| [Hunyuan3D 2](https://github.com/Tencent-Hunyuan/Hunyuan3D-2) | 6 GB cho hình khối, 16 GB nếu cả texture | [Cấm dùng và phân phối sản phẩm tạo ra tại EU, Anh, Hàn Quốc](https://huggingface.co/tencent/Hunyuan3D-2mini/raw/main/LICENSE) [Đ] | **Không dùng.** Game bán toàn cầu trên Steam sẽ vi phạm |
| [TRELLIS.2](https://github.com/microsoft/TRELLIS.2) | Tối thiểu 24 GB, chỉ thử trên Linux | MIT [Đ] | Không chạy được trên máy này |

VRAM 6 GB còn phải chia cho Windows, nên hai công cụ "khoảng 6 GB" có thể hết bộ nhớ. Tôi chưa chạy thử. Nếu cài, môi trường Python và cache model phải nằm trong `.tools/` và `.cache/`.
### 3.2 Dịch vụ trực tuyến, gói miễn phí
| Dịch vụ | Hạn mức | Điều khoản sản phẩm ở gói miễn phí | Kết luận |
|---|---|---|---|
| [Meshy](https://docs.meshy.ai/en/webapp/pricing) | 100 credit/tháng; một lần ảnh-sang-3D đầy đủ tốn 20, tức khoảng 5 model | CC BY 4.0, cho thương mại, phải ghi công [Đ]. [Terms](https://www.meshy.ai/terms-of-use) ghi **Meshy sở hữu** sản phẩm, còn trang giá ghi người dùng sở hữu. Đăng lên Community thì thành CC0 | **Dùng được**, có ghi công |
| Tripo | Không xác minh | Các trang của chính hãng nói khác nhau; trang trợ giúp yêu cầu gói trả phí mới có quyền thương mại [G] | **Không dùng gói miễn phí** |
| Rodin / Hyper3D | [C] | [C] | Chưa dùng |

Cả ba cần tài khoản của người dùng. API key, nếu có, do người dùng tự tạo và không đưa vào git.
### 3.3 Dùng AI cho việc gì
- **Hợp:** đồ vật tĩnh nhỏ và vừa mà kho miễn phí thiếu (xe ba gác, bếp than, tủ thuốc lá, thùng xốp), tượng trang trí, ý tưởng hình ảnh.
- **Kém:** nhân vật gần camera, bàn tay, súng, vật cứng nhiều chi tiết, mô-đun ghép khít, chữ tiếng Việt. Lưới thường rối và ánh sáng bị nướng vào texture.
- Ảnh đầu vào phải là ảnh tự chụp hoặc CC0. Không đưa ảnh game, phim hay sản phẩm có thương hiệu.
- **Steam:** nội dung AI mà người chơi nhìn thấy phải khai trong Content Survey và hiện trên trang cửa hàng [G]. Vì vậy sổ giấy phép có cột "AI".
## 4. Khoảng trống
| Thiếu ở mức tả thực, miễn phí | Phương án |
|---|---|
| **Zombie thường dân Việt Nam** (áo thun, đồ bộ, áo xe ôm, đồng phục) | Lát đầu: Rocketbox đổi vật liệu cộng 2 zombie Sketchfab. Về sau: mua 1 gói zombie mô-đun hoặc thuê họa sĩ |
| **6 nhân vật sống sót nét Việt, chất lượng cao** | Lát đầu: Rocketbox. Về sau: MakeHuman cộng quần áo, hoặc thuê làm. Đây là khoản đáng chi nhất |
| **Bộ tay + 3 súng + hoạt ảnh đồng bộ** | Không tìm thấy bộ miễn phí đủ cả ba. Ghép từ nhiều nguồn; nếu nhìn vụng, mua một bộ (ví dụ đã thấy [FPS Weapons Set URP/HDRP](https://assetstore.unity.com/packages/3d/props/weapons/fps-weapons-set-urp-hdrp-187205), khoảng 15 USD [G], chưa kiểm có tay hay không) |
| **Hoạt ảnh zombie đánh, trúng đạn, chết** không cần đăng nhập | Mixamo (người dùng tải); chết có thể dùng ragdoll |
| **Nhà ống tả thực hoàn chỉnh** | Tự ghép mô-đun: hộp + vật liệu Poly Haven + cửa cuốn + decal + bộ của `ngdkh`. Hợp với sinh ngẫu nhiên |
| **Xe ba gác, xe khách Việt, xe số nhẹ lưới** | AI cho đồ tĩnh; xe buýt cũ thay tạm |
| **Máu và lửa nòng tả thực** | Sinh texture bằng script Python tất định trong `tools/` |
| **Biển hiệu tiếng Việt** | Sinh bằng script với font OFL, tên cửa hàng hư cấu |
| **Âm thanh phố Việt Nam** | Freesound, hoặc tự thu bằng điện thoại |
## 5. Danh sách tải đợt đầu
Thư mục đích `.tmp/asset-staging/<nguồn>/`; chỉ chép vào `Assets/` sau khi ghi sổ giấy phép. Nhóm (a) khoảng **2,21 GB**, nhóm (b) khoảng **0,65 GB**, tổng khoảng **2,86 GB**, dưới trần 3 GB.
### 5a. Tự động, không cần tài khoản — khoảng 2.206 MB
**Đã tải ngày 2026-12-25** bằng `python -I tools/fetch-assets.py`; danh sách chính thức là `asset-manifest.json`. Nhóm (b): xem `USER-DOWNLOADS.md`.

| Mục | Số lượng | MB | Đã kiểm |
|---|---|---|---|
| Poly Haven model, FBX 2K | 40 | 682,8 | HEAD 200 và khớp dung lượng, toàn bộ |
| Poly Haven vật liệu, JPG 2K (Diffuse, nor_gl, arm) | 19 | 152,0 | Như trên |
| Poly Haven HDRI | 6 | 91,4 | Như trên |
| ambientCG, 2K-JPG | 16 | 160,9 | HEAD 200 từng tệp |
| Rocketbox, 8 người | 8 | 777,9 | Dung lượng từng tệp qua HEAD |
| Rocketbox hoạt ảnh | 11 | 24,0 | Như trên |
| 100STYLE, chỉ 12 tệp FBX | 12 | 54,6 | Đọc mục lục zip và tải thử 1 tệp |
| Unity VFX flipbooks và máu OGA | 10 | 46,9 | HEAD 200 |
| Âm thanh OpenGameArt | 15 | 213,7 | HEAD 200 |
| Font | 7 | 1,2 | HEAD 200 |

**Poly Haven.** Gọi `GET https://api.polyhaven.com/files/<id>` với `User-Agent` riêng. Không cần khóa, được dùng thương mại.
- Model: đọc `fbx["2k"].fbx.url` và mọi mục trong `include`; giữ nguyên đường dẫn tương đối. Mỗi mục có `size` và `md5` để kiểm.
```
rollershutter_door rollershutter_window_01 rollershutter_window_02 rollershutter_window_03 exterior_aircon_unit modular_electricity_poles modular_electric_cables mounted_fluorescent_lights plastic_monobloc_chair_01 plastic_crate_01 plastic_crate_02 plastic_crate_03 trashbag cardboard_box_01 propane_tank small_lpg_tank power_box_01 utility_box_01 utility_box_02 concrete_road_barrier concrete_road_barrier_02 modular_chainlink_fence steel_frame_shelves_01 worn_metal_rack hand_truck portable_generator vintage_radio_transceiver medical_box ammo_box service_pistol covered_car wicker_basket_01 old_tyre wooden_crate_01 water_manhole_cover modular_pipes_plastic_01 security_light painted_wooden_table caged_hanging_light barrel_03
```
- Vật liệu: đọc `Diffuse`, `nor_gl`, `arm` rồi `["2k"].jpg.url`.
```
asphalt_02 worn_asphalt concrete_floor_worn_001 damaged_concrete_floor concrete_wall_008 worn_plaster_wall blue_plaster_weathered peeling_painted_wall worn_mossy_plasterwall rough_plaster_brick painted_metal_shutter rusted_shutter worn_shutter corrugated_iron_02 rusty_corrugated_iron patterned_concrete_pavers floor_tiles_06 square_tiled_wall concrete_moss
```
- HDRI: đọc `hdri[<cỡ>].hdr.url`. Cỡ 4K: `cobblestone_street_night`, `qwantani_night_puresky`, `kloppenheim_02_puresky`. Cỡ 2K: `shanghai_bund`, `rooftop_night`, `street_lamp`.
- Tường vàng vôi: nhuộm màu `worn_plaster_wall`; không dùng `yellow_plaster_02` vì trông như vách đất.

**ambientCG.** `https://ambientcg.com/get?file=<ID>_2K-JPG.zip`
```
Leaking012A Leaking013A Leaking014A Leaking016A Leaking017A Leaking018A RoadLines007 GraffitiSet001 CorrugatedSteel005 CorrugatedSteel009 Metal024 Tiles074 Tiles107 SurfaceImperfections003 PaintedMetal006 Plastic010
```

**Rocketbox.** Gốc `https://raw.githubusercontent.com/microsoft/Microsoft-Rocketbox/master/`. Lấy danh sách tệp không dính giới hạn API:
```
git clone --filter=blob:none --no-checkout --depth 1 https://github.com/microsoft/Microsoft-Rocketbox.git
git -C Microsoft-Rocketbox ls-tree -r --name-only HEAD
```
- Người, trong `Assets/Avatars/Adults/`: `Male_Adult_01`, `Male_Adult_05`, `Female_Adult_01`, `Female_Adult_05`. Trong `Assets/Avatars/Professions/`: `Medical_Male_01`, `Medical_Female_01`, `Construction_Male_01`, `Security_Male_01`. Bỏ tệp `.meta`.
- Hoạt ảnh trong `Assets/Animations/`: các tệp FBX khớp `m_walk_drunk`, `m_walk_bruised`, `m_run_injured`, `f_run_injured`, `f_walk_injured`, `f_walk_drunk`, `m_idle_drunk`, `m_run_neutral.`, `m_walk_neutral.`, `m_run_fast_01`.
- Tải kèm `LICENSE.md` của kho.

**100STYLE.** `https://theorangeduck.com/media/uploads/Geno/100style-retarget/fbx.zip` nặng **3,5 GB, không tải cả tệp**. Máy chủ hỗ trợ `Range`, nên dùng Python `zipfile` trên luồng đọc theo khoảng để lấy riêng: `fbx/Zombie_{BR,BW,FR,FW,ID,SR,SW,TR1}.fbx`, `fbx/Rushed_FW.fbx`, `fbx/LimpLeft_FW.fbx`, `fbx/LimpLeft_ID.fbx`, `fbx/DragLeftLeg_FW.fbx`. **Bỏ lưới Geno** như mục 2.4.

**Unity VFX.** `https://unity3d.com/files/labs/downloads/vfx/assets01/<Tên>/<Tên>-flipbooks.zip` với `WispySmoke01`, `WispySmoke03`, `Explosion02`, `Flame02`, `CandleSmoke01`, `Cloud01`, `DiscSmoke01`, `FireBall01`; riêng ngọn lửa nhỏ là `SmallFlame01-temperature/SmallFlame01-flipbooks.zip`.

**OpenGameArt.** Gốc `https://opengameart.org/sites/default/files/`
```
Prepared%20SFX%20Library.7z (194 MB, súng)   sounds.zip (5,5; súng)      shotgunsounds.zip
assaultriflereload1_0.wav                    undead-moans.zip            hungry-ghoul_0.ogg
monster_-_starninjas.zip                     slightscreams.7z            sfx_loops.zip
independent_nu_ljudbank-wet_squish_slurp_impacts.7z                       metal_steps_48k24b.7z
Rain%20OGG.zip   rain-gutter-loop_0.mp3      Fantozzi-footsteps.7z       100-CC0-wood-metal-SFX.zip
bloodsplat.zip (hình máu, tính ở nhóm hiệu ứng)
```
Tất cả các mục trên có nhãn CC0 tại trang gốc.

**Font.** Gốc `https://raw.githubusercontent.com/google/fonts/main/ofl/`: `bevietnampro/BeVietnamPro-Regular.ttf`, `bevietnampro/BeVietnamPro-Bold.ttf`, `barlowcondensed/BarlowCondensed-SemiBold.ttf`, `anton/Anton-Regular.ttf`, `oswald/Oswald%5Bwght%5D.ttf`, `bungee/Bungee-Regular.ttf`, `robotocondensed/RobotoCondensed%5Bwght%5D.ttf`. Mỗi thư mục tải thêm `OFL.txt` (đều trả 200).
### 5b. Người dùng tự đăng nhập — khoảng 655 MB
Dung lượng Sketchfab là của gói gốc theo API; gói glTF thường nhẹ hơn.

**Bước 1: Sketchfab, khoảng 620 MB.**
1. Đăng nhập hoặc tạo tài khoản miễn phí tại `https://sketchfab.com`.
2. Mở `https://sketchfab.com/3d-models/<id>` cho từng ID dưới đây, bấm **Download 3D Model**.
3. Chọn **glTF** (hoặc GLB), texture 2K nếu được hỏi.
4. Lưu vào `D:\DuAn\DUAN-AI\Game-Zombie\.tmp\asset-staging\sketchfab\`, giữ tên có tên tác giả.

| Ưu tiên | Món | MB |
|---|---|---|
| 1 | Toàn bộ bảng `ngdkh` ở mục 2.6 (12 món) và ghế nhựa đỏ | 116 |
| 1 | FP arms `06ee…`, M4 pack `662f…` | 96 |
| 1 | Zombie aidenstudios `1316…`, Hazmat `49b3…`, oscar_creativo `165f…`, pxltiger `73ef…` | 82 |
| 2 | AKM `fe8b…`, shotgun Black_vizual `d954…` | 179 |
| 3 | Old Scooter `5e9b…`, Abandoned Old Bus `7acc…` | 146 |

**Bước 2: Mixamo, khoảng 20 MB (ước tính).**
1. Đăng nhập Adobe ID tại `https://www.mixamo.com`.
2. Tìm và chọn khoảng 15 clip: zombie attack, zombie death, zombie hit reaction, zombie run; rifle idle, rifle walk, rifle run, firing rifle, reloading, pistol idle, downed/crawl, falling, getting up.
3. Tải **FBX for Unity**, **Without Skin**, 30 fps; bật **In Place** với clip đi và chạy.
4. Lưu vào `.tmp\asset-staging\mixamo\`.

**Bước 3: Quaternius, khoảng 15 MB.** Mở trang itch.io ở mục 2.4, bấm **Download Now**, nhập 0. Trang không nói có cần tài khoản hay không.

**Để đợt sau, vượt trần 3 GB:** Sonniss GDC 2026 (phần `1of5` tại `https://gdc.sonniss.com/`, trung bình 1,5 GB mỗi phần), Unity Particle Pack (160 MB), Megascans. Với **Megascans**, nên đăng nhập Fab sớm và bấm thêm vào thư viện các món nhựa đường, bê tông vỡ, gạch vụn, rác, tường ẩm; việc này chưa cần tải về.
### 5c. Thứ tự dựng lát hình ảnh đầu tiên
Làm hẻm B1 (dài 30 m) trước: vật liệu tường và đường, cửa cuốn, cục nóng, dây điện, đèn cao áp, sương; rồi một zombie và một khẩu súng. Duyệt hình ở độ phân giải chơi thật, rồi mới nhân ra sân chợ.
## 6. Mẫu sổ giấy phép `THIRD_PARTY_ASSETS.md`
Đặt ở gốc dự án. **Không có dòng trong sổ thì không được vào `Assets/`.** Sổ có đúng hai bảng: asset bên thứ ba (mỗi asset một dòng) và "Tự làm". Máy đọc theo **tên cột** (`03-architecture.md` mục 6), nên mười cột đầu phải đúng từng chữ. Kiểm bằng `python -I tools/check-ledger.py`.

| Cột máy đọc | Ghi gì |
|---|---|
| `ID` | `TPA-001`, không dùng lại, không dùng dải |
| `Tên` | Chữ thường như trang nguồn, không chèn link |
| `Tác giả` | Đúng như trang nguồn |
| `Giấy phép` | Kèm phiên bản, ví dụ `CC BY 4.0` |
| `Bắt buộc ghi công` | Có / Không. MIT và OFL là Có |
| `Cấm phát lại tệp gốc` | Có / Không. Có thì tệp chỉ nằm trong `Restricted/` |
| `Dòng ghi công` | Nguyên văn hiện ở màn Credits. Chỉ được trống khi không bắt buộc |
| `Tệp trong dự án` | Đường dẫn trong `Assets/`, cách nhau bằng `;`, nhận mẫu `**`. Trống khi chưa dùng |
| `AI` | "Không", hoặc công cụ, gói dùng, ngày tạo. Không được trống |
| `Trạng thái` | Chờ duyệt / Được dùng / Chỉ thử nghiệm / Đã gỡ |

Cột cho người đọc: `Nguồn`, `Loại`, `Thay đổi`, `Rủi ro, việc cần kiểm`, `Bằng chứng` (thư mục trong `docs/licenses/`), `Trang nguồn`, `URL giấy phép`, `Thư mục bản gốc`, `Tệp / MB`, `SHA-256`. Bảng "Tự làm": `Đường dẫn`, `Script hoặc người tạo`, `Ngày`, `AI`.

Ví dụ mười cột máy đọc:

| ID | Tên | Tác giả | Giấy phép | Bắt buộc ghi công | Cấm phát lại tệp gốc | Dòng ghi công | Tệp trong dự án | AI | Trạng thái |
|---|---|---|---|---|---|---|---|---|---|
| TPA-900 | ModularKit Vietnam | Khoa Nguyen (ngdkh) | CC BY 4.0 | Có | Không | "ModularKit Vietnam" by Khoa Nguyen (ngdkh), CC BY 4.0, modified | Assets/GameZombie/Art/Environment/Modular/** | Không | Được dùng |

## 7. Bộ asset cho G2 và G4
Chọn ngày 2026-12-25. Gốc giải nén: `.tmp/asset-staging/extracted/` (viết tắt `E/`), 169 tệp, 773 MB. Kết quả soát từng món nằm ở cột `Rủi ro, việc cần kiểm` của sổ; vị trí ghi theo % từ góc trên trái texture. Trạng thái và điều kiện từng món xem ở sổ.

### 7a. G2: zombie mẫu
Mỗi nhân vật có một mesh, 80 xương, 3 vật liệu (body, head, opacity), texture 2048². FBX ở `E/rocketbox/<Tên>/Export/<Tên>.fbx`, texture ở `E/rocketbox/<Tên>/Textures/<mã>_{body,head}_{color,normal,specular}.tga` và `<mã>_opacity_color.tga`.

| ID | Tên | Mã | Tam giác | Cao (cm) | Trang phục | Việc riêng |
|---|---|---|---|---|---|---|
| TPA-082 | Male_Adult_01 | m002 | 7.440 | 182,4 | Áo polo kẻ, quần soóc, giày vải | **Mẫu chính của G2**, hợp phố Việt nhất, không có gì phải xóa |
| TPA-083 | Male_Adult_05 | m009 | 7.836 | 181,2 | Gi lê, quần nâu, râu bạc | Nhuộm râu tóc sẫm |
| TPA-084 | Female_Adult_01 | f001 | 8.732 | 174,3 | Áo hồng, quần jean | Nhuộm tóc vàng thành đen (head và opacity); xóa chỉ chữ V trên túi |
| TPA-085 | Female_Adult_05 | f005 | 8.288 | 173,6 | Áo khoác hồng, quần jean, tóc đen | Xóa mác túi quần và dấu ép trong giày |

Việc chung, để đạt yêu cầu ở `07-rendering-plan.md` mục 8:
- Gộp 3 vật liệu thành một atlas 2K, một submesh. Phần tóc dùng alpha clip.
- Bỏ xương mặt và ngón tay để còn tối đa 40 xương, tối đa 4 trọng số mỗi đỉnh; đưa chiều cao về 1,8 m.
- Lưới 7–9 nghìn tam giác, thấp hơn mức khoảng 14 nghìn của zombie chính thức: đủ để thử đường ống, chưa đủ để đo hiệu năng cuối.
- Rocketbox dùng specular, không dùng metallic: đặt metallic 0, dựng smoothness từ specular. TGA đổi sang PNG.
- Da tái, bẩn, máu và mắt đục phải che được nét mặt gốc. Cả bốn mặt không mang nét Việt; Medical_Female_01 (TPA-087) gần hơn nhưng mặc đồng phục y tế, để dành cho G3.

Clip 100STYLE (TPA-091): `E/100style/retarget-clips/*_nomesh.fbx`, 12 clip, 75 xương, đã bỏ mesh. Năm clip thử cho G2: `Zombie_ID`, `Zombie_FW`, `Zombie_FR`, `Rushed_FW`, `DragLeftLeg_FW`. Bộ này không có đánh, trúng đạn, chết: xem mục 7e.

### 7b. G4: hẻm B3 và góc nam sân chợ C
Vật liệu, mỗi thư mục `E/<nguồn>/<Tên>/`:

| ID | Tên | Dùng cho |
|---|---|---|
| TPA-046 | worn_plaster_wall | Tường hẻm chính |
| TPA-048 | peeling_painted_wall | Tường sơn bong; đổi màu đỏ sang vàng vôi hoặc xanh nhạt |
| TPA-049 | worn_mossy_plasterwall | Chân tường ẩm, tường sau |
| TPA-050 | rough_plaster_brick | Mảng lộ gạch, dùng ít |
| TPA-043 | concrete_floor_worn_001 | Nền sân chợ, bậc thềm |
| TPA-041 | asphalt_02 | Mặt hẻm; độ ướt và vũng nước làm trong shader |
| TPA-054, TPA-055 | corrugated_iron_02, rusty_corrugated_iron | Mái và vách tôn |
| TPA-078 | Tiles107 | Gạch men trắng ở quầy và chân tường; nhuộm bẩn |
| TPA-080 | PaintedMetal006 | Cổng và cửa sắt sơn xanh |
| TPA-066, TPA-069 | Leaking012A, Leaking016A | Decal vệt nước; không có opacity, phải dựng mặt nạ từ Color hoặc Roughness |

Đồ vật, FBX ở `E/polyhaven/<Tên>/<Tên>_2k.fbx`, texture ở `textures/` cạnh đó:

| ID | Tên | Tam giác trong FBX | Xử lý |
|---|---|---|---|
| TPA-001 | rollershutter_door | 1.104 (2 mesh) | Chỉ giữ mesh trơn. Rộng 1,08 m: ghép hoặc kéo cho cửa tiệm |
| TPA-005 | exterior_aircon_unit | 18.986 (2 bản) | Giữ bản trơn 9.493, xóa tem, giảm lưới còn khoảng 3.000, texture 1K |
| TPA-006 | modular_electricity_poles | 200.610 (103 mesh) | Chỉ lấy vài phụ kiện sứ và xà, giảm lưới, xóa tem. Thân trụ dùng TPA-136 |
| TPA-007 | modular_electric_cables | 42.078 (49 mesh) | Lấy hộp nối và vài đoạn dây; dây võng dài tự dựng |
| TPA-008 | mounted_fluorescent_lights | 17.820 (7 mesh) | Lấy một mẫu, giữ emission |
| TPA-009 | plastic_monobloc_chair_01 | 3.356 | Nhuộm màu, thêm LOD |
| TPA-011 | plastic_crate_02 | 5.840 | Giảm lưới, alpha clip |
| TPA-012 | plastic_crate_03 | 21.740 | Giảm còn khoảng 3.000 |
| TPA-013 | trashbag | 4.482 | Thay texture màu bằng đen nhám đồng màu |
| TPA-014 | cardboard_box_01 | 16.952 | Giảm còn khoảng 500, xóa chữ |
| TPA-015 | propane_tank | 5.238 | Xóa logo và chữ, giảm lưới |
| TPA-038 | painted_wooden_table | 600 | Dự phòng; sạp chính là TPA-125 |

HDRI: **TPA-062 kloppenheim_02_puresky**, `E/polyhaven/kloppenheim_02_puresky/`, 4K. Trời đêm mù sương, không có nhà hay chữ nên phản chiếu trên nền ướt không lộ cảnh lạ. Chỉ dùng cho ánh sáng nền và phản chiếu xa; hạ sáng, xoay trăng khuất sau nhà, che sao bằng mây và sương. Phản chiếu gần lấy từ probe.

Việc chung:
- Đóng gói `_BC`, `_N`, `_MOS`. Tệp `arm` của Poly Haven là AO, rough, metal; phải đổi thứ tự kênh và đảo rough thành smoothness.
- Đồ nhỏ hạ texture xuống 1K hoặc gộp atlas 2K; món từ 500 tam giác trở lên cần LOD.
- Chỗ có chữ hay logo phải xóa trên **cả** texture màu lẫn normal. Normal và rough dạng EXR (nén DWAA) chưa mở được ngoài Unity: phải xem trước khi chép vào `Assets/`.

### 7c. Loại sau khi soát
| ID | Món | Lý do |
|---|---|---|
| TPA-010 | plastic_crate_01 | Nhãn "GALLER" |
| TPA-016 | small_lpg_tank | Chữ "Greg's Gas", số "1799" |
| TPA-017 | power_box_01 | Nhãn "PowerHaven", nhiều tem chữ |
| TPA-060 | cobblestone_street_night | Biển số xe, biển tên đường |
| TPA-063 | shanghai_bund | Người thật, tòa nhà nhận ra được |

Ngoài ra không giải nén bản graffiti của TPA-001 và bản rỉ của TPA-005 (logo "MONST Electric").

### 7d. Bổ sung từ đợt Sketchfab và Quaternius
Đã tải đủ 23 món Sketchfab (TPA-123 đến TPA-145, CC BY 4.0, bắt buộc ghi công) và Quaternius (TPA-146, CC0). Giải nén ở `E/sketchfab/<thư mục>/` và `E/quaternius/universal-animation-library/`. Sketchfab là glTF: cần đổi sang FBX bằng Blender trước khi vào Unity.

**Cảnh báo quyền texture.** Hai gói của Khoa Nguyen còn watermark ảnh stock (iStock ở TPA-124; Shutterstock và 123RF ở TPA-137). Giấy phép CC BY của người đăng không cho ta quyền với ảnh của bên khác. Quy tắc: với đồ của tác giả này **chỉ dùng lưới, thay texture bằng CC0 hoặc tự làm**, trừ TPA-142 và TPA-143 đã xem là sạch. Xóa watermark không giải quyết được vấn đề quyền.

| ID | Món | Dùng cho G4 |
|---|---|---|
| TPA-124 | ModularKit Vietnam (24.166 tam giác, 71 mesh, 21 vật liệu) | Lưới mặt tiền; gán vật liệu mục 7b: tường TPA-046/048, tôn TPA-054, sắt TPA-080, nền TPA-041/043 |
| TPA-125 | Sạp thịt (3.689) | Lưới; thay cho bàn tạm TPA-038. Mặt sạp dùng TPA-078; bỏ miếng thịt cho tới khi có texture riêng |
| TPA-138 | Ghế đẩu nhựa đỏ (1.500) | Dùng được cả texture; làm tối màu đỏ để không trùng màu báo nguy hiểm |
| TPA-136 | Trụ điện Việt Nam (1.824) | Lưới; thay cột gỗ TPA-006, vật liệu bê tông TPA-043, biển báo vẽ lại |
| TPA-142, TPA-143 | Hàng rào tôn, dù (2.008; 758) | Tùy chọn, dùng được cả texture |

Loại hẳn: TPA-134 (cục nóng, logo hãng), TPA-137 (dây phơi, ảnh stock), TPA-140 (bàn thờ, mặt người), TPA-144 (xe máy, dáng và biển số nhận ra được). Chi tiết ở sổ.

Zombie cho G2 và G3 (đều chưa thấy chữ hay logo trên texture màu):

| ID | Gói | Tam giác | Xương | Vật liệu | Clip kèm |
|---|---|---|---|---|---|
| TPA-123 | zombie-aidenstudios | 19.508 | 34 | 5 | Attack1.001, Idle, Walk1 |
| TPA-130 | zombie-hazmat | 15.521 | 53 | 2 | 4 clip, không dùng khi chưa rõ nguồn |
| TPA-131 | zombie-oscar-creativo | 32.880 | 66 | 1 | 1 clip, không dùng khi chưa rõ nguồn |
| TPA-132 | zombie-pxltiger | 4.824 | 56 | 1 | 10 clip, **nguồn clip zombie chính** |

TPA-130 và TPA-131 có xương tên `mixamorig`. Clip của chúng có thể là hàng Mixamo, nên chưa dùng clip.

### 7e. Hoạt ảnh thay Mixamo
Đã xem khung que của các clip in đậm; chưa thử trong Unity. Mọi clip dưới đây khác bộ xương với thân Rocketbox nên phải retarget (Unity Humanoid hoặc Blender), trừ clip Rocketbox cùng họ xương.

| Nhu cầu | Nguồn | Mức đáp ứng |
|---|---|---|
| Zombie đánh 1 | **pxltiger `Attack`** (1,00 s, hai tay quật) | Đủ |
| Zombie đánh 2 | **aidenstudios `Attack1.001`** (2,16 s) | Đủ; chậm, cần tăng tốc hoặc cắt |
| Zombie trúng đạn | **Quaternius `Hit_Chest`** (0,33 s), **`Hit_Head`** (0,43 s) | Đủ, biên độ nhỏ, tư thế người thường: chồng cộng dồn lên clip đi |
| Zombie chết ngã sau | **pxltiger `FallingBack`** (1,40 s) | Đủ |
| Zombie chết ngã trước | **pxltiger `FallingForward`** (1,17 s) | Đủ |
| Zombie chạy | **pxltiger `Run_InPlace`** (1,53 s); 100STYLE `Zombie_FR` | Đủ |
| Đồng đội cầm súng trường: đứng, bắn, nạp | Quaternius **`Pistol_Idle_Loop`**, **`Pistol_Shoot`**, **`Pistol_Reload`** | **Tạm**: tư thế súng lục, phải kéo tay trái bằng IK; nạp không khớp băng đạn súng trường |
| Đồng đội chạy với súng trường | Chân: Quaternius `Jog_Fwd_Loop`, **`Sprint_Loop`** hoặc Rocketbox `m_run_neutral`; thân trên: như dòng trên | **Tạm**: ghép hai lớp |
| Súng lục đứng, bắn, nạp | Ba clip `Pistol_*` của Quaternius | Đủ |
| Gục | **Quaternius `Death01`** (2,40 s, ngã ngửa), giữ khung cuối | Đủ cho ngã; không có động tác nằm chờ cứu |
| Đứng dậy | Không có. Tạm: chạy ngược `Death01` | **Thiếu** |
| Người cứu quỳ xuống | **Quaternius `Fixing_Kneeling`** (5,20 s) | Đủ |

Góc nhìn thứ nhất: TPA-126 có `Draw`, `Fire`, `Reload`, `Reload_Empty`, `Holster` cho tay và súng trường; không dùng cho thân đồng đội nhìn từ ngoài.

**Vẫn chưa có nguồn đúng nghĩa nếu không có Mixamo:** súng trường đứng, chạy, bắn, nạp ở góc nhìn thứ ba; đứng dậy sau khi gục. Zombie không còn bị chặn.

43 clip Quaternius (một tệp FBX, bản `_RM` có root motion): A_TPose, Crouch_Fwd_Loop, Crouch_Idle_Loop, Dance_Loop, Death01, Driving_Loop, Fixing_Kneeling, Hit_Chest, Hit_Head, Idle_Loop, Idle_Talking_Loop, Idle_Torch_Loop, Interact, Jog_Fwd_Loop, Jump_Land, Jump_Loop, Jump_Start, PickUp_Table, Pistol_Aim_Down, Pistol_Aim_Neutral, Pistol_Aim_Up, Pistol_Idle_Loop, Pistol_Reload, Pistol_Shoot, Punch_Cross, Punch_Jab, Push_Loop, Roll, Sitting_Enter, Sitting_Exit, Sitting_Idle_Loop, Sitting_Talking_Loop, Spell_Simple_Enter, Spell_Simple_Exit, Spell_Simple_Idle_Loop, Spell_Simple_Shoot, Sprint_Loop, Swim_Fwd_Loop, Swim_Idle_Loop, Sword_Attack, Sword_Idle, Walk_Formal_Loop, Walk_Loop.
