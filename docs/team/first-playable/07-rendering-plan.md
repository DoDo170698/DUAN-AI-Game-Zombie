# Kế hoạch dựng hình: tả thực trên URP

Ngày: 2026-12-25. Ghế: `senior-game-graphics`. Đầu vào: `CLAUDE.md`, `03-architecture.md` (**03**), `04-game-design.md` (**04**), mã `Scripts/Client`, mã nguồn URP 17.6.0 trong `Library/PackageCache`. Lúc viết chưa có `06-art-direction.md` (**06**). Khi hai tệp lệch nhau: 06 quyết phong cách và nguồn asset, tệp này quyết ngân sách và kỹ thuật.

Nhãn dùng trong tài liệu:
- **[Mã]** đã thấy trong mã nguồn URP 17.6 hoặc API của Editor 6000.6.6f1 trên máy này. **[TL]** theo tài liệu Unity (nguồn ở cuối).
- **[Kiểm]** cần kiểm khi chạy Unity.
- Mọi số ms và VRAM là **ngân sách ước lượng, chưa phải số đo**, trừ chỗ ghi "đã đo".

## 1. Mục tiêu hình ảnh và giới hạn thật
**Hướng hình:** khu chợ và bến xe Việt Nam ban đêm sau mưa. Đèn cao áp vàng cam, neon và bảng hiệu lạnh, nền ướt phản chiếu, sương mỏng. Tương phản sáng tối dẫn đường cho người chơi.

**Đọc được trước, đẹp sau:**
1. Zombie ở 25 m (`visionRange`) phải tách khỏi nền. Đèn đặt sau hoặc bên cạnh lối đi để tạo viền sáng; shader zombie có thêm một chút sáng viền. Không vùng chơi nào tối đen.
2. Đỏ bão hòa chỉ dành cho nguy hiểm và sát thương; vàng tương tác chỉ dành cho công tắc, bộ đàm, vật phẩm. Neon trang trí tránh hai màu đó ở gần vật tương tác.
3. Biến thể tốc độ đọc bằng dáng: chậm to nặng, thường trung bình, nhanh gầy. Màu chỉ hỗ trợ.

**Làm được trên GTX 1660 SUPER:** vật liệu PBR quét thật, ánh sáng gián tiếp nướng sẵn, nền ướt, nhân vật 14–25 nghìn tam giác ở gần, hậu kỳ điện ảnh. Đây là chất lượng "tả thực, ánh sáng đẹp, đồng nhất".

**Không làm được, cần nói thẳng với người dùng:** ngang bom tấn hiện nay. Card không có nhân RT, 6 GB VRAM, nên không có ray tracing, chiếu sáng toàn cục động hay hình học kiểu Nanite. Nguồn asset miễn phí và AI cũng làm chất lượng không đều; ánh sáng và chỉnh màu thống nhất che được một phần. Mặt người ở cự ly gần và hoạt ảnh là hai chỗ dễ lộ nhất.
### 1.1 Mức đồ họa
| | Thấp | Vừa | **Cao (mốc)** | Rất cao |
|---|---|---|---|---|
| Phần cứng nhắm tới | yếu hơn cấu hình tối thiểu, không cam kết | GTX 1660 SUPER, dự phòng | **GTX 1660 SUPER, 1080p, 60 fps** | mạnh hơn rõ rệt, 8 GB VRAM trở lên |
| Render scale + nâng hình | 0,59 + STP | 0,67 + STP | **0,86 + STP** (trước bản 5.1: 0,77) | 1,0 + STP |
| Bóng trăng: cỡ / cascade / tầm | 1024 / 1 / 20 m | 2048 / 2 / 30 m | **2048 / 2 / 35 m** | 4096 / 4 / 60 m |
| Đèn phụ đổ bóng cùng lúc | 0 | 1 | **2** | 6 |
| AO | tắt | SSAO nửa độ phân giải | **SSAO nửa độ phân giải** | GTAO |
| Texture (mip limit toàn cục) | 1/4 | 1/2 | **đủ** | đủ |
| Trần zombie LOD0 / LOD1 | 4 / 20 | 8 / 30 | **12 / 38** | 24 / 60 |
| Vết máu, xác, ragdoll | 16 / 16 / 2 | 32 / 28 / 4 | **64 / 40 / 8** | 128 / 40 / 12 |
| Tia sáng giả, hạt không khí | ít | vừa | **đủ** | đủ + sương theo độ cao |

- "Cao" là mức nhắm 60 fps trên máy tối thiểu. Đây là **dự kiến**; lát G2 và G7 đo để xác nhận. Nếu hụt sau danh sách cắt ở mục 6, "Vừa" thành mặc định cho máy này.
- Mỗi mức là một `UniversalRenderPipelineAsset` + renderer riêng gắn vào Quality Level. `GraphicsTierApplier` (Client) áp các giá trị ngoài URP. Số zombie, tầm nhìn sương và cự ly thấy zombie **không** đổi theo mức, để không ai lợi hơn trong co-op.

## 2. Cấu hình URP
### 2.1 Hiện trạng
`PC_Renderer` đang là Forward+ (`m_RenderingMode: 2`), màu Linear, HDR bật, MSAA tắt, SSAO bật, 4 cascade tầm 50 m, bóng mềm mức cao, GPU Resident Drawer tắt, Light Probe Group. Mức nền này nặng hơn cần ở phần bóng. `LightingBuilder` đang là nắng chiều.

