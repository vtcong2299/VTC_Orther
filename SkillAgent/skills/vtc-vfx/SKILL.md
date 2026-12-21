---
name: vtc-vfx
description: Khối dựng VFX thêm cho vfx-apply (VTC_Orther) - material uber 'VTC/VFX/Uber' (gradient map, mask, noise distort, dissolve có viền, fresnel, soft particle, chế độ pixel), mesh VFX sinh bằng code (cung chém, vòng sóng, đĩa, nón, trụ, vòm, cầu), bản pixel art của texture VFX, và nhập hiệu ứng pixelfx thành prefab ParticleSystem, kèm kho ảnh ref dùng chung ~/.vtc/VTC_Ref_VFXImage (khoảng 4000 contact sheet VFX) để tham khảo khi làm chưa giống ref hoặc cần texture/hình đẹp hơn. Dùng cùng matrix-vfx khi làm hiệu ứng cần mesh hoặc shader đặc biệt - "vệt chém", "sóng xung kích", "dissolve", "lửa có gradient", "vfx pixel", "hiệu ứng 2D pixel", "nhập pixelfx", "mesh vfx", "chưa giống ref", "vfx chưa đẹp".
---

# VTC VFX (tool `vtc-vfx`)

Tool nằm trong `VTC_Orther/Vfx`, chỉ biên dịch khi project có `com.vtcong.mcp`; action `pixelfx` cần thêm
`com.unity.2d.sprite` và pixelfx đã cài (VTC > Add Package > PixelFX). Tool tắt sẵn: `tool-set-enabled-state`
`vtc-vfx` = true. Mọi asset sinh ra được dùng trong `vfx-apply` bằng đường dẫn asset, nên luồng làm VFX vẫn là
skill `matrix-vfx` (spec JSON, preview, history); tool này chỉ thêm vật liệu dựng.

## Quy trình: preview trước, duyệt mới tạo

Không tạo VFX thật trước khi user duyệt.

1. Dựng bản nháp trong `Assets/_MxVfxDraft/`: prefab, và material/mesh/texture với tên có tiền tố `_draft_`.
2. `vfx-preview` bản nháp (contact sheet; thêm `bg` sáng nếu có blend alpha). Gửi ảnh cho user kèm 1-2 dòng mô tả,
   rồi dừng lại chờ.
3. User muốn sửa thì sửa bản nháp và preview lại. User duyệt thì mới tạo bản thật ở đường dẫn đích
   (`Assets/VFX/...` hoặc đường dẫn user đã nói) bằng cùng spec và recipe, rồi chuyển bản nháp vào thùng rác.

## Kho ảnh ref khi chưa giống ref

Khi bản nháp chưa giống ref user gửi, user không có ref, hoặc cần ý tưởng cho texture/hình khối đẹp hơn: tra kho ảnh ref
VTC_Orther trước khi đoán tiếp. Kho có khoảng 4000 ảnh `.jpg`, mỗi ảnh là
contact sheet 2x2 (512px, nền xám, đọc trái sang phải rồi xuống dưới theo thời gian) của một prefab VFX thật từ các
pack (Epic Toon FX, Polygon Arsenal, Voxel Arsenal, Hovl, game của studio...). Đường dẫn `<pack>/.../<TênPrefab>.jpg`
cho biết loại hiệu ứng (Slash, Explosion, Projectile, Zone, Loot, Fire...).

