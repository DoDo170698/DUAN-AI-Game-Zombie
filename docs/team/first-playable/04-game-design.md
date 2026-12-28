# Thiết kế game M1: 1 người thật + 5 bot đấu bầy zombie
Ngày: 2026-12-25. Dựa trên `01-requirements.md` (BR/AC). Mọi số là **giá trị khởi điểm, chưa qua chơi thử**; tech lead đưa vào ScriptableObject theo nhóm ghi ở tiêu đề mục.
Quy ước: khóa camelCase; số trong `[ ]` là khoảng chỉnh an toàn; ô có nhiều khóa ngăn bằng " / " thì giá trị, đơn vị, khoảng theo cùng thứ tự; bảng khóa đọc từ trái sang phải; góc tản là **nửa góc** hình nón; mọi mục phải có trong M1, trừ các mục **[P2]** ở 11.4.

**Trụ cột**
1. **Bắn đã tay**: mỗi phát trúng có phản hồi ngay; bắn đầu luôn đáng công.
2. **Sáu người mới sống**: bot giữ được sườn, nhưng người thật quyết định đi đâu, khi nào, cứu ai.
3. **Căng rồi thở**: luôn có đoạn nghỉ để nạp đạn, băng bó, nhặt đồ, và người chơi cảm nhận được nó.
## 1. Vòng lặp lõi
Mỗi 10 giây: phát hiện → chọn mục tiêu → bắn/đẩy → nạp. Mỗi 2 phút: tích lũy → bầy lớn → nghỉ và nhặt đồ. Cả trận: đi tới bến xe, gọi cứu hộ, cầm cự.
| Đoạn | Thời gian dự kiến | Người chơi làm gì | Cảm xúc |
|---|---|---|---|
| Mở đầu, sân xuất phát | 0:00–0:45 | Thử di chuyển, bắn vài zombie lang thang | Tò mò, an toàn |
| Hẻm, bầy 1, cổng 1 | 0:45–3:00 | Đi hẻm hẹp, vào nhà nhặt đồ, mở cổng cuốn | Dè chừng, rồi "đội mình bắn được" |
| Sân chợ, bầy 2 | 3:00–5:00 | Chỗ rộng, nhiều hướng; dựa sạp chống bầy | Choáng, phải xoay sở |
| Nhà xuyên/hẻm phụ, bầy 3, cổng 2 | 5:00–6:30 | Giữ hành lang trong lúc cổng mở | Dồn ép, tiết kiệm đạn |
| Kích hoạt cứu hộ | khoảng 6:30 | Nhặt đồ, chọn thời điểm bấm bộ đàm | Hồi hộp, tự quyết |
| Cầm cự | 6:30–9:00 | Năm đợt bầy, đợt cuối lớn nhất | Cao trào |
| Lên xe | 9:00–9:30 | Cứu người gục, vào vùng cứu hộ | Hoảng, rồi nhẹ nhõm |

Chạy thẳng không làm trận ngắn dưới 8 phút: gọi cứu hộ càng sớm thì cầm cự càng lâu (mục 7).
## 2. Nhân vật sống sót — `SurvivorConfig`
| Khóa | Mặc định | Ghi chú | Khóa | Mặc định | Ghi chú |
|---|---|---|---|---|---|
| maxHealth | 100 HP [80–150] | Người thật và bot như nhau; không tự hồi máu | walkSpeed | 4.0 m/s [3.5–4.5] |  |
| sprintSpeed | 6.0 m/s [5.5–6.5] | Chỉ khi tiến; không bắn, ngắm, nạp khi chạy. Không có thể lực | adsMoveSpeed | 2.4 m/s [2–3] |  |
| crouchSpeed | 2.0 m/s [1.5–2.5] |  | backpedalMultiplier | 0.8 hệ số [0.7–1] | Chống vừa lùi vừa bắn vô hạn |
| moveAcceleration | 40 m/s² [25–60] |  | airControlMultiplier | 0.4 hệ số [0.2–0.6] |  |
| jumpHeight | 0.8 m [0.7–0.9] | Thấp hơn sạp 1.2 m để không trèo lên chỗ zombie không tới | gravity | 20 m/s² [15–25] |  |
| capsuleHeight / capsuleRadius | 1.8 / 0.35 m |  | crouchCapsuleHeight | 1.2 m |  |
| eyeHeight / crouchEyeHeight | 1.65 / 1.0 m |  | stepOffset | 0.3 m |  |
| baseFieldOfView | 60 độ dọc | Cũng dùng để xét zombie sinh ngoài tầm nhìn (BR-15), nên không phải khóa hiển thị. Tỉ lệ khung nhìn cố định ở `TechConfig.spawnViewAspect` |  |  |  |
| interactRange | 1.8 m [1.5–2.2] | Cứu, nhặt, công tắc, bộ đàm | interactCancelRange | 2.5 m [2–3] | Xa hơn thì hủy cứu/băng bó |
| footstepNoiseRadius / sprintNoiseRadius | 6 / 12 m [0–15] | Nguồn ồn không phải súng (BR-14); đi ngồi không phát | footstepNoiseInterval | 0.5 s [0.3–1] |  |

**Đẩy lùi**: đẩy quạt trước mặt; dùng được cả khi đang nạp và không ngắt nạp. Đối trọng: không gây sát thương, có hồi chiêu. Chỉ người Khỏe đẩy được; chọn zombie gần nhất trước và phải thấy nó; choáng do đẩy bỏ qua `staggerCooldown`; đang giữ thao tác (cứu, băng, công tắc) mà đẩy thì hủy thao tác đó.
| Khóa | Mặc định | Khóa | Mặc định |
|---|---|---|---|
| shoveRange / shoveArc | 1.8 / 90 (m / độ) [1.5–2.2 / 60–120] | shoveMaxTargets | 4 zombie [2–6] |
| shoveKnockback / shoveStunSeconds | 1.5 / 0.8 (m / s) [1–2 / 0.5–1.2] | shoveCooldown | 1.0 s [0.8–1.5] |

**Gục và cứu** (BR-05…BR-08). Không bò được. Chỉ dùng súng lục; người gục là một ụ súng yếu, không phải người xem.
| Khóa | Mặc định | Ghi chú | Khóa | Mặc định | Ghi chú |
|---|---|---|---|---|---|
| downedBleedOutSeconds | 40 s [30–60] | "Thời gian chờ cứu" của BR-06; thay cho máu rỉ | downedRepeatPenaltySeconds | 8 s [0–10] | Mỗi lần gục sau ngắn hơn lần trước |
| downedMinBleedOutSeconds | 20 s [15–30] | Sàn của phép trừ trên | downedHitTimePenalty | 3 s/đòn [1–5] | Zombie đánh người gục |
| downedSpreadMultiplier | 1.5 hệ số [1–2] |  | downedEyeHeight | 0.6 m |  |
| reviveSeconds | 4.0 s [3–6] | Đang cứu: thời gian chờ **dừng hẳn**, kể cả khi bị đánh | revivedHealth | 35 HP [25–50] |  |
| reviveInvulnerableSeconds | 1.5 s [1–2.5] | Chỉ người vừa được cứu; người cứu không được bảo vệ |  |  |  |

**Vật phẩm mang theo**
| Khóa | Mặc định | Ghi chú | Khóa | Mặc định | Ghi chú |
|---|---|---|---|---|---|
| medkitCarryMax / startMedkits | 1 / 1 túi [1–2 / 0–1] |  | medkitHealAmount | 60 HP [40–80] | Không vượt maxHealth |
| medkitUseSeconds | 3.0 s [2–4] | Giữ phím; buông thì hủy, không mất túi. Bị đánh không hủy | medkitMoveMultiplier | 0.5 hệ số [0–0.7] | Không bắn khi đang băng |
| medkitMinMissingHealth | 10 HP [1–30] | Thiếu ít hơn mức này thì không băng được, tránh phí túi | ammoBoxRifleRounds / ammoBoxShotgunShells | 90 / 24 viên [60–120 / 16–32] | Cho súng chính, không vượt trần; đầy thì không nhặt được |

