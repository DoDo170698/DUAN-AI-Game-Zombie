# Bước atlas (Blender)
- 2026-12-26 00:06 lượt 3. Trong processed\ đã là bản atlas, verify OK, đã xem ảnh: Male_Adult_01, Male_Adult_05, Female_Adult_01, Female_Adult_05, Zombie_Aiden (kèm 3 clip).
- Đang chạy ra `.tmp\asset-work\blender\stage\`: Zombie_Pxltiger (10 clip), Zombie_Hazmat, Zombie_Oscar (không xuất clip vì nghi gốc Mixamo, 06 mục 7d).
- Lệnh: `.tmp\asset-work\blender\run_<Tên>.cmd`, log `stage_<Tên>.log` cùng chỗ.
- Vừa sửa: hệ số metallic/roughness/specular của glTF (đầu Hazmat từng bị thành kim loại), UV đối xứng của nguồn (`--mirrored-uv`), bỏ mặt lật còn sót ở LOD xa.
- Bước kế: log có VERIFY OK và ảnh stage\previews ổn thì chép stage\zombies\<Tên> và ảnh sang processed.
- 2026-12-26 10:40: LOI tim thay: A_*.fbx luu tu the nghi = khung cuoi (ca 3 clip Zombie_Aiden trong processed). Da sua _clips.py + verify; dang dung lai Pxltiger (LOD3 tu luoi voxel), roi Aiden, roi Oscar. KHONG dung clip Aiden cu.

## CLIP DA DAT
### Zombie_Pxltiger (2026-12-26 ~10:55, verify OK, da xem anh `_clips.png`)
- Thu muc: `.tmp/asset-staging/processed/zombies/Zombie_Pxltiger/A_Zombie_Pxltiger_<Clip>.fbx` (moi clip 1 FBX, chi co xuong), than `MS_Zombie_Pxltiger.fbx`.
- 24 fps. Ten clip (so khung): Attack 25, FallingBack 35 (root, lui 0,69 m, nam ngua), FallingForward 29 (root, toi 1,16 m, nam sap), Idle 65, Run 41 (root 6,6 m), Run_InPlace 38 (~1,8 m/s), Walk 49 (root 0,57 m), Walk1 49 (root), Walk_InPlace 49 (~0,24 m/s), Walk1_InPlace 49 (~0,20 m/s). Clip lap: khung cuoi = khung dau. Dai Run_InPlace/FallingBack tron len khung nguyen (nguon 1,53 s / 1,40 s).
- Xuong goc = hips `Base HumanPelvis_01`, 24 xuong; bang anh xa Humanoid: `MS_Zombie_Pxltiger.json` > `skeleton.humanoidRoles` (ten la, khai Avatar bang tay/ma).
- Truc Y len, +Z toi, met, UnitScaleFactor 100, node goc khong co transform; cao 1,8 m.
- Tu the nghi: A-pose (tay ha ~40 do), KHONG phai T-pose: bat `Enforce T-Pose` khi tao Avatar. Clip gio dung cung tu the nghi voi than, dung `Copy From Other Avatar` tu MS_ duoc. Chua thu trong Unity.
- Do cham dat (LOD0, mm; am = chim): Attack -4, FallingBack -48, FallingForward -88 (thoang qua khi nga), Idle -26, Run -15, Walk -11. Nen bat dau clip tan cong: tay nhanh nhat ~0,52 s.
### Zombie_Aiden (2026-12-26 11:10, verify OK, da xem anh; THAY ban clip cu bi sai tu the nghi)
- `.tmp/asset-staging/processed/zombies/Zombie_Aiden/A_Zombie_Aiden_{Attack1,Idle,Walk1}.fbx`: moi clip 55 khung, 25 fps, 2,16 s, khong root motion. Walk1 ~0,30 m/s, ho vong lap 24 mm (bat Loop Pose). Attack1 tay nhanh nhat ~0,75-0,78 s.
- Xuong goc = hips `root.x`, 25 xuong, ten kieu Auto-Rig Pro (`spine_01.x`, `arm_stretch.l`): khai Humanoid bang `skeleton.humanoidRoles` trong JSON. Truc/ti le/tu the nghi A-pose nhu Pxltiger.
- Chan chim 29-63 mm so voi tu the nghi: bat Foot IK hoac `Based Upon = Feet`. Nguon keo gian xuong; Humanoid bo tinh tien nay nen ban tay/chan se lech nhe.
### Chua kiem trong Unity. Hazmat va Oscar: bo, chi thu nghiem.

## G6: XONG phan Blender (2026-12-26 12:55). Tat ca verify nhap lai OK, da xem anh. CHUA mo trong Unity.
Chung: 1 vat lieu, met, Y len, +Z toi, UnitScaleFactor 100; N kieu OpenGL; MOS = R metallic, G AO, A smoothness (sRGB tat); chi tiet trong `MS_<Ten>.json`.
### Sung `processed/weapons/` (tam giac LOD0/1/2/3)
- Weapon_Rifle 19604/7872/2948/1475, 4K: Body, Magazine, Trigger, Bolt. Weapon_Shotgun 6588/4915/2453/1272, 4K: Body, Shell, Lifter, Pump, Trigger. Weapon_Pistol 16648/5899/2944/1489, 2K: Body, Magazine, Slide, Trigger, Hammer.
- Goc toa do o bao tay, nong +Z. Socket: Muzzle, Eject, Sight, Grip_L (shotgun them Load), dat bang tay tru Muzzle: can chinh trong Unity. Hanh trinh khoa nong/pump: `partTravel`.
- Shell cua shotgun nam duoi sung: mac dinh an. Ti le shotgun (~1,04 m) la uoc luong. Rifle va Pistol khong co AO nguon.
### Tay `processed/arms/Arms_FP`: 9860 tam giac, 1 LOD, 44 xuong, 2K, `Socket_Weapon_L/R`, KHONG co clip.
- TPA-126 co clip M4 (Draw/Fire/Reload/Reload_Empty/Holster) tren bo xuong rieng, chua xu ly.
### Nguoi song sot `processed/survivors/` (2K, 55 xuong gom `Socket_Weapon_L/R`, khong clip)
- Worker 10152/6000/2799/1199 (1,74 m), Nurse 8328/5998/2798/1199 (1,60), Doctor 7581/5999/2798/1199 (1,72), Guard 9515/5998/2798/1195 (1,76), Mechanic 6696/6000/2798/1198 (1,68), Vendor 8328/5998/2798/1199 (1,54).
- A-pose: bat Enforce T-Pose; map Humanoid theo `skeleton.humanoidRoles`. Toc can alpha clip 0,4.
- Chi co 4 than goc: Worker/Mechanic chung, Nurse/Vendor chung (khac mau, phu kien, chieu cao).
- LOD3: mat meo, ca vat Guard ngan: chi dung o xa.
- TPA-086..089 va service_pistol van "Cho duyet" trong so: chua dua vao Assets/.
### Lam lai
- `tools\blender\survivors.cmd [Survivor_<Ten>]` (ra `.tmp\asset-work\blender\stage\zombies\`, xem anh roi chep sang processed).
- `tools\blender.cmd -b --factory-startup --python-exit-code 1 --python tools/blender/weapon_build.py -- Rifle|Shotgun|Pistol`; `arms_build.py` khong tham so.
- Da xoa tep trung gian (`survivor-src`, ban trung trong `stage`); script tu sinh lai.

## SÚNG ĐÃ SOÁT CHỮ 2026-12-26 13:05 (soát trực tiếp BC, N, MOS và các mặt từng bộ phận, không chỉ ảnh preview)
- Weapon_Rifle: SẠCH, tệp không đổi (tôi soát mặt trái và phải; ghế G6 đã soát cả texture). Bản đã chép dùng tiếp được.
- Weapon_Shotgun: ĐÃ SỬA, sạch. Xóa "12 ★" trên đế đồng, bỏ mọi ô vá kiểu chép vùng khác, tô theo mép; thân vỏ đạn giữ gân dọc.
- Weapon_Pistol: ĐÃ SỬA, sạch. Xóa "Military Issue / Kal 9mm", làm phẳng vết mòn trên chốt; tô lại số sê-ri, "F", chữ băng đạn, số thước ngắm.
- Pivot, socket, số tam giác không đổi. Lấy bản mới từ `processed/weapons/`. Sổ: TPA-030 = Được dùng, đích `Assets/GameZombie/Art/Weapons/Weapon_Pistol/` (dòng "service_pistol Cho duyet" ở mục G6 phía trên đã cũ).
- Soát lại: `tools\blender.cmd -b --factory-startup --python-exit-code 1 --python tools/blender/weapon_marks.py -- <thư mục Weapon_X> <thư mục ảnh>`.

## SURVIVOR ĐÃ CHE MẶT (mỗi dòng dưới đây = người đó được chép vào `Assets/GameZombie/Art/Characters/Survivors/<Tên>/`)
Thay toàn bộ FBX + texture cũ của người đó. Xương, tên lưới, socket giữ nguyên; xương hàm vẫn còn nhưng không kéo gì. Ảnh cận: `processed/previews/<Tên>_face.png`.
- SURVIVOR ĐÃ CHE MẶT 2026-12-26 14:13 Survivor_Doctor: khẩu trang y tế xanh; tam giác 7555/5998/2798/1199; 55 xương; verify OK. 
- SURVIVOR ĐÃ CHE MẶT 2026-12-26 14:13 Survivor_Nurse: khẩu trang y tế trắng; tam giác 8306/5998/2799/1199; 55 xương; verify OK. LOD3 có vài mảng da nhỏ ở mép khẩu trang: chỉ dùng ở xa.
- SURVIVOR ĐÃ CHE MẶT 2026-12-26 14:19 Survivor_Guard: mũ kê-pi có lưỡi trai, khẩu trang vải đen; tam giác 9516/5998/2799/1195; 55 xương; verify OK. LOD3 rách nhẹ ở mép khẩu trang: chỉ dùng ở xa.
- SURVIVOR ĐÃ CHE MẶT 2026-12-26 14:49 Survivor_Worker: khẩu trang chống bụi (giữ mũ bảo hộ); tam giác 10154/5998/2798/1198; 55 xương; verify OK. LOD3 rách nhẹ ở mép khẩu trang: chỉ dùng ở xa.
- SURVIVOR ĐÃ CHE MẶT 2026-12-26 14:49 Survivor_Mechanic: khăn rằn quấn mặt; tam giác 6981/5999/2798/1198; 55 xương; verify OK. 
- SURVIVOR ĐÃ CHE MẶT 2026-12-26 14:56 Survivor_Vendor: nón lá, khẩu trang vải hoa; tam giác 8742/5999/2798/1199; 55 xương; verify OK. LOD2 có vệt nhạt/nâu ở sống mũi: chỉ dùng ở xa. Tâm đầu lệch mốc 1.64 m quá 0.10 m vì thân thấp 1.54 m (chưa kể nón): đặt vùng trúng đầu theo xương head.

## ĐỒ ĐỘI ĐẦU ZOMBIE XONG (2026-12-26, headwear)
- Nguồn: `.tmp/asset-staging/processed/zombies/_headwear/`, 24 FBX `MS_Headwear_<Món>_<Thân>.fbx` (mỗi tệp LOD0 và LOD1), atlas `T_Zombie_Headwear_{BC,N,MOS}` 1K, mục lục `headwear.json`. Đích: `Assets/GameZombie/Art/Characters/Zombies/Headwear/`.
- Món: `Helmet_Red`, `Helmet_Blue`, `Helmet_Black`, `NonLa`, `BucketHat`, `Mask`. Thân: Female_Adult_01, Female_Adult_05, Male_Adult_01, Male_Adult_05. Không dùng chéo thân.
- Xương và tư thế nghỉ trùng thân; mọi đỉnh nặng 100% `Bip01 Head`. Một vật liệu `M_Zombie_Headwear`, không cần alpha hay hai mặt.
- Ba mũ bảo hiểm cùng lưới, chỉ lệch UV theo U (`helmetUvOffset`); có thể dùng một lưới và đổi offset trong shader.
- LOD1 dựng để đội trên thân từ LOD1 hoặc LOD2 trở đi. `maxRadius` đo quanh tâm sọ ở tư thế nghỉ.
- Mask không theo xương hàm: clip há miệng rộng có thể lộ cằm.
- Chạy lại: `python -I tools/blender/zombie_headwear_textures.py .tmp/asset-staging/processed/zombies/_headwear`, rồi `tools\blender.cmd -b --factory-startup --python-exit-code 1 --python tools/blender/zombie_headwear.py -- build` (và `-- preview`).

## VẬT PHẨM NHẶT XONG (2026-12-26, pickups)
- Nguồn: `.tmp/asset-staging/processed/pickups/`: `MS_Pickup_Medkit.fbx`, `MS_Pickup_Ammo.fbx` (nút `MS_Pickup_<Medkit|Ammo>_LOD0..2`), `T_Pickup_<Medkit|Ammo>_{BC,N,MOS}.png` 1K, `pickups.json`. Đích: `Assets/GameZombie/Art/Pickups/`.
- Một khe vật liệu mỗi món (`M_Pickup_<Tên>`); N OpenGL; MOS = kim loại, AO, 0, độ nhẵn (tuyến tính). Gốc ở giữa đáy, mặt trước là +Z trong Unity.
- Tam giác LOD0/1/2: Medkit 1520/230/42, Ammo 2290/468/34. Cỡ: Medkit 0,38 x 0,24 x 0,20 m; Ammo 0,50 x 0,32 x 0,45 m (khay 0,26 m, nắp mở nghiêng ra sau).
- Medkit không có mặt đáy: chỉ đặt trên mặt phẳng. Hai món không có collider.
- Chạy lại: `pickup_build.py -- bake`, `python -I tools/blender/pickup_textures.py`, `pickup_build.py -- finish` (qua `tools\blender.cmd -b --factory-startup --python-exit-code 1 --python ...`).