**Đã đo** (`.tmp/perf/shots.json`, 150 zombie khối hộp, 1080p, DX12, cảnh trống): CPU chính 1,36 ms, luồng dựng hình 2,40 ms, GPU 3,16 ms, sim 0,81 ms. Chỉ chạy 5 giây và có chụp ảnh nên **không phải phép đo hợp lệ** theo 03 mục 5; 1% thấp (16 fps) có thể do chụp ảnh. Dùng làm gợi ý rằng CPU còn dư nhiều và GPU sẽ là nút thắt.
### 2.2 Quyết định theo tính năng
| Tính năng | Trạng thái | Quyết định |
|---|---|---|
| Forward+ | có **[Mã]** | **Dùng.** Nhiều đèn nhỏ (trần 256 đèn thấy được trên máy bàn), shader zombie tự viết chỉ cần một đường chiếu sáng. Bỏ Deferred+: thêm pass GBuffer phải viết và thêm băng thông |
| Depth priming | có **[Mã]** | Bật `Auto`: AO và decal đã đòi prepass, tận dụng để giảm vẽ chồng |
| GPU Resident Drawer | có, cần Forward+/Deferred+ **[Mã]** | Bật `Instanced Drawing` cho đồ vật tĩnh. Cần `BatchRendererGroup Variants = Keep All`, tắt Static Batching, không dùng `MaterialPropertyBlock` trên đồ vật tĩnh **[TL]**. Không áp cho lưới có xương. GPU occlusion culling: đo rồi mới bật |
| Lightmap | có **[TL]** | Tường, sàn, nhà lớn. Khoảng 24 texel/m, tối đa 4 tấm 2K |
| Unity Compute Light Baker | mới ở 6.6, tự chọn bật **[TL]** | Thử trước. Tài liệu nói chậm hơn Progressive GPU khi phải giả lập ray tracing, đúng trường hợp card này. Phương án lùi: Progressive GPU. Nướng trong batch mode **[Kiểm]** |
| Adaptive Probe Volumes (APV) | có, chiếu theo điểm ảnh **[TL]** | Thay Light Probe Group cho zombie, nhân vật, súng, đồ vật nhỏ. Hợp với vẽ instanced vì không cần probe theo từng vật |
| Đèn thời gian thực | có | Đèn đường và neon chủ yếu **Baked**. Khoảng 12 đèn Realtime không bóng cho vùng quan trọng. Lửa nòng: tối đa 4 đèn ngắn hạn không bóng (2 cho đồng đội, 2 cho súng của mình: một chiếu súng và tay, một chùm rộng cho tường và đất) |
| Đèn đổ bóng | có | Trăng (yếu, lạnh) + 2 đèn phụ gần nhất. Mỗi đèn thêm là vẽ lại zombie một lần |
| SSAO / GTAO | cả hai có **[Mã]** | SSAO nửa độ phân giải; GTAO chỉ cho Rất cao. Lọc theo thời gian của GTAO **[Kiểm]** |
| STP | có; tự bật TAA **[Mã]** | **Dùng.** Không đi cùng camera stacking, dynamic resolution **[TL]**. Cần motion vector đúng cho zombie (mục 3.4) |
| FSR2, DLSS | có mã nhưng khung nâng hình đang tắt trong bản biên dịch hiện tại **[Mã]** | Không dựa vào. FSR1 có sẵn, là phương án lùi nếu STP nhòe |
| Phản chiếu màn hình (SSR) | mã có nhưng bị loại: thiếu define `URP_SCREEN_SPACE_REFLECTION` **[Mã]**; Unity nhắm phát hành ở 6.7 **[TL]** | **Không đưa vào kế hoạch.** Thay bằng Reflection Probe |
| Reflection Probe | có, box projection và atlas **[Mã]** | 10–14 probe nướng sẵn, 128–256 px, đặt theo vùng của 04 mục 10 |
| Surface Cache GI | mã có, sau define `SURFACE_CACHE` **[Mã]** | Không dùng: bản xem trước, quá nặng cho máy mốc |
| Decal | có, DBuffer hoặc Screen Space **[Mã]** | DBuffer: đã có prepass. Vết máu, vũng nước, rác, chữ tường |
| Sương | chỉ sương theo khoảng cách; **không có volumetric cho 3D [Mã]** | Exp2 của URP + nón sáng giả + thẻ sương mềm. Sương theo độ cao toàn màn hình cho Rất cao |
| Tone mapping | None, Neutral, ACES | ACES làm mặc định thử, so với Neutral vì ACES dễ cháy màu neon |
| Bloom, chỉnh màu, vignette, hạt phim | có **[Mã]** | Bloom ngưỡng khoảng 1,1, cường độ thấp. Vignette nền rất nhẹ, để dành viền đỏ sát thương. Hạt phim 0,15 |
| Motion blur, DOF, quang sai màu | có **[Mã]** | Motion blur **tắt mặc định**, có tùy chọn. DOF chỉ ở menu, màn kết quả. Không dùng quang sai màu khi chơi |
### 2.3 Không khí đêm
- **Trời và trăng:** cubemap HDR đêm nhiều mây; đèn Directional lạnh, cường độ thấp, là nguồn bóng thời gian thực chính.
- **Đèn cao áp:** nướng sẵn, màu khoảng 2000–2200 K; bóng đèn phát sáng HDR 4–8 lần trắng, để bloom vừa đủ. Mỗi đèn quan trọng có nón sáng giả, mờ dần khi camera lại gần.
- **Neon, bảng hiệu:** vật liệu emissive tham gia nướng sáng. Nhấp nháy chỉ đổi emissive và một đèn Realtime nhỏ, không đổi phần đã nướng. Nội dung bảng hiệu do 06 quyết, không dùng thương hiệu thật.
- **Nền ướt:** độ nhám thấp theo mặt nạ vũng nước + probe có box projection. Đây là thứ cho cảm giác "đắt tiền" nhiều nhất với chi phí nhỏ.
- **Đèn pin:** 04 chưa có. Đề xuất đèn pin gắn súng, **chỉ hiển thị** (không ảnh hưởng tầm nhìn zombie), chỉ đèn của người chơi tại chỗ đổ bóng. Chờ quyết ở mục 10.
### 2.4 Ngân sách GPU, mức Cao, 1080p (vẽ ở 1478×832)
| Pass | ms | Pass | ms |
|---|---|---|---|
| Bóng trăng 2 cascade + 2 đèn phụ | 2,0 | Lửa, khói, nón sáng, sương | 1,2 |
| Prepass độ sâu + pháp tuyến | 1,4 | STP | 1,6 |
| AO nửa độ phân giải | 0,9 | Bloom + hậu kỳ gộp | 1,0 |
| Vật đục, ánh sáng, decal | 4,3 | Giao diện | 0,3 |
| Motion vector | 0,4 | Compute xương zombie | 0,1 |