**Phím**: WASD đi, Shift chạy, Space nhảy, Ctrl ngồi (giữ), chuột trái bắn, chuột phải ngắm (bấm bật, bấm lại tắt), R nạp, 1/2/cuộn chuột đổi súng, F đẩy, E tương tác (giữ để cứu; nhìn đồng đội bị thương và giữ để băng cho họ bằng túi của mình), 4 tự băng (giữ), Esc tạm dừng. Ngồi: vướng trần thì chưa đứng dậy; ngồi và ngắm cùng lúc lấy tốc độ nhỏ hơn. Ngắm, bắn, nạp thắng chạy: đang làm thì nút chạy không có tác dụng.
## 3. Vũ khí — `WeaponConfig` (mỗi súng một asset)
Người thật chọn súng chính ở menu: "Súng trường" (mặc định) hoặc "Shotgun". Bot: 3 súng trường, 2 shotgun (`botRifleCount` = 3, `botShotgunCount` = 2). Tất cả là hitscan.
| Khóa | Đơn vị | Súng lục | Súng trường | Shotgun |
|---|---|---|---|---|
| fireMode | – | từng phát | tự động | từng phát |
| damage (mỗi viên) | HP | 26 | 34 | 18 |
| pelletsPerShot | viên | 1 | 1 | 9 |
| headMultiplier | hệ số | 4.0 | 3.0 | 1.5 |
| roundsPerMinute | phát/phút | 300 | 600 | 75 |
| magazineSize | viên | 15 | 30 | 8 |
| reserveStart / reserveMax | viên | vô hạn | 180 / 180 | 40 / 40 |
| reloadSeconds | s | 1.5 | 2.2 | theo từng viên |
| reloadStartSeconds / reloadPerShellSeconds | s | – | – | 0.4 / 0.45 (bắn để ngắt) |
| equipSeconds / adsSeconds | s | 0.35 / 0.15 | 0.5 / 0.2 | 0.5 / 0.2 |
| spreadStand | độ | 1.0 | 1.5 | 3.2 |
| spreadMove | độ | 2.0 | 2.8 | 3.8 |
| spreadAds | độ | 0.2 | 0.25 | 2.4 |
| spreadAir | độ | 4.0 | 5.0 | 5.0 |
| spreadCrouchMultiplier | hệ số | 0.8 | 0.8 | 0.9 |
| spreadBloomPerShot / spreadBloomMax | độ | 0.4 / 1.2 | 0.35 / 1.5 | 0.9 / 1.2 |
| spreadBloomRecovery | độ/s | 1.2 | 2 | 0.8 |
| recoilPitch (mỗi phát) | độ | 1.2 | 1.0 | 4.5 |
| recoilYawRange (±) | độ | 0.3 | 0.25 | 0.6 |
| recoilRecoverySpeed / recoilMaxPitch | (độ/s) / độ | 3.5 / 5 | 5 / 6 | 4.5 / 7 |
| recoilAdsMultiplier | hệ số | 0.7 | 0.7 | 0.85 |
| falloffStart / falloffEnd / maxRange | m | 15 / 40 / 80 | 25 / 60 / 120 | 8 / 22 / 40 |
| falloffMinMultiplier | hệ số | 0.6 | 0.7 | 0.3 |
| penetrationCount (thêm) / penetrationDamageMultiplier | mục tiêu / hệ số | 0 / – | 1 / 0.5 | 1 / 0.6 |
| noiseRadius | m | 30 | 45 | 50 |

- Suy giảm tuyến tính từ `falloffStart` đến `falloffEnd`, sau đó giữ mức tối thiểu. Đạn không xuyên tường.
- Đạn **đi xuyên đồng đội**, không gây sát thương, không tính là một lần xuyên (BR-11).
- Nút bắn được nhớ trước `fireInputBufferSeconds` = 0.1 s. Hết băng mà bấm bắn: kêu "cạch" rồi tự nạp nếu còn đạn (`autoReloadOnEmpty` = true). Hai khóa này thuộc `SurvivorConfig`.
- Góc tản và giật ngang lấy từ seed của trận (BR-04).

**Kiểm giật và nở tâm khi giữ cò.** Hồi chạy liên tục, cả giữa hai phát. Với nhịp bắn `T = 60 / roundsPerMinute`, mỗi phát tích thêm `net = tích mỗi phát − tốc độ hồi × T`; **bắt buộc net > 0**. Phát chạm trần: `n = 1 + ceil((trần − tích) / net)`; hồi hết sau khi nhả: `trần / tốc độ hồi`. Súng từng phát tính theo bấm nhanh nhất. Ngắm nhân giật (không nhân nở tâm) với `recoilAdsMultiplier`.
| Kiểm | Súng lục (T = 0.2 s) | Súng trường (T = 0.1 s) | Shotgun (T = 0.8 s) |
|---|---|---|---|
| Giật, không ngắm: net → chạm trần | 1.2 − 0.7 = 0.5° → phát 9 (1.6 s) | 1.0 − 0.5 = 0.5° → phát 11 (1.0 s) | 4.5 − 3.6 = 0.9° → phát 4 (2.4 s) |
| Giật, khi ngắm: net → chạm trần | 0.14° → hết băng ở khoảng 2.8° | 0.2° → phát 28 (2.7 s) | 0.225° → hết băng ở khoảng 5.4° |
| Nở tâm: net → chạm trần | 0.4 − 0.24 = 0.16° → phát 8 (1.4 s) | 0.35 − 0.2 = 0.15° → phát 9 (0.8 s) | 0.9 − 0.64 = 0.26° → phát 3 (1.6 s) |
| Hồi hết từ trần: giật / nở tâm | 1.43 / 1.25 s | 1.2 / 0.75 s | 1.56 / 1.5 s |

Ngắm và bắn loạt ngắn là cách kiểm soát giật: ngắm bằng súng lục hoặc shotgun không chạm trần trong một băng là chủ ý. Loạt 3–5 phát của bot vẫn nằm trong dải trúng ở mục 6.3.

**TTK mong đợi lên zombie 100 HP** (mọi viên trúng, tính từ phát đầu):
| Tình huống | Súng lục | Súng trường | Shotgun |
|---|---|---|---|
| Thân, tầm gần | 4 phát / 0.60 s | 3 phát / 0.20 s | 1 phát nếu trúng ≥ 6/9 viên |
| Đầu, tầm gần | 1 phát | 1 phát | 1 phát (≥ 4/9 viên vào đầu) |
| Thân, từ `falloffEnd` | 7 phát / 1.20 s | 5 phát / 0.40 s | 3 phát / 1.60 s |
| Đầu, từ `falloffEnd` | 2 phát / 0.20 s | 2 phát / 0.10 s | – |

