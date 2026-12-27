# Những món bạn cần tự tải

## Tình trạng ngày 2026-12-25
- **Đã có đủ:** 23 món Sketchfab (số 1, 6–14, 17–29) và Quaternius (số 30). Không cần tải lại.
- **Chưa có: Mixamo** (số 2–5, 15, 16). Cần bạn đăng nhập tài khoản Adobe.

| Món Mixamo | Còn cần không | Đang thay bằng |
|---|---|---|
| 2 Zombie Attack, 4 Zombie Death, 5 Zombie Run | Không bắt buộc | Clip trong gói zombie số 14 và số 1 |
| 3 Zombie Reaction Hit | Không bắt buộc | Quaternius `Hit_Chest`, `Hit_Head` |
| **15 Rifle Idle, Rifle Run, Firing Rifle, Reloading** | **Cần**, để đồng đội cầm súng trường trông đúng | Tạm dùng clip súng lục của Quaternius |
| **16 Getting Up** | **Cần** | Chưa có; tạm chạy ngược clip ngã |
| 16 Pistol Idle, Death | Không bắt buộc | Quaternius `Pistol_Idle_Loop`, `Death01` |

Chỉ cần tải **5 clip**: Rifle Idle, Rifle Run, Firing Rifle, Reloading, Getting Up. Bảng đầy đủ ở `06-art-direction.md` mục 7e. Phần dưới giữ lại để tra cứu.

Các trang này bắt đăng nhập nên không tải tự động được. Làm từ trên xuống; **làm xong nhóm 1 là đủ để bắt đầu lát hình ảnh đầu tiên** (một con zombie thật và một góc hẻm + chợ).

Link, tác giả, giấy phép và dung lượng Sketchfab lấy từ API của Sketchfab ngày 2026-12-25.

