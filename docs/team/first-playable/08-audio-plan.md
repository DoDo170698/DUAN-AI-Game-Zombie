# Kế hoạch âm thanh M1

Dùng cho lát 5 (`Client/Audio`). Hợp đồng gốc: `03-architecture.md` mục 2, 3.6, 4.1, 6. Tệp đã xử lý nằm ở `.tmp/asset-staging/processed/audio/`, cùng cây con với `Assets/GameZombie/Audio/`.

**Tình trạng:** kiểm bằng máy và ảnh phổ, **chưa có người nghe**. Danh sách nghe thử ở mục 8. `AudioBuilder` và WAV tạm mà 03 nhắc tới chưa từng được tạo trong mã, nên không có clip cũ phải thay.

## 1. Quy ước
- WAV PCM 16-bit, 48 kHz. `SFX_*` là mono (3D, hoặc 2D khi `spatialBlend` = 0); `MUS_*` và `AMB_*` là stereo, luôn 2D. Đuôi `_Loop` là vòng liền mạch; đuôi `_01`, `_02`… là biến thể.
- Mức gốc đã cân tương đối khi dựng. Cột **Âm lượng** là `AudioSource.volume`; giá trị khởi điểm, chỉnh khi nghe trong game.
- Biến thể: chọn ngẫu nhiên, không lặp clip vừa phát, cao độ ±4% (tiếng súng ±2%). Dùng `System.Random` hoặc `UnityEngine.Random` phía Client, **không** dùng RNG của Sim (AC-37).
- **Tầm**: `minDistance` / `maxDistance` theo mét, rolloff logarit, có đoạn về 0 ở `maxDistance`. Doppler = 0.
- **Ưu tiên**: 0 cao nhất, 255 thấp nhất, đúng thang của `AudioSource.priority`.

## 2. Sự kiện → clip
"Mình" là người thật tại máy này: phát 2D. "Khác" là đồng đội hoặc bot: phát 3D tại `Position`.

### Vũ khí (`Weapons/`), nhóm `Guns` trừ khi ghi khác
| Sự kiện | Clip (số biến thể) | 2D/3D | Tầm | Âm lượng | Ưu tiên |
|---|---|---|---|---|---|
| `ShotFired`, `Param` = `WeaponId`, mình | `SFX_Rifle_Fire` (4), `SFX_Pistol_Fire` (3), `SFX_Shotgun_Fire` (3) | 2D | – | 0.85 | 20 |
| `ShotFired`, khác, gần hơn 20 m | như trên | 3D | 4 / 70 | 0.6 | 90 |
| `ShotFired`, khác, từ 20 m | `SFX_Rifle_FireFar` (2), `SFX_Pistol_FireFar` (2), `SFX_Shotgun_FireFar` (2) | 3D | 10 / 120 | 0.6 | 130 |
| Sau `ShotFired` shotgun 0,30 s, còn đạn | `SFX_Shotgun_Pump` (1) | mình 2D, khác 3D | 2 / 15 | 0.6 | 100 |
| Sau `ShotFired` súng lục, súng trường 0,35 s, chỉ mình | `SFX_Casing` (4), nhóm `Foley` | 2D | – | 0.35 | 200 |
| `DryFire` | `SFX_Weapon_DryFire` (2) | mình 2D | – | 0.8 | 60 |
| `ReloadStarted` súng trường, súng lục | `SFX_Rifle_Reload` (1), `SFX_Pistol_Reload` (1). Đã canh vừa 2,2 s và 1,5 s; ngắt bằng fade 50 ms khi đổi súng hoặc gục | mình 2D, khác 3D | 2 / 15 | 0.7 / 0.4 | 70 |
| `ReloadStarted` shotgun, rồi mỗi lần băng tăng 1 viên | `SFX_Shotgun_ReloadStart` (1), `SFX_Shotgun_ShellInsert` (4, dài tối đa 0,45 s) | như trên | 2 / 15 | 0.7 / 0.4 | 70 |
| `WeaponSwitched` | `SFX_Weapon_Switch` (2) | mình 2D | – | 0.6 | 110 |
| `Shoved` | `SFX_Weapon_Shove` (3); `Amount` > 0 thì thêm `SFX_Weapon_ShoveHit` (3) | mình 2D, khác 3D | 2 / 20 | 0.7 | 60 |

