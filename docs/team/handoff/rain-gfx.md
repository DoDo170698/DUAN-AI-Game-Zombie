MƯA LỚN (HÌNH) - MÃ XONG, CHƯA CHẠY UNITY
d1. Nguồn `.tmp/ws/rain-gfx/Assets/GameZombie`, gốc so sánh `.tmp/ws/rain-gfx-base` (bằng `run` lúc 01:50). csc Editor/TestsEdit/TestsPlay 0 lỗi. Shader chưa được Unity biên dịch, test chưa chạy, chưa có ảnh, chưa đo GPU.

## Nối vào trận (02:10, đã nối với mã của C)
`CombatVfx.Update` đọc `IMatchView.Rain` (C, `.tmp/ws/rain`). Lớn hơn 0 thì tạo `RainView`, về 0 thì trả lại; chặng khô `CombatVfx.Rain` là null. Người vào khi mưa đã đủ mạnh thấy đường ướt ngay. Vì thế rain-gfx CHỈ biên dịch được cùng mã của C: gộp C trước. Kiểm bằng bản gộp `.tmp/g8-rain/both`: csc Editor/TestsEdit/TestsPlay 0 lỗi.
Tiếng: cường độ lấy thẳng `IMatchView.Rain`; sấm nghe `CombatVfx.Rain.Struck` (chỉ có sau bước đầu của chặng mưa, phải kiểm null).

## Cách làm
- `Client/Weather/RoofMap.cs`: chụp độ cao nhìn từ trên xuống một lần khi chặng mưa bắt đầu, giữ bản CPU để biết mắt có dưới mái không và để tìm mép mái cho nước chảy.
- `Client/Weather/RainView.cs`: cường độ, độ ướt (ướt dần 16 s), sương, chớp chỉ ở trời và sương (28-75 s một lần, giảm nháy = không chớp).
- `Art/Shaders/Weather/GZ_WetGround.shader`: ghi vào DBuffer của decal, nên mọi vật URP Lit ướt mà không đổi vật liệu và không nướng lại sáng.
- `Art/Shaders/Weather/GZ_Rain.shader`: vệt mưa, tóe nước, nước mái trong một lưới; bắt sáng đèn nướng qua light probe và đèn thật trực tiếp.
- `GZ_ZombieLit`, `GZ_HandheldLit`: zombie ướt, súng và tay có giọt khi đứng ngoài trời.
- Tổng 2 lệnh vẽ theo thiết kế, 0 khi khô. Mức Thấp: ít hạt hơn, không gợn, không giọt.

## Ảnh hưởng khi gộp
- `RenderSetupBuilder`: mỗi mức có renderer thứ hai `PC_<Mức>_Rain_Renderer.asset` (decal đủ ba ảnh đệm). Renderer 0 giữ nguyên thiết lập bản 5 (decal chỉ màu). `RainView` chuyển camera sang renderer 1 khi tạo, trả về 0 khi hủy. Không tắt decal lúc khô: vết bẩn trên tường (`EnvLevelProps`) đang dùng.
- Lần dựng đầu phải biên dịch thêm biến thể Lit cho kiểu decal mới.
- Phải chạy `RenderSetupBuilder.Build`, `VfxArtBuilder.Build` và dựng lại cảnh (vật liệu mưa nằm trong `CombatVfx._art`). `BuildAll` làm đủ.
- Tệp mới chưa có `.meta`.

## Lượt Unity gộp (chờ lead báo giờ)
`bash .tmp/turn-unity.sh d1 bash .tmp/g8-rain/run.sh put art run stage check rain tests clean`
put: gộp ba chiều C + rain-gfx vào rogue-gfx rồi csc; art: nướng lại zombie; run: ảnh dáng chạy ngang; check: dựng vật liệu, renderer, biên dịch shader; tests: test hiển thị + mưa; stage: ảnh xe loa, vòng Powered, đèn Ông Gác trên `Level_M1`; rain: 6 góc khô/mưa, chớp, phim, lúc bắt đầu mưa, mức Thấp, và ba số (khô như bản 5 / khô có decal đủ / mưa) ở `alley` và `station`, 1080p và 540p.
Số chốt cho ngân sách 1,2 ms: exe, `-gz-road mua` so với `-gz-road quen` cùng góc.

## Nguồn để gộp (03:23)
Dùng `.tmp/ws/rain-only` (luật mưa của C) và `.tmp/ws/rain-gfx-only` (hình mưa): chỉ có tệp của mưa. KHÔNG gộp cả `.tmp/ws/rain`: từ 02:16 thư mục đó có thêm việc súng nhặt (`ReachQuery`, `PickupKind.Gun`, `ApplyGuns`...). `rain-only` thiếu test `ARoadCanBeAskedFor` trong `InterfaceTests`.
Lệnh: `python -I .tmp/g8-rain/merge.py <đích> .tmp/ws/rain-base=.tmp/ws/rain-only .tmp/ws/rain-gfx-base=.tmp/ws/rain-gfx-only` (dừng khi xung đột).
- 27/12 08:08, mưa trắng xóa toàn màn: pass "Roofs" trong `Art/Shaders/Weather/GZ_Rain.shader` không có LightMode nên URP vẽ nó cùng mưa và phủ cả khung bằng độ cao mái. Sửa: Tags { "LightMode" = "GzRoofs" }. Đã nhìn thấy mưa trong Unity 08:31, trung bình sáng 0,29-0,30 (trước 0,904). Hai lỗi NaN riêng cũng đã chặn: LightAt (GZ_LightOnDrops.hlsl) và vệt chói vô cực trong GZ_Mirror.shader.

## 27/12 08:50, sau hai vòng ảnh (nguồn: `.tmp/ws/next`)
ĐÃ NHÌN trong Editor, mức Cao, `Level_M1`: mưa ở puddle, meat, yard, station, alley; súng và tay lúc mưa; bị vây 0,6-3 m; 5 màn hình chờ. `GfxPictures` qua, chốt trung bình sáng 0,02-0,6.
Đã đổi: nước đọng rộng hơn, nền ướt tối hơn, màng nước che hạt nhựa đường (`GZ_Weather.hlsl`, `GZ_WetGround`); nước mái mảnh và mờ khi sát mắt, hạt gần mắt mờ dần (`GZ_Rain`); zombie ướt bớt bóng (`GZ_ZombieLit`); găng tay bớt bóng (`GZ_HandheldLit`).
Đèn pin (`Flashlight.cs`, `LampLimit.cs`): giảm sáng theo khoảng cách tới người, chùm rộng khi bị áp sát, đèn đầy lạnh, khung đầu lấy ngay cường độ đúng.
Nhòe chuyển động mặc định TẮT: `held_rain_alley.png` có súng nhòe nặng 1 giây sau khi dời máy quay 100 m; chưa biết do nhòe chuyển động hay lịch sử STP.
CHƯA NHÌN / CHƯA ĐO: mức Rất cao; GPU trong exe; găng tay sau khi sửa; chớp trời; chớp súng sát zombie; khung đầu khi vào chặng; đồng đội áo trắng sát đèn; `horde-close` và `holdout`.
Ảnh: `.tmp/shots/gfx` (vòng 2), `vong1`, `truoc` (đèn pin cũ), `.tmp/shots/keys`. Công cụ: `.tmp/g9/pictures.sh`, `more.sh`.
