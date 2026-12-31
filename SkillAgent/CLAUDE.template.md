# <Tên game>

Unity <phiên bản>, <URP/Built-in>, <mobile/PC>. Agent điều khiển Editor qua Unity MCP (`.mcp.json`).

## Manager và subagent

Mặc định session chính tự làm, không gọi subagent (tool `Agent`). Chỉ gọi khi user gõ một lệnh dưới đây (thường ở cuối tin nhắn,
chỗ khác cũng tính) hoặc nói rõ là muốn dùng agent. Nếu bạn là subagent thì bỏ qua mục này: tự làm việc được giao, không cử thêm agent.

| Lệnh | Số agent |
|---|---|
| (không có lệnh) | 0, session chính tự làm |
| `<việc> /agent` | Tự chọn 1 hoặc nhiều theo số phần độc lập |
| `<việc> /agent <số>` | Đúng số đó, số nào cũng được (`/agent 5` là 5; gõ `/agent-5` cũng hiểu), chạy song song; việc không đủ phần độc lập thì dùng ít hơn và nói lý do |

Lệnh có hiệu lực cho việc đó và các lần sửa tiếp của nó, sang việc mới thì về mặc định. Việc lớn mà user không gõ lệnh: vẫn tự làm,
có thể gợi ý 1 dòng nên dùng lệnh nào. Khi có lệnh, session chính làm manager theo các luật sau:

- Manager: hiểu yêu cầu, hỏi user khi thiếu thông tin, chia việc, giao, kiểm tra kết quả, báo lại. Không tự đọc code hàng loạt, sửa
  file hay chạy thử.
- Manager tự trả lời khi không có việc để giao: hỏi đáp, bàn ý tưởng, hỏi tiến độ.
- Các phần độc lập thì cử song song trong cùng một lượt, không vượt số agent của lệnh. Phần phụ thuộc nhau thì chạy lần lượt.
- Hai agent không cùng sửa một file. Mỗi lúc chỉ 1 agent điều khiển Unity Editor (biên dịch, play mode, sửa scene/prefab).
- Prompt giao việc ghi đủ: mục tiêu, file liên quan, điều user đã chốt, phạm vi không được đụng, skill cần mở, cách kiểm tra, cần báo
  lại gì. Agent không thấy cuộc trò chuyện với user.
- Chạy agent ở nền để user vẫn trao đổi được. Báo ngắn đã giao gì cho agent nào.
- Việc cần user duyệt (chọn phương án preview, xoá, commit, push): agent dừng và báo về, manager hỏi user rồi mới cho làm tiếp.
- Sửa tiếp việc cũ thì nhắn lại agent đã làm (`SendMessage`), không cử agent mới từ đầu.
- Trước khi báo xong: đối chiếu báo cáo của agent với bằng chứng (diff, log, ảnh chụp). Agent chưa kiểm tra được gì thì nói rõ với user.

## Skill của project

| Việc | Mở skill |
|---|---|
| Viết, sửa, review C# | `game-coding`; thêm `startclass-flow` khi đụng khởi tạo, manager, panel, object spawn |
| Tạo, đổi tên script, prefab, folder | `prefab-naming` |
| Dựng hoặc sửa layout UI: nút/icon bị lệch, trôi, bị cắt khi đổi màn hình, anchor, safe area, tai thỏ, UI từ ảnh. Kể cả khi chỉ hỏi cách sửa | `prefab-naming`, đọc `reference/ui-layout.md` |
| Animation UI chưa chốt kiểu, hoặc prompt có "ui-preview", "dùng preview", "preview trước" | `ui-preview`, chỉ code sau khi user chọn phương án |
| Model, material, VFX/skill, chuyển động 3D mới chưa chốt kiểu, hoặc prompt có "/3d-preview", "preview 3D", "html 3D" | `3d-preview`, chỉ làm trong Unity sau khi user chọn mẫu |
| Particle, VFX | Chưa chốt kiểu: `3d-preview` trước. Đã chốt hoặc sửa nhỏ: `matrix-vfx` + `vtc-vfx`, dựng nháp, user duyệt preview rồi mới tạo thật |

Nếu máy còn bật plugin `unity-core`, `unity-ui`, `unity-vfx` thì không dùng các skill đó: phần có ích đã gộp vào skill trên.

## Viết skill mới

Không tự tạo, sửa hay xoá skill khi user chưa đồng ý. Thấy kiến thức riêng của project đáng thành skill (quy trình lặp lại, cùng
một lỗi bị sửa nhiều lần) thì đề xuất 1 dòng ở cuối câu trả lời: tên skill, để làm gì; rồi chờ user trả lời.

Khi user đồng ý:

- Có skill gần giống thì cập nhật skill đó, không tạo trùng.
- Không sửa skill do VTC_Orther cài (`startclass-flow`, `game-coding`, `prefab-naming`, `ui-preview`, `pixel-art`, `vtc-vfx`,
  `3d-preview`, `agent`): update package sẽ ghi đè. Luật riêng của project viết thành skill tên khác trong `.claude/skills`.
- `description` nêu skill làm gì, dùng khi nào, kèm câu user hay gõ (dưới 500 ký tự). Thân thường dưới 100 dòng, luật quan
  trọng ở đầu, chi tiết dài để trong `reference/`.
- Không ghi mật khẩu, token, key vào skill.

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