### Va chạm (`Impacts/`), nhóm `Impacts`
| Sự kiện | Clip | 2D/3D | Tầm | Âm lượng | Ưu tiên |
|---|---|---|---|---|---|
| `BulletImpact`, `Direction` khác 0 | `SFX_Impact_Concrete` (4); `SFX_Impact_Metal` (3) khi tia trúng vật có tag kim loại, chưa có tag thì luôn dùng bê tông | 3D | 2 / 30 | 0.5 | 190 |
| `ZombieHit`, `ZombieKilled`: trúng thân | `SFX_Impact_Flesh` (4) | 3D | 2 / 30 | 0.6 | 150 |
| `ZombieHit`, `ZombieKilled`: `Param` là đầu | `SFX_Impact_Head` (3) | 3D | 3 / 35 | 0.7 | 120 |

Xác nhận trúng của **người thật** (nhóm `UI`, 2D, ưu tiên 30, thư mục `UI/`): `SFX_Hit_Body` 0.8, `SFX_Hit_Head` 0.6, `SFX_Hit_Kill` 0.6. Một nhịp chỉ phát một tiếng, theo thứ tự hạ > đầu > thân. Bot bắn trúng thì không phát.

### Zombie (`Zombies/`), nhóm `Zombies`
| Nguồn kích hoạt | Clip | 2D/3D | Tầm | Âm lượng | Ưu tiên |
|---|---|---|---|---|---|
| Bộ điều phối giọng (mục 4) | `SFX_Zombie_Idle` (8) | 3D | 2 / 25 | 0.6 | 170 |
| `ZombieAlerted` | `SFX_Zombie_Alert` (4) | 3D | 3 / 35 | 0.7 | 110 |
| `ZombieAttack` (lúc bắt đầu vung) | `SFX_Zombie_Attack` (5); nhắm vào mình thì ưu tiên 10 | 3D | 2 / 25 | 0.85 | 40 |
| `ZombieHit`, xác suất 25% | `SFX_Zombie_Pain` (4) | 3D | 2 / 25 | 0.5 | 180 |
| `ZombieKilled` | `SFX_Zombie_Death` (5), xác suất 60%; `SFX_Zombie_BodyFall` (3) sau 0,45 s | 3D | 2 / 30 | 0.6 / 0.5 | 140 / 200 |
| Con đang đi, 6 con gần nhất | `SFX_Zombie_Footstep` (5), nhịp theo quãng đường 0,7 m | 3D | 1.5 / 14 | 0.4 | 220 |
| Cụm zombie (mục 4) | `SFX_Zombie_CrowdNear_Loop`, `SFX_Zombie_CrowdFar_Loop` | 3D, `spread` 120° | 6 / 45; 15 / 90 | 0–0.7 | 50 |
| `HordeWarning` | `SFX_Zombie_HordeHowl` (3) tại `Position`, ở cả hai trường hợp `Param` | 3D | 25 / 200 | 1.0 | 5 |