Vai trò: súng trường linh hoạt nhưng tốn đạn; shotgun giữ nút thắt; súng lục không bao giờ hết đạn và thưởng cho người bắn đầu giỏi.
## 4. Zombie thường — `ZombieConfig`
| Khóa | Mặc định | Ghi chú | Khóa | Mặc định | Ghi chú |
|---|---|---|---|---|---|
| zombieHealth | 100 HP [80–130] | Không đổi theo thời gian, giữ TTK dễ học | bodyHitRadius / headHitRadius | 0.30 / 0.16 m [– / 0.14–0.2] | Đầu hơi lớn hơn hình để dễ chịu |
| wanderSpeed | 0.8 m/s [0.5–1.2] |  | chaseSpeed | 4.4 m/s [3.8–4.8] | Nhân với biến thể và `speedMultiplier` mục 5 |
| chaseSpeedCap | 5.6 m/s [< sprintSpeed] | Người chơi luôn chạy thoát được khi thẳng đường | variantSpeedMultipliers | 0.8 / 1.0 / 1.2 hệ số [0.7–1.3] | Chậm / thường / nhanh |
| variantWeights | 25 / 55 / 20 % | Hình dáng khác nhau để đọc được tốc độ | attackDamage | 10 HP [6–15] |  |
| attackWindupSeconds | 0.45 s [0.3–0.7] | Vung tay rõ; đẩy hoặc khựng thì ngắt đòn | attackIntervalSeconds | 1.5 s [1.2–2] | Từ đòn này đến đòn kế, gồm cả vung tay |
| attackStartRange / attackHitRange | 1.4 / 1.8 m [1.2–2] | Lúc đòn rơi mà ngoài attackHitRange là trượt | maxAttackersPerTarget | 4 zombie [3–6] | Bốn con đánh đều: người 100 HP trụ khoảng 4 s |
| visionRange / visionAngle | 25 / 120 (m / độ) [18–35 / 90–160] | Phải không bị che | visionConfirmSeconds | 0.4 s [0.2–0.8] |  |
| proximityDetectRange | 4 m [2–6] | Không cần hướng nhìn, vẫn cần không bị che | hearingMultiplier | 1.0 hệ số [0.5–1.5] | Nhân với bán kính của nguồn ồn |
| retargetInterval | 1.0 s [0.5–2] | Chọn người gần nhất theo **khoảng cách thẳng** trong số người đang thấy hoặc nghe được; bỏ người không có đường đi trọn vẹn | retargetHysteresis | 3 m [1–5] | Chỉ đổi khi mục tiêu mới gần hơn chừng này |
| downedTargetDistancePenalty | 6 m [0–12] | Ưu tiên người Khỏe hơn người gục | searchSeconds | 8 s [5–15] | Tìm quanh vị trí biết cuối cùng rồi lang thang |
| hitSlowMultiplier / hitSlowSeconds | 0.7 / 0.2 (hệ số / s) | Mọi phát trúng | staggerDamageThreshold / staggerWindowSeconds | 50 / 0.2 (HP / s) [40–80] | Tổng sát thương trong cửa sổ đủ ngưỡng thì khựng |
| staggerSeconds / staggerCooldown | 0.4 / 1.0 s [0.2–0.6 / 0.6–2] | Trúng đầu mà chưa chết thì luôn khựng | shotgunKnockback | 0.8 m [0–1.5] |  |
| corpseSeconds / corpseFadeSeconds | 6 / 1 s [3–10] | Xác không va chạm, không tính là zombie sống | corpseMax | 40 xác [20–60] | Vượt thì xóa xác cũ nhất |
| stuckRepathSeconds | 3 s [2–5] | Đang đuổi mà đi < stuckMoveThreshold: tìm đường lại (AC-20) | stuckRemoveSeconds | 8 s [6–9] | Vẫn kẹt và không ai thấy: xóa, trả ngân sách |
| stuckMoveThreshold | 0.5 m [0.3–1] | Không áp dụng cho trạng thái "chờ lượt đánh" | waitCircleRadius | 2.5 m [2–4] | Hết suất đánh: chọn mục tiêu khác còn suất; không có thì đi vòng quanh ở bán kính này, không đứng yên |

**Không có chỗ đứng an toàn**: người đứng giữa hoặc trên đồ vật, cách nền đi được một khoảng hở, vẫn bị đánh. Zombie tới sát mép nền rồi bắt đầu đòn trong max(attackStartRange; khoảng hở + 0,25 m), trúng trong max(attackHitRange; khoảng hở + 0,5 m). Đích của bầy là điểm đi được nhìn thấy người đó, không phải điểm gần nhất (có thể nằm sau tường). Thêm sau lỗi QA ngày 26/12.

**Manh mối ban đầu của bầy**: zombie trong bầy khi sinh được ghi *một lần* vị trí người sống gần nhất làm "vị trí biết cuối cùng". Sau đó theo đúng BR-13, chỉ biết thêm nhờ nhìn và nghe.
## 5. Điều phối nhịp độ — `DirectorConfig`
### 5.1 Độ căng (0–100)
Mỗi người chưa chết có `intensity`, cập nhật mỗi `directorTickSeconds`:
- Tăng: `damageTaken × intensityPerDamage` + `min(số zombie đang đuổi trong intensityNearRadius × intensityPerNearZombie, intensityNearCap) × dt`. Khi gục: đặt bằng 100 và giữ đến lúc được cứu.
- Giảm: `intensityDecay × dt` nếu đã `intensityDecayDelay` giây không tăng.
- Đội: `teamIntensity = 0.5 × trung bình có trọng số + 0.5 × lớn nhất`. Trọng số là `intensityHumanWeight` hoặc `intensityBotWeight`; người chết bị loại.

| Khóa | Mặc định | Khóa | Mặc định |
|---|---|---|---|
| directorTickSeconds | 0.5 s [0.25–1] | intensityPerDamage | 1.0 điểm/HP [0.5–1.5] |
| intensityNearRadius | 8 m [6–12] | intensityPerNearZombie / intensityNearCap | 0.8 / 5 điểm/s [0.4–1.5 / 3–8] |
| intensityDecay / intensityDecayDelay | 5 / 3 (điểm/s / s) [3–8 / 2–5] | intensityHumanWeight / intensityBotWeight | 1.0 / 0.5 hệ số [1 / 0.3–1] |
| teamAverageShare / teamMaxShare | 0.5 / 0.5 hệ số [tổng = 1] |  |  |
### 5.2 Các pha
| Pha | Sinh gì | Kết thúc khi | Khóa (mặc định, s hoặc điểm) |
|---|---|---|---|
| Khởi động | Chỉ zombie lang thang đặt lúc đầu trận | Hết giờ | openingGraceSeconds = 25 |
| Tích lũy (`BuildUp`) | Nhóm nhỏ theo `buildUpRate` | Đã qua min và `teamIntensity` ≥ ngưỡng, hoặc tới max | buildUpMinSeconds = 40, buildUpMaxSeconds = 75, peakEnterIntensity = 55 |
| Cao trào (`Peak`) | Một bầy lớn `hordeSize`, cộng `buildUpRate × peakTrickleMultiplier` | Đã qua min và ≥ ngưỡng thoát liên tục peakExitHoldSeconds, hoặc tới max | peakMinSeconds = 15, peakMaxSeconds = 35, peakExitIntensity = 75, peakExitHoldSeconds = 3, peakTrickleMultiplier = 0.5 |
| Nghỉ (`Rest`) | Không sinh gì | Đã qua min và `teamIntensity` ≤ ngưỡng, hoặc tới max | restMinSeconds = 20, restMaxSeconds = 35, restExitIntensity = 25 |
| Cầm cự (`Holdout`) | Lịch riêng, mục 5.5 | Vùng cứu hộ đóng | – |

Mở cổng xin một Cao trào (`gateRequestsPeak` = true): đang Tích lũy thì chuyển ngay; đang Nghỉ thì đợi hết Nghỉ và bỏ qua Tích lũy; đang Cao trào thì không cộng thêm. Nhờ vậy không vi phạm BR-16.
### 5.3 Đường cong độ khó — `difficultyCurve`
Nội suy tuyến tính theo thời gian trận đã chơi (không tính tạm dừng).
| Phút | buildUpRate (zombie/s) | hordeSize (zombie) | maxAlive (zombie) | speedMultiplier (hệ số) |
|---|---|---|---|---|
| 0 | 0.30 | 16 | 35 | 0.90 |
| 2 | 0.45 | 24 | 50 | 0.95 |
| 4 | 0.60 | 32 | 65 | 1.00 |
| 6 | 0.75 | 40 | 80 | 1.05 |
| 9 | 0.90 | 50 | 95 | 1.10 |
| 12 | 1.20 | 65 | 120 | 1.15 |
| 15 trở đi | 1.60 | 80 | 140 | 1.20 |

