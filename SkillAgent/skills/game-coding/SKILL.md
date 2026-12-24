---
name: game-coding
description: Studio C# standard for Unity games - existing systems to reuse (FastSaveData, EventManager, VtcFastPool, UniTask, CustomBehaviour), GameState pause checks, per-frame performance, Unity object safety, serialization, UI, builds, code style with a 1-line comment on every method. Use whenever writing, editing, refactoring or reviewing any C# file in a Unity project, even small edits ("viết class", "sửa code"). Pairs with startclass-flow (init) and prefab-naming (prefabs).
---

# Game coding

**Language: write code comments and replies to the user in Vietnamese**, even though this skill is in English.

Always: write the least code that works; no interface, event or config "for later". Look for an existing method or system before
writing a new one. Change only what the task needs and never delete existing comments. Missing data: `LogWarning` and keep running.
Unknown key or enum: `LogError` with its name, never silently use a default. Creating a new file (class, panel, item, config): open the
`prefab-naming` skill first for its name and folder.

## 1. Use the existing systems, do not write your own

| Job | Use | Do not use |
|---|---|---|
| Save data | `FastSaveData.SetInt("coin", 1000)`, `GetInt`, `SetClass`, `GetClass<T>`; keys are constants in one shared key file | `PlayerPrefs`, custom file writing |
| Events | `EventManager.Instance.AddListener<GoldEvent>(OnGold)` / `RemoveListener` / `Raise(evt)`; events inherit `GameEvent`, cache the event instance | Hand-made static events, `SendMessage` |
| Pool | `VtcFastPool` (`using Vtcong.Pool;`) | Repeated `Instantiate`/`Destroy`, custom pools, NabaGame's `FastPoolManager` |
| Per-frame update | `CustomBehaviour` + `IUpdateBehaviour.OnBehaviourUpdate(float dt)` (`IFixedUpdateBehaviour`, `ILateUpdateBehaviour`) | Own `void Update()`, `TickManager`, `InvokeRepeating` |
| Async / waiting | `await UniTask.Delay(500, cancellationToken: destroyCancellationToken);` | `async void`, bare `Task.Delay`, `Invoke("MethodName")` |

Gameplay prefabs by type (Enemy, Sword, Effect...) live together in `GameManager.Instance.objectPool`. Gameplay classes only call
`pool.InstantiateXxx(type, ...)` / `pool.DestroyXxx(go)`; they do not call `VtcFastPool` directly and do not keep their own prefab
lists. When writing spawn/pool code or adding a prefab type: read [reference/pool.md](reference/pool.md).

## 2. Pause through GameState

`GameController.Instance.ChangeGameState(GameState.Paused)` only changes `state` and pauses tweens with id `TweenId.GameState`. It
does **not** change `Time.timeScale`. Everything else keeps running unless the code checks for itself.

```csharp
// giảm hồi chiêu và bắn khi hết
public void OnBehaviourUpdate(float dt)
{
    if (GameController.Instance.state != GameState.Playing) return;
    _cooldown -= dt;
    if (_cooldown > 0f) return;

    Fire();
}
```

- **Must check on the first line**: updates of gameplay classes (movement, AI, spawning, timers), methods receiving gameplay input,
  `OnTriggerEnter`/`OnCollisionEnter` with a gameplay effect, every iteration of a gameplay async/coroutine loop (or
  `await UniTask.WaitUntil(() => GameController.Instance.state == GameState.Playing, cancellationToken: destroyCancellationToken);`).
- Use `!= GameState.Playing`, not `== GameState.Paused`, so states added later (GameOver, Win...) also stop gameplay.
- **Do not check in**: UI, pause/settings panels, the Resume button, ads/IAP callbacks, save, SDK, UI tweens.
- **Gameplay tweens** get `.SetId(TweenId.GameState)`; UI tweens do not. Look at the id in the project's `ChangeGameState` first:
  older games without `TweenId` use `.SetId("Playing")`.
