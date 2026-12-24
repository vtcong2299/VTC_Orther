---
name: vtc-vfx
description: Tạo material, mesh và texture cho VFX Unity bằng tool vtc-vfx của VTC_Orther - material uber 'VTC/VFX/Uber' (gradient, mask, distort, dissolve có viền, fresnel, chế độ pixel), mesh cung chém, vòng sóng, nón, trụ, vòm, texture pixel art, và nhập hiệu ứng pixelfx thành prefab ParticleSystem; kèm kho khoảng 4000 ảnh VFX tham khảo. Dùng cùng matrix-vfx khi hiệu ứng cần mesh hoặc shader đặc biệt - "vệt chém", "sóng xung kích", "dissolve", "lửa có gradient", "vfx pixel", "hiệu ứng 2D pixel", "nhập pixelfx", "mesh vfx", cho VFX combat ("vfx chiêu", "vùng sát thương", "đạn", "nổ", "buff"), VFX trong UI ("coin bay", "glow item hiếm", "hiệu ứng mở rương"), VFX môi trường ("mưa", "lửa đuốc", "sương mù"), hoặc khi user nói "chưa giống ref", "vfx chưa đẹp".
---

# VTC VFX (tool `vtc-vfx`)

Tool chỉ biên dịch khi project có `com.vtcong.mcp`; action `pixelfx` cần thêm `com.unity.2d.sprite` và pixelfx đã cài
(VTC > Add Package > PixelFX). Tool tắt sẵn: bật bằng `tool-set-enabled-state` `vtc-vfx` = true. Luồng làm VFX vẫn là skill
`matrix-vfx` (spec JSON, preview, history); asset tool này sinh ra được dùng trong `vfx-apply` bằng đường dẫn.

## Quy trình: user duyệt preview rồi mới tạo thật

1. Dựng bản nháp trong `Assets/_MxVfxDraft/`: prefab, và material/mesh/texture tên có tiền tố `_draft_`.
2. `vfx-preview` bản nháp (thêm `bg` sáng nếu có blend alpha). Gửi ảnh kèm 1-2 dòng mô tả, rồi dừng lại chờ.
3. User muốn sửa thì sửa bản nháp và preview lại. User duyệt thì tạo bản thật ở đường dẫn đích (`Assets/VFX/...` hoặc đường
   dẫn user đã nói) bằng cùng spec và recipe, rồi chuyển bản nháp vào thùng rác.

## Luật theo loại hiệu ứng

Đọc thêm đúng một file khi hiệu ứng thuộc loại đó:

- Chiêu, đòn đánh, đạn, vùng sát thương, buff: [reference/combat.md](reference/combat.md)
- Nằm trong Canvas, nhận thưởng, độ hiếm: [reference/ui.md](reference/ui.md)
- Lặp mãi trong màn, thời tiết, nước, lửa, sương: [reference/environment.md](reference/environment.md)

Áp dụng cho mọi loại:

- Mobile: xương sống là mesh đơn giản có texture chạy trên đó, particle chỉ là phần phụ. Giới hạn nằm ở diện tích phủ chồng nhau,
  không phải số hạt: một vòng sóng bằng mesh nhẹ hơn nhiều so với cùng vòng đó bằng khói.
- Mỗi lớp trong suốt chồng nhau có `sortingOrder` riêng, lớp sáng nhất trên cùng, để không nhấp nháy khi camera di chuyển.
- Texture dữ liệu (noise, mask, flow) tắt sRGB; ramp không nén, Clamp, không mipmap.
- Lấy từ pool, tạo sẵn lúc load, `Clear` rồi `Play` khi dùng lại, seed ngẫu nhiên mỗi lần spawn.
- Hiệu ứng không tự gây sát thương hay quyết định thời điểm: gameplay gọi nó.

## Kho ảnh ref

Tra kho trước khi đoán tiếp khi: bản nháp chưa giống ref, user không có ref, hoặc cần ý tưởng texture/hình khối đẹp hơn.