Từ phút 12 độ khó dốc lên để trận không kéo dài vô hạn khi đội đứng yên.
### 5.4 Quy tắc sinh (BR-15, BR-17)
| Khóa | Mặc định | Ghi chú | Khóa | Mặc định | Ghi chú |
|---|---|---|---|---|---|
| hardMaxAlive | 150 zombie [≤ 150] | Chặn cuối, tính mọi zombie sống. `maxAlive` và `holdoutMaxAlive` không tính zombie lang thang ban đầu chưa bị đánh động | initialWanderers | 20 zombie [10–30] | Đặt trước khi trận chạy, rải khắp màn. Miễn điều kiện đường đi và khoảng cách max; vẫn giữ tầm nhìn và spawnMinDistance |
| spawnMinDistance | 18 m [15–25] | Tới **mọi** người sống, đường thẳng | spawnMaxDistance | 45 m [35–60] | Tới người sống gần nhất |
| spawnMaxPathLength | 80 m [60–120] | Đường đi phải trọn vẹn; cổng đóng là không có đường | spawnViewMarginDegrees | 10 độ [5–20] | Cộng quanh khung nhìn của người thật |
| botSpawnViewAngle | 100 độ [90–120] | Góc nhìn ngang của bot khi xét BR-15 | spawnVisibilityRays | 5 tia/điểm [3–7] | Dò nhiều chỗ: đầu, ngực, hai vai, chân. Đúng chỗ zombie sắp hiện ra hay biến mất thì nhìn kỹ bằng 34 điểm trải đều khắp thân, lề góc cộng thêm độ xoay của máy quay (bản 5.1); một tia thông là "bị thấy" |
| spawnGroupMin / spawnGroupMax | 3 / 6 zombie [1–8] | Nhóm nhỏ ở pha Tích lũy | hordeReleaseSeconds | 10 s [6–12] | Rải bầy, không hiện cùng lúc. hordeWarningSeconds + khóa này ≤ peakMinSeconds |
| hordeDirectionsMin / hordeDirectionsMax | 1 / 2 hướng [1–3] | Cầm cự dùng 2–3 | spawnWeightAhead / spawnWeightSide / spawnWeightBehind | 50 / 30 / 20 % | So với hướng tuyến chính |
| maxSpawnsPerSecond | 10 zombie/s [5–15] | Tránh giật khung hình | spawnBudgetCap | 40 zombie [20–60] | Chỉ giới hạn phần rải nhỏ bị hoãn; bầy và đợt cầm cự giữ đủ số đã ra lệnh. Vào Nghỉ thì xóa mọi phần còn hoãn |
| recycleDistance / recycleUnseenSeconds | 60 / 15 (m / s) [50–80 / 10–30] | Zombie quá xa, không ai thấy: xóa, trả ngân sách. Zombie lang thang ban đầu được miễn đến lần đầu bị đánh động | hordeWarningSeconds | 3 s [2–5] | Nhạc bầy vào sau tiếng hú chừng này (cú trống dứt). Đợt cuối của điểm giữ: tiếng hú báo trước khi con đầu tiên sinh |
| hordeArrivalSeconds | 9.5 s [6–12] | Tiếng hú vang lên khi con đầu của bầy còn cách người gần nhất chừng này theo đường đi (bản 5.1). Giờ sinh và chỗ sinh không đổi. Từ tiếng hú tới lúc thấy con đầu [ĐO, 120 chuyến]: trung vị 5,4 s, 90% ≤ 8,0 s; trước là 8,0 và 13,2 s | | | |

**Đánh động**: zombie bắt đầu đuổi, hoặc đi tới một nguồn ồn. Nghe ồn mà không có đường đi trọn vẹn tới đó (ví dụ sau cổng đóng) thì bỏ qua, vẫn lang thang và **chưa** tính là bị đánh động; nhờ vậy tiếng súng trong hẻm không làm zombie ở chợ dồn vào cổng rồi bị xóa vì kẹt.
### 5.5 Cầm cự — `HoldoutConfig`
| Khóa | Mặc định | Ghi chú | Khóa | Mặc định | Ghi chú |
|---|---|---|---|---|---|
| firstWaveDelay / waveInterval | 5 / 30 s [3–10 / 25–40] |  | waveBaseSize / waveSizeStep / waveSizeMax | 18 / 6 / 42 zombie | Đợt thứ i (từ 0): min(base + step × i, max) |
| waveSkipRemaining | 40 s [30–45] | Còn ít hơn thì không ra đợt thường | finalWaveRemaining / finalWaveSize | 25 / 48 (s / zombie) [20–35 / 36–70] | Đợt cuối, ba hướng, có tiếng hú báo trước |
| finalWaveWarningSeconds | 3 s [2–5] |  | holdoutTrickleRate | 0.5 zombie/s [0.3–0.8] |  |
| boardingTrickleRate | 0.8 zombie/s [0.5–1.2] | Lúc vùng cứu hộ mở | holdoutMaxAlive | 110 zombie [80–140] | Thay `maxAlive` |
| rescueNoiseRadius / rescueNoiseInterval | 120 / 5 (m / s) | Bộ đàm hú còi: nguồn ồn kéo cả màn về |  |  |  |

Với 150 s: đợt ở giây 5/35/65/95 (18, 24, 30, 36) và đợt cuối ở giây 125 (48) = 156, cộng rải khoảng 75.
Dự kiến cả trận 9–10 phút: đường đi khoảng 200, cầm cự và lên xe khoảng 255, tổng khoảng **450 zombie sinh ra**.

**Theo số người thật**: M1 **không điều chỉnh**; đội luôn 6 thân nên hỏa lực gần cố định. Để sẵn `humanCountSpawnMultiplier` = [1, 1, 1, 1, 1, 1] cho 1–6 người, chỉnh ở M2 khi có số đo thật.
## 6. Bot đồng đội — `BotConfig`
Nguyên tắc: bot giữ sườn và cứu người đáng tin, hỏa lực khoảng 60–80% một người chơi trung bình. Bot chịu cùng luật (BR-19), chỉ ra lệnh qua interface đầu vào.
### 6.1 Thứ tự ưu tiên (đánh giá mỗi `botThinkInterval`)
1. **Tự vệ**: zombie đang đuổi trong `botSelfDefenseRange`. Từ 2 con trở lên, hoặc băng rỗng: đẩy trước; còn lại thì bắn. Đang cứu thì chỉ bỏ dở nếu máu < `botReviveAbortHealth`.
2. **Cứu người gục**: bot có đường đi ngắn nhất nhận việc (người thật được cứu trước bot). Một bot cứu, tối đa `botReviveGuards` bot đứng canh và bắn. Người thật bắt đầu cứu thì bot nhường và chuyển sang canh.
3. **Bắn** zombie nhìn thấy trong tầm. Vẫn vừa bắn vừa di chuyển về chỗ bám.
4. **Hồi máu**, theo mục 6.4.
5. **Nhặt đồ**, theo mục 6.4.
6. **Bám đội**.