Tổng **13,2 ms**, dự phòng 3,5 ms so với 16,67 ms. Bảng này thay cột GPU ở 03 mục 5. Trần CPU: luồng chính ≤ 11 ms, luồng dựng hình ≤ 8 ms.

## 3. Vẽ 150 zombie tả thực
### 3.1 So sánh
| Kỹ thuật | Lệnh vẽ và CPU | Bộ nhớ | Chất lượng | Kết luận |
|---|---|---|---|---|
| A. `SkinnedMeshRenderer` + Animator + LOD | Mỗi con một lệnh × mỗi pass: 600 lệnh trở lên. 150 Animator và 150 cây xương mỗi khung hình. `GPUBatched` gộp phần biến dạng **[TL]** nhưng không gộp lệnh vẽ | Thấp | Tốt nhất: chuyển cảnh, IK, ragdoll sẵn có | Loại cho bầy. Dùng cho 6 nhân vật |
| B. Nướng vị trí đỉnh vào texture (VAT) + instancing | Rất thấp | Lớn: theo số đỉnh × khung hình × lưới × LOD | Khó trộn hai động tác, khó ragdoll, pháp tuyến phải nướng thêm | Loại |
| C. Nướng **ma trận xương**, vertex shader tự lấy mẫu | Rất thấp | Vài chục MB | Trộn được; đọc nhiều mẫu mỗi đỉnh và lặp lại ở mọi pass | Phương án lùi |
| **D. Như C, thêm một compute pass tính bảng xương cuối mỗi khung hình, rồi vẽ instanced** | Rất thấp, một lần dispatch | Vài chục MB + dưới 1 MB bảng xương | Trộn, giật khi trúng đạn, ragdoll, motion vector đúng; mỗi pass chỉ đọc bảng đã tính | **Chọn** |
| E. Entities Graphics / plugin | Thấp | – | Tốt | Loại: thêm hệ sinh thái hoặc phụ thuộc bên ngoài |

D hơn C vì mỗi con được vẽ khoảng 4–6 lần một khung hình (prepass, màu, motion vector, các bóng): tính trộn một lần cho mỗi xương rẻ hơn lặp lại cho mỗi đỉnh mỗi pass.
### 3.2 Đường đi dữ liệu
```
IMatchView.Zombies (chỉ đọc) + GameplayEventRaised
  -> ZombieAnimator   (CPU, mảng struct, 0 GC): chọn clip, pha, trộn, giật, xác
  -> GraphicsBuffer _ZombieAnimStates (190 phần tử)
  -> CS_ZombiePalette  đọc _ClipMatrices, ghi _BonePalette hiện tại; bản của khung trước giữ lại
  -> ZombieRenderer    chọn LOD, lọc khung nhìn, Graphics.RenderMeshInstanced theo lô
  -> GZ_ZombieLit      mọi pass đọc _BonePalette[slot * BoneCount + bone]
```
- Sức chứa **190** = 150 sống + 40 xác (`corpseMax`). Xương mỗi con: **tối đa 40** (gộp ngón tay, giữ hàm).
- Bảng xương: 190 × 40 × 48 byte = 365 KB, hai bản luân phiên = 0,73 MB.
- `RenderMeshInstanced` nhận tối đa 511 con mỗi lệnh **[TL]**, nên 190 con không bị tách. Slot, seed ngoại hình, độ nháy, độ tan truyền bằng thuộc tính instanced trong `RenderParams.matProps` **[Kiểm]**; nếu hỏng thì tra bảng slot theo `SV_InstanceID`.
- Lưới lưu chỉ số và trọng số xương trong hai kênh UV, vẽ như lưới tĩnh.
### 3.3 Ngân sách
| LOD | Tam giác | Xương mỗi đỉnh | Trần số con (Cao) | Cự ly gợi ý | Tổng tam giác |
|---|---|---|---|---|---|
| 0 | 14 000 | 4 | 12 | < 7 m | 168 k |
| 1 | 6 000 | 4 | 38 | 7–18 m | 228 k |
| 2 | 2 200 | 2 | 60 | 18–35 m | 132 k |
| 3 | 700 | 1 | còn lại (40) | > 35 m | 28 k |

- Chọn LOD theo **thứ hạng gần nhất** có trần, nên một đám đông sát mặt không phá ngân sách. Có độ trễ 10% để không nhảy qua lại; đổi LOD bằng dither.
- Tổng zombie sống 556 k tam giác mỗi pass màu; xác tính thêm, dùng LOD cao hơn một bậc, **trần chung 650 k**. Tính cả prepass, motion vector và bóng: khoảng 2,3 triệu tam giác mỗi khung hình ở tình huống xấu nhất.
- **Lệnh vẽ:** 6 thân × 4 LOD = 24 lô mỗi pass; ba pass camera 72, bóng tối đa khoảng 36. Trần **110** cho cả bầy. Mỗi thân đúng một vật liệu, một submesh.
- **Hoạt ảnh:** 60 giây clip × 30 khung/giây × 40 xương × 48 byte = 3,5 MB mỗi thân; 6 thân = **21 MB** GPU, cộng một bản CPU để dựng ragdoll. Lưu float đủ, không cần nén.
- **CPU:** `ZombieAnimator` + chọn LOD + gửi lô ≤ 0,8 ms. Compute ≤ 0,1 ms GPU.
### 3.4 Shader và motion vector
`GZ_ZombieLit` là HLSL viết tay trên thư viện `Lighting.hlsl` của URP, năm pass: `ForwardLit`, `ShadowCaster`, `DepthOnly`, `DepthNormals`, `MotionVectors`. Tất cả dùng chung một include giải xương, vì lệch công thức giữa prepass và pass màu sẽ gây lỗ hổng khi depth priming bật.
- Hỗ trợ: đèn Forward+, bóng, APV, reflection probe, SSAO, sương. **Không** nhận DBuffer, nên vết máu trên sàn không dính lên zombie đi qua.
- Motion vector: `prevObjectToWorld` trong dữ liệu instance **[TL]** cộng bảng xương khung trước. Con vừa sinh hoặc đổi `Generation` thì dùng vị trí hiện tại, tránh vệt nhòe. Pass này chạy đúng với `RenderMeshInstanced` khi `motionVectorMode = Object` **[Kiểm]**, là rủi ro kỹ thuật đầu tiên phải thử.
### 3.5 Quy trình nướng (`ZombieAnimBaker`, Editor, chạy được trong batch)
1. Nhập thân và clip ở dạng **Humanoid**. Mỗi thân có Avatar riêng, nên một bộ clip dùng cho mọi thân.
2. Dựng tạm thân, chạy clip bằng `PlayableGraph` đánh giá tay ở 30 khung/giây.
3. Mỗi khung: lưu `root⁻¹ × bone.localToWorld × bindpose` dạng 3×4. Bỏ dịch chuyển ngang của root vì Sim quyết vị trí; ghi lại **tốc độ mặt đất** của clip.
4. Căn đầu (mục 3.7), rồi chuyển chỉ số và trọng số xương vào UV của từng LOD.
5. Xuất `ZA_<Body>.asset`: ma trận, bảng clip (`start`, `count`, `fps`, `loop`, `groundSpeed`, `contactTime`), tên xương, dữ liệu ragdoll. Seed và thứ tự cố định để nướng lại cho cùng kết quả.
6. Kiểm tự động: sai số so với `SkinnedMeshRenderer` ≤ 5 mm tại 20 khung mẫu, và kiểm đầu.

