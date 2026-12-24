---
name: startclass-flow
description: Init order and run flow for every class in the studio's Unity games - GameController owns the only Start, StartClass() runs exactly once for pre-placed objects, SetInfo(data) for runtime-spawned objects (VtcFastPool), avoid Awake, references assigned in OnValidate. Use when writing or editing a MonoBehaviour, manager, panel, item or pooled object, or when the user says "khởi tạo ở đâu", "Start/Awake", "thứ tự chạy", "luồng game", "null reference lúc mở game".
---

# StartClass flow

**Language: write code comments and replies to the user in Vietnamese.**

Unity does not guarantee `Awake`/`Start` order between scripts, so init order is decided by one explicit call chain.

## 1. Two kinds of object, two methods

| Kind | Main method | Times called | Called by |
|---|---|---|---|
| Already in the scene or parent prefab (manager, panel, fixed widget) | `StartClass()` | Exactly once | The parent class that manages it |
| Spawned at runtime (`VtcFastPool.GetPool`, `Instantiate`) | `SetInfo(...)` | Many times | Whatever spawned it |

- `StartClass()` prepares itself first, then calls `StartClass()` on its children. Never call it again to refresh data.
- `SetInfo(...)` receives data and displays it. It must be correct when called again on the same object: no accumulating listeners, no
  assumption that old state is empty.
- Spawned objects have no `StartClass` and need no `Awake`: state is reset in `SetInfo`.
- Pre-placed objects may also have a `SetInfo` if their data changes several times.

```csharp
var item = VtcFastPool.GetPool<ForgeSlotItem>(_itemPrefab.gameObject, _content);
item.SetInfo(slotData, OnSlotClicked);
```

## 2. Management tree

```
GameController.Start()                    <- the only Start in the tree
 |- <Core>Manager.StartClass()             data, gameplay, ads, sound...
 '- UIManager.StartClass()
      '- Panel<Name>.StartClass()          UIManager calls every panel
           '- fixed widget .StartClass()   a panel calls its own fixed elements
```

- **Mandatory**: core classes, `UIManager` and every panel have no `Start()`.
- Order inside `GameController.Start()` follows dependencies: data/profile, gameplay, UI last.
- Children are `[SerializeField] private` fields; do not use `Find` or the child's `Instance` to call `StartClass`.
- Classes outside the tree (self-running effects, standalone objects) may use `Start()`; if a parent manages it, the parent should
  call `StartClass()`.

```csharp
public class GameController : MonoBehaviour
{
    [SerializeField] private ForgeManager _forgeManager;
    [SerializeField] private UIManager _uiManager;

    void Start()
    {
        _forgeManager.StartClass();
        _uiManager.StartClass();
    }
}
```

## 3. Avoid Awake

Do not write a new `Awake` unless there is no other way (e.g. a singleton assigning `Instance`). Then touch only that object itself:
do not read/write other classes, call another manager's `Instance`, `Raise` events, read saves or call `StartClass`, because other
objects may not have run `Awake` yet.

## 4. References: SerializeField + OnValidate

```csharp
[SerializeField] private TMP_Text _txtGold;
[SerializeField] private Image _icon;

#if UNITY_EDITOR
// tự gán tham chiếu còn thiếu
void OnValidate()
{
    if (!_txtGold) _txtGold = transform.Find("TxtGold").GetComponent<TMP_Text>();
    if (!_icon) TryGetComponent(out _icon);
}
#endif
```

- Assign only when null; never overwrite something assigned by hand. Dragging by hand is the fallback.
- Search only the object itself and its children. Other scene objects are dragged in, or passed by the parent through
  `StartClass`/`SetInfo`.
- Buttons need no field: `onClick` is assigned on the prefab (see `game-coding`).

## 5. With CustomBehaviour

Classes that need Update/FixedUpdate/LateUpdate inherit `CustomBehaviour`:

- Do not declare `Start`, `OnEnable`, `OnDisable`: the package already uses them and the Editor reports CS0108.
- Init still goes through `StartClass()` called by the parent, or `SetInfo()` for spawned objects. Classes outside the management tree
  use `OnBehaviourStart`.
- Paired event subscribe/unsubscribe uses `OnBehaviourEnable` / `OnBehaviourDisable`.

## 6. Self-check before reporting done

1. Among core classes, UIManager and panels, `void Start(` exists only in `GameController`.
2. Each new `StartClass()` has exactly one call site, inside the parent's `StartClass()` or `GameController.Start`.
3. Objects taken from a pool get `SetInfo` immediately and have no `StartClass`.
4. Calling `SetInfo` twice does not duplicate listeners or elements.
5. No new `Awake` (except a singleton assigning `Instance`).
6. Every `[SerializeField]` internal reference has an assignment line in `OnValidate`.