### Người sống sót (`Survivors/`), nhóm `Voices` hoặc `Foley`
| Nguồn kích hoạt | Clip | 2D/3D | Tầm | Âm lượng | Ưu tiên |
|---|---|---|---|---|---|
| Quãng đường đi được: 1,9 m khi đi, 2,4 m khi chạy, 1,4 m khi cúi | `SFX_Footstep_Concrete` (6) | mình 2D, khác 3D | 1.5 / 16 | mình: đi 0.74, chạy 1.07, cúi 0.24; khác ×0.35 | 210 |
| Chạm đất sau khi rơi trên 0,35 s | `SFX_Survivor_Land` (1) | mình 2D | – | 0.5 | 160 |
| `SurvivorDamaged`, `Amount` > 0 | `SFX_Survivor_Hurt` (6), cách nhau ít nhất 0,6 s mỗi người. **Chỉ có giọng nam** | mình 2D, khác 3D | 3 / 30 | 0.7 / 0.6 | 35 |
| `SurvivorDamaged`, mình | thêm `SFX_Survivor_BreathHurt` (3), cách nhau ít nhất 4 s | 2D | – | 0.6 | 80 |
| Máu mình < `lowHealthThreshold` | `SFX_Survivor_Heartbeat` (2) mỗi `heartbeatInterval`, cùng nhịp với viền đỏ | 2D | – | 0.6 | 30 |
| `SurvivorDowned` | `SFX_Survivor_Downed` (2); mình gục thêm `SFX_Survivor_DownedDrone_Loop` tới khi hết gục | mình 2D, khác 3D | 12 / 90 | 1.0 | 0 |
| `SurvivorDied` | `SFX_Survivor_Death` (2) | mình 2D, khác 3D | 10 / 80 | 0.9 | 0 |
| `ReviveStarted` → `ReviveCancelled`, `SurvivorRevived` | `SFX_Survivor_Revive_Loop`, fade 80 ms | 3D | 2 / 15 | 0.6 | 100 |
| `SurvivorRevived` | `SFX_Survivor_Revived` (1) | mình 2D, khác 3D | 2 / 20 | 0.8 | 30 |
| `HealStarted` → `HealCancelled`, `Healed` | `SFX_Survivor_Heal_Loop`; `Healed` phát `SFX_Survivor_Healed` (1) | mình 2D, khác 3D | 2 / 12 | 0.6 | 100 |
| `PickupTaken`, theo `Param` | `SFX_Pickup_Medkit` (1), `SFX_Pickup_Ammo` (1) | mình 2D, khác 3D | 2 / 12 | 0.7 | 90 |

`SFX_Survivor_Hurt` chỉ gắn cho nhân vật nam. Nhân vật nữ (Hạnh, Linh) dùng `SFX_Survivor_BreathHurt` (hệ số thêm: mình ×1.6, khác ×1.4) cho tới khi có giọng thật.

### Thế giới (`World/`), nhóm `World`
| Sự kiện | Clip | 2D/3D | Tầm | Âm lượng | Ưu tiên |
|---|---|---|---|---|---|
| Bắt đầu giữ công tắc cổng | `SFX_Gate_Switch` | 3D | 2 / 25 | 0.8 | 60 |
| `GateActivated` | `SFX_Gate_Start`, rồi `SFX_Gate_Move_Loop` tới `GateOpened` | 3D | 8 / 70 | 0.9 | 25 |
| `GateOpened` | dừng loop bằng fade 60 ms, phát `SFX_Gate_Stop` | 3D | 8 / 70 | 0.9 | 25 |
| Bộ đàm khi chưa gọi | `SFX_Radio_Static_Loop`; bắt đầu giữ E: `SFX_Radio_Key` | 3D | 1.5 / 12 | 0.6 | 90 |
| `RescueCalled` | `SFX_Radio_Call`; sau 2 s bật `SFX_Rescue_Siren_Loop` | 3D | 3 / 30; 15 / 150 | 0.9; 0.55 | 15 |
| 7 s trước `RescueArrived` (đếm ngược trong `MatchState`) | `SFX_Bus_Arrive`, nối `SFX_Bus_Idle_Loop` bằng ghép chéo 0,3 s | 3D | 8 / 90 | 0.9 | 25 |
| `RescueArrived` | `SFX_Bus_Horn`, `SFX_Bus_Door`; tắt còi trong 1,5 s | 3D | 15 / 150 | 0.9 | 10 |
| `ZoneClosed` | `SFX_Bus_Door`, sau 1 s `SFX_Bus_Depart` | 3D | 10 / 120 | 0.9 | 15 |

Còi chỉ để người chơi nghe; tiếng ồn cho zombie vẫn do Sim phát (`rescueNoiseInterval`), không nối hai thứ với nhau.

### Môi trường (`Ambience/`), nhóm `Ambience`
| Vùng (04 mục 10) | Nền stereo | Điểm phát thêm |
|---|---|---|
| A, B1, B2, B3, D2 | `AMB_Alley_Night_Loop`, 0.6 | `SFX_Amb_AirCon_Loop` ở cục nóng (3D, 1.5 / 12, 0.5) |
| C, E | `AMB_Market_Night_Loop`, 0.6 | `SFX_Amb_NeonBuzz_Loop` ở đèn, biển hiệu (3D, 1 / 8, 0.35) |
| Trong nhà A1–A3, D | `AMB_Interior_Dark_Loop`, 0.6 | `SFX_Amb_NeonBuzz_Loop` |
| F | `AMB_Station_Night_Loop`, 0.6 | – |