**Tạo LOD:** LOD0 do artist giao; LOD1–3 giảm lưới có giữ trọng số trong Blender. Mesh LOD của Unity gọi được qua `RenderParams.forceMeshLod` **[Mã]**, nhưng bộ sinh không xét trọng số xương và vẫn giữ toàn bộ đỉnh **[TL]**, nên chỉ là phương án tạm.
### 3.6 Khớp với trạng thái Sim
| Trạng thái Sim | Hoạt ảnh |
|---|---|
| `Idle`, `Wander` | Đứng lắc lư; đi lê. Pha theo **quãng đường thật** / `groundSpeed` để chân không trượt |
| `Investigate`, `Chase` | Đi nhanh hoặc chạy theo `Speed`; trộn hai clip gần tốc độ nhất. Lệch pha theo hash |
| `WaitTurn` | Đi ngang, gầm gừ, quay mặt về mục tiêu |
| `Attack` | Clip đánh co giãn để điểm chạm rơi đúng `attackWindupSeconds` (0,45 s) theo `ModeTime`. Sim chuyển về `Chase` ngay khi đòn rơi, nên Client tự giữ phần thu tay khoảng 0,35 s ở thân trên |
| `Stagger` | Clip khựng 0,4 s, hướng ngã theo `ZombieHit.Direction` gần nhất |
| `ZombieHit` | Giật cộng thêm ở cột sống 0,15 s, nháy sáng `hitFlashSeconds`, thêm một vết thương vào mặt nạ |
| `ZombieKilled` | Khựng `killFreezeSeconds` ở tư thế cuối, rồi thành xác |
| `ZombieRemoved` | Ẩn ngay, không có xác |

- Trộn chuyển trạng thái 0,12–0,2 s. Riêng vào `Attack` và `Stagger` ≤ 0,08 s để không che tín hiệu gameplay.
- Client không giữ `ref` trạng thái qua khung hình; mọi bộ nhớ hiển thị gắn với cặp slot + `Generation` như `ZombieRenderer` hiện tại.
### 3.7 Đầu nhìn thấy phải trùng đầu bắn được
`HitMath` đặt cầu đầu **cố định trên trục đứng của chân, tâm cao 1,64 m, bán kính 0,16 m**. Clip chạy chồm thật thường đưa đầu ra trước 0,3–0,4 m và thấp xuống: bắn trúng đầu trên hình sẽ trượt. Khối hộp hiện tại không lộ vấn đề vì chỉ nghiêng 10 độ.

**Mặc định đề xuất, không đổi Sim:** baker dời root để đầu trung bình của clip nằm trên trục, giới hạn góc chồm, và báo lỗi nếu tâm đầu lệch quá **0,10 m** ở `Idle`, `Wander`, `Investigate`, `Chase`, `WaitTurn`, hoặc quá 0,15 m ở `Attack` trước điểm chạm. Mọi thân cao 1,8 m; biến thể chỉ đổi bề ngang.
**Phương án hai, nếu dáng bị cứng:** baker xuất bảng độ lệch đầu theo `ZombieMode`, tech lead đưa vào `ZombieConfig`, `HitMath` dùng bảng đó. Vẫn thuần và tất định, nhưng phải sửa hợp đồng và test.
### 3.8 Biến thể
6 thân (3 biến thể tốc độ × 2), texture gom thành `Texture2DArray`. Thêm: tông da, màu áo quần theo mặt nạ, mức bẩn, mức máu, vết thương, co giãn ngang ±4%. Tất cả suy từ hash (`Seed`, slot, `Generation`), nên mọi máy khách ở M2 thấy giống nhau mà không gửi thêm dữ liệu.
### 3.9 Bóng, xác, ragdoll
- Zombie trong 20 m đổ bóng trăng và đèn phụ, dùng LOD cao hơn một bậc. Xa hơn: vệt tối giả dưới chân (một quad instanced).
- `ZombieKilled` lấy tư thế đang vẽ, tối đa 8 ragdoll cùng lúc: 11 thân cứng, chỉ va với `World`, xung lực `corpseImpulse` / `corpseImpulseShotgun` theo `Direction`. Sau 2,5 s hoặc khi nằm yên thì chụp tư thế vào `_CorpsePoses` và trả ragdoll về pool. Hết pool thì dùng clip ngã đã nướng.
- Xác tan bằng dither trong `corpseFadeSeconds`. Ragdoll chỉ là hiển thị, Sim không biết.
### 3.10 Phần đổi trong hợp đồng 03 (tech lead cập nhật)
| Chỗ | Đổi thành |
|---|---|
| D5 | "Vẽ zombie bằng `Graphics.RenderMeshInstanced`, xương nướng sẵn, bảng xương tính bằng compute; nhân vật dùng `SkinnedMeshRenderer`". `SkinnedMeshRenderer` cho bầy là phương án đã loại |
| 2.1 | Thêm `Art/{Characters,Weapons,Environment,Textures,Animations,Volumes}`; `Client/Views/Zombies`; `Editor/Art`; nguồn thô ở `ArtSource/` ngoài `Assets` |
| 2.2 | Thêm layer `Ragdoll` (13), va chạm với `World` và chính nó; không vào mặt nạ đạn, tầm nhìn, NavMesh |
| 3.3 hoặc 6 | Ghi ràng buộc mục 3.7: đầu hiển thị lệch không quá 0,10 m so với cầu đầu; mọi thân cao 1,8 m |
| 4 | Collider màn chơi tách khỏi lưới hiển thị. **Nướng sáng là lệnh riêng** `ProjectBuilder.BakeLighting`: `BuildAll` ghi đè scene, nên phải gắn lại dữ liệu sáng hoặc báo "sáng đã cũ" |
| 4 | Tham số bản build thêm `-gz-quality <low\|medium\|high\|ultra>` và `-gz-view <tên>` (camera cố định để chụp trước/sau) |
| 5 | Bảng GPU thay bằng mục 2.4; danh sách cắt thay bằng mục 6; đoạn "Vẽ zombie" thay bằng mục 3 |
| 7 | Lát 6 tách thành G1–G7; G2 nên chạy **trước** khi engineer hoàn thiện hiển thị zombie khối hộp |
| 04 mục 8 | "Tia máu cách điệu" thành máu tả thực (designer sửa) |

