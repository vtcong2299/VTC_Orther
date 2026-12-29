# Skill agent cho game Unity

Bộ 10 skill Claude Code dùng chung cho các project Unity của studio.

| Skill | Nội dung |
|---|---|
| `startclass-flow` | GameController giữ Start duy nhất của cây quản lý; `StartClass()` gọi 1 lần cho object có sẵn; `SetInfo()` cho object spawn từ pool; hạn chế Awake; reference gán trong OnValidate |
| `game-coding` | Quy tắc hiệu năng, an toàn, serialization, rendering/UI, build; dùng FastSaveData, EventManager, VtcFastPool, UniTask, CustomBehaviour; check pause theo GameState; kiểu viết tiết kiệm dòng |
| `prefab-naming` | Folder, tên class/prefab/SO/scene/sprite, cách agent tự tạo prefab |
| `ui-preview` | Chụp UI thật trong scene/prefab, dựng 1 file HTML chạy offline với 4 phương án hiệu ứng A/B/C/D trên chính ảnh đó để chọn, kèm công thức DOTween / VTC UI. Gọi bằng `/ui-preview` hoặc ghi "dùng ui-preview" trong prompt |
| `pixel-art` | Vẽ nhân vật, trang bị, icon, tile pixel bằng lưới JSON rồi nhập qua **VTC > Pixel Art** |
| `vtc-vfx` | Material uber, mesh, texture pixel, pixelfx cho VFX; kho ảnh ref; duyệt preview rồi mới tạo thật |
| `agent`, `agent-1`, `agent-2`, `agent-3` | Gõ `/agent <việc>` để tự chọn số subagent, `/agent-1`, `/agent-2`, `/agent-3` để định sẵn số lượng. Không gõ lệnh thì session chính tự làm |

## Cài vào project mới

1. Cài VTC Orther bằng git URL `https://github.com/vtcong2299/VTC_Orther.git`. Sau khi compile, script Editor tự copy:
   - `SkillAgent/skills/*` của package vào `<project>/.claude/skills/`.
   - `CLAUDE.template.md` thành `<project>/CLAUDE.md` nếu project chưa có `CLAUDE.md`.
2. Update package thì skill, mục `## graphify` (nếu có) và bảng chọn skill trong `CLAUDE.md` tự cập nhật. Bảng đã sửa tay thì giữ
   nguyên và báo trong Console. Bản cũ bị thay nằm trong `Library/SkillAgentBackup/`. Cài lại bằng tay: `VTC > Skill Agent > Install Skills (overwrite)`.
3. Mở `CLAUDE.md`, điền tên game, folder, namespace, entry. Mục `Cách trả lời` trong đó bắt agent
   in đậm ý chính, đánh dấu `⚠️`/`✅`/`❌` và thêm mục `📌 Cần chú ý` cuối câu trả lời dài. Project đã có
   `CLAUDE.md` từ trước thì installer tự chèn mục này và mục `Viết skill mới` vào cuối file (một lần, nếu chưa có).
   Mục `Viết skill mới` bắt agent hỏi trước khi tạo, sửa hoặc xoá skill.
   Mục `Manager và subagent` (cũng tự chèn): mặc định session chính tự làm, chỉ cử subagent khi user gõ `/agent`, `/agent-1`,
   `/agent-2`, `/agent-3` hoặc nói rõ. Luật cũ (1.35.0, 1.36.0) chưa sửa tay thì tự được thay khi update.
   Muốn tắt ở một project: giữ dòng tiêu đề, thay nội dung bên dưới, vì xoá cả mục thì installer chèn lại.
4. Mở session Claude Code mới trong project để skill được nạp.
5. Tuỳ chọn: `VTC > Skill Agent > Setup Graphify (bản đồ code)` dựng bản đồ code cho agent tra thay cho grep
   (cần `uv tool install graphifyy` một lần mỗi máy). Xem mục Skill Agent trong `README.md` của package.

## Sửa skill

- Dòng `description` ở đầu file quyết định khi nào Claude tự gọi skill: thêm câu user hay gõ vào đó
  nếu skill không được gọi đúng lúc.
- Thân skill và `reference/` viết tiếng Anh. Câu gọi skill trong `description`, comment mẫu trong code và nhãn của tool giữ
  tiếng Việt.
- Sửa skill trong package `VTC_Orther`, không sửa trong `.claude/skills/` của project: lần update sau sẽ ghi đè.
- Nội dung riêng của một game (tên folder, namespace, việc tồn) để trong `CLAUDE.md` của project,
  không viết vào skill.
