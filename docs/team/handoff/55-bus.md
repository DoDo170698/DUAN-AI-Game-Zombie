# Xe cứu hộ chạy vào thật (cho bản 5.5)

Ghế "quay phim", 27/12/2026. Cây `.tmp/ws/bus`, gốc gộp `.tmp/ws/base-54a` (không sửa). **Chưa ai thấy nó chạy trong Unity hay trong exe**: mới có mã biên dịch được, test đường chạy và hình thử bằng khối hộp.

## Người chơi thấy gì
Tường bắc của sân bến (x -12..-4 so với tâm vùng cứu hộ) thành một cổng sắt hai cánh, có rào chắn trước nửa phía đông.
| Giây trước khi `RescueArrived` | |
|---|---|
| 7,0 | Cổng bắt đầu mở, 1,8 giây thì mở hẳn (tiếng cổng có sẵn) |
| 6,0 | Xe bắt đầu chạy từ con đường sau bến, 6,2 m/s |
| khoảng 5 | Từ giữa vùng cứu hộ đã thấy đèn xe qua cổng; từ góc sát tường bắc thì muộn hơn, khoảng 2 giây |
| 2,8 | Phanh: đầu xe chúi 1,3 độ, đèn phanh, đèn đỏ hắt ra sau, bụi ở bánh |
| 0 | Mũi xe đứng ở cổng, cách tâm vùng cứu hộ 14 m; xe nhún rồi yên; đèn pha hạ còn 75% |
| sau khi thắng, hoặc thua vì vùng trống | 1 giây sau xe lùi ra đường. Màn kết quả (nền tối 94%) mở đúng lúc đó, nên gần như chỉ nghe tiếng xe đi |

Người vào muộn giữa pha lên xe thấy xe đứng sẵn, cổng mở sẵn.

## Vì sao đỗ ở cổng, không vào sân
Cả sân đều là lưới đi lại (NavMesh), không có chỗ trống nào cho xe dài 10 m. Ngay sau tường bắc, giữa hai hẻm cụt của zombie, là khoảng trống không ai tới được, và là chỗ gần vùng cứu hộ nhất. Khối va chạm của tường giữ nguyên, nên cổng mở mà không ai đi qua được; nửa phía đông có rào chắn để người chơi hiểu điều đó, nửa phía tây có xe chắn. Trong khoảng 5 giây từ lúc cổng mở đến lúc xe tới, ai chạy vào nửa phía tây sẽ chạm tường vô hình.

## Tệp mới (đều có `.meta`)
- `Scripts/Client/Views/Level/RescueBusTrack.cs`: đường chạy, chỉ là hàm của số giây còn lại. `SecondsLeft(view)` đọc đồng hồ: giữ điểm thường, trùm (`ActLeft` lúc `Dying`), pha lên xe.
- `Scripts/Client/Views/Level/RescueBus.cs`: cổng, xe, đèn, bụi. Tự tắt hai mảnh tường và đồ treo trên đó lúc vào trận; tường khác với dự tính thì không dựng xe và ghi cảnh báo.
- `Scripts/Editor/Art/RescueBusBuilder.cs`: tạo `Prefabs/PF_RescueBus.prefab`, `Art/Meshes/MS_RescueRoad.asset`, vật liệu `M_Env_CoachPaint`, `M_Env_CoachGlass` từ bộ đồ dựng cảnh có sẵn. Không có tài sản tải về mới.
- `Scripts/Editor/Art/RescueBusShots.cs`: chụp ảnh trong Editor.
- `Tests/EditMode/RescueBusTrackTests.cs`: 11 test đường chạy, chạy được ngoài Unity.
- `Tests/EditMode/Level/RescueBusSceneTests.cs`: 3 test cho hai cảnh, **chỉ chạy trong Unity**: đúng hai mảnh tường bị thay và tường vẫn chặn; đường xe không đè lên NavMesh hay khối va chạm; prefab không có collider, tối đa 2 đèn, không từ khóa shader lạ.

## Tệp có sẵn đã sửa
| Tệp | Sửa gì |
|---|---|
| `Client/Vfx/CombatVfx.cs` | Trường `Coach` trong `CombatVfxArt`, tạo xe trong `Awake`, một hệ hạt bụi; đạn trúng cổng tóe lửa như kim loại |
| `Client/Weather/StreetLife.cs` | `Headlights`: hai luồng sương đèn pha (từ mức Vừa) |
| `Client/Audio/MatchAudio.cs` | `AudioContext.Coach` |
| `Client/Audio/WorldAudio.cs` | Tiếng xe tới và tiếng máy đi theo xe; tiếng cổng; `BusLead` 7 → 5,4 giây để tiếng phanh trong tệp trùng lúc xe dừng |
| `Editor/ProjectBuilder.cs`, `Editor/Art/StageShots.cs` | Gọi `RescueBusBuilder.Build()` sau `EnvKit.Build()` |
| `Editor/Art/StageShots.cs` | `Shoot` thành `internal` |
| `Editor/Art/VfxArtBuilder.cs` | Gán prefab vào `CombatVfx` |
| `Tests/EditMode/BossAudioTests.cs` | `TheBusWaitsForTheEndOfTheBoss`: đặt cả trạng thái `Dying` và `ActLeft`, vì tiếng xe giờ theo đồng hồ đó |

