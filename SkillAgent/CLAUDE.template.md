# <Tên game>

Unity <phiên bản>, <URP/Built-in>, <mobile/PC>. Agent điều khiển Editor qua Feeder MCP (`.mcp.json`).

## Skill của project (ưu tiên hơn skill global)

- `startclass-flow`: khởi tạo và luồng chạy (GameController, StartClass, SetInfo, Awake, OnValidate).
- `game-coding`: code tối ưu, hệ thống có sẵn, kiểu viết.
- `prefab-naming`: tên, folder, cách tạo prefab.
- `ui-preview`: chụp UI thật, dựng 4 phương án hiệu ứng trong 1 file HTML để chọn trước khi code.

Khi prompt có "ui-preview", "dùng preview" hoặc "preview trước", hoặc khi làm hiệu ứng/animation UI mà chưa chốt kiểu:
gọi skill `ui-preview` trước, chỉ viết code Unity sau khi người dùng chọn phương án.

Các skill này **ghi đè** `unity-coding`, `unity-ui-panel` và `unity-core:*` ở những điểm trùng:

- Hàm khởi tạo là `StartClass()`, không phải `Initialize()`. Chuỗi khởi tạo bắt đầu từ
  `GameController.Start()`.
- `SetInfo(...)` là hàm set chính của object spawn lúc runtime, được phép dùng.
- Phần nào các skill global nói mà skill project không nhắc tới thì vẫn áp dụng skill global.

## Thông tin project

- Folder game: `Assets/_<GameName>/`, namespace `<GameName>`.
- Entry: `Assets/_<GameName>/Scripts/Core/GameController.cs`.
- Hệ thống dùng: `FastSaveData` (Vtcong), `EventManager` (NabaGame), `VtcFastPool` (Vtcong), UniTask,
  `CustomBehaviour` (Vtcong), DOTween, Odin.

## Việc còn tồn

- (ghi lỗi hoặc việc cần dọn ở đây)
