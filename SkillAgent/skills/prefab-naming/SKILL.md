---
name: prefab-naming
description: Quy tắc đặt tên và đặt folder cho class, prefab, ScriptableObject, scene, sprite trong game Unity của studio, cách agent tự tạo prefab bằng C# qua Unity MCP, và cách dựng layout UI (anchor, pivot, thứ tự Canvas, dựng UI từ ảnh mockup). Dùng mỗi khi tạo hoặc đổi tên script, prefab, panel, item, config, scene, folder, chỉnh layout UI, hoặc khi user nói "tạo prefab", "làm panel mới", "thêm item", "đặt tên", "để file ở đâu", "dọn folder", "dựng UI theo ảnh này", "UI lệch khi đổi màn hình". Đi kèm startclass-flow và game-coding.
---

# Prefab, class và folder

Nhìn tên là biết loại, nhìn đường dẫn là biết tính năng, từ prefab tìm ra script không cần đoán.

## 1. Folder

Mọi thứ của game nằm trong `Assets/_<GameName>/` (tên cụ thể xem `CLAUDE.md`), không đặt vào `_GameBase`, `VTC_Core` hay
folder của package.

```
Assets/_<GameName>/
  Scripts/
    Core/                  GameController, các <Ten>Manager, profile, save key
    Gameplay/<Feature>/    logic theo tính năng (Forge/, Loot/, Enemy/...)
    UI/
      UIManager.cs
      Panels/<PanelTen>/   PanelForge.cs và các item chỉ panel đó dùng
      Elements/            widget dùng chung nhiều panel
    Data/                  class ScriptableObject và class data thuần
    Editor/                tool Editor của game
  Prefabs/
    Gameplay/<Feature>/
    UI/Panels/
    UI/Elements/
  Data/                    asset ScriptableObject (.asset)
  Sprites/<Feature>/       UI/ cho sprite giao diện dùng chung
  Scenes/
```

- Tên folder tiếng Anh, PascalCase, không dấu cách, đúng chính tả (`Others`, không `Orther`; `Data`, không `Datas`).
- Tính năng mới có cùng tên `<Feature>` ở cả `Scripts/Gameplay/` và `Prefabs/Gameplay/`.

## 2. Tên

| Loại | Quy tắc | Ví dụ |
|---|---|---|
| Script | PascalCase, tên file trùng tên class, mỗi file một class MonoBehaviour | `ForgeManager.cs` |
| Namespace | Tên game, PascalCase | `namespace LootToForge` |
| Manager core | `<Ten>Manager`; chỉ `GameController` dùng hậu tố Controller | `LootManager` |
| Panel | `Panel<Ten>` | `PanelForge` |
| Phần tử lặp lại | `<Cha>Item`, mỗi loại một prefab riêng | `ForgeSlotItem` |
| Widget dùng chung | Tên theo chức năng, không tiền tố | `CurrencyBar` |
| Prefab, GameObject trong scene | Trùng tên script gốc trên root, không dấu cách, không `_` | `PanelForge.prefab` |
| Con trong prefab | Tiền tố theo loại: `Btn`, `Txt`, `Img`, `Icon`, `Content` | `BtnClose`, `TxtGold` |
| ScriptableObject | Class `<Ten>Config` (thông số) hoặc `<Ten>Data` (danh sách nội dung); asset trùng tên class | `ForgeConfig.asset` |
| Event | `<Ten>Event : GameEvent` | `GoldChangedEvent` |
| Scene | `Scn_<Ten>` | `Scn_Main` |
| Sprite | `<feature>_<ten>` chữ thường | `forge_slot_bg` |
| Field private | `_camelCase` | `_slotCount` |
| Property, hàm, field public | PascalCase | `SlotCount`, `SetInfo` |
| Hằng số | PascalCase, `const` hoặc `static readonly` | `MaxSlot` |

`OnValidate` tìm con theo tên (`transform.Find("TxtGold")`, xem `startclass-flow`): đổi tên con thì sửa luôn dòng đó.

## 3. Agent tự tạo prefab

1. Viết script trước, chờ Unity compile xong, Console không lỗi.
2. Dựng bằng C# qua Unity MCP `script-execute`, không viết tay YAML: tạo GameObject, thêm component, đặt tên con theo bảng
   trên, gán mọi `[SerializeField]` bằng code, `PrefabUtility.SaveAsPrefabAsset(root, path)`, huỷ object tạm.
3. Lưu đúng folder ở mục 1; chưa có thì `AssetDatabase.CreateFolder`.
4. Mở lại prefab, kiểm tra không còn reference null. `OnValidate` chỉ là lưới an toàn.
5. Phần tử lặp lại là prefab riêng, panel giữ reference và lấy bằng `VtcFastPool`, không đặt sẵn nhiều bản copy.
6. Panel mới: thêm field vào `UIManager` và dòng gọi trong `UIManager.StartClass()`.

Panel, popup, HUD hoặc dựng UI từ ảnh: đọc [reference/ui-layout.md](reference/ui-layout.md) trước khi đặt vị trí.

## 4. Đổi tên, di chuyển

- Làm trong Unity (Project window hoặc `AssetDatabase.MoveAsset`), không làm trong Explorer: mất `.meta` là mất GUID, mọi
  reference thành Missing. Luôn commit `.meta` kèm file.
- Đổi tên class MonoBehaviour thì đổi tên file theo. Đổi tên field đã serialize thì thêm `[FormerlySerializedAs]`.

## 5. Tự kiểm trước khi báo xong

1. Tên file = tên class = tên prefab = tên GameObject trong scene; không dấu cách, không dấu tiếng Việt.
2. Prefab trong `Prefabs/...`, script trong `Scripts/...`, cùng tên `<Feature>`.
3. Mọi file mới có `.meta`.
4. Prefab mở ra không có reference null, không có Missing Script.