Ghép chéo 1,5 s khi đổi vùng. Mỗi 25–60 s phát ngẫu nhiên một trong `SFX_Amb_ThunderFar` (3, 2D, 0.4) hoặc `SFX_Amb_MetalCreak` (3, 3D, cách 15–25 m, 0.4); không phát ở pha Cao trào và Cầm cự. Tối đa 4 điểm phát loop gần nhất cùng lúc.

### Giao diện (`UI/`), nhóm `UI`, 2D, ưu tiên 20
| Lúc | Clip | Lúc | Clip |
|---|---|---|---|
| Tiêu điểm đổi nút | `SFX_UI_Hover` | Bấm nút | `SFX_UI_Click` |
| Quay lại, Esc | `SFX_UI_Back` | Bật/tắt, đổi ô chọn | `SFX_UI_Toggle` |
| "Chơi", "Chơi lại" | `SFX_UI_Start` | Nhả thanh âm lượng | `SFX_UI_VolumeTest` |
| `CommandRejected` của mình | `SFX_UI_Reject`, cách nhau ≥ 0,5 s | Thông báo thường | `SFX_UI_Notice` |
| Đồng đội gục, chết | `SFX_UI_NoticeDanger` | Mục tiêu mới | `SFX_UI_Objective` |
| 10 s cuối trước khi xe đi | `SFX_UI_CountdownTick` mỗi giây | | |

UI phải bật `ignoreListenerPause`. Khi tạm dừng: `AudioListener.pause = true`.

## 3. Nhóm, ducking, âm lượng
**Dùng bus bằng mã, không dùng `AudioMixer`.** Unity không có API công khai để tạo asset mixer bằng script, trong khi mọi asset của dự án được dựng lại bằng `BuildAll`. `AudioBus` là bảng hệ số nhân vào `AudioSource.volume` mỗi khung hình.

| Nhóm | Hệ số gốc | Nhóm | Hệ số gốc |
|---|---|---|---|
| `Guns` | 0.80 | `World` | 0.85 |
| `Impacts` | 0.75 | `Ambience` | 0.56 |
| `Zombies` | 0.90 | `Music` | 0.55 |
| `Voices` | 1.00 | `UI` | 0.80 |
| `Foley` | 0.70 | | |

| Kích hoạt | Tác động | Vào / giữ / ra |
|---|---|---|
| `ZombieAttack` nhắm vào mình; `SurvivorDowned`, `SurvivorDied` | `Guns` −4 dB (`gunDuckingDb`) | 0,03 / `gunDuckingSeconds` = 0,3 / 0,25 s |
| `HordeWarning` | `Music`, `Ambience` −6 dB | 0,1 / 2,5 / 1,0 s |
| Mình bắn | `Ambience` −3 dB | 0,02 / 0,2 / 0,6 s |
| Mình đang gục | mọi nhóm trừ `Voices`, `UI` −6 dB; thêm `AudioLowPassFilter` 1.200 Hz trên listener | 0,4 / tới khi hết / 0,6 s |

- Nhiều ducking cùng lúc lấy mức thấp nhất, không cộng dồn. Mọi thay đổi đều đi dốc, không nhảy bậc.
- `MasterLimiter` trên listener giữ đỉnh mẫu dưới −0,4 dBFS. Chạm trần liên tục lúc 6 người cùng bắn thì hạ `Guns` trước.

**Số đo bản trộn (2026-12-26, vòng 2).** Tính từ clip và hằng số bằng `tools/audio/levels.py`: RMS 50 ms cao nhất, dBFS, âm lượng tổng 80. Nền = không gian ngõ + nhạc khi yên + một cục nóng cách 3 m, cộng 2,1 dB để khớp số QA đo trong game (−36,5 dB). **Chưa đo lại trong bản dựng.**