Interface `IZombieHordeView`, `ZombieState`, `GameplayEvent` **không cần đổi**.

## 4. Súng, đồng đội, VFX
### 4.1 Súng góc nhìn thứ nhất
- Một camera, vì STP không đi cùng camera stacking. Chống xuyên tường: thu nhỏ cả cụm tay súng khoảng 0,3 lần **quanh tâm camera**; hình chiếu không đổi nhưng súng nằm trong bán kính thân 0,35 m. Near clip 0,03 m. Không cần shader riêng **[Kiểm]** bóng nhận được và AO.
- Tay + súng: một Animator, `SkinnedMeshRenderer`, tổng ≤ 45 k tam giác, không đổ bóng. Nội dung che dưới 1/4 màn hình, tâm ngắm luôn trống.
- Lắc, giật lùi, ngắm bằng mã theo khóa ở 04 mục 8. Hướng bắn luôn từ Sim; súng chỉ minh họa.
- Người chơi tại chỗ không thấy thân mình; thân vẫn đổ bóng (`ShadowsOnly`).
### 4.2 Đồng đội
6 `SkinnedMeshRenderer` + Animator, `meshDeformation = GPUBatched` (tự lùi về GPU thường nếu lưới không đủ điều kiện **[TL]**). LOD 25 k / 10 k / 4 k. Tầng dưới: di chuyển; tầng trên: ngắm, bắn, nạp, đẩy; toàn thân: gục, cứu, băng bó. Mỗi người khác dáng và một mảng màu nhận diện đọc được ở 20 m; tên và viền do HUD lo.
### 4.3 VFX
Dùng Particle System có sẵn; không thêm Visual Effect Graph ở M1. Mọi thứ có pool, làm nóng khi nạp trận.
| Hiệu ứng | Cách làm | Trần |
|---|---|---|
| Lửa nòng | 1–2 quad flipbook ngẫu nhiên góc + đèn 0,05 s | 6 quad; 4 đèn |
| Vệt đạn | Quad kéo dài theo `ShotFired` → `BulletImpact`, 0,06 s; ghi motion vector 0 | 32 |
| Trúng zombie | Tia máu flipbook + sương máu ngắn; đầu mạnh hơn | 24 |
| Máu lên tường, sàn | `DecalProjector` sâu 0,15 m, atlas 8 mẫu, mờ sau 30 s | 64 |
| Trúng vật | Bụi, mảnh, tia lửa, lỗ đạn theo chất liệu | 32 |
| Khói súng, bụi, sương | Hạt mềm, tối đa 3 lớp chồng gần camera | 150 hạt |
| Vỏ đạn | Lưới instanced, quỹ đạo tính tay | 40 |

- Chất liệu bề mặt: component `SurfaceKind` trên collider `World`, Client tự raycast lại quanh `BulletImpact`. Không đổi sự kiện.
- Hạt nằm trước STP có thể nhòe; kiểm riêng vệt đạn và tia lửa. Có tùy chọn giảm máu và giảm chớp sáng.
### 4.4 Shader phải viết
| Shader | Loại | Ghi chú |
|---|---|---|
| `GZ_ZombieLit` + `GZ_ZombieSkinning.hlsl` | HLSL | mục 3.4; keyword riêng: chỉ `LOD_FADE_CROSSFADE` |
| `CS_ZombiePalette` | Compute | lấy mẫu, trộn 2 clip + 1 lớp cộng thêm |
| `GZ_BlobShadow` | HLSL nhỏ | vệt tối giả |
| `GZ_WetSurface` | Shader Graph Lit | trộn hai lớp, vũng nước, bẩn theo màu đỉnh |
| `GZ_LightCone` | Shader Graph Unlit | mềm theo độ sâu, mờ khi gần |
| `GZ_ParticleSoft` | Shader Graph (particle) | flipbook, mềm theo độ sâu |
| `GZ_HeightFog` | Full Screen Pass | chỉ Rất cao |

Còn lại dùng `URP/Lit`. Da, tóc, vải không có shader riêng ở M1.

### 4.5 Bóng của người đi lại dưới đèn nướng sẵn (0.7)

Đèn đường và biển hiệu là đèn Baked nên thứ gì đứng yên đã có bóng trong lightmap, còn người và zombie thì không. Từ 0.7:

1. `StreetLamps` giao cho shader các đèn gần camera nhất, kèm bản đồ tường chắn của từng đèn (đã có từ phần khói bụi).
2. `LampCasts` chọn 2/3/4 đèn (mức Vừa/Cao/Rất cao) chiếu nhiều nhất lên những người gần camera. Đèn được chọn giữ chỗ cho tới khi có đèn hơn hẳn; bóng hiện và tắt trong 0,35 giây.
3. Mỗi đèn vẽ một ảnh chiều sâu chỉ có người và zombie (pass `LampCast` của `GZ_ZombieLit`, pass `Cast` của `GZ_LampCast` cho sáu nhân vật và thứ họ cầm). Dùng đúng LOD của bóng thường.
4. Một lượt toàn màn hình (`Shade`) tính xem mỗi điểm ảnh bị ai che đèn nào, rồi bớt đúng phần sáng của đèn đó. Mép bóng rộng dần theo khoảng cách tới người đổ bóng. Tường, đường, đồ vật và chính người đều đi qua lượt này, nên không shader nào khác phải thêm biến thể.

Ánh sáng trên thân: `GZ_LampBody.hlsl` lấy phần của đèn đường ra khỏi light probe (probe chỉ giữ một bậc cầu điều hòa nên hầu như không biết hướng) và chiếu lại từng đèn từ chỗ nó treo, có vệt bóng và viền sáng. Phần còn lại của probe chỉ bớt độ sáng, giữ nguyên sắc: trừ theo từng kênh màu thì đèn vàng để lại một lớp dư màu xanh. Viền sáng giúp thấy zombie trong tối (`_RimStrength`) cũng lấy màu của ánh sáng chung quanh. Dùng trong `GZ_ZombieLit`, `GZ_BodyLit` (nhân vật) và `GZ_HandheldLit` (súng, tay).

## 5. Ngân sách asset
### 5.1 Lưới và texture
| Loại | Tam giác LOD0 | Texture mỗi bộ |
|---|---|---|
| Zombie (6 thân) | 14 k | 1 bộ 2K |
| Nhân vật (6) | 25 k | thân 2K + đầu 2K |
| Tay + súng | 20 k + 25 k mỗi súng | súng 1 bộ 4K (Cao trở lên), tay 2K |
| Kiến trúc mô-đun | 200–3 000 mỗi mảnh | vật liệu lặp 2K, 512 texel/m |
| Đồ vật lớn (xe buýt, sạp) | 8–15 k | 2K |
| Đồ vật nhỏ | 300–3 000 | 1K hoặc atlas chung 2K |
| VFX, decal | – | atlas 1K–2K |

Khung nhìn: tối đa 1,5 triệu tam giác mỗi pass màu, trong đó môi trường ≤ 600 k. Tổng lệnh vẽ mọi pass ≤ 1 200. Đồ vật có từ 500 tam giác phải có LOD.

**Một bộ PBR = 3 tấm:** `_BC` màu (BC7, sRGB), `_N` pháp tuyến (BC5), `_MOS` kim loại / AO / nhẵn (BC7, Linear; kênh theo `_MetallicGlossMap` và `_OcclusionMap` của URP: R kim loại, G AO, A nhẵn). Với mipmap: 1K = 4,2 MB, 2K = 16,8 MB, 4K = 67 MB. Không dùng texture 8K.
### 5.2 VRAM, mức Cao
| Nhóm | MB | Nhóm | MB |
|---|---|---|---|
| Môi trường: 50 bộ 2K | 840 | Lưới | 250 |
| Đồ vật: 60 bộ 1K | 250 | Render target, lịch sử STP, AO, bloom | 200 |
| Zombie: 6 bộ 2K + hoạt ảnh | 125 | Bản đồ bóng | 50 |
| Nhân vật: 12 bộ 2K | 200 | VFX, decal, giao diện | 150 |
| Tay và 3 súng | 220 | Lightmap, APV, probe | 300 |

Tổng khoảng **2,6 GB**, trần cứng **3,5 GB** do game cấp. Phần còn lại dành cho Windows, trình điều khiển và phân mảnh. Bật Mipmap Streaming sau khi có số đo, ngân sách 1,5 GB, loại trừ súng, tay và giao diện.
### 5.3 Cài đặt import (`ArtImportPostprocessor` ép theo thư mục và hậu tố)
- Texture: nén chất lượng cao, mipmap bật, `Read/Write` tắt, đúng sRGB/Linear, Aniso 4 (nền 8). Giới hạn cỡ theo bảng 5.1.
- Lưới: đơn vị mét, `Read/Write` tắt trừ lưới baker cần, nén lưới tắt cho nhân vật, tangent lấy từ tệp hoặc MikkTSpace, UV2 riêng cho vật nhận lightmap.
- Rig: Humanoid cho thân và clip; bật `Optimize Game Objects` cho đồng đội.
- Tệp sai quy ước báo lỗi khi import. Vật liệu nhúng trong FBX không được nhập.
### 5.4 Ổ đĩa (D còn khoảng 31 GB)
| Mục | Trần | Ghi chú |
|---|---|---|
| `ArtSource/` (bản gốc, `.blend`) | 4 GB | không đưa vào git; xóa tệp nén sau khi nhập |
| `Assets/` | 4 GB | tải đúng cỡ cần, không tải 8K |
| `Library/` tăng thêm | 5 GB | texture đã nén, cache shader, cache ánh sáng |
| Git LFS cục bộ | 4 GB | mỗi bản của tệp nhị phân lưu thêm một lần |
| Build + `.tmp` | 3 GB | giữ một bản build |

Tổng **20 GB**, giữ lại tối thiểu **10 GB** trống. Báo người dùng trước mỗi lô lớn hơn 1 GB (quy tắc `CLAUDE.md`). Cache ánh sáng của Unity mặc định có thể nằm trong hồ sơ người dùng ở ổ C: phải chuyển về `.cache/` trước lần nướng đầu tiên **[Kiểm]**.