- Vị trí: `~/.vtc/VTC_Ref_VFXImage/` (Windows: `%USERPROFILE%\.vtc\VTC_Ref_VFXImage\`), dùng chung mọi project. Chưa có thì
  nhờ user bấm **VTC > VFX Ref Images (tải / cập nhật)**; user không tải thì làm tiếp và nói rõ là không có kho.
- Mỗi ảnh là contact sheet 2x2 của một prefab thật, đọc trái sang phải rồi xuống dưới theo thời gian. Đường dẫn
  `<pack>/.../<TênPrefab>.jpg` cho biết loại hiệu ứng.
- Tìm: `Grep -i` trên `index.txt` bằng từ khoá tiếng Anh và từ đồng nghĩa (`slash|sword`, `explosion|blast|nova`,
  `aura|buff`), rồi mở 3-5 ảnh gần nhất bằng `Read` (đường dẫn tuyệt đối).
- Rút ra: hình khối (mesh hay billboard, mấy lớp), màu (lõi, viền, màu tối dần), nhịp (khung bùng, khung tan), chi tiết phụ.
  Dựng lại bằng tool của mình, không chép asset của pack. Gửi preview thì nói tên file ref đã tham khảo.

## Khi nào dùng gì

| Cần | Action |
|---|---|
| Vệt chém, sóng xung kích, khiên, cột sáng, vòm (mesh-first, ít overdraw) | `mesh` rồi renderer `{"renderMode":"Mesh","mesh":"<path>"}` |
| Màu lửa/điện theo gradient, tan biến có viền, méo noise, viền sáng mesh | `uber` rồi `"material":"<path>"` |
| Dissolve hoặc trượt U theo vòng đời từng particle | `uber` với `custom:true`, sau `vfx-apply` chạy `streams` |
| Game pixel 2D: texture VFX thành pixel art | `pixel`, rồi `uber` với `pixel:true` |
| Game pixel 2D: hiệu ứng có sẵn (lửa, nổ, phép...) | `list` từ khoá, rồi `pixelfx` |

## uber

`recipe` chỉ cần key muốn đổi. Ra `Assets/VFX/_Materials/Uber/<name>.mat`; tạo lại cùng tên giữ GUID.

| Key | Giá trị |
|---|---|
| `texture` | tên trong `Assets/VFX/_Textures` hoặc đường dẫn `Assets/...` (mặc định `vfx_glow`) |
| `blend` | `add` (phát sáng) `alpha` (khói, bụi) `premul` `mul` |
| `color`, `intensity` | `"#ff8020*3"` (HDR), số nhân |
| `tiling`, `scroll` | `[u,v]`; `scroll` báo lỗi nếu texture wrap Clamp |
| `polar` | `true`: uv cực, cho vòng sóng/xoáy |
| `ramp` | `"#200,#c20,#f80,#ffd"` tối đến sáng: độ sáng texture tra màu theo ramp |
| `mask`, `maskTiling` | texture nhân alpha |
| `noise`, `noiseTiling`, `noiseScroll` | noise cho distort và dissolve (mặc định `vfx_noise` tự sinh) |
| `distort` | 0..1 méo uv theo noise, không khúc xạ màn hình |
| `dissolve` | số 0..1 hoặc `{amount, soft, edge, edgeColor}` |
| `fresnel` | số mũ; chỉ có tác dụng trên mesh |
| `soft` | khoảng mềm khi chạm mặt đất; cần Depth Texture, không có ở 2D/ortho |
| `pixel` | `true` hoặc `{grid, steps}`: bám lưới texel, lượng tử alpha |
| `custom` | `true`: đọc Custom1.xy của particle (x cộng vào dissolve, y lệch U) |
| `cull`, `ztest`, `zwrite` | `off|back|front`, ... |

Shader unlit, không nhận Light2D.

## streams

`path` = prefab đã `vfx-apply`. Gán vertex stream `Position, Normal, Color, UV, Custom1.xy` cho mọi emitter dùng uber, bật
`custom` trên material. `recipe` tuỳ chọn `{"dissolve":"0:0,0.6:0.1,1:1","offset":0}`: curve theo vòng đời, cú pháp giống
`vfx-apply` (`vfx-apply` chưa tự đặt được curve của module `customData`). `offset` khác 0 trên texture Clamp đẩy hình ra ngoài.

## mesh

Ra `Assets/VFX/_Meshes/<name>.asset`. `uv.x` chạy dọc cung/vòng, `uv.y` từ trong ra ngoài hoặc dưới lên trên.

| Shape | Key chính (mặc định) |
|---|---|
| `arc` | `angle` 160, `radius` 1, `inner` 0.6, `taper` 0.7, `fade` 0.15, `plane` xy\|xz |
| `ring` / `disc` | `inner` 0.8 / 0, `segments` 48 |
| `cone` / `cylinder` | `height`, `top` (tỉ lệ bán kính đỉnh so với `radius`: cylinder 1, cone 0), `axis` x\|y\|z, `twist` (độ) |
| `dome` / `sphere` | `rings` 8 / 12 |

Mesh particle thêm `"alignment":"Local"`. Preview đóng khung theo size particle, không theo mesh: hình bị cắt hoặc trống thì
truyền `frame` (`"1.6@0,0,0.9"`).

## pixel

`path` = texture nguồn; `recipe {name, pixels (mỗi frame, 32), steps (4), dither, palette, cutoff}`. Ra PNG Point filter cạnh
texture nguồn, giữ thông tin flipbook.

## pixelfx

`name` = id (`fire/torch`), `palette` tối đến sáng, `blend` add\|alpha, `path` = thư mục ra (mặc định `Assets/VFX/PixelFX`). Ra
prefab ParticleSystem (texture sheet chế độ Sprites) với material uber pixel. Pivot sprite lệch tâm nên preview có thể trống:
truyền `frame` (`"3@0,1.5,0"`).
