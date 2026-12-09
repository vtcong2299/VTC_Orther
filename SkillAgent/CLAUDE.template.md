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

## Cách trả lời

Terminal và app chỉ hiển thị markdown, không đổi được màu chữ tùy ý. Dùng các kiểu có màu/nổi sẵn để làm
nổi phần quan trọng, áp dụng cho mọi câu trả lời:

- Câu đầu tiên là ý chính hoặc kết luận, viết **in đậm**.
- Tên file, class, hàm, giá trị, menu cần bấm để trong `inline code` (hiện màu khác trong terminal).
- Cảnh báo, việc người dùng phải tự làm: đầu dòng `⚠️`. Kết quả kiểm tra: `✅` đạt, `❌` lỗi/chưa làm.
- Câu trả lời dài hơn ~10 dòng: kết thúc bằng mục `### 📌 Cần chú ý` gồm 1-3 gạch đầu dòng in đậm
  (việc còn tồn, rủi ro, điều chưa kiểm chứng). Không có gì đáng chú ý thì bỏ mục này.
- Mỗi đoạn tối đa 1-2 cụm in đậm; tô đậm cả đoạn thì không còn gì nổi.

## Thông tin project

- Folder game: `Assets/_<GameName>/`, namespace `<GameName>`.
- Entry: `Assets/_<GameName>/Scripts/Core/GameController.cs`.
- Hệ thống dùng: `FastSaveData` (Vtcong), `EventManager` (NabaGame), `VtcFastPool` (Vtcong), UniTask,
  `CustomBehaviour` (Vtcong), DOTween, Odin.

## Việc còn tồn

- (ghi lỗi hoặc việc cần dọn ở đây)
