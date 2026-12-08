---
name: prefab-naming
description: Quy tắc đặt tên và đặt folder cho class, prefab, ScriptableObject, scene, sprite trong game Unity của studio, và cách agent tự tạo prefab (bằng C# chạy trong Editor qua Feeder MCP, gán reference rồi lưu prefab). Dùng mỗi khi tạo hoặc đổi tên script, prefab, panel, item, config, scene, folder, hoặc khi user nói "tạo prefab", "làm panel mới", "thêm item", "đặt tên", "để file ở đâu", "dọn folder". Đi kèm startclass-flow và game-coding.
---

# Prefab, class và folder

Mục tiêu: nhìn tên là biết loại, nhìn đường dẫn là biết thuộc tính năng nào, và tìm script từ prefab
(hoặc ngược lại) không cần đoán.

## 1. Folder

Mọi thứ của game nằm trong một folder gốc `Assets/_<GameName>/` (tên cụ thể xem `CLAUDE.md` của
project). Không đặt file game vào `_GameBase`, `VTC_Core` hay folder của package.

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

- Không đặt prefab trong `Scripts/`, không đặt script trong `Prefabs/`.
- Tên folder là tiếng Anh, PascalCase, không dấu cách, không sai chính tả (`Others`, không `Orther`;
  `Data`, không `Datas`).
- Tính năng mới thì tạo cùng tên ở cả `Scripts/Gameplay/<Feature>/` và `Prefabs/Gameplay/<Feature>/`.

## 2. Tên

| Loại | Quy tắc | Ví dụ |
|---|---|---|
| Script | PascalCase, tên file trùng tên class, mỗi file một class MonoBehaviour | `ForgeManager.cs` |
| Namespace | Tên game, PascalCase | `namespace LootToForge` |
| Manager core | `<Ten>Manager`; chỉ `GameController` dùng hậu tố Controller | `LootManager` |
| Panel | `Panel<Ten>` | `PanelForge` |
| Phần tử lặp lại | `<Cha>Item`, mỗi loại một prefab riêng | `ForgeSlotItem` |
| Widget dùng chung | Tên theo chức năng, không tiền tố | `CurrencyBar` |
| Prefab | Trùng tên script gốc trên root, không dấu cách, không `_` | `PanelForge.prefab` |
| GameObject trong scene | Trùng tên prefab/script của nó | `PanelForge` |
| Con trong prefab | Tiền tố theo loại: `Btn`, `Txt`, `Img`, `Icon`, `Content` | `BtnClose`, `TxtGold` |
| ScriptableObject | Class `<Ten>Config` (thông số) hoặc `<Ten>Data` (danh sách nội dung); asset trùng tên class | `ForgeConfig.asset` |
| Event | `<Ten>Event : GameEvent` | `GoldChangedEvent` |
| Scene | `Scn_<Ten>` | `Scn_Main` |
| Sprite | `<feature>_<ten>` chữ thường | `forge_slot_bg` |
| Field private | `_camelCase` | `_slotCount` |
| Property, hàm, field public | PascalCase | `SlotCount`, `SetInfo` |
| Hằng số | PascalCase, `const` hoặc `static readonly` | `MaxSlot` |

Tên con trong prefab cố định theo bảng trên vì `OnValidate` tìm reference theo tên này
(`transform.Find("BtnClose")`, xem `startclass-flow`). Đổi tên con thì sửa luôn dòng `OnValidate`.

## 3. Agent tự tạo prefab

1. Viết script trước, để Unity compile xong (kiểm tra Console không lỗi).
2. Dựng prefab bằng C# chạy trong Editor (Feeder MCP `script-execute`), không viết tay file `.prefab`
   YAML: tạo GameObject, thêm component, đặt tên con theo bảng trên, gán mọi `[SerializeField]` bằng
   code, rồi `PrefabUtility.SaveAsPrefabAsset(root, path)` và huỷ object tạm.
3. Lưu vào đúng folder ở mục 1. Folder chưa có thì tạo bằng `AssetDatabase.CreateFolder`.
4. Mở lại prefab đã lưu, kiểm tra không còn reference nào null (OnValidate là lưới an toàn, không phải
   cách gán chính khi dựng bằng script).
5. Phần tử lặp lại (item trong list, slot, icon) là prefab riêng, panel giữ reference tới prefab đó và
   lấy ra bằng `VtcFastPool`, không đặt sẵn nhiều bản copy trong panel.
6. Panel mới: thêm field vào `UIManager` và dòng `StartClass()` tương ứng trong `UIManager.StartClass()`.

## 4. Đổi tên, di chuyển

- Di chuyển và đổi tên asset trong Unity (Project window hoặc `AssetDatabase.MoveAsset`), không làm
  trong Explorer: file `.meta` giữ GUID, mất nó là mọi reference thành Missing.
- Luôn commit file `.meta` đi kèm file của nó.
- Đổi tên class MonoBehaviour thì đổi tên file theo, trong Unity.
- Đổi tên field đã serialize thì thêm `[FormerlySerializedAs]` (xem `game-coding`).

## 5. Tự kiểm trước khi báo xong

1. Tên file = tên class = tên prefab = tên GameObject trong scene.
2. Prefab nằm trong `Prefabs/...`, script trong `Scripts/...`, cùng tên `<Feature>`.
3. Không có dấu cách hay ký tự có dấu trong tên file, folder, prefab.
4. Mọi file mới đều có `.meta` (Unity tạo khi refresh).
5. Prefab mở ra không có reference null, không có Missing Script.