**Ngoại lệ dây neo**: vượt `botLeashDistance` thì bám đội đứng trên mức 3–5. Tự vệ và cứu người vẫn cao hơn.
### 6.2 Di chuyển
| Khóa | Mặc định | Ghi chú | Khóa | Mặc định | Ghi chú |
|---|---|---|---|---|---|
| botThinkInterval | 0.2 s [0.1–0.4] | Lệch pha giữa các bot | botFollowMin / botFollowMax | 3 / 8 m [2–4 / 6–10] | Trong khoảng này không cần đi |
| botSlotAngles | 60, −60, 120, −120, 180 độ | So với hướng nhìn của người thật; **không slot nào ở trước mặt** | botSlotRadius | 5 m [3–6] | Hẻm hẹp: lấy điểm đi được gần nhất, xếp hàng sau |
| botSlotRefreshDegrees | 45 độ [30–90] | Quay nhìn ít hơn thì slot không xoay theo | botSprintDistance | 12 m [10–15] |  |
| botLeashDistance | 25 m [20–30] | "Khoảng cách cấu hình" của AC-14 | botWarpAfterSeconds | 12 s [8–14] | Kẹt, hoặc vượt dây neo liên tục (BR-21). Phải < 15 |
| botWarpMinDistance / botWarpMaxDistance | 8 / 15 m | Cách người thật, ngoài mắt họ, không zombie trong botWarpClearRadius | botStuckMoveThreshold / botStuckSeconds | 0.5 / 2 (m / s) | Kẹt thì tìm đường lại |
| botPersonalSpace | 1.2 m [1–1.5] | Người thật đi tới gần: bot bước tránh, không chặn cửa | botLineOfFireClearance / botLineOfFireLength | 1.0 / 15 m | Vùng ống trước nòng người thật |
| botLineOfFireGrace | 0.3 s [0.2–0.6] | Đứng trong ống lâu hơn thì bước ngang ra | botSidestepDistance / botWarpClearRadius | 1.5 / 6 m |  |
| botAlertRange | 30 m [20–40] | Zombie đang đuổi, còn cách chừng này theo đường đi | botGazeMinSeconds / botGazeMaxSeconds | 2 / 5 s | Một hướng nhìn giữ bao lâu |
| botGazeTurnSpeed | 180 độ/s [90–300] | Quay đầu khi rảnh; ngắm bắn vẫn dùng botTurnSpeed | botGazeNear / botGazeFar | 2.5 / 12 m | Không nhìn vật cản gần hơn số đầu; chỗ trống tới số sau là đủ thoáng |

Bot đi theo người thật dùng `botSlotRefreshSeconds` = 3 s: hướng nhìn mới phải giữ đủ 3 s thì đội hình mới xoay theo (bản 5.1).

**Khi rảnh bot nhìn đâu** (bản 5.1, `BotGaze`), theo thứ tự:
1. Zombie đang đuổi trong `botAlertRange`: nhìn điểm xa nhất còn thấy trên đường chúng tới. Đứng khuất sau góc tường thì bước ra tối đa khoảng 4 m tới chỗ thấy đường đó, vẫn trong `botFollowMax`.
2. Trong phòng an toàn: nhìn đồng đội và cửa ra.
3. Còn lại: mỗi bot canh một cung (trước, hai bên, sau), đổi hướng mỗi 2–5 s, ưu tiên chỗ thoáng và đường đi tiếp.

Không nhìn vật cản gần hơn 2,5 m quá 1 giây. Đo trên 60 chuyến: thời gian đứng nhìn tường 20,6% → 1,4%.
### 6.3 Bắn
`targetScore = distanceWeight × (1 − d / tầm bắn) + các điểm cộng − crowdPenalty × số bot khác đang nhắm`. Chọn điểm cao nhất, đổi khi hơn `botTargetSwitchMargin`.
| Khóa | Mặc định | Ghi chú | Khóa | Mặc định | Ghi chú |
|---|---|---|---|---|---|
| distanceWeight | 50 điểm |  | attackingMeBonus / attackingHumanBonus / attackingDownedBonus | 40 / 35 / 30 điểm | Đang vung đòn hoặc cách mục tiêu đó < botThreatNearDistance |
| crowdPenalty | 12 điểm/bot [5–20] |  | botTargetSwitchMargin | 10 điểm [5–20] |  |
| botSelfDefenseRange | 2.5 m [2–3.5] |  | botReactionMin / botReactionMax | 0.35 / 0.60 s [0.2–1] | Từ lúc thấy đến phát đầu; ngẫu nhiên theo seed |
| botTurnSpeed | 300 độ/s [180–540] |  | botViewRange / botViewAngle | 40 / 120 (m / độ) | Nghe thấy zombie trong botHearingRange thì quay lại |
| botFireRangeRifle / botFireRangeShotgun / botFireRangePistol | 35 / 12 / 25 m | Người thật bắn không mở rộng tầm này | botAimSigma | 1.6 độ [1.1–2.3] | Sai số Gauss ngang và dọc, cộng độ tản khi ngắm của súng |
| botFirstShotSigmaMultiplier / botAimSettleSeconds | 1.8 / 0.6 (hệ số / s) | Mới đổi mục tiêu thì lệch nhiều hơn, giảm dần | botMovingSigmaMultiplier | 1.5 hệ số [1–2] |  |
| botHeadAimChance | 10 % [0–20] | Mỗi loạt; còn lại nhắm ngực | botBurstMin / botBurstMax | 3 / 5 phát | Súng trường |
| botBurstPauseMin / botBurstPauseMax | 0.25 / 0.45 s |  | botPistolInterval | 0.35 s [0.25–0.5] |  |
| botThreatNearDistance | 3 m |  | botHearingRange | 6 m |  |

Tỉ lệ trúng đo được phải nằm trong (súng trường, đứng yên, zombie đứng yên, sau khi ổn định ngắm):
| Khoảng cách | 5 m | 10 m | 20 m | 30 m |
|---|---|---|---|---|
| Bot | 85–100% | 55–75% | 22–38% | 8–20% |

Lệch khỏi dải thì chỉnh `botAimSigma`, không sửa sát thương.
### 6.4 Đạn, hồi máu, vật phẩm
| Khóa | Mặc định | Ghi chú | Khóa | Mặc định | Ghi chú |
|---|---|---|---|---|---|
| botTacticalReloadPercent / botTacticalReloadSafeRange | 40 / 10 (% / m) | Băng ≤ mức này và không có zombie trong tầm thì nạp. Băng rỗng: luôn nạp, trừ khi phải tự vệ (đẩy hoặc rút súng lục) | botSaveAmmoPercent | 15 % tổng đạn | Dưới mức này dùng súng lục nếu số zombie trong botDangerRadius < botSaveAmmoMaxZombies |
| botSeekAmmoPercent | 40 % dự trữ | Dưới mức này mới nhặt hộp đạn | botPickupRange | 12 m | Chỉ đi nhặt khi không có zombie đuổi trong botDangerRadius |
| botYieldRange | 15 m | Người thật cách vật phẩm trong tầm này và cũng thiếu: bot nhường, **không giới hạn thời gian** | humanNeedsAmmoPercent | 60 % dự trữ | Người thật "thiếu đạn" |
| botPickupDelay | 4 s | Chờ sau khi người thật vào botYieldRange, kể cả khi họ không thiếu | botHealSelfHealth | 40 HP | Và không có zombie trong botHealSafeRange |
| botHealSafeRange | 8 m |  | botHealHumanHealth / botHealHumanRange | 35 / 10 (HP / m) | Người thật máu thấp, **không có túi**, đứng trong tầm; bot có túi |
| botHealSelfFirstHealth | 25 HP | Máu bot dưới mức này thì tự băng trước | botHealBotHealth | 25 HP | Băng cho bot khác hết túi, khi bản thân ≥ botHealBotOwnHealth |
| botReviveMaxPath | 40 m |  | botReviveGuards | 2 bot |  |
| botReviveAbortHealth | 20 HP |  | botHealBotOwnHealth | 60 HP |  |
| botDangerRadius / botSaveAmmoMaxZombies | 10 / 3 (m / zombie) |  | botItemGazeRange | 3 m | Xem dòng dưới bảng |

