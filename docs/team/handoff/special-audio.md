# Tiếng M3 lát 1: zombie đặc biệt, còi, thẻ

- 22 clip, 14 nhóm, 5 MB: `.tmp/audio/special/clips/` (cùng cây con với `Assets/GameZombie/Audio/`). Script: `tools/audio/special.py`.
- Nghe thử: `.tmp/audio/special/special-preview.wav`; mốc giờ in ra khi chạy `python -I tools/audio/special.py --preview`. Từng tiếng ở xa rồi ở 6 m, trên nền ngõ và bầy zombie.
- Kiểm: `check.py .tmp/audio/special/clips` 22 tệp, 0 lỗi. Rít loa: đỉnh −8,5 dBFS, dải 3–4 kHz thấp hơn tổng 45 dB. CHƯA có người nghe, chưa đo trong game.
- `03-architecture.md` chưa có lúc viết: tên tệp là tạm. Đổi tên trong `special.py` (hàm `@clip` và `TABLE`); hạt giống tính từ tên nên đổi tên làm biến thể khác đi chút ít.

## Bảng đề xuất cho AudioBuilder
"/nền" là mức tính được ở khoảng cách phải nghe ra, so với nền −38,5 dB (`special.py --report`); âm 2D so tại tai. Chưa tính tường che.

| Clip | Bus | VoiceGroup | min / max m | Âm lượng | Ưu tiên | Nghe ra ở | /nền dB | Khi nào phát |
|---|---|---|---|---|---|---|---|---|
| `Specials/SFX_Helmet_Breath_Loop` | Zombies | `Free` (loop, tự giới hạn số lượng) | 12 / 70 | 1.0 | 45 | 40 m | +3,5 | còn mũ, còn sống; chỉ 2 con gần nhất; dừng fade 0,08 s khi rơi mũ. Sau đó dùng tiếng zombie thường |
| `Specials/SFX_Helmet_Hit` | Impacts | Impacts | 6 / 60 | 1.0 | 60 | 30 m | +5,1 | đạn vào đầu lúc còn mũ (thay `ImpactHead`, không phát `HitHead`) |
| `Specials/SFX_Helmet_Drop` | World | World | 5 / 45 | 0.9 | 70 | 20 m | +4,3 | sự kiện rơi mũ, đặt tại chỗ mũ chạm đất |
| `Specials/SFX_KeoKeo_Music_Loop` | Zombies | `Free` (loop, tự giới hạn số lượng) | 14 / 95 | 0.8 | 30 | 50 m | +6,5 | từ lúc sinh tới khi loa nổ hoặc chết; bắt đầu ở vị trí ngẫu nhiên trong bài |
| `Specials/SFX_KeoKeo_Screech` | Zombies | ZombieVoice | 10 / 80 | 0.9 | 8 | 40 m | +7,7 | loa nổ; dừng nhạc fade 0,02 s; chỉ hạ `Music` 4 dB trong 1 s (tiếng rít nằm ở bus `Zombies`) |
| `Specials/SFX_KeoKeo_SpeakerDie` | Zombies | ZombieVoice | 8 / 50 | 0.8 | 60 | 25 m | +4,8 | loa nổ, trễ 1,0 s; cũng dùng khi nó chết lúc loa còn (không kèm rít) |
| `Specials/SFX_Mannequin_Step` | Zombies | ZombieVoice | 10 / 65 | 1.0 | 45 | 40 m | +7,5 | mỗi 2,6 m đi được (0,5 s ở 5,2 m/s); đứng im thì im lặng hẳn |
| `Specials/SFX_Mannequin_Crack` | Impacts | Impacts | 6 / 60 | 1.0 | 40 | 30 m | +5,1 | bị đẩy, vỏ nứt |
| `Specials/SFX_Mannequin_Windup` | Zombies | ZombieVoice | 8 / 50 | 1.0 | 5 | 20 m | +12,7 | đúng lúc bắt đầu báo đòn; cú gãy ở 0,42 s, vồ ở 0,5 s. Nhắm vào mình: nhóm `Free`, như `ZombieAttack` |
| `Survivors/SFX_Whistle` | Voices | Survivors | 6 / 60 | 0.8 | 25 | 28 m | +5,2 | phím T; mình 2D hệ số 0,6, người khác 3D |
| `World/SFX_Card_Locker` | World | World | 3 / 20 | 0.8 | 60 | 8 m | +5,7 | tủ đồ mở |
| `UI/SFX_UI_CardDeal` | UI | Free | 2D | 1.0 | 20 | – | +10,6 | bảng 3 lá hiện ra; lá lật ở 0 / 0,14 / 0,28 s |
| `UI/SFX_UI_CardPick` | UI | Free | 2D | 1.0 | 20 | – | +12,7 | chọn thẻ cá nhân |
| `UI/SFX_UI_CardTeam` | UI | Free | 2D | 1.0 | 20 | – | +14,7 | thẻ đội được chốt |