- **Gameplay timers** accumulate `dt` as above; do not use `UniTask.Delay`, `WaitForSeconds` or `Invoke`, which run during pause.
- Animator, ParticleSystem, Rigidbody and AudioSource do not stop on pause yet. If a feature needs them stopped, tell the user; do
  not add a separate pause mechanism.

## 3. Inspector and data

- `[SerializeField] private`, never `public` just to show in the Inspector. Runtime fields that are not saved: `[NonSerialized]`.
- Components on the object itself or on child prefabs are assigned in `OnValidate`, not with `GetComponent` at runtime.
- `Button.onClick` is wired on the prefab; do not declare a `Button` field and `AddListener`. Handlers are `public`
  (`public void OnClickClose()`); when a handler is created or renamed, tell the user to reassign `onClick`.
- Renaming a serialized field: add `[FormerlySerializedAs("oldName")]`, otherwise the value in prefabs is lost.
- ScriptableObjects are read-only config; if a value must change at runtime, copy it to a runtime variable. Balance numbers live in
  an SO or prefab, never hardcoded.

## 4. Safety

- Check Unity objects (`GameObject`, `Component`, `ScriptableObject`, `Material`...) with `if (obj)`, not `?.`, `??`, `??=`,
  `is null`, because those do not know the object was destroyed (`Destroy`). Plain C# classes and delegates still use `?.`.
- `TryGetComponent` only for objects known only at runtime (collisions, raycasts). If a pooled item must be looked up from a library,
  inherit the library's item class (`IndexItem : LoopGridViewItem`) and cast; do not use `Awake`.
- Subscribe/unsubscribe events in matching pairs: `OnEnable` ↔ `OnDisable` (`CustomBehaviour`: `OnBehaviourEnable` ↔
  `OnBehaviourDisable`), or `StartClass` ↔ `OnDestroy` for objects that live the whole game.
- Async always takes `destroyCancellationToken`. A handler that has to be `async void` is wrapped in try/catch.
- A coroutine is run by the object it controls: `b.PlayScroll()`, not `StartCoroutine(b.Scroll())` from A.
- UI that must run at `Time.timeScale = 0` (ads, popups): `unscaledDeltaTime`, `WaitForSecondsRealtime`, `.SetUpdate(true)`,
  Animator `Unscaled Time`.
- Read input in Update, apply physics forces in FixedUpdate.
- Waiting on an SDK (ads, IAP): have a busy flag and a timeout, so the button works again if the SDK never answers. If a reward
  cannot be granted, `LogError`.
- Real-world time (offline cooldowns, daily resets) is read through one shared class; do not scatter `DateTime.UtcNow`.
- Detecting the app going to background on an object that may be disabled: `Application.focusChanged`, not `OnApplicationPause`.
- `switch` on an internal enum: the `default` branch throws `ArgumentOutOfRangeException`.
- Keep tweens in a field, `Kill()` before replaying, `.SetLink(gameObject)`.

## 5. Performance

In code that runs every frame or in large loops:

- No garbage: no LINQ, string concatenation, `enum.ToString()` (use a `string[]` lookup), `foreach` over `IEnumerable<T>`, capturing
  lambdas, or `new WaitForSeconds` inside a loop (cache it `static readonly`).
- Text: `_txt.SetText("{0}", gold)`, and only when the value changes.
- No repeated `Find`, `FindAnyObjectByType`, `Camera.main`; find once and keep it.
- `CompareTag`, `SetPositionAndRotation`, `RaycastNonAlloc`/`OverlapSphereNonAlloc`, `GetComponents(list)`. Read `transform.position`
  once into a variable, modify it, assign it back.
- Animator/shader access uses cached `static readonly int` ids (`Animator.StringToHash`, `Shader.PropertyToID`).
- Delete empty `Start`/`Update`.

Rendering and UI:

- Changing a whole group: `sharedMaterial`, `sharedMesh`, `fontSharedMaterial`. Per-object: take `.material` once, cache it,
  `Destroy` it in `OnDestroy`. Change colour through `SpriteRenderer.color` / `Graphic.color`.
- Split static and dynamic Canvases. Turn off `raycastTarget` on Images/Texts that are not clickable.
- Popups toggled often use `Canvas.enabled`, not `SetActive`; a hidden panel stops its tweens/Animator.
- Long lists: ScrollRect + pooled items; no nested LayoutGroups on constantly changing content.

## 6. Build

- Editor APIs only inside `#if UNITY_EDITOR` or an `Editor` folder, including the `using UnityEditor;` line.
- No `Shader.Find`, no `Resources.Load` for gameplay assets; drag in references.
- Classes created through JSON/reflection: add `[Preserve]` so IL2CPP does not strip them.

## 7. Style

- Short conditions on one line: `if (isNoAds) return;`. Single-statement methods use `=>`.
- One statement per line, lambdas included: a lambda with 2 or more statements gets a multi-line `{ }` body.
- Parameters stay on one line; wrap only when too long or to separate groups with different meaning.
- Blank lines only separate logic blocks.
- **Every method in a feature class has a 1-line comment directly above it** (above any attributes) saying what it does: `// mô tả`,
  in Vietnamese, lowercase, about 10 words at most, not repeating the method name. When the behaviour changes, update the comment too.
  - Feature classes: every class of the game, including panels, VFX, feature managers (`MapManager`...) and Editor tools.
  - Also applies to constructors, Unity methods, overrides and `=>` methods. Skip properties, fields, local functions, lambdas,
    interfaces.
  - Does not apply to `GameController`, `UIManager`, `GameManager` and template code in `_GameBase`.

```csharp
// hiển thị ô theo data
public void SetInfo(SlotData data, Action<SlotData> onClick)
{
    if (data == null) return;
    _data = data;
    _onClick = onClick;

    _icon.sprite = data.Icon;
    _txtLevel.SetText("{0}", data.Level);
}

// xem quảng cáo để nhận thưởng
public void OnClickAds()
{
    AdMobMaxController.ShowRewarded(AdsPlacement, rewarded =>
    {
        if (!rewarded) return;
        Finish(true);
    });
}

// báo ô được chọn, gán vào onClick trên prefab
public void OnClickSlot() => _onClick?.Invoke(_data);
```

## 8. Compile and verify

1. Finish all `.cs` edits, exit Play mode, then one `assets-refresh` and `console-get-logs`. Until then Unity still runs the old code.
   `isCompiling` stuck: ask the user to click the Unity window.
2. Try it in Play mode following the `matrix-playmode` skill. Panels: opening/closing 5 times must not duplicate items or listeners;
   one missing reference must not block the flow.
3. Features that are hard to reproduce (time up, rare drop, losing) should have an Odin `[Button]` test method in `#region Debug` at
   the end of the class.
4. Only report done with evidence (logs, screenshots). If it cannot be run, say exactly which part is unverified; do not infer from
   the code.

## 9. Self-check before reporting done

Search the files just edited; each item must give 0 results or have a clear reason:

- `GetComponent`/`TryGetComponent` outside `OnValidate` (except objects known only at runtime); `Button` + `AddListener`.
- `Find`, `.tag ==`, `new WaitForSeconds`, `System.Linq`, `+ "` in per-frame code.
- `?.` / `??` after a Unity Object variable.
- `void Update()` / `FixedUpdate()` / `LateUpdate()` outside `CustomBehaviour`; empty `Start()`/`Update()`.
- `PlayerPrefs`, `async void`, `Instantiate(` for objects that have a pool, uncached `.material`.
- `using UnityEditor` outside `#if UNITY_EDITOR`.
- Gameplay code without a `GameState.Playing` check, gameplay tweens without `SetId`, gameplay timers using `Delay`/`WaitForSeconds`.
- Methods without a comment, or with a comment not in Vietnamese; several statements on one line.
