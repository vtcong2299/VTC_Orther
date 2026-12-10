# Changelog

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