Không đụng mô phỏng, băm, gói mạng, từ khóa shader. Không rung máy ở bất cứ mức nào.

**Khi gộp:** phải dựng lại nội dung (`ProjectBuilder.BuildAll`), vì cảnh cần giữ tham chiếu tới prefab mới. Thiếu bước đó thì trận vẫn chạy, chỉ không có xe.

## Số đo
- Đường chạy 29,4 m; phanh 2,48 m/s²; giữa thân xe nhanh nhất 6,4 m/s, mũi xe 8,0 m/s (lúc quẹo), xoay nhanh nhất 40 độ/giây. Dưới mức 12 m/s.
- Khoảng hở nhỏ nhất: hẻm zombie 0,31 m, cánh cổng mở 0,19 m, rào chắn 0,49 m.
- Đèn thật: 2 (đèn pha chung một đèn rọi, đèn phanh). Đèn pha chếch 12 độ về phía đội: tính ra 0,33 ở tâm vùng cứu hộ lúc xe đỗ (đèn súng của đồng đội là 0,7). Bóng đổ chỉ ở Cao và Rất cao. Ở Thấp và Vừa tầm đèn pha bị cắt tới tường khi xe chưa nhìn qua cổng, để không rọi xuyên.
- Xe và con đường chỉ bật từ 7 giây trước khi xe tới. **Chưa đo khung hình.**

## Kiểm tra đã chạy
- csc bảy assembly: 0 lỗi.
- `bash .tmp/bus/test/run.sh`: 11 đạt, 0 rớt. Phá mã tám kiểu: bảy kiểu bị bắt ngay, kiểu thứ tám (đồng hồ không kéo về giờ thật) lúc đầu không bị bắt, đã thêm kiểm tra và giờ cũng bị bắt.
- Bộ test chung trên cây này: 935 đạt, 7 rớt. Sáu cái (`NetTests.ABadLine…` bốn ca, `BotDodgeTests.TheyLeaveEachOther…(True)`, `RunVariantTests.RP01`) rớt y như vậy trên `base-54a` chưa sửa (`.tmp/run-c/base-t.log`); cái thứ bảy (`RunnerStepsMatch…`) không chạy được ngoài Unity từ trước. Không tệp nào tôi sửa nằm trong bộ test này.
- Dấu vân tay nướng sáng (`light_current.py`): không tệp nguồn nào trong danh sách khác bản chính, nên không cảnh nào phải nướng lại vì phần này.
- Hình thử khối hộp: `.tmp/bus/previz-views.jpg`, `.tmp/bus/previz-xe55.jpg`.

## Chưa kiểm, cần làm khi có Unity
1. Chụp ảnh (cần card đồ họa, không dùng `-nographics`), ra `.tmp/shots/bus/<cảnh>/`: `0-gate-shut`, `1-far`, `2-coming`, `3-standing`, `4-from-the-zone`, `5-above`:
   `Unity.exe -batchmode -quit -projectPath . -executeMethod GameZombie.Editor.RescueBusShots.Capture -logFile Logs\bus-shots.log` (biến môi trường từ `tools\_env.cmd`; `GZ_STAGE`, `GZ_SHOTS`, `GZ_QUALITY` tùy chọn).
2. Nhìn trong ảnh: màu xe (trắng đục, một dòng `_BaseColor` trong `Paint()`), độ sáng kính (0,42), đèn pha (`Beam` 220), bãi sau cổng có quá tối hay quá sáng không (nằm ngoài vùng đầu dò ánh sáng), chỗ nối nền đường với nền sân.
3. `BossAudioTests` và `RescueBusSceneTests` chỉ chạy được trong Unity; mới biên dịch.
4. Tiếng xe và tiếng cổng: chưa nghe.

## Phim
Bản 5.5 quay thêm một phim và chỉ thay hai cảnh cuối; các phim khác dùng lại của 5.4:
```
bash tools/film/shots54.sh xe55
python -X utf8 -I tools/film/cut.py .tmp/trailer/trailer-55.json check
python -X utf8 -I tools/film/cut.py .tmp/trailer/trailer-55-en.json check
```
Tệp máy `tools/film/cameras/xe55.json`: `xe-cong` (cổng mở, đèn rọi vào), `xe-vao` (sát đất, xe tới và phanh, dưới chữ "Xe tới!"), `xe-doi` (đội ngược sáng trước xe), `xe-den` (từ đầu xe nhìn về đội). `cut.py` có thêm `cuts` để một danh sách dựa trên danh sách khác. Chưa quay thử.