Bot không có túi thì nhặt túi cứu thương, cùng luật nhường (người thật "thiếu" khi không mang túi). Bot không bao giờ lấy vật phẩm mà người thật đang nhìn vào trong `botItemGazeRange`.
### 6.5 Mục tiêu trận
| Khóa | Mặc định | Ghi chú | Khóa | Mặc định | Ghi chú |
|---|---|---|---|---|---|
| botHoldoutHumanRadius | 20 m | Người thật trong bán kính này quanh tâm vùng: bot giữ 5 điểm phòng thủ (mục 10). Ngoài ra: bám người thật | botBoardAtRemaining | 20 s | Vùng đã mở, còn chừng này: vào vùng, trừ bot đang cứu |
| botStopReviveRemaining | 8 s | Không bắt đầu cứu mới ở ngoài vùng nữa | botLeaderClearRadius | 4 m | Bot dẫn đường chỉ đi tiếp khi không có zombie đuổi trong tầm này và cả đội cũng ở trong tầm này. Đo 30 seed ngày 26/12: 12 m làm đội 6 bot chạy thẳng, gọi cứu hộ ở giây 112; 4 m là giây 280 |
| botLeaderMaxWaitSeconds | 12 s | Chờ lâu hơn thì vẫn đi | botLeaderReadyHealth | 50 HP trung bình | Trước khi bấm bộ đàm; chờ tối đa botLeaderMaxWaitSeconds |

Người thật còn sống (kể cả đang gục): bot không bấm cổng hay bộ đàm (BR-22). Người thật chết hoặc chế độ tự chơi: bot Khỏe có chỉ số nhỏ nhất làm **bot dẫn đường**, đi theo các mốc W ở mục 10, mở cổng và gọi cứu hộ; các bot khác bám nó.
## 7. Cứu hộ và vật phẩm — `RescueConfig`
Trình tự: giữ E ở bộ đàm → còi hú, đếm ngược → xe cứu hộ tới, vùng mở → vùng đóng, chốt kết quả.

`holdoutSeconds = clamp(rescueEarliestArrival − thời gian trận, holdoutMin, holdoutMax)`, tính **một lần** khi kích hoạt (AC-22).
| Khóa | Mặc định | Ghi chú | Khóa | Mặc định | Ghi chú |
|---|---|---|---|---|---|
| radioHoldSeconds | 2 s [1–4] | Buông thì về 0 | rescueEarliestArrival | 500 s [360–540] | Phút 8:20 |
| holdoutMin / holdoutMax | 150 / 210 s [90–180 / 180–300] | Tới sau phút 5:50: luôn 150 s. Trước 27/12 là 240 s: người chạy thẳng tới bộ đàm thắng 27–30 %, với 210 s là 45 % | rescueZoneRadius | 6 m [5–8] | Hình trụ cao rescueZoneHeight, hiện vòng trên đất từ lúc kích hoạt |
| boardingSeconds | 30 s [20–45] | Vùng mở; hết giờ thì đóng (BR-24) | boardingEarlyCloseSeconds | 3 s [2–5] | Mọi người chưa chết đều ở trong vùng và ít nhất một người Khỏe, liên tục: đóng sớm |
| gateHoldSeconds | 1.5 s [1–3] | Bấm công tắc cổng | gate1OpenSeconds / gate2OpenSeconds | 20 / 30 s [10–45] | Cổng cuốn lên dần, chỉ qua được khi mở xong; không đóng lại |
| gateNoiseRadius | 40 m [30–60] | Phát mỗi gateNoiseInterval trong lúc mở | mapMedkits / mapAmmoBoxes | 6 / 10 cái [4–8 / 8–14] | Không xuất hiện lại |
| gateNoiseInterval | 5 s [3–8] |  | rescueZoneHeight | 3 m |  |

Người gục **trong** vùng khi đóng được tính là được cứu; ngoài vùng là bị bỏ lại.
Cân đạn: đội có khoảng 225 mạng từ đạn súng chính lúc đầu, hộp đạn thêm khoảng 165; thiếu khoảng 60 so với 450 zombie. Phần thiếu do súng lục và bắn đầu bù, nên đạn đáng quý nhưng không ai bị tay trắng.
## 8. Cảm giác bắn — `GameFeelConfig`
Tất cả chỉ là hiển thị; **không đổi `Time.timeScale`**, không đổi trạng thái trận. Giật nòng (`recoil*`) và nở tâm (`spreadBloom*`) thuộc mục 3; các khóa dưới đây chỉ là rung thêm, tự tắt, không cộng dồn và không đổi hướng đạn. Nhân mọi độ rung với `cameraShakeScale` (0–1, mặc định 1).
| Sự kiện | Phản hồi | Khóa (mặc định, đơn vị) |
|---|---|---|
| Bắn | Chớp nòng, vệt đạn, súng giật lùi, rung nhẹ | muzzleFlashSeconds = 0.04 s, tracerSeconds = 0.06 s, weaponKickback = 0.05 m, fireShakePistol / fireShakeRifle / fireShakeShotgun = 0.15 / 0.12 / 0.6 độ, fireShakeSeconds = 0.1 s |
| Trúng thân | Dấu X trắng, tiếng "bụp", tia máu cách điệu | hitMarkerSeconds = 0.12 s |
| Trúng đầu | Dấu X vàng lớn hơn, tiếng đanh | headshotMarkerScale = 1.4 hệ số |
| Hạ gục | Dấu X đỏ, tiếng riêng, **khựng hình** ở súng và hoạt ảnh con bị hạ, xác văng theo hướng đạn | killMarkerSeconds = 0.25 s, killFreezeSeconds = 0.05 s, killFreezeCooldown = 0.15 s, corpseImpulse = 4 m/s, corpseImpulseShotgun = 7 m/s |
| Zombie bị trúng | Ánh đỏ sẫm rất nhẹ (không nháy trắng), giật thân về hướng đạn, máu | hitFlashSeconds = 0.06 s |
| Đẩy | Tay quét, rung, tiếng thụp nếu trúng | shoveShake = 0.4 độ |
| Bị đánh | Cung đỏ chỉ hướng, viền đỏ, camera giật, tiếng thở gấp | damageArcSeconds = 1.0 s, damageVignetteSeconds = 0.4 s, damageShake = 0.8 độ, damageShakeSeconds = 0.15 s |
| Máu thấp | Viền đỏ đập theo nhịp tim | lowHealthThreshold = 30 HP, heartbeatInterval = 0.9 s |
| Gục | Camera hạ và nghiêng, giảm màu, tiếng ù | downedCameraSeconds = 0.4 s, downedRoll = 12 độ, downedDesaturation = 60 % |
| Được cứu | Màu trở lại, tiếng hít mạnh | revivedFadeSeconds = 0.6 s |
| Ngắm | Thu góc nhìn | từ `baseFieldOfView` (mục 2) xuống adsFieldOfView = 48 độ dọc, adsSensitivityMultiplier = 0.75 hệ số |
| Bầy lớn tới | Tiếng hú xa từ hướng bầy, nhạc trống tạm | Thời gian: `hordeArrivalSeconds`, `hordeWarningSeconds` ở mục 5.4 |

Âm thanh ưu tiên: đòn zombie sau lưng và tiếng đồng đội gục luôn nghe được trên tiếng súng (`gunDuckingDb` = −4 dB trong `gunDuckingSeconds` = 0.3 s). Dấu trúng của **người thật** mới hiện; bot bắn trúng thì không.
## 9. HUD và lời hướng dẫn
Bố cục 1920×1080, chữ trắng viền đen. Trạng thái luôn có **hình hoặc chữ** ngoài màu. Khóa thuộc `HudConfig`.
| Khóa | Mặc định | Khóa | Mặc định |
|---|---|---|---|
| hudSafeMargin / hudMinFontSize | 48 / 20 px | damageArcRadius / damageArcMax | 140 / 4 (px / cung) |
| noticeMaxLines / noticeSeconds | 4 / 4 (dòng / s) | hintSeconds | 6 s |
| healthWarnThreshold | 60 HP (dưới 30: lowHealthThreshold) | ammoWarnPercent | 25 % băng |

