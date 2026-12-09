# Changelog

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
