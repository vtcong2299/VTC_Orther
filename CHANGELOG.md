# Changelog

## [1.6.0] - 2026-12-10

### Added
- **VTC > Add Package > UI Particle (ParticleEffectForUGUI)** và **Uni Window Controller**: cài
  `com.coffee.ui-particle` và `com.kirurobo.uniwinc` từ git.

## [1.5.0] - 2026-12-10

### Added
- **VTC > Pixel Art > Generator**: vẽ pixel art (nhân vật có animation, trang bị theo slot, icon, prop, tile,
  background) từ mô tả hoặc ảnh ref bằng Claude Code (`claude -p`, trả lưới pixel JSON) hoặc API sinh ảnh bất kỳ qua
  HTTP. Có preview, rồi nhập thành sprite đã cắt. Loại có animation ra Sprite Library Asset cho từng slot, prefab paper doll
  (`SpriteLibrary` + `SpriteResolver` cho mỗi slot) và `AnimationClip` đổi label mọi slot cùng lúc.
- Tab **Cài đặt** trong cửa sổ Pixel Art (vẽ bằng Odin, lưu ở `ProjectSettings/VtcPixelArt.asset`): kích thước, pivot, palette, phong cách,
  slot, animation, backend, theo từng project.
- **VTC > Add Package > Pixel Art (2D Animation + Aseprite)**: cài `com.unity.2d.sprite`, `com.unity.2d.animation`,
  `com.unity.2d.aseprite`. Phần Pixel Art cần thêm Odin Inspector.
- Mỗi animation có cột **Vẽ** (bật/tắt nhanh ở tab Vẽ) để bỏ animation không cần cho từng con.
- Palette mặc định 48 màu, tối đa 62 (chỉ số `0-9 a-z A-Z`).
- Nút **Đo pixel ảnh ref**: tìm tỉ lệ phóng, kích thước gốc, khung vật thể của ảnh pixel art; áp nhanh vào khung loại hoặc PPU.
- Backend Claude Code mặc định `sonnet` + effort `low` và chạy tối giản (không MCP, hook, CLAUDE.md): icon 32x32 từ khoảng 140 giây ($0.60) xuống khoảng 30 giây ($0.05). Cảnh báo khi lưới quá lớn.
- Skill `pixel-art` cho Claude Code.
- Tool MCP `vtc-vfx` (cần `com.vtcong.mcp`): material `VTC/VFX/Uber` từ recipe (gradient map, mask, noise distort,
  dissolve có viền, fresnel, soft particle, chế độ pixel), vertex stream và curve Custom1 cho emitter uber, mesh VFX
  sinh bằng code (cung, vòng, đĩa, nón, trụ, vòm, cầu), bản pixel art của texture VFX, nhập hiệu ứng pixelfx thành
  prefab ParticleSystem. Kèm skill `vtc-vfx`.

### Changed
- PixelFX: logic xuất tách sang `PixelFxExporter` (gọi được từ code). Khi có Unity MCP, Export ParticleSystem dùng
  material `VTC/VFX/Uber` chế độ pixel thay cho URP Particles.

## [1.4.0] - 2026-12-10

### Added
- **VTC > Add Package > PixelFX (2D pixel art)**: clone pixelfx vào `PixelFX~/`, chép skill cho Claude Code, cài
  `com.unity.2d.sprite`.
- **VTC > PixelFX > Export Effect**: preview hiệu ứng ngay trong cửa sổ (nền, zoom, palette), rồi xuất thành sprite
  đã cắt kèm `AnimationClip` (Export Animation) hoặc prefab `ParticleSystem` (Export ParticleSystem, Alpha/Additive). Chỉ biên dịch khi project có `com.unity.2d.sprite`.

## [1.3.0] - 2026-12-10

### Added
- **VTC > Sculta**: thêm Sculta MCP vào `.mcp.json`, cài glTFast, tạo script `.sculta` mẫu, dựng `.sculta`
  thành `.glb` qua `npx sculta-3d`.

## [1.2.0] - 2026-12-09

### Added
- `CLAUDE.template.md` có mục `Cách trả lời`: agent in đậm ý chính, đánh dấu `⚠️`/`✅`/`❌`, thêm mục
  `📌 Cần chú ý` cuối câu trả lời dài.
- Skill Agent tự chèn mục `Cách trả lời` vào `CLAUDE.md` đã có của project nếu chưa có.

## [1.1.0] - 2026-12-09

### Added
- **VTC > Add Package > Multi-Leg Locomotion** cài `com.vtcong.multileg` từ git.

## [1.0.0] - 2026-12-08

### Changed
- Cài bằng git URL (`https://github.com/vtcong2299/VTC_Orther.git`) thay cho `.unitypackage`.
- `UI` chỉ biên dịch khi project có VTC UI (`com.vtcong.ui`) và Odin Inspector.
- `CameraForward` tách ra assembly riêng `vtcong.orther.cameraforward`, chỉ biên dịch khi có VTC Custom Behaviour;
  phần còn lại của `Core` không cần package đó nữa.
- Skill Agent đọc skill từ đúng thư mục của package (git package nằm trong `Library/PackageCache`).
- `UiCapture` nhận cả prefab nằm trong `Packages/`.