| Cặp | Trước | Sau | Cần |
|---|---|---|---|
| Bước chạy của mình / nền | −0,4 (QA) | +8,0 | +6 tới +9 |
| Bước đi của mình / nền | khoảng −4 | +4,8 | +3 tới +5 |
| Súng trường / bước chạy của mình | +19,1; QA +15,9 | +13,4; theo số QA khoảng +10,1 | từ +10 |
| Zombie đánh cách 2 m / bước chạy của mình | +16,9 | +11,1 | từ +6 |
| Zombie rên cách 3 m / bước chạy của mình | +1,8 | −2,4 | từ −4 |
| Thay đạn súng trường / nền | khoảng +12 | +14,5 | từ +9, dưới súng ít nhất 6 |
| Gầm bầy cách 40 m / nhạc báo đợt | +6,3 | +6,3 | từ +3 |
| Trúng thân, đầu, hạ gục / súng trường | −15,7; −11,7; −10,7 | −11,6; −10,1; −9,1 | −13 tới −4 |
| Đau của mình / súng trường: nam; nữ | −5,9; −15,3 | −5,9; −11,2 | nam −9 tới 0; nữ −13 tới 0 |
| Nhạc khi yên / không gian ngõ | −0,7 | −0,5 | −4 tới +3 |

Kiểm trên bản dựng: chạy exe với `-gz-record-mix <tệp.wav>`, rồi `python -I tools/audio/measure-mix.py <tệp.wav> --since <giờ trong log>`.

**Khóa cài đặt** (03 mục 4.1): chỉ có `masterVolume`, nguyên 0–100, mặc định 80. Áp bằng `AudioListener.volume = (masterVolume / 100)²`; 0 là tắt hẳn. Cập nhật qua `SettingsStore.Changed`. Không thêm khóa khác vào `settings.json` ở M1. Đề nghị cho M5, cần tech lead duyệt: `musicVolume`, `sfxVolume`; `AudioBus` đã có sẵn chỗ nhân.

## 4. Ngân sách voice
Đặt `AudioManager`: 48 voice thật, 96 voice ảo. Tạo sẵn 44 `AudioSource` trong pool; **không** gắn `AudioSource` vào từng zombie.

| Nhóm | Trần | Luật khi đầy |
|---|---|---|
| Súng mình / khác | 4 / 8 | Cướp tiếng cũ nhất của cùng người bắn, fade 10 ms. Mỗi bot tối đa 2 |
| Va chạm | 6 | Tối đa 2 mỗi nhịp mỗi người bắn (shotgun có 9 `BulletImpact`), bỏ phần còn lại |
| Zombie, giọng lẻ | 8 | Đòn đánh > đánh động > chết > đau > rên |
| Zombie, bước chân và ngã | 4 | Bỏ con xa hơn |
| Zombie, đám đông | 3 | Cố định |
| Người sống sót | 5 | Gục và chết không bao giờ bị cướp |
| Thế giới + môi trường | 4 + 6 | Loop gần nhất |
| Nhạc, UI | 5 + 3 | – |

**150 zombie không thành 150 nguồn phát:**
1. **Giọng lẻ:** mỗi 0,25 s chọn trong tối đa 12 zombie gần nhất (dưới 25 m). Mỗi con nghỉ 4–9 s giữa hai tiếng rên; cả bầy cách nhau ≥ 0,35 s.
2. **Đám đông:** mỗi 0,2 s chia zombie trong 45 m thành 2 cung (trước, sau so với hướng nhìn). Mỗi cung một `CrowdNear` đặt ở trọng tâm cung, âm lượng = `clamp01((n − 4) / 20)`. Zombie từ 45 m tới 90 m dùng chung một `CrowdFar`. Âm lượng và vị trí nội suy 0,5 s.
3. **Sự kiện dồn dập:** mỗi khung hình tối đa 3 tiếng zombie mới, xếp theo khoảng cách sau khi xét ưu tiên.

Hạn mức CPU đề nghị: dưới 0,3 ms/khung hình trên luồng chính với 150 zombie, không cấp phát GC mỗi khung hình.