## 6. Kế hoạch đo
- **Tái dùng** `PerfHorde`, `PerfHordeSession`, `PerformanceRecorder` và cách đo ở 03 mục 5: bỏ 10 s, đo 60 s, 3 lần, lấy lần thấp nhất. Đạt khi `avgFps` ≥ 60, `low1PercentFps` ≥ 45 (AC-29), `minAliveZombies` = 150.
- **Đề nghị engineer thêm vào JSON:** `qualityTier`, `renderScale`, `drawCalls`, `triangles`, `gfxMemoryMB`, `visibleZombiesPerLod`. Bộ đếm nào có trong bản không Development **[Kiểm]**; giá trị 0 hoặc −1 là phép đo hỏng.
- **Cảnh đo cần khó hơn:** `PerfHorde` hiện là sàn trống. Thêm `-gz-view`: (a) `horde-close`: 40 con trong 10 m, đang bắn; (b) `market-wide`: nhìn dọc sân chợ C ở `Level_M1`; (c) `holdout`: vùng cứu hộ F với đèn, khói, 40 xác. Mốc 60 fps phải đạt ở cả ba.
- **Tìm nút thắt:** `gpuMsAvg` so với `cpuMsAvg`; chi phí từng pass đo bằng cách tắt từng tính năng, chụp Frame Debugger khi cần. Đo lại sau mỗi lát.
- **Khựng khi gặp hiệu ứng lần đầu:** DX12 tạo pipeline lúc vẽ lần đầu. Làm nóng shader bằng `GraphicsStateCollection` khi nạp trận **[Kiểm]** và theo dõi `frameMsMax`.

**Cắt theo thứ tự khi vượt GPU** (đo sau mỗi bước):
1. Đèn phụ đổ bóng 2 → 1, tầm bóng 35 → 25 m.
2. Nón sáng, khói: giảm lớp chồng.
3. Zombie đổ bóng 20 → 12 m, bóng dùng LOD2.
4. Trần LOD0 / LOD1: 12 / 38 → 8 / 30.
5. Render scale 0,86 → 0,77 → 0,67.
6. Tắt AO, dựa vào AO trong texture và lightmap.
7. Hạ mặc định xuống mức Vừa và báo người dùng.

**Vượt CPU:** đưa `ZombieAnimator` sang Burst Job; giảm lô nhỏ; gộp vật liệu môi trường. **Vượt VRAM:** súng 4K → 2K, môi trường mip limit 1/2, rồi bớt bộ vật liệu. **Không cắt:** số zombie, viền sáng zombie, tín hiệu đòn đánh.

## 7. Các lát việc
Chỉ một tiến trình Unity mở dự án tại một thời điểm: các lát chạy tuần tự, phải xin quyền giữ Unity từ engineer. Việc ngoài Unity (Blender, soạn shader, chọn asset) làm song song. Mỗi lát: compile sạch, test cũ xanh, ảnh trước/sau cùng camera trong `.tmp/shots/<lát>/`, một báo cáo JSON.

| Lát | Tệp sở hữu | Nội dung | Xong khi |
|---|---|---|---|
| **G1. Nền dựng hình** | `Assets/Settings/PC_*`, `Art/Volumes`, `Client/Graphics/GraphicsTierApplier.cs`, `Editor/Art/RenderSetupBuilder.cs`, `Editor/LightingBuilder.cs` | 4 mức, STP, bóng, hậu kỳ, đêm tạm; `-gz-quality`, `-gz-view` (cùng engineer) | Ảnh 4 mức; số đo nền hợp lệ 60 s; không lỗi console |
| **G2. Zombie, chứng minh kỹ thuật** | `Client/Views/Zombies/*`, `Art/Shaders/Zombie/*`, `Editor/Art/ZombieAnimBaker.cs` | 1 thân + 5 clip thử, trọn đường ở 3.2, 5 pass, motion vector | 150 con chạy; sai số nướng ≤ 5 mm; dưới 110 lệnh vẽ; không vệt nhòe STP; GPU của bầy ≤ 5 ms. **Cổng quyết định:** hỏng thì lùi về C, rồi A có LOD |
| **G3. Zombie hoàn chỉnh** | như G2, `Art/Characters/Zombies`, `Prefabs/PF_ZombieRagdoll` | 6 thân, đủ clip, LOD, biến thể, vết thương, ragdoll, xác | Mọi dòng bảng 3.6 có ảnh; kiểm đầu đạt; đọc được 3 biến thể ở 20 m |
| **G4. Góc cảnh mẫu** | `Editor/Art/LevelArtBuilder.cs`, `Art/Environment`, `Art/Textures` | Hoàn thiện **chỉ** B3 + góc nam sân chợ C, sáng nướng, probe, nền ướt | Delivery lead duyệt ảnh thay người dùng trước khi làm cả màn (ảnh vẫn gửi người dùng xem, không chặn G5); lưới lệch collider ≤ 5 cm |
| **G5. Cả màn** | như G4 | Phủ hết các vùng, bảng hiệu, sương, đèn dẫn đường | Test cổng và NavMesh vẫn xanh; `market-wide` đạt mốc; VRAM ≤ 3,5 GB |
| **G6. Súng, đồng đội, VFX** | `Client/Vfx`, `Art/{Weapons,Vfx}`, `Art/Characters/Survivors`, prefab hiển thị | mục 4 | Đủ phản hồi ở 04 mục 8; 0 byte GC khi giao tranh; `holdout` đạt mốc |
| **G7. Chỉnh và khóa** | tất cả ở trên | Chỉnh màu thống nhất, làm nóng shader, cắt theo mục 6 | AC-29 đạt ở 3 góc đo, mức Cao; bảng số trước/sau; QA nhận bàn giao |

- Phụ thuộc: G2 cần lát 2 của engineer xong (đã có mã `ZombieRenderer`, `PerfHorde`). G4 cần `LevelBuilder` ở lát 3. G6 cần `Client/{Camera,Views}` ở lát 3.
- G2 có thể dùng nhân vật thử bất kỳ đúng giấy phép; không chờ asset cuối.
- Ranh giới với engineer: `LevelBuilder` giữ collider, tọa độ, NavMesh; `LevelArtBuilder` chỉ thêm lưới hiển thị con, không collider, chạy sau và gọi lại được nhiều lần.

## 8. Yêu cầu gửi artist
**Chung:** FBX, đơn vị mét, Y hướng lên, Z hướng tới, transform đã áp. Tên không dấu: `MS_`, `T_<Tên>_<BC|N|MOS>`, `A_<Tên>`. Pháp tuyến kiểu OpenGL (+Y). Texture PNG hoặc TGA vuông, lũy thừa 2; màu đúng dải PBR, không nướng sáng tối vào màu. Mỗi tệp kèm nguồn, giấy phép và ghi rõ có phải AI tạo.

