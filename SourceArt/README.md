# Đồ họa gốc phải đăng nhập mới tải được

Những gói này không có địa chỉ tải thẳng nên giữ trong git (Git LFS). Chỉ cần khi làm lại mô hình hay ảnh từ đầu; dựng và chơi game không cần, vì bản đã xử lý nằm trong `Assets/GameZombie/Art`.

Lệnh clone thường không tải thư mục này. Lấy về rồi để công cụ chép vào đúng chỗ và tải nốt các gói công khai:

```
git lfs pull --include "SourceArt/**" --exclude ""
python -I tools/fetch-assets.py
```

Từ TPA-308 trở đi là bản gốc đã thu gọn để kho nhẹ: giữ nguyên lưới của phần có dùng, bỏ phần không dùng và chuyển động, ảnh tối đa 2048 điểm (`tools/blender/hq_originals.py`). Dựng lại từ bản này ra đúng món như từ gói gốc.

| Mã | Tên | Tác giả | Giấy phép | Trang gốc |
|---|---|---|---|---|
| TPA-123 | Zombie (Rigged & Animated) | Aiden Studios | CC BY 4.0 | https://sketchfab.com/3d-models/zombie-rigged-animated-131688807ad444609ed9b2ed572dc4aa |
| TPA-124 | ModularKit Vietnam | Khoa Nguyen | CC BY 4.0 | https://sketchfab.com/3d-models/modularkit-vietnam-40c57d9e7d944ee5a0524f0677349c04 |
| TPA-125 | Vietnamese Meat Market stall | Khoa Nguyen | CC BY 4.0 | https://sketchfab.com/3d-models/vietnamese-meat-market-stall-0cd04f3c727347d9899b52b9b88be871 |
| TPA-126 | M4 - FPS Weapon Animations Pack (v.1) | BarcodeGames | CC BY 4.0 | https://sketchfab.com/3d-models/m4-fps-weapon-animations-pack-v1-662fc74dda2646cfb48fc610705768ef |
| TPA-127 | FP arms | DJMaesen | CC BY 4.0 | https://sketchfab.com/3d-models/fp-arms-06ee1407117d4e5ab343becb4ee44bb6 |
| TPA-128 | AKM | Armored Wave | CC BY 4.0 | https://sketchfab.com/3d-models/akm-fe8b79ae8a8142fb9ba706912c6b9df8 |
| TPA-129 | Shotgun Remington Model 31 in 3 types (Rigged) | Black vizual | CC BY 4.0 | https://sketchfab.com/3d-models/shotgun-remington-model-31-in-3-types-rigged-d95413fcdc9844aa9a09c413dfa4b293 |
| TPA-130 | Zombie Hazmat | LxNazarov | CC BY 4.0 | https://sketchfab.com/3d-models/zombie-hazmat-49b3b4307f6a4d2386fdb02354158d04 |
| TPA-131 | Zombie Walk Test | OSCAR CREATIVO | CC BY 4.0 | https://sketchfab.com/3d-models/zombie-walk-test-165fd9342c364216bfdd8c2f1102223c |
| TPA-132 | Zombie | pxltiger | CC BY 4.0 | https://sketchfab.com/3d-models/zombie-73ef58af341e46afba1da53366ed79cf |
| TPA-133 | Vietnamese Vegetable Market | Khoa Nguyen | CC BY 4.0 | https://sketchfab.com/3d-models/vietnamese-vegetable-market-a3c935d758624c8f866bc27776f86712 |
| TPA-134 | Air conditioner pack | Khoa Nguyen | CC BY 4.0 | https://sketchfab.com/3d-models/air-conditioner-pack-3b930497c77f47269847e75b9ee85b20 |
| TPA-135 | BanhMi Cart | Khoa Nguyen | CC BY 4.0 | https://sketchfab.com/3d-models/banhmi-cart-f45b8dfd3a874779ac18323399a10258 |
| TPA-136 | Vietnam Electric Pole | Khoa Nguyen | CC BY 4.0 | https://sketchfab.com/3d-models/vietnam-electric-pole-838358343f2a4a7e82cff10326207902 |
| TPA-137 | Laundry Clothesline | Khoa Nguyen | CC BY 4.0 | https://sketchfab.com/3d-models/laundry-clothesline-6f13cc3c463f43888fb5db634cc603aa |
| TPA-138 | Vietnamese Red Plastic Stool — Game-ready PBR | Saigon Sidewalk | CC BY 4.0 | https://sketchfab.com/3d-models/vietnamese-red-plastic-stool-game-ready-pbr-f07bfecbffa648c3b61227760901942b |
| TPA-139 | Vietnamese House in 2000s | Khoa Nguyen | CC BY 4.0 | https://sketchfab.com/3d-models/vietnamese-house-in-2000s-582936c8eac641a885343e91766e71b1 |
| TPA-140 | Vietnamese altar | Khoa Nguyen | CC BY 4.0 | https://sketchfab.com/3d-models/vietnamese-altar-5d65b1d0919c4394808727f461773c11 |
| TPA-141 | Trash Bins | Khoa Nguyen | CC BY 4.0 | https://sketchfab.com/3d-models/trash-bins-41adbcf80c4e4bcebc99e29b9c4a2f6f |
| TPA-142 | Fences | Khoa Nguyen | CC BY 4.0 | https://sketchfab.com/3d-models/fences-8e4d9e0ad9224158a79a3ef0a76b3b31 |
| TPA-143 | Outdoor umbrella | Khoa Nguyen | CC BY 4.0 | https://sketchfab.com/3d-models/outdoor-umbrella-258d0f6f96274a06b806e6f0ca399a8c |
| TPA-144 | Old Scooter | Nadia Ribitis | CC BY 4.0 | https://sketchfab.com/3d-models/old-scooter-5e9b5072b2224ba982366490ad5f31d9 |
| TPA-145 | Abandoned Old Bus | dylanheyes | CC BY 4.0 | https://sketchfab.com/3d-models/abandoned-old-bus-7acca98c959a4740b5aa8a42647dfc58 |
| TPA-146 | Universal Animation Library [Standard] | Quaternius | CC0 1.0 | https://quaternius.itch.io/universal-animation-library |
| TPA-308 | Abandoned Old Bus | dylanheyes | CC BY 4.0 | https://sketchfab.com/3d-models/abandoned-old-bus-7acca98c959a4740b5aa8a42647dfc58 |
| TPA-309 | Aquarium | lennartburgold | CC BY 4.0 | https://sketchfab.com/3d-models/aquarium-e954de85f1f64c7eb5657c8f644fc066 |
| TPA-310 | bamboo | evolveduk | CC BY 4.0 | https://sketchfab.com/3d-models/bamboo-a02bf0e3ffe44617ad49daf3cd94fe59 |
| TPA-311 | Banana Plant | evolveduk | CC BY 4.0 | https://sketchfab.com/3d-models/banana-plant-85695b82c7ba4b3497a663616cc3bf25 |
| TPA-312 | Bicycle Collection Free | Nicholas-3D | CC BY 4.0 | https://sketchfab.com/3d-models/bicycle-collection-free-980b7f6ddcfb434cbd347d919ddbef06 |
| TPA-313 | Electrical Breaker Panel Box – LP model | Nikoleta.Zhecheva | CC BY 4.0 | https://sketchfab.com/3d-models/electrical-breaker-panel-box-lp-model-4b12b4e00fc14f95beb55d7016eaf28d |
| TPA-314 | Disco Ball | Erik Bänder | CC BY 4.0 | https://sketchfab.com/3d-models/disco-ball-e4543e8721614511b0e8b3bfd809bd07 |
| TPA-315 | Electric Fan | Lillya | CC BY 4.0 | https://sketchfab.com/3d-models/electric-fan-c27f71e432b84353a245fb9b65dcdbf2 |
| TPA-316 | Flip Flops | Remie07 | CC BY 4.0 | https://sketchfab.com/3d-models/flip-flops-ac0eaae976a545caa52908e977f59ae0 |
| TPA-317 | Game Ready Fruit Asset Pack | Meerschaum Digital | CC BY 4.0 | https://sketchfab.com/3d-models/game-ready-fruit-asset-pack-105da0b01b414fceb2feac631b0f64e8 |
| TPA-318 | Loudspeakers_Horn_Speaker_17_MB | Mehdi Shahsavan | CC BY 4.0 | https://sketchfab.com/3d-models/loudspeakers-horn-speaker-17-mb-74ed4efc03b64919bb185beae1ab34ef |
| TPA-319 | House Plants | Nicolai Kilstrup | CC BY 4.0 | https://sketchfab.com/3d-models/house-plants-1347ac536bea469281cc07d68e076654 |
| TPA-320 | Chinese Incense Burner-LowPory-Material test | chiwei | CC BY 4.0 | https://sketchfab.com/3d-models/chinese-incense-burner-lowpory-material-test-69dbb96caea84dcab6ac8fa83af78ff9 |
| TPA-321 | Ivy pack (12 variations, lowpoly, LODs) | LOLIPOP | CC BY 4.0 | https://sketchfab.com/3d-models/ivy-pack-12-variations-lowpoly-lods-0c80d67aa8fb4688bd1187518e4cc686 |
| TPA-322 | Leather Sofa | alexguerreros | CC BY 4.0 | https://sketchfab.com/3d-models/leather-sofa-812492013524436788d827e100f935f8 |
| TPA-323 | LIVISTONA PALM LOW POLY | THEAPPXR | CC BY 4.0 | https://sketchfab.com/3d-models/livistona-palm-low-poly-cbe3dc17ef094e369e895ef8599d3910 |
| TPA-324 | Microphone | anathlyst | CC BY 4.0 | https://sketchfab.com/3d-models/microphone-cf9580db045e4bd6818306d50f2fa2ce |
| TPA-325 | Door_Wooden_Old -9MB | Mehdi Shahsavan | CC BY 4.0 | https://sketchfab.com/3d-models/door-wooden-old-9mb-77815b3a55504037aa4641eb9650e9de |
| TPA-326 | Old Fridge | dylanheyes | CC BY 4.0 | https://sketchfab.com/3d-models/old-fridge-68d173f205344455933f861042b99fe3 |
| TPA-327 | Japanese Paper Lantern | WIsEman_Tavern | CC BY 4.0 | https://sketchfab.com/3d-models/japanese-paper-lantern-f993239d99304992aef9701af1f31a3c |
| TPA-328 | CC0 - Plastic Wash Basin 2 | plaggy | CC BY 4.0 | https://sketchfab.com/3d-models/cc0-plastic-wash-basin-2-1524f04f2d8147d7a63d36bfee1c5458 |
| TPA-329 | Plastic Basket | YIK | CC BY 4.0 | https://sketchfab.com/3d-models/plastic-basket-c674944ba76843b69501b8cdbbfd7fa4 |
| TPA-330 | Pole transformer - Free 3D Model | Horrd | CC BY 4.0 | https://sketchfab.com/3d-models/pole-transformer-free-3d-model-63ebe45426574170aed7f7d0c786d3a4 |
| TPA-331 | Rice cooker (炊飯器) | horse_water | CC BY 4.0 | https://sketchfab.com/3d-models/rice-cooker-0dcc5c7c67d547f28deba21d20d45e9b |
| TPA-332 | Chinese \ Japanese paper lantern chochin | DeepDown | CC BY 4.0 | https://sketchfab.com/3d-models/chinese-japanese-paper-lantern-chochin-20bcc5d20f2847f88aef3a267275d16c |
| TPA-333 | MOPED Derbi DS-50 Scooter | Scanamatics | CC BY 4.0 | https://sketchfab.com/3d-models/moped-derbi-ds-50-scooter-5e3ba0954ffc4a8f853c86cb7fdaa91b |
| TPA-334 | Snake plant In Pot | FranklySketch | CC BY 4.0 | https://sketchfab.com/3d-models/snake-plant-in-pot-68b8acaeb29e402ea4dc7c981cb5b497 |
| TPA-335 | Stage Monitor Speaker | Sousinho | CC BY 4.0 | https://sketchfab.com/3d-models/stage-monitor-speaker-be94233262e24cbfa3723b607567afac |
| TPA-336 | Stage Speaker - black | Sousinho | CC BY 4.0 | https://sketchfab.com/3d-models/stage-speaker-black-f3209a6a45b844df92560099f982a508 |
| TPA-337 | Stereo Mixer (Soundcraft SA-100) | AleixoAlonso | CC BY 4.0 | https://sketchfab.com/3d-models/stereo-mixer-soundcraft-sa-100-328fc488ca014c4591dde2f79ae9d892 |
| TPA-338 | 煎饼车/Gerobak Lumpia | billionlioe | CC BY 4.0 | https://sketchfab.com/3d-models/gerobak-lumpia-bca4551289cb456dbf2de4ed91e4acfc |
| TPA-339 | Abandoned street lights pack | sergeilihandristov | CC BY 4.0 | https://sketchfab.com/3d-models/abandoned-street-lights-pack-c853eca300e8435d8fe9206bcb524eda |
| TPA-340 | Subwoofer Stage Speaker | Eveston - Elite Big Speakerman - Hugo | CC BY 4.0 | https://sketchfab.com/3d-models/subwoofer-stage-speaker-78aa11be4ae24065aa9bedf3c4146ff0 |
| TPA-341 | Honda Super cub | Aleksandr Sagidullin | CC BY 4.0 | https://sketchfab.com/3d-models/honda-super-cub-9ce554228fc746c89f6d02b995f43c41 |
| TPA-342 | Willoughsby Sewing Machine | Kuba Wójcik | CC BY 4.0 | https://sketchfab.com/3d-models/willoughsby-sewing-machine-0d0e00e5735440efa86b5da2ea8498b1 |
| TPA-343 | Washing Machine | Zlat | CC BY 4.0 | https://sketchfab.com/3d-models/washing-machine-a27aa928a6664473a0ebfbe2c7f72b23 |
| TPA-400 | School Backpack | MadeByYeshe | CC BY 4.0 | https://sketchfab.com/3d-models/school-backpack-524d7fc724094ead9f203ed06bae76e1 |
| TPA-401 | First Aid Kit Molle Pouch | Mateusz Woliński | CC BY 4.0 | https://sketchfab.com/3d-models/first-aid-kit-molle-pouch-42afc71afb2943078c61b183898eca9d |
| TPA-402 | Messenger Bag | Gwyneth.Valdehueza | CC BY 4.0 | https://sketchfab.com/3d-models/messenger-bag-ef22142bf6e94939bffd7fe74ca23184 |
| TPA-404 | Military Canteen | FrieDev | CC BY 4.0 | https://sketchfab.com/3d-models/military-canteen-a657cba8121c4da0a529f54ecbec10ef |
| TPA-405 | Walkie Talkie | barism09 | CC BY 4.0 | https://sketchfab.com/3d-models/walkie-talkie-5d57f97915a844f584157cb86a474eba |
| TPA-406 | Backpack | MadeByYeshe | CC BY 4.0 | https://sketchfab.com/3d-models/backpack-dd087558c1a24a9ea82d50d764ad4b78 |
| TPA-407 | Flashlight | Georg_Evd | CC BY 4.0 | https://sketchfab.com/3d-models/flashlight-acc058520f7d47f7b31b6e3d1dabf19a |