## 5. Nhạc thích ứng
Sáu stem dài đúng 40 s (96 BPM, 16 nhịp, Rê ngũ cung). Năm stem trong trận bắt đầu cùng lúc bằng `PlayScheduled(AudioSettings.dspTime + 0.2)` và **chạy suốt trận**; chỉ âm lượng thay đổi nên luôn khớp phách. Không dùng `Play()` riêng lẻ, không dừng rồi phát lại từng stem.

| Trạng thái | Explore | Tension | HordeDrums | HordeStrings | Holdout |
|---|---|---|---|---|---|
| Khởi động, Nghỉ | 0.65 | 0 | 0 | 0 | 0 |
| Tích lũy | 0.57 | `teamIntensity` / 55, tối đa 0.8 | 0 | 0 | 0 |
| Cao trào (từ `HordeStarted`) | 0.2 | 0.5 | 1.0 | 0.8 | 0 |
| Cầm cự | 0 | 0.6 | 0.8, đợt cuối 1.0 | 0.6, đợt cuối 0.9 | 0.8 |
| Lên xe (`Boarding`) | 0 | 0.6 | 1.0 | 1.0 | 1.0 |
| Mình gục | giữ tỉ lệ, đã giảm theo mục 3 | | | | |

- Lấy pha từ `PacingChanged` (`Param` pha, `Value` teamIntensity) và `MatchState.Phase`. Tăng cường độ: ghép chéo 1 s bắt đầu ở đầu nhịp kế (`dspTime` chia 2,5 s). Giảm: 4 s.
- `HordeWarning`: phát `MUS_Stinger_Horde` ngay. Cú trống dứt rơi đúng giây thứ 3 = `hordeWarningSeconds`; đổi khóa đó thì phải dựng lại stinger.
- `RescueArrived`: `MUS_Stinger_Rescue`. `MatchEnded`: tắt stem trong 0,6 s, phát `MUS_Victory` hoặc `MUS_Defeat` theo `Param`; nền môi trường giữ ở 0.3.
- Menu: `MUS_Menu_Loop`, 0.8, vào 2 s, ra 1 s khi bấm "Chơi".

## 6. Cài đặt import
| Nhóm | Load Type | Nén | Ghi chú |
|---|---|---|---|
| `Weapons`, `Impacts`, `UI`, bước chân | Decompress On Load | ADPCM | Force To Mono tắt, tệp đã mono |
| Giọng, `World`, `SFX_*_Loop` | Compressed In Memory | Vorbis 0,7 | Vorbis của Unity giữ đúng số mẫu, vòng lặp vẫn liền |
| `MUS_*`, `AMB_*` | Streaming, Load In Background | Vorbis 0,6 | Tối đa 7 luồng stream; giật ổ đĩa thì chuyển sang Compressed In Memory |

Tắt Normalize ở mọi clip, nếu không cân mức gốc sẽ mất tác dụng.

## 7. Việc của kỹ sư ở lát 5
1. **Chỉ nhập 169 clip trong `processed/audio/`.** Cả 169 đã truy được về dòng "Được dùng" hoặc mục "Tự làm" trong sổ. Không nhập tệp âm thanh nào khác.
2. Chép `processed/audio/*` vào `Assets/GameZombie/Audio/`, giữ cây con. Đường dẫn trong sổ đã điền sẵn.
3. `AudioBuilder` (Editor): đặt import theo mục 6, tạo `CFG_Audio` ánh xạ sự kiện → clip, tầm, âm lượng, ưu tiên theo mục 2; ném lỗi khi thiếu clip. Thêm vào `BuildAll`.
4. `AudioBus`, `AudioPool`, `CombatAudio` (sự kiện), `ZombieAudio` (mục 4), `MusicDirector`, `AmbienceZones`, `UiAudio`. Chỉ đọc `IMatchView` và `GameplayEventRaised`; bỏ đăng ký ở `OnDisable`.
5. Nối `masterVolume` với `SettingsStore`; phát `SFX_UI_VolumeTest` khi nhả thanh trượt.
6. Xử lý ngắt thao tác: gục, chết, đổi súng, tạm dừng, chơi lại phải dừng mọi loop đang gắn với người đó.
7. Test: không ném lỗi khi thiếu thiết bị âm thanh (`-nographics`, `AudioSettings.driverCapabilities`); pool không vượt trần với 150 zombie; `PresentationIsolationTests` vẫn xanh khi bật và tắt âm.