| Hạng mục | Cần có |
|---|---|
| Zombie | 6 thân cao đúng 1,8 m: 2 to nặng, 2 trung bình, 2 gầy. 14 k tam giác, **một** vật liệu, tư thế T hoặc A, xương humanoid ≤ 40, tối đa 4 trọng số mỗi đỉnh. Mặt nạ màu áo quần trong một texture riêng. **Làm mẫu 1 thân trước cho G2** |
| Clip zombie | Humanoid, 30 fps, lặp kín, tại chỗ: đứng ×2, đi lê ×2 (0,8 m/s), đi nhanh (2 m/s), chạy ×3 (3,5 / 4,4 / 5,3 m/s), đi ngang ×2, đánh ×3 (điểm chạm đánh dấu), khựng trước/sau, ngã ×3. Tổng ≤ 60 giây. **Đầu ở gần trục thân, cao khoảng 1,64 m; ít chồm** |
| Nhân vật | 6 người Việt khác dáng và màu áo, 25 k, humanoid, xương tay cầm súng `Socket_Weapon_R` |
| Clip nhân vật | Đi/chạy 8 hướng, ngồi, nhảy, ngắm và bắn 3 súng, nạp, đẩy, gục, cứu, băng bó |
| Tay và súng | Tay có ngón, 3 súng hư cấu (không nhãn hiệu), bộ phận động tách rời, `Socket_Muzzle`, `Socket_Eject`; clip lấy, bắn, nạp, đẩy khớp thời gian ở 04 mục 3 |
| Môi trường | Bộ mô-đun lưới 1 m hoặc 2 m: tường ống, cửa cuốn, mái tôn, sạp chợ 2,4×1,2×1,2, xe buýt 10×2,5×3, xe ba gác, cột điện và dây, bảng hiệu. Kích thước ngoài khớp 04 mục 10 |
| Vật liệu lặp | Bê tông ẩm, nhựa đường, gạch vỉa hè, tường vôi bong, tôn gỉ, gỗ cũ, bạt nhựa |
| VFX | Flipbook lửa nòng, khói, máu; atlas decal máu 8 mẫu, lỗ đạn 4 chất liệu |

**Tiêu chí nhận với lưới AI:** phải dựng lại lưới, UV sạch, không dính ngón hay dính quần áo vào thân, biến dạng tốt ở vai và hông. Lưới AI thô không dùng trực tiếp cho nhân vật có xương.

## 9. Rủi ro
| Rủi ro | Mức | Giảm thiểu |
|---|---|---|
| Motion vector instanced hoặc `matProps` không chạy như dự tính | Cao | Thử đầu tiên ở G2; lùi sang `RenderMeshIndirect` tự đọc buffer; sau đó FSR1 + SMAA |
| Asset nhiều nguồn, không đồng nhất | Cao | Góc cảnh mẫu G4 làm chuẩn; chuẩn hóa màu, độ nhám; ít bộ vật liệu, dùng lại nhiều |
| Mức Cao không đạt 60 fps | Cao | Đo từ G2; danh sách cắt; mức Vừa đã sẵn |
| Đầu hiển thị lệch vùng bắn | Cao | Baker báo lỗi; phương án hai ở 3.7 |
| Đêm tả thực làm khó thấy zombie | Trung bình | Kiểm ảnh ở 10 / 20 / 25 m trên màn hình thường; thanh chỉnh độ sáng |
| Ổ đĩa đầy | Trung bình | Trần ở 5.4, kiểm dung lượng đầu mỗi lát |
| Nướng sáng mất khi dựng lại scene, hoặc quá lâu | Trung bình | Lệnh nướng riêng; bản nháp độ phân giải thấp khi làm việc |
| Biến thể shader nhiều, build lâu | Trung bình | Bỏ keyword không dùng, bỏ DX11 nếu mọi máy mốc chạy DX12 |
| Màn ngẫu nhiên về sau không hợp lightmap một khối | Trung bình | Mô-đun hóa ngay từ G4; khi có màn ngẫu nhiên thì xét chỉ dùng APV |
| Bám cập nhật shader khi nâng URP | Thấp | Một include chung; giữ nguyên phiên bản đến hết M1 |

## 10. Quyết định còn mở (kèm mặc định)
1. **Thời điểm trong ngày:** đêm sau mưa. 04 chưa quy định; engineer đang dựng nắng chiều.
2. **Đèn pin gắn súng, chỉ hiển thị:** có. Cần designer xác nhận không ảnh hưởng luật phát hiện.
3. **Mức máu me:** máu và vết thương, **không** cắt rời chi. Kèm tùy chọn giảm máu.
4. **Đầu zombie:** căn hoạt ảnh theo Sim, không đổi `HitMath`.
5. **`CLAUDE.md` và `01-requirements.md`** vẫn ghi "low-poly": người điều phối cập nhật.

## 11. Nguồn đã kiểm
- Mã cục bộ: `com.unity.render-pipelines.universal@9b1eb8be54e0`, `com.unity.render-pipelines.core@e18bd88df4e3`; API `forceMeshLod`, `LightBaker`, `MeshDeformation` trong XML của Editor 6000.6.6f1; danh sách define trong `Library/Bee`.
- Tài liệu 6000.6 (gốc `https://docs.unity.com/en-us/engine/6000.6/`): `manual/whats-new/unity66`, `script-reference/unityengine/graphics/rendermeshinstanced`, `script-reference/unityeditor/meshdeformation/gpubatched`, và các trang Mesh LOD Introduction, Unity Compute Light Baker, Adaptive Probe Volumes in URP, Make a GameObject compatible with the GPU Resident Drawer.
- SSR: `https://discussions.unity.com/t/preview-of-screen-space-reflections-for-urp/1721494`.
- STP, chỉ đọc qua kết quả tìm kiếm, bản 6000.3: `https://docs.unity3d.com/Manual/urp/stp/stp-enable.html`.
