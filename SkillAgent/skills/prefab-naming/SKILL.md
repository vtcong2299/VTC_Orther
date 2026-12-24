---
name: prefab-naming
description: Names and folders for scripts, prefabs, configs, scenes, sprites; building prefabs through Unity MCP; UI layout (anchor, pivot, safe area, Canvas order, UI from a mockup). Use whenever creating or renaming a script, panel, item, prefab, config or folder, or fixing UI layout - "tạo prefab", "làm panel mới", "thêm item", "đặt tên", "để file ở đâu", "dọn folder", "dựng UI theo ảnh này", "UI lệch khi đổi màn hình", "nút/icon bị lệch, bị trôi". Pairs with startclass-flow and game-coding.
---

# Prefabs, classes, folders and UI layout

**Language: write code comments and replies to the user in Vietnamese.** File, class and folder names are English.

**Panel, popup, HUD, an element that drifts or is cut off on another screen ratio, or UI built from an image: read
[reference/ui-layout.md](reference/ui-layout.md) before setting or fixing positions.**

The name tells the type, the path tells the feature, and the script can be found from the prefab without guessing.

## 1. Folders

Everything in the game lives in `Assets/_<GameName>/` (see `CLAUDE.md` for the actual name), not in `_GameBase`, `VTC_Core` or package
folders.

```
Assets/_<GameName>/
  Scripts/
    Core/                  GameController, <Name>Manager classes, profile, save keys
    Gameplay/<Feature>/    logic by feature (Forge/, Loot/, Enemy/...)
    UI/
      UIManager.cs
      Panels/Panel<Name>/  PanelForge/: PanelForge.cs and items only that panel uses
      Elements/            widgets shared by several panels
    Data/                  ScriptableObject classes and plain data classes
    Editor/                the game's Editor tools
  Prefabs/
    Gameplay/<Feature>/
    UI/Panels/
    UI/Elements/
  Data/                    ScriptableObject assets (.asset)
  Sprites/<Feature>/       UI/ for shared interface sprites
  Scenes/
```

- Folder names are English, PascalCase, no spaces, spelled correctly (`Others`, not `Orther`; `Data`, not `Datas`).
- A new feature uses the same `<Feature>` name in `Scripts/Gameplay/` and `Prefabs/Gameplay/`.

## 2. Names

| Kind | Rule | Example |
|---|---|---|
| Script | PascalCase, file name equals class name, one MonoBehaviour class per file | `ForgeManager.cs` |
| Namespace | Game name, PascalCase | `namespace LootToForge` |
| Core manager | `<Name>Manager`; only `GameController` uses the Controller suffix | `LootManager` |
| Panel | `Panel<Name>` | `PanelForge` |
| Repeated element | `<Parent>Item`, one separate prefab per kind | `ForgeSlotItem` |
| Shared widget | Named by function, no prefix | `CurrencyBar` |
| Prefab, GameObject in a scene | Same as the main script on its root, no spaces, no `_` | `PanelForge.prefab` |
| Child inside a prefab | Prefix by type: `Btn`, `Txt`, `Img`, `Icon`, `Content` | `BtnClose`, `TxtGold` |
| ScriptableObject | Class `<Name>Config` (parameters) or `<Name>Data` (content list); asset named after the class | `ForgeConfig.asset` |
| Event | `<Name>Event : GameEvent` | `GoldChangedEvent` |
| Scene | `Scn_<Name>` | `Scn_Main` |
| Sprite | `<feature>_<name>` lowercase | `forge_slot_bg` |
| Private field | `_camelCase` | `_slotCount` |
| Property, method, public field | PascalCase | `SlotCount`, `SetInfo` |
| Constant | PascalCase, `const` or `static readonly` | `MaxSlot` |

`OnValidate` finds children by name (`transform.Find("TxtGold")`, see `startclass-flow`): when renaming a child, update that line too.

## 3. Agent builds the prefab

1. Write the script first, wait for Unity to finish compiling, Console has no errors.
2. Build it with C# through Unity MCP `script-execute`, never hand-write YAML: create GameObjects, add components, name children by the
   table above, assign every `[SerializeField]` in code, `PrefabUtility.SaveAsPrefabAsset(root, path)`, destroy the temporary object.
3. Save to the right folder from section 1; if missing, `AssetDatabase.CreateFolder`.
4. Reopen the prefab and check that no reference is null. `OnValidate` is only a safety net.
5. Repeated elements are separate prefabs; the panel holds a reference and gets them with `VtcFastPool`, not several pre-placed copies.
6. New panel: add a field to `UIManager` and a call line in `UIManager.StartClass()`.

## 4. Renaming, moving

- Do it in Unity (Project window or `AssetDatabase.MoveAsset`), not in Explorer: losing the `.meta` loses the GUID and every reference
  becomes Missing. Always commit the `.meta` with the file.
- Renaming a MonoBehaviour class means renaming its file too. Renaming a serialized field needs `[FormerlySerializedAs]`.

## 5. Self-check before reporting done

1. File name = class name = prefab name = GameObject name in the scene; no spaces, no Vietnamese diacritics.
2. Prefabs under `Prefabs/...`, scripts under `Scripts/...`, same `<Feature>` name.
3. Every new file has a `.meta`.
4. The opened prefab has no null references and no Missing Script.