## 8. Còn thiếu và cần nghe thử
| Thiếu | Tạm thời | Cách bổ sung |
|---|---|---|
| Tiếng người Việt: gọi đồng đội, kêu đau có lời, giọng nữ | Tiếng gằn nam không lời; nữ dùng hơi thở | Thu diễn viên, M5 |
| Không gian Việt Nam thật: ve, tắc kè, chó sủa xa, chợ, xe máy | Dế, nhỏ giọt, bạt sạp tổng hợp, một bản thu ve (Ấn Độ) | Tự thu bằng điện thoại ban đêm; hoặc người dùng tự tải từ Freesound (CC0, BY) |
| Bước chân theo mặt nền (tôn, nước, gạch) | Chỉ có đá, bê tông | Thu khi có vật liệu mặt nền ở G4 |
| Thư viện SFX phong phú hơn | – | BigSoundBank là CC0 nhưng cấm công cụ tự động tải. Người dùng có thể tải gói zip bằng tài khoản miễn phí |

Clip **tổng hợp hoàn toàn, xem là tạm** nếu nghe không đạt: va chạm bê tông, hơi thở, tiếng ù khi gục, vải băng bó, bộ đàm, neon, dế.

Nghe trước tiên, theo thứ tự: súng trường bắn liên thanh 30 viên; tiếng hú báo bầy (có rõ hướng không); đòn zombie sau lưng khi đang bắn; loop cổng chạy 30 s; loop còi trong 150 s cầm cự (dễ gây mệt, hạ xuống 0.35 nếu cần); chuyển nhạc Tích lũy → Cao trào.

## 9. Nguồn và dựng lại
```
python -I tools/fetch-assets.py            tải nguồn theo kê khai
python -I tools/audio/build.py [chuỗi]     dựng SFX và AMB (cần giải nén nguồn OpenGameArt vào .tmp/asset-staging/extracted/opengameart/<gói>/)
python -I tools/audio/music.py             dựng nhạc
python -I tools/audio/levels.py            kiểm mức giữa các tiếng theo hằng số trong mã, sau mỗi lần chỉnh âm lượng
python -I tools/audio/check.py             kiểm định dạng, đỉnh, điểm nối, độ dài
```
Cùng nguồn và cùng seed cho ra cùng tệp. Wikimedia giới hạn tốc độ: gặp lỗi 429 thì chờ 10 phút rồi chạy lại với `--jobs 1`.

**Nên có người mở lại sáu trang trước khi phát hành (khoảng 5 phút).** Các dòng này "Được dùng" dựa trên bản ghi trang nguồn ngày 2026-12-25 ở `docs/licenses/`: tác giả, nhãn CC0, ghi chú bản quyền. Bản ghi không phải ảnh chụp trang, và chỉ TPA-105 kèm toàn văn giấy phép. `robots.txt` của opengameart.org cấm tác tử AI nên công cụ không được mở lại:
- TPA-101 https://opengameart.org/content/the-free-firearm-sound-library
- TPA-103 https://opengameart.org/content/shotgun-reload-sound-effects
- TPA-104 https://opengameart.org/content/gun-reload-sounds
- TPA-105 https://opengameart.org/content/undead-moans (gói có kèm toàn văn CC0)
- TPA-106 https://opengameart.org/content/hungry-ghoul
- TPA-114 https://opengameart.org/content/fantozzis-footsteps-grasssand-stone

**TPA-102 đã gỡ:** trang ghi CC0 nhưng tệp trong gói ghi CC BY 3.0, © 2009 Vincent Sevedge.

Nếu một trang không còn ghi CC0: đổi dòng đó thành "Đã gỡ" và dựng lại các clip dùng nó. TPA-101 ảnh hưởng mọi tiếng súng; TPA-103, TPA-104 tiếng nạp đạn; TPA-105, TPA-106 giọng zombie; TPA-114 bước chân.

**Bản quyền nguồn Commons:** 40 tệp, 31 tệp CC BY phải hiện trên màn ghi công (cột `Dòng ghi công` trong sổ).