Kho nằm ở `~/.vtc/VTC_Ref_VFXImage/` (Windows: `%USERPROFILE%\.vtc\VTC_Ref_VFXImage\`), mọi project trên máy dùng
chung, không nằm trong package. Chưa có thư mục này thì nhờ user bấm **VTC > VFX Ref Images (tải / cập nhật)**; user
không tải thì làm tiếp không có kho và nói rõ. `index.txt` trong
kho liệt kê mọi ảnh, mỗi dòng một đường dẫn tương đối. Tìm theo từ khoá tiếng Anh bằng `Grep` trên `index.txt`
(`-i`, ví dụ `slash|sword`), rồi mở `<kho>/<dòng tìm được>` (đường dẫn tuyệt đối) bằng `Read` để xem. Thử vài từ
khoá đồng nghĩa (`explosion|blast|nova`, `heal|regen`, `aura|buff`), xem 3-5 ảnh gần nhất rồi rút ra: hình khối
(mesh hay billboard, mấy lớp), màu (lõi sáng, viền, màu tối dần), nhịp (khung nào bùng, khung nào tan), chi tiết phụ
(tia lửa, vòng sóng, khói). Dựng lại bằng `vfx-apply` + `uber`/`mesh`/`vfx-texture` của mình, không chép asset của pack.
Khi gửi preview cho user, nói ảnh ref nào đã tham khảo (tên file) để user so.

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
| `tiling`, `scroll` | `[u,v]`; `scroll` báo lỗi nếu texture wrap Clamp (glow sẽ trượt mất) |
| `polar` | `true`: uv cực, cho vòng sóng/xoáy |
| `ramp` | `"#200,#c20,#f80,#ffd"` tối đến sáng, sinh texture 256x1; độ sáng texture tra màu theo ramp |
| `mask`, `maskTiling` | texture nhân alpha |
| `noise`, `noiseTiling`, `noiseScroll` | noise dùng cho distort và dissolve (mặc định `vfx_noise` tự sinh) |
| `distort` | 0..1 méo uv theo noise |
| `dissolve` | số 0..1 hoặc `{amount, soft, edge, edgeColor}` |
| `fresnel` | số mũ; chỉ có tác dụng trên mesh |
| `soft` | khoảng mềm khi chạm mặt đất; cần Depth Texture, không có ở 2D/ortho |
| `pixel` | `true` hoặc `{grid, steps}`: bám lưới texel, lượng tử alpha |
| `custom` | `true`: đọc Custom1.xy của particle (x cộng vào dissolve, y lệch U) |
| `cull`, `ztest`, `zwrite` | `off|back|front`, ... |

## streams

`path` = prefab đã `vfx-apply`. Gán vertex stream `Position, Normal, Color, UV, Custom1.xy` cho mọi emitter dùng
uber, bật `custom` trên material. `recipe` tuỳ chọn `{"dissolve":"0:0,0.6:0.1,1:1","offset":0}`: curve theo
vòng đời, cú pháp giống `vfx-apply`. `offset` khác 0 trên texture Clamp sẽ đẩy hình ra ngoài.

## mesh

Ra `Assets/VFX/_Meshes/<name>.asset`. `uv.x` chạy dọc cung/vòng, `uv.y` từ trong ra ngoài hoặc dưới lên trên.

| Shape | Key chính (mặc định) |
|---|---|
| `arc` | `angle` 160, `radius` 1, `inner` 0.6, `taper` 0.7, `fade` 0.15, `plane` xy\|xz |
| `ring` / `disc` | `inner` 0.8 / 0, `segments` 48 |
| `cone` / `cylinder` | `height`, `top` (tỉ lệ bán kính đỉnh so với `radius`: cylinder 1, cone 0), `axis` x\|y\|z, `twist` (độ) |
| `dome` / `sphere` | `rings` 8 / 12 |

Mesh particle: thêm `"alignment":"Local"`. Preview tự đóng khung theo size particle, không theo mesh: truyền
`frame` (`"1.6@0,0,0.9"`) nếu hình bị cắt hoặc trống.

## pixel

`path` = texture nguồn; `recipe {name, pixels (mỗi frame, 32), steps (4), dither, palette, cutoff}`. Ra PNG
Point filter cạnh texture nguồn, giữ thông tin flipbook.

## pixelfx

`name` = id (`fire/torch`), `palette` tối đến sáng, `blend` add\|alpha, `path` = thư mục ra (mặc định
`Assets/VFX/PixelFX`). Ra prefab ParticleSystem (texture sheet chế độ Sprites) với material uber pixel. Pivot sprite
lệch tâm nên preview tự động có thể trống: truyền `frame` (`"3@0,1.5,0"`).

## Giới hạn

- Shader unlit, không nhận Light2D. Distort chỉ méo uv, không khúc xạ màn hình.
- Fresnel chỉ có nghĩa trên mesh; soft particle cần Depth Texture.
- `vfx-apply` chưa đặt được curve của module `customData`: dùng `streams` với `recipe`.