## Lưu ý khi nối
- `AudioBuilder` ném lỗi với clip không có dòng trong `Table()`: chép tệp và thêm dòng, thêm `AudioCue` trong cùng một lần sửa.
- `AudioCue` là enum lưu bằng số trong `CFG_Audio`: thêm giá trị mới xong phải dựng lại `CFG_Audio`.
- `CombatAudio` so `cue > _confirm` theo thứ tự enum: đừng chèn giá trị mới vào giữa `HitBody`, `HitHead`, `HitKill`.
- Zombie đặc biệt không được phát `ZombieIdle`, `ZombieStep` và không tính vào `Crowd`, nếu không tiếng riêng sẽ bị lẫn. Riêng Nón Bảo Hiểm vẫn có bước chân thường.
- Ông Gác (lát sau) phải dùng còi khác hẳn: một hơi dài 1,5 s, trầm hơn. Còi người chơi là các hơi ngắn khoảng 2,3–2,4 kHz.

## Độ khác nhau (phổ 1/3 bát độ, trung bình dB mỗi dải; tôi lấy dưới 4 là dễ lẫn)
- Gần nhau nhất: Windup / bước chân zombie thường 4,0; Helmet_Hit / Helmet_Drop 4,3 (cùng cái mũ, chấp nhận); Helmet_Hit / bầy gần 4,3; Mannequin Step / Windup 4,5 (cùng con, chấp nhận).
- Nhạc Kẹo Kéo liên tục, bước Ma-nơ-canh là từng cú gõ, hơi thở Nón Bảo Hiểm có nhịp: khác cả về nhịp. Đây là số đo máy, chưa phải bằng chứng người chơi phân biệt được.

## Dự thảo dòng sổ (bảng "Tự làm"; chỉ thêm khi chép vào Assets)
Không có nguồn bên thứ ba, không cần dòng TPA. Nhạc Kẹo Kéo do script soạn, không dựa trên bài nào; chưa đối chiếu với kho bài hát.

| Assets/GameZombie/Audio/Specials/SFX_Helmet_Breath_Loop.wav | tools/audio/special.py | 2026-12-26 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Specials/SFX_Helmet_Drop.wav | tools/audio/special.py | 2026-12-26 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Specials/SFX_Helmet_Hit_01.wav | tools/audio/special.py | 2026-12-26 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Specials/SFX_Helmet_Hit_02.wav | tools/audio/special.py | 2026-12-26 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Specials/SFX_Helmet_Hit_03.wav | tools/audio/special.py | 2026-12-26 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Specials/SFX_KeoKeo_Music_Loop.wav | tools/audio/special.py | 2026-12-26 | Nhạc và âm tổng hợp; giai điệu và script do Claude viết, không mẫu thu |
| Assets/GameZombie/Audio/Specials/SFX_KeoKeo_Screech.wav | tools/audio/special.py | 2026-12-26 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Specials/SFX_KeoKeo_SpeakerDie.wav | tools/audio/special.py | 2026-12-26 | Nhạc và âm tổng hợp; giai điệu và script do Claude viết, không mẫu thu |
| Assets/GameZombie/Audio/Specials/SFX_Mannequin_Crack_01.wav | tools/audio/special.py | 2026-12-26 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Specials/SFX_Mannequin_Crack_02.wav | tools/audio/special.py | 2026-12-26 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Specials/SFX_Mannequin_Step_01.wav | tools/audio/special.py | 2026-12-26 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Specials/SFX_Mannequin_Step_02.wav | tools/audio/special.py | 2026-12-26 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Specials/SFX_Mannequin_Step_03.wav | tools/audio/special.py | 2026-12-26 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Specials/SFX_Mannequin_Step_04.wav | tools/audio/special.py | 2026-12-26 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Specials/SFX_Mannequin_Windup.wav | tools/audio/special.py | 2026-12-26 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Survivors/SFX_Whistle_01.wav | tools/audio/special.py | 2026-12-26 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Survivors/SFX_Whistle_02.wav | tools/audio/special.py | 2026-12-26 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Survivors/SFX_Whistle_03.wav | tools/audio/special.py | 2026-12-26 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/UI/SFX_UI_CardDeal.wav | tools/audio/special.py | 2026-12-26 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/UI/SFX_UI_CardPick.wav | tools/audio/special.py | 2026-12-26 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/UI/SFX_UI_CardTeam.wav | tools/audio/special.py | 2026-12-26 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/World/SFX_Card_Locker.wav | tools/audio/special.py | 2026-12-26 | Không có mẫu thu; script do Claude viết |

SPECIAL AUDIO SẴN SÀNG