## Cách làm
**Sketchfab** (tài khoản miễn phí)
1. Đăng nhập tại [sketchfab.com/login](https://sketchfab.com/login), rồi mở link trong bảng.
2. Bấm **Download 3D Model**. Kiểm trang vẫn ghi giấy phép **CC Attribution**; nếu khác thì bỏ qua món đó và báo lại.
3. Chọn định dạng **glTF** (tệp `.zip`). Nếu có hỏi cỡ texture thì chọn 2K.
4. Để nguyên tệp `.zip`, **không giải nén, không đổi tên**, đặt vào thư mục ghi ở bảng (tạo mới nếu chưa có).

**Mixamo** (tài khoản Adobe miễn phí)
1. Đăng nhập tại [mixamo.com](https://www.mixamo.com), mở link tìm kiếm trong bảng, chọn clip hợp nhất. Tên clip trên trang có thể khác đôi chút; tôi chưa kiểm được vì cần đăng nhập.
2. Clip đi hoặc chạy: bật ô **In Place**.
3. Bấm **Download**, chọn **FBX for Unity (.fbx)**, **Without Skin**, **30 fps**, không giảm keyframe.

Mọi thư mục lưu nằm trong `D:\DuAn\DUAN-AI\Game-Zombie\.tmp\asset-staging\downloads\`. Tải xong thì báo lại để ghi mã băm vào kê khai và ghi sổ giấy phép.

## Nhóm 1 — Thiếu là lát hình ảnh đầu tiên bị chặn
Khoảng 55 MB Sketchfab và 6 clip Mixamo.

| # | Món (bấm để mở) | Tác giả | Giấy phép | MB | Định dạng | Lưu vào | Nếu thiếu |
|---|---|---|---|---|---|---|---|
| 1 | [Zombie (Rigged & Animated)](https://sketchfab.com/3d-models/zombie-rigged-animated-131688807ad444609ed9b2ed572dc4aa) | Aiden Studios | CC BY | 38,5 | glTF | `sketchfab\zombie-aidenstudios\` | Không có zombie nào; chỉ thử kỹ thuật được bằng người thường Rocketbox |
| 2 | [Zombie Attack](https://www.mixamo.com/#/?page=1&query=zombie+attack) — lấy **2 clip** khác nhau | Mixamo | Điều khoản Adobe | ~1 mỗi clip | FBX for Unity | `mixamo\zombie-attack\` | Zombie không có đòn đánh |
| 3 | [Zombie Reaction Hit](https://www.mixamo.com/#/?page=1&query=zombie+reaction+hit) — **1 clip** | Mixamo | Điều khoản Adobe | ~1 | FBX for Unity | `mixamo\zombie-hit\` | Bắn trúng không có phản ứng |
| 4 | [Zombie Death](https://www.mixamo.com/#/?page=1&query=zombie+death) — **2 clip**: ngã trước, ngã sau | Mixamo | Điều khoản Adobe | ~1 mỗi clip | FBX for Unity | `mixamo\zombie-death\` | Không có động tác chết |
| 5 | [Zombie Run](https://www.mixamo.com/#/?page=1&query=zombie+run) — **1 clip**, In Place | Mixamo | Điều khoản Adobe | ~1 | FBX for Unity | `mixamo\zombie-run\` | Dùng tạm 100STYLE đã tải |
| 6 | [ModularKit Vietnam](https://sketchfab.com/3d-models/modularkit-vietnam-40c57d9e7d944ee5a0524f0677349c04) | Khoa Nguyen (ngdkh) | CC BY | 14,2 | glTF | `sketchfab\modularkit-vietnam\` | Hẻm chỉ có tường phẳng, không ra chất Việt Nam |
| 7 | [Vietnamese Meat Market stall](https://sketchfab.com/3d-models/vietnamese-meat-market-stall-0cd04f3c727347d9899b52b9b88be871) | Khoa Nguyen (ngdkh) | CC BY | 1,7 | glTF | `sketchfab\meat-market-stall\` | Góc chợ không có sạp |

## Nhóm 2 — Nên có: chặn các lát sau, không chặn lát đầu
Khoảng 145 MB chưa tính shotgun. Tay và súng cần cho lát súng (G6); hai zombie cần cho lát bầy hoàn chỉnh (G3).

| # | Món (bấm để mở) | Tác giả | Giấy phép | MB | Định dạng | Lưu vào | Dùng để |
|---|---|---|---|---|---|---|---|
| 8 | [M4 – FPS Weapon Animations Pack (v.1)](https://sketchfab.com/3d-models/m4-fps-weapon-animations-pack-v1-662fc74dda2646cfb48fc610705768ef) | BarcodeGames | CC BY | 10,5 | glTF | `sketchfab\m4-fps-animations\` | Tay và súng trường có sẵn hoạt ảnh |
| 9 | [FP arms](https://sketchfab.com/3d-models/fp-arms-06ee1407117d4e5ab343becb4ee44bb6) | DJMaesen (bumstrum) | CC BY | 74,3 | glTF, 2K nếu có | `sketchfab\fp-arms\` | Tay góc nhìn thứ nhất |
| 10 | [AKM](https://sketchfab.com/3d-models/akm-fe8b79ae8a8142fb9ba706912c6b9df8) | Armored Wave | CC BY | 22,5 | glTF | `sketchfab\akm\` | Súng trường |
| 11 | [Shotgun Remington Model 31 in 3 types](https://sketchfab.com/3d-models/shotgun-remington-model-31-in-3-types-rigged-d95413fcdc9844aa9a09c413dfa4b293) | Black vizual | CC BY | ~97 | glTF | `sketchfab\shotgun-model31\` | Shotgun, có hoạt ảnh nạp |
| 12 | [Zombie Hazmat](https://sketchfab.com/3d-models/zombie-hazmat-49b3b4307f6a4d2386fdb02354158d04) | LxNazarov | CC BY | 22,7 | glTF | `sketchfab\zombie-hazmat\` | Dáng zombie thứ hai |
| 13 | [Zombie Walk Test](https://sketchfab.com/3d-models/zombie-walk-test-165fd9342c364216bfdd8c2f1102223c) | OSCAR CREATIVO | CC BY | 5,3 | glTF | `sketchfab\zombie-oscar-creativo\` | Dáng zombie thứ ba |
| 14 | [Zombie](https://sketchfab.com/3d-models/zombie-73ef58af341e46afba1da53366ed79cf) | pxltiger | CC BY | 4,4 | glTF | `sketchfab\zombie-pxltiger\` | Zombie nhẹ, có 10 hoạt ảnh |
| 15 | [Rifle Idle](https://www.mixamo.com/#/?page=1&query=rifle+idle), [Rifle Run](https://www.mixamo.com/#/?page=1&query=rifle+run), [Firing Rifle](https://www.mixamo.com/#/?page=1&query=firing+rifle), [Reloading](https://www.mixamo.com/#/?page=1&query=reloading) | Mixamo | Điều khoản Adobe | ~1 mỗi clip | FBX for Unity | `mixamo\survivor-rifle\` | Đồng đội cầm súng |
| 16 | [Pistol Idle](https://www.mixamo.com/#/?page=1&query=pistol+idle), [Death](https://www.mixamo.com/#/?page=1&query=falling+back+death), [Getting Up](https://www.mixamo.com/#/?page=1&query=getting+up) | Mixamo | Điều khoản Adobe | ~1 mỗi clip | FBX for Unity | `mixamo\survivor-downed\` | Đồng đội gục và được cứu |

## Nhóm 3 — Chỉ thêm cho đẹp
Khoảng 104 MB. Thiếu món nào thì cảnh bớt chi tiết món đó, không hỏng gì.

| # | Món (bấm để mở) | Tác giả | Giấy phép | MB | Định dạng | Lưu vào |
|---|---|---|---|---|---|---|
| 17 | [Vietnamese Vegetable Market](https://sketchfab.com/3d-models/vietnamese-vegetable-market-a3c935d758624c8f866bc27776f86712) | Khoa Nguyen (ngdkh) | CC BY | 1,8 | glTF | `sketchfab\vegetable-market\` |
| 18 | [Air conditioner pack](https://sketchfab.com/3d-models/air-conditioner-pack-3b930497c77f47269847e75b9ee85b20) | Khoa Nguyen (ngdkh) | CC BY | 2,4 | glTF | `sketchfab\air-conditioner-pack\` |
| 19 | [BanhMi Cart](https://sketchfab.com/3d-models/banhmi-cart-f45b8dfd3a874779ac18323399a10258) | Khoa Nguyen (ngdkh) | CC BY | 1,0 | glTF | `sketchfab\banhmi-cart\` |
| 20 | [Vietnam Electric Pole](https://sketchfab.com/3d-models/vietnam-electric-pole-838358343f2a4a7e82cff10326207902) | Khoa Nguyen (ngdkh) | CC BY | 17,4 | glTF, 2K nếu có | `sketchfab\vietnam-electric-pole\` |
| 21 | [Laundry Clothesline](https://sketchfab.com/3d-models/laundry-clothesline-6f13cc3c463f43888fb5db634cc603aa) | Khoa Nguyen (ngdkh) | CC BY | 3,1 | glTF | `sketchfab\laundry-clothesline\` |
| 22 | [Vietnamese Red Plastic Stool](https://sketchfab.com/3d-models/vietnamese-red-plastic-stool-game-ready-pbr-f07bfecbffa648c3b61227760901942b) | Saigon Sidewalk | CC BY | 0,4 | glTF | `sketchfab\red-plastic-stool\` |
| 23 | [Vietnamese House in 2000s](https://sketchfab.com/3d-models/vietnamese-house-in-2000s-582936c8eac641a885343e91766e71b1) | Khoa Nguyen (ngdkh) | CC BY | 5,2 | glTF | `sketchfab\vietnamese-house-2000s\` |
| 24 | [Vietnamese altar](https://sketchfab.com/3d-models/vietnamese-altar-5d65b1d0919c4394808727f461773c11) | Khoa Nguyen (ngdkh) | CC BY | 2,2 | glTF | `sketchfab\vietnamese-altar\` |
| 25 | [Trash Bins](https://sketchfab.com/3d-models/trash-bins-41adbcf80c4e4bcebc99e29b9c4a2f6f) | Khoa Nguyen (ngdkh) | CC BY | 2,4 | glTF | `sketchfab\trash-bins\` |
| 26 | [Fences](https://sketchfab.com/3d-models/fences-8e4d9e0ad9224158a79a3ef0a76b3b31) | Khoa Nguyen (ngdkh) | CC BY | 1,7 | glTF | `sketchfab\fences\` |
| 27 | [Outdoor umbrella](https://sketchfab.com/3d-models/outdoor-umbrella-258d0f6f96274a06b806e6f0ca399a8c) | Khoa Nguyen (ngdkh) | CC BY | 1,0 | glTF | `sketchfab\outdoor-umbrella\` |
| 28 | [Old Scooter](https://sketchfab.com/3d-models/old-scooter-5e9b5072b2224ba982366490ad5f31d9) | Nadia Ribitis | CC BY | 13,5 | glTF | `sketchfab\old-scooter\` |
| 29 | [Abandoned Old Bus](https://sketchfab.com/3d-models/abandoned-old-bus-7acca98c959a4740b5aa8a42647dfc58) | dylanheyes | CC BY | 37,2 | glTF | `sketchfab\abandoned-old-bus\` |
| 30 | [Universal Animation Library, bản Standard](https://quaternius.itch.io/universal-animation-library) — bấm **Download Now**, nhập 0 | Quaternius | CC0 | ~15 | FBX | `quaternius\universal-animation-library\` |

## Lưu ý giấy phép
- **CC BY**: được bán game, nhưng phải ghi tên tác giả trong màn Credits. Việc này làm sau, từ sổ giấy phép.
- **Mixamo**: được dùng trong game, nhưng **không được đưa tệp gốc lên nơi công khai**. Clip Mixamo chỉ nằm trong `Assets/GameZombie/Restricted/` và kho git phải để riêng tư.
- Dung lượng món 11 là số đọc ở lần kiểm trước; lần kiểm sau API không trả về. Dung lượng Mixamo là ước tính.