| Phần tử | Vị trí | Trạng thái và chuỗi |
|---|---|---|
| Máu | Dưới trái | Thanh + "{hp}"; > 60 trắng, 30–60 vàng, < 30 đỏ nháy. Cạnh đó biểu tượng "Túi cứu thương ×{n}" |
| Đạn | Dưới phải | "{băng} / {dự trữ}", súng lục "{băng} / ∞"; tên "Súng lục", "Súng trường", "Shotgun". Băng ≤ 25%: vàng. "Đang nạp…", "Hết đạn" |
| Tâm ngắm | Giữa | Bốn vạch nở theo độ tản hiện tại; ẩn khi ngắm, còn chấm. Dấu trúng ở mục 8 |
| Hướng bị đánh | Quanh tâm | Cung đỏ |
| 5 đồng đội | Trái, giữa màn hình | Tên + thanh máu + biểu tượng: khỏe; "GỤC {s}s"; "Đang được cứu"; "Đã chết" (mờ, gạch) |
| Người gục | Trong không gian, ghim mép màn hình nếu khuất | "{tên} · {m} m", vòng thời gian còn lại |
| Mục tiêu | Trên giữa | Các chuỗi mục tiêu bên dưới |
| Thanh cầm cự | Dưới mục tiêu | "Cứu hộ đến sau {m:ss}", rồi "Xe rời đi sau {s} giây" |
| Gợi ý tương tác | Dưới tâm | "[Giữ E] Cứu {tên}", "[Giữ E] Băng bó cho {tên}", "[E] Nhặt túi cứu thương", "[E] Nhặt hộp đạn", "[Giữ E] Mở cổng", "[Giữ E] Gọi cứu hộ"; vòng tiến độ. Từ chối: "Đã mang đủ", "Đạn đã đầy" |
| Thông báo | Trên phải | "{tên} đã gục!", "{A} đã cứu {B}", "{tên} đã chết", "{tên} đang băng bó cho bạn" |
| Khi mình gục | Giữa dưới | "BẠN ĐÃ GỤC · còn {s} giây", "Dùng súng lục để cầm cự", "{tên} đang cứu bạn" |
| Xem đồng đội | Dưới giữa | "Đang theo dõi {tên} · Chuột trái/phải để đổi người" |

Phím E chọn theo thứ tự: người gục trước; sau đó là vật gần tâm ngắm nhất trong 60° (công tắc, bộ đàm, đồ nhặt); băng bó đồng đội chỉ thắng khi tâm ngắm gần đồng đội hơn ít nhất 25°, để người chơi không mất túi cứu thương vì một bot bị thương đứng cạnh công tắc.

Chuỗi mục tiêu: "Đi theo con hẻm tới cổng chợ" → "Mở cổng chợ" → "Băng qua chợ tới bến xe" → "Mở cổng bến xe" → "Dùng bộ đàm gọi cứu hộ" → "Cầm cự chờ cứu hộ" → "Vào vùng cứu hộ!". Có mốc chỉ hướng kèm số mét.

Tên tạm của nhân vật (M5 đặt lại): Tâm, Hạnh, Khoa, Bảy, Linh, Vinh. Người thật là Tâm.

**Màn kết quả**: "ĐÃ THOÁT!" + "{n}/6 người lên xe"; hoặc "CẢ ĐỘI ĐÃ NGÃ XUỐNG"; hoặc "XE ĐÃ ĐI MÀ KHÔNG CÓ AI". Bảng: Tên, Zombie hạ, Lần gục, Lần cứu, Kết cục ("Thoát", "Bị bỏ lại", "Đã chết"). Dưới: "Thời gian {m:ss}", "Mã trận {seed}". Nút "Chơi lại", "Về menu". Tạm dừng: "Tiếp tục", "Cài đặt", "Bỏ trận".

**Dạy bằng ngữ cảnh**: mỗi gợi ý hiện một lần mỗi trận, tắt khi làm xong hoặc sau `hintSeconds`.
| Lúc | Gợi ý | Lúc | Gợi ý |
|---|---|---|---|
| Vào trận | "WASD để đi, Shift để chạy" | Zombie đầu tiên trong 20 m | "Nhắm vào đầu để hạ nhanh hơn" |
| Zombie đầu tiên trong 3 m | "F để đẩy lùi" | Lần đầu băng ≤ 25% | "R để nạp đạn" |
| Lần đầu máu ≤ 50 và có túi | "Giữ 4 để tự băng bó" | Đồng đội đầu tiên gục | "Lại gần và giữ E để cứu" |

Mọi cơ chế của đoạn cầm cự (bầy, công tắc kèm chờ, cứu người) đều đã gặp ở hai cổng trước đó.
## 10. Màn thử gray-box
Hệ tọa độ mét: x sang đông, z lên bắc, mặt đất y = 0. Ghi theo `x đầu..x cuối, z đầu..z cuối`. Tường cao 4 m, dày 0.3 m, không có mái ngoài trời. Tuyến chính dài khoảng 190 m.
| Vùng | Hình chữ nhật | Nội dung và lối thông |
|---|---|---|
| A Sân xuất phát | 0..14, 0..12 | 6 điểm xuất hiện: x = 3, 7, 11 tại z = 3 và 6. Thông B1 ở z = 12 |
| B1 Hẻm | 5..9, 12..42 | Rộng 4 m, **nút thắt 1**. Hai chồng thùng 1×1×1.2 ở (5.6, 19), (8.4, 34) |
| B2 Hẻm ngang | 9..29, 38..42 | Xe ba gác 2.5×1.2×1.2 ở (18, 41.2) |
| B3 Hẻm cuối | 25..29, 42..60 | Cổng 1 ở z = 60 rộng 4 m; công tắc (25.5, 58) |
| A1, A2, A3 Nhà bên | −3..5, 20..30 · 9..19, 22..32 · 29..39, 44..54 | Mỗi nhà một cửa 1.6 m ra hẻm: (5, 25), (9, 27), (29, 49); một bàn 2×1×0.8 trong nhà |
| C Sân chợ | 5..55, 60..96 | Sạp 2.4×1.2×1.2, bốn dãy z = 68, 75, 82, 89; mỗi dãy 6 sạp x = 12, 18.5, 25, 31.5, 38, 44.5. Hai kệ cao 4×0.8×2.4 ở (15, 78.5), (48, 78.5). Bốn cột 0.8×0.8×4 ở (22, 71.5), (41, 71.5), (22, 85.5), (41, 85.5) |
| D Nhà xuyên | 24..36, 96..112 | Lối ngắn, tối, **nút thắt 2**. Cửa 2 m: nam tâm x = 29, bắc tâm x = 31. Vách ngang z = 104, cửa 1.6 m tâm x = 27. Có trần 3 m |
| D2 Hẻm phụ | 44..48, 96..112 | Lối thoáng, rộng 4 m, không vật phẩm |
| E Hành lang | 24..48, 112..118 | Cổng 2 ở z = 118, x 33.5..38.5; công tắc (33, 117.3). Hai rào 3×0.6×1.2 ở (29, 115), (43, 115) |
| F Bến xe | 14..58, 118..154 | Bộ đàm trên bàn (24, 136); tâm vùng cứu hộ (36, 144). Xe buýt 10×2.5×3 ở (20, 147), (48, 130). Rào 3×0.6×1.2 cách tâm 8 m: (36, 136), (28, 144), (44, 144), (36, 152) |

**Ngách sinh zombie**: mỗi ngách 4×12 m, cụt. Để không nhìn thẳng tới đáy: vách chắn 1 cách miệng 5 m, dài 2.5 m từ tường trái; vách chắn 2 cách miệng 8 m, dài 2.5 m từ tường phải (cao 4 m, khe 1.5 m). Bốn điểm sinh ở 2 × 2 lưới trong 3.5 m cuối.
| Ngách | Hình chữ nhật (miệng) | Ngách | Hình chữ nhật (miệng) |
|---|---|---|---|
| S1 | −12..0, 2..6 (đông) | S10 | 10..14, 96..108 (nam) |
| S2 | 9..21, 14..18 (tây) | S11 | 12..24, 113..117 (đông) |
| S3 | −7..5, 38..42 (đông) | S12 | 48..60, 113..117 (tây) |
| S4 | 29..41, 38..42 (tây) | S13 | 2..14, 126..130 (đông) |
| S5 | 13..25, 50..54 (đông) | S14 | 58..70, 138..142 (tây) |
| S6 | −7..5, 66..70 (đông) | S15 | 20..24, 154..166 (nam) |
| S7 | −7..5, 86..90 (đông) | S16 | 48..52, 154..166 (nam) |
| S8 | 55..67, 64..68 (tây) | S17 | 58..70, 122..126 (tây) |
| S9 | 55..67, 84..88 (tây) | | |

Thêm điểm sinh phụ trong A1, A2, A3, D (2 điểm mỗi nhà, ở góc không thấy từ cửa); cùng quy tắc BR-15.

**Vật phẩm** (x, z), đặt trên bàn, sạp hoặc đất:
| Loại | Vị trí |
|---|---|
| Túi cứu thương (6) | A1 (−1, 28) · A3 (37, 52) · C (8, 93) · D (34, 101) · F (17, 122) · F (55, 151) |
| Hộp đạn (10) | A1 (−1, 22) · A2 (17, 24) · A3 (37, 46) · C (52, 63) · C (30, 78.5) · C (8, 80) · D (26, 110) · E (46.5, 116.5) · F (26, 138) · F (55, 134) |

**Mốc đường cho bot dẫn đường**: W1 (7, 14) → W2 (7, 40) → W3 (27, 40) → W4 công tắc cổng 1 → W5 (28.5, 71.5) → W6 (28.5, 93) → W7 (29, 98) → W8 (27, 104) → W9 (31, 110) → W10 công tắc cổng 2 → W11 (36, 122) → W12 bộ đàm.
**Điểm phòng thủ khi cầm cự**: (31, 139), (41, 139), (31, 149), (41, 149), (36, 140); nhìn ra ngoài tâm vùng.
## 11. Playtest và số liệu cho QA
### 11.1 Sự kiện ghi log (kèm giây trận và seed)
`matchStart`, `phaseChanged` (pha, teamIntensity), `hordeSpawned` (số, hướng), `spawnDeferred` (lý do), `zombieKilled` (người hạ, súng, trúng đầu, khoảng cách), `shotStats` (theo người, mỗi 30 s), `damageTaken`, `survivorDowned`, `reviveStarted/Finished/Cancelled`, `survivorDied`, `itemPicked`, `medkitUsed`, `botWarped`, `gateActivated`, `rescueActivated` (holdoutSeconds), `zoneOpened`, `matchEnded` (kết quả, số người thoát).
### 11.2 Chỉ số cân bằng
Đây là mục tiêu thiết kế để chỉnh số, chưa phải kết quả đo. AC ở `01-requirements.md` vẫn là cổng nghiệm thu; lệch bảng này là việc cân bằng, không phải lỗi, trừ dòng đánh dấu (*).
Đã rà theo `03-architecture.md` mục 3.9: các mục tiêu dưới đây giữ nguyên, vì tổng khoảng 450 zombie đã gồm đủ 20 con ban đầu và đủ quân số từng bầy; chỉ cách đo CB-12 đổi.
| Mã | Chỉ số | Mục tiêu | Cách đo | Chỉnh trước tiên nếu lệch |
|---|---|---|---|---|
| CB-01 | Tỉ lệ thắng, người chơi FPS trung bình | 55–70% | ≥ 10 trận chơi tay | finalWaveSize, hordeSize |
| CB-02 | Tỉ lệ thắng tự chơi (6 bot) | 30–50% | 30 seed | botAimSigma, waveSizeStep |
| CB-03 | Thời lượng trận thắng | 8–12 phút, trung vị 9–10 | Log | holdoutMin, gate1OpenSeconds, gate2OpenSeconds |
| CB-04 | Người thật đứng yên ở A, không bắn: bot trụ được | 5–9 phút, không trận nào quá 16 phút | 10 seed | difficultyCurve từ phút 6 |
| CB-05 | Zombie hạ cả đội mỗi phút: đường đi / cầm cự | 25–45 / 70–100 | Log | buildUpRate, waveInterval |
| CB-06 | Tổng zombie hạ trong trận thắng | 330–460 | Log | hordeSize |
| CB-07 | Phần hạ của người thật trung bình | 20–30%; nhiều hơn mọi bot ở ≥ 70% số trận | Log | botAimSigma, botBurstPauseMin/Max |
| CB-08 | Số lần gục cả đội trong trận thắng | 3–8; người thật 0–2 | Log | attackDamage, maxAttackersPerTarget |
| CB-09 | Cứu thành công / số lần gục | 65–85% | Log | botReviveGuards, reviveSeconds |
| CB-10 | Đạn dự trữ súng chính lúc bấm bộ đàm | 30–60% trung bình đội | Log | mapAmmoBoxes |
| CB-11 | Số chu kỳ trọn (Tích lũy–Cao trào–Nghỉ) trước cứu hộ | 2–4 | Log | buildUpMaxSeconds |
| CB-12 | Zombie bị hoãn sinh quá 10 s vì không có điểm hợp lệ / tổng số đã ra lệnh, gồm cả bầy và đợt; không tính hoãn do trần hay giới hạn tốc độ | < 15% | Log `spawnDeferred`, lý do `NoValidPoint` | Thêm điểm sinh; **không** nới BR-15 |
| CB-13 (*) | Tỉ lệ trúng của bot | Theo bảng mục 6.3 | Test 500 phát mỗi mức | botAimSigma |
| CB-14 (*) | TTK | Theo bảng mục 3 | Test | – |
| CB-15 | Bot đứng trong ống bắn người thật | < 5% thời gian người thật bắn | Log mỗi 0.5 s | botLineOfFireGrace |
| CB-16 | Số lần đưa bot về (`botWarped`) | ≤ 2 mỗi trận | Log | NavMesh, botSlotRadius |
### 11.3 Chơi thử tay
- **Vòng 1**: người dùng chơi 3 trận, không giải thích trước. Quan sát: có biết đẩy, cứu, băng bó trong 3 phút đầu không; có biết đi đâu không.
- **Vòng 2**: 3–5 người, mỗi người 2 trận (một trận mỗi loại súng chính).
- Hỏi sau trận, thang 1–5: "Bắn có đã tay không?", "Bot có ích không?", "Bot có gây bực không?", "Thua có thấy oan không?", "Muốn chơi lại ngay không?". Đạt khi trung bình ≥ 3.5 (câu "bực" và "oan" ≤ 2.5).
- Mỗi vòng chỉnh tối đa 3 khóa, ghi giá trị cũ và mới.
### 11.4 Thứ tự làm và cắt
- **Làm trước**: bắn và zombie trong sân C (mục 2, 3, 4, 8) → bot bám, bắn, cứu → điều phối → màn đủ và cứu hộ → HUD và chỉnh số.
- **[P2], cắt trước nếu thiếu thời gian**, theo thứ tự: bot băng cho bot khác, cột và kệ trong chợ, gợi ý ngữ cảnh ngoài ba gợi ý đầu, camera nghiêng khi gục, hệ thống ồn bước chân (nhưng vẫn giữ test nguồn ồn giả lập của AC-16).
- **Không cắt**: phản hồi trúng/hạ, luật nhường vật phẩm, tránh ống bắn, pha Nghỉ, BR-15.
### 11.5 Chỗ còn cần làm rõ trong `01-requirements.md`
BR-15: ghi ngoại lệ cho zombie lang thang ban đầu (miễn điều kiện có đường đi, vì cổng còn đóng). Các đề nghị trước đã được đưa vào BR-06, 09, 13, 22, 24, 28–30.
