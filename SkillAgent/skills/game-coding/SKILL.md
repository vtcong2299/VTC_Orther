---
name: game-coding
description: Chuẩn viết C# tối ưu cho game Unity của studio - quy tắc hiệu năng mỗi frame (cache GetComponent, CompareTag, NonAlloc, TMP SetText, không LINQ/nối string), an toàn với object Unity (if (obj) thay cho ?./??), serialization, rendering/UI, build, dùng đúng hệ thống có sẵn (FastSaveData, EventManager, VtcFastPool, UniTask, CustomBehaviour), check pause theo GameState cho gameplay, kiểu viết tiết kiệm dòng, và comment 1 dòng mô tả mỗi hàm trong class chức năng. Dùng mỗi khi viết, sửa, refactor hoặc review bất kỳ file C# nào trong project Unity, kể cả sửa nhỏ. Đi kèm startclass-flow (khởi tạo) và prefab-naming (tạo prefab). Ghi đè unity-core:coding ở những điểm trùng.
---

# Game coding

Mỗi quy tắc dưới đây kèm lý do ngắn. Gặp tình huống không có trong danh sách thì suy ra từ lý do.
Nguyên lý chung: mỗi lần gọi API Unity là một lần đi qua ranh giới C# sang C++, và mỗi lần `new`
trong code chạy mỗi frame là rác cho GC dọn.

## 1. Code chạy mỗi frame (Update, Tick, FixedUpdate, vòng lặp lớn)

| Nên | Tránh | Vì sao |
|---|---|---|
| Gán component vào field `[SerializeField]` trong `OnValidate` | `GetComponent` / `TryGetComponent` / `GetComponentInChildren` trong logic chạy (Awake, Update, hàm bấm nút, callback) | Mỗi lần gọi là một lần duyệt danh sách component |
| `other.CompareTag("Enemy")` | `other.tag == "Enemy"` | `.tag` tạo string mới mỗi lần |
| `var p = transform.position; p.x += 1; transform.position = p;` | Đọc `transform.position` nhiều lần trong một dòng | Mỗi lần đọc là một lần gọi engine |
| `SetPositionAndRotation(pos, rot)` | Gán position rồi rotation riêng | Cập nhật cây transform 2 lần |
| Vòng `for`, `foreach` trên `List<T>` cụ thể | LINQ, `foreach` trên `IEnumerable<T>`, lambda bắt biến ngoài | Tạo rác |
| `_txt.SetText("{0}", gold)` và chỉ gán khi giá trị đổi | `"Gold: " + gold`, `$"..."`, `string.Format`, `.text =` mỗi frame | Nối string tạo rác, gán text làm Canvas rebuild |
| `Physics.RaycastNonAlloc`, `OverlapSphereNonAlloc`, `GetComponents(list)` | `RaycastAll`, `OverlapSphere`, `GetComponents<T>()` | Bản không NonAlloc tạo mảng mới mỗi lần |
| `static readonly WaitForSeconds Wait = new(0.5f);` khi lặp | `new WaitForSeconds` trong vòng lặp | Mỗi lần new là một object rác |
| `string[]` tra cứu cho tên enum | `enum.ToString()` | Tạo string |
| Xoá hết `Update`/`Start` rỗng | Để lại hàm rỗng Unity tạo sẵn | Hàm rỗng vẫn bị engine gọi mỗi frame |

Không gọi `Find`, `FindAnyObjectByType`, `Camera.main` lặp lại trong Update. Phải tìm thì tìm 1 lần.

## 2. An toàn

- Kiểm tra object Unity còn sống bằng `if (obj)` hoặc `obj != null`. Không dùng `?.`, `??`, `??=`,
  `is null` với `GameObject`, `Component`, `ScriptableObject`, `Material`... Các cú pháp này chỉ nhìn
  vỏ C#, không biết object đã bị `Destroy` (fake null). Với class C# thường thì `?.` vẫn dùng bình thường.
- Component có thể không có: `if (TryGetComponent(out Shield shield)) shield.Block();`. Chỉ dùng cho object chỉ biết lúc chạy
  (va chạm, raycast). Component của chính nó hoặc prefab con thì gán trong `OnValidate`; object spawn từ pool
  cần tra ngược (vd ô của LoopGridView ra IndexItem) thì cho class item kế thừa class item của thư viện
  (`IndexItem : LoopGridViewItem`) để ép kiểu trực tiếp, không dùng `Awake`.
- Đăng ký và huỷ event phải đúng cặp: `OnEnable` ↔ `OnDisable` (CustomBehaviour: `OnBehaviourEnable`
  ↔ `OnBehaviourDisable`), hoặc `StartClass` ↔ `OnDestroy` cho object sống suốt game. Lệch cặp là
  handler bị gọi nhiều lần.
- Async luôn truyền token huỷ theo vòng đời object: `destroyCancellationToken`. Không dùng `async void`
  (trừ handler sự kiện bắt buộc void, khi đó bọc try/catch). `async void` và `Task.Delay` trần vẫn chạy
  sau khi object bị Destroy và sau khi thoát Play.
- Coroutine thuộc về MonoBehaviour gọi `StartCoroutine`. Coroutine điều khiển object nào thì để chính
  object đó chạy (A gọi `b.PlayScroll()`, không gọi `StartCoroutine(b.Scroll())`).
- `Time.timeScale = 0` (quảng cáo hoặc popup có thể đặt): UI cần chạy lúc đó dùng `unscaledDeltaTime`,
  `WaitForSecondsRealtime`, DOTween `.SetUpdate(true)`, Animator Update Mode = Unscaled Time.
  Pause gameplay của game thì theo mục 3.
- Input đọc trong Update, lực vật lý áp trong FixedUpdate.

## 3. Pause theo GameState

Game dừng bằng `GameController.Instance.ChangeGameState(GameState.Paused)`. Hàm này **không** đổi
`Time.timeScale`: nó chỉ đổi `GameController.Instance.state` và dừng các tween có id `TweenId.GameState`. Mọi thứ
khác vẫn chạy khi pause, trừ khi code tự kiểm tra.

**Phải check pause ở dòng đầu hàm**: `if (GameController.Instance.state != GameState.Playing) return;`

- `OnBehaviourUpdate` / `OnBehaviourFixedUpdate` / `OnBehaviourLateUpdate` của class gameplay: di
  chuyển, AI, spawn, đếm giờ, hồi chiêu.
- Hàm nhận input gameplay: joystick, chạm/kéo trên màn chơi, nút hành động trong màn chơi.
- `OnTriggerEnter` / `OnCollisionEnter` gây hiệu ứng gameplay (vật lý vẫn chạy khi pause).
- Vòng lặp async/coroutine gameplay: check trong mỗi vòng, hoặc chờ chạy lại bằng
  `await UniTask.WaitUntil(() => GameController.Instance.state == GameState.Playing, cancellationToken: destroyCancellationToken);`

Dùng `!= GameState.Playing`, không dùng `== GameState.Paused`: khi thêm state mới (GameOver, Win...)
gameplay tự dừng theo mà không phải sửa lại từng hàm.

**Không check pause**: UI, panel pause/setting, nút Resume, callback quảng cáo/IAP, save, SDK, tween UI.
Những thứ này phải chạy được trong lúc pause.

**Tween**: tween gameplay gắn `.SetId(TweenId.GameState)` để `ChangeGameState` dừng và chạy lại được; thiếu id thì
tween vẫn chạy khi pause. Tween UI không gắn id `TweenId.GameState`.
Game cũ chưa có class `TweenId` thì `ChangeGameState` gọi `DOTween.Pause("Playing")`: ở game đó dùng `.SetId("Playing")`.
Luôn xem id trong `ChangeGameState` của project trước khi gắn.

**Đếm giờ gameplay**: cộng `dt` trong `OnBehaviourUpdate` (đã check pause). Không dùng `UniTask.Delay`,
`WaitForSeconds`, `Invoke` cho thời gian gameplay: chúng vẫn chạy khi pause vì timeScale không đổi.

```csharp
public void OnBehaviourUpdate(float dt)
{
    if (GameController.Instance.state != GameState.Playing) return;
    _cooldown -= dt;
    if (_cooldown > 0f) return;

    Fire();
}
```

**Chưa dừng được khi pause**: Animator, ParticleSystem, Rigidbody, AudioSource vẫn chạy vì
`ChangeGameState` chỉ dừng tween. Tính năng nào có những thứ này cần dừng khi pause thì báo user,
không tự thêm cơ chế pause riêng.

## 4. Dữ liệu và serialization

- Field hiện trong Inspector: `[SerializeField] private`. Không để `public` chỉ để hiện Inspector.
  Field chỉ dùng lúc chạy, không muốn lưu: `[NonSerialized]` (không phải `[HideInInspector]`).
- Đổi tên field đã serialize: thêm `[FormerlySerializedAs("tenCu")]`, nếu không giá trị trong prefab mất.
- ScriptableObject là config chỉ đọc. Không sửa field của SO lúc chạy (trong Editor nó ghi thẳng vào
  file asset). Cần giá trị thay đổi thì copy ra biến runtime.
- Số cân bằng game nằm trong SO config hoặc prefab, không hardcode trong code.
- Animator / shader dùng id cache: `static readonly int HashOpen = Animator.StringToHash("Open");`,
  `Shader.PropertyToID("_Color")`. Không truyền tên dạng string mỗi lần.
- `Button.onClick` gắn trên prefab/Inspector, không gắn bằng code: không khai báo field `Button` rồi
  `onClick.AddListener(...)`. Hàm xử lý để `public` (vd `public void OnClickClose()`) cho user kéo vào
  `onClick`. Đổi tên hàm này thì báo user gán lại, vì Inspector lưu tên hàm dạng string.

## 5. Rendering và UI

- Đổi material cho cả nhóm: `sharedMaterial`. Cần material riêng cho một object: lấy `renderer.material`
  1 lần, cache lại, `Destroy` nó trong `OnDestroy`. Mỗi lần gọi `.material` là nhân bản material.
- Tương tự: `sharedMesh`, `sharedMaterials`, `fontSharedMaterial`. Đổi màu sprite/UI bằng
  `SpriteRenderer.color` / `Graphic.color` (giữ được batching).
- Tách Canvas tĩnh và Canvas động (phần thay đổi liên tục như timer, thanh máu).
- Tắt `raycastTarget` trên mọi Image/Text không bấm được.
- Popup bật/tắt thường xuyên: bật/tắt `Canvas.enabled`, không phải `SetActive`.
- Danh sách dài: ScrollRect + pool item, không dùng LayoutGroup lồng nhau trên nội dung thay đổi liên tục.
- Panel ẩn thì dừng tween/Animator của nó.

## 6. Build

- API Editor (`UnityEditor`, `MenuItem`, `AssetDatabase`) chỉ nằm trong `#if UNITY_EDITOR` hoặc trong
  folder `Editor`. Một dòng `using UnityEditor;` trần trong code runtime là build lỗi.
- Không `Shader.Find`, không `Resources.Load` cho asset gameplay; kéo thả reference.
- Class được tạo bằng JSON/reflection: thêm `[Preserve]` để IL2CPP không strip.

## 7. Dùng đúng hệ thống có sẵn, không tự viết thêm

| Việc | Dùng | Không dùng |
|---|---|---|
| Lưu dữ liệu | `FastSaveData.SetInt("coin", 1000)`, `GetInt`, `SetClass`, `GetClass<T>`; key là hằng số trong một file key chung | `PlayerPrefs`, tự ghi file |
| Sự kiện | `EventManager.Instance.AddListener<GoldEvent>(OnGold)` / `RemoveListener` / `Raise(evt)`; event kế thừa `GameEvent`, cache instance event để `Raise` không tạo rác | Event tĩnh tự viết, `SendMessage` |
| Pool | `VtcFastPool` (`using Vtcong.Pool;`): `GetPool<T>(prefab.gameObject, parent)` / `GetPool<T>(prefab.gameObject, pos, rot)`, `ReturnPool(obj)`; reset state trong `IPoolable.OnSpawn/OnReturn` | `Instantiate`/`Destroy` lặp lại, pool tự viết, `FastPoolManager` của NabaGame |
| Update mỗi frame | Kế thừa `CustomBehaviour` + `IUpdateBehaviour.OnBehaviourUpdate(float dt)` (`IFixedUpdateBehaviour`, `ILateUpdateBehaviour`) | `void Update()` riêng, `TickManager`, `InvokeRepeating` |
| Async / chờ | UniTask: `await UniTask.Delay(500, cancellationToken: destroyCancellationToken);` | `async void`, `Task.Delay` trần, `Invoke("TenHam")` |

`VtcFastPool`:
- Nhận `GameObject`, không nhận component: prefab khai báo kiểu component thì truyền `.gameObject`.
- `GetPool` tự tạo pool khi chưa có. `CreatePool(prefab, prewarmCount)` chỉ dùng để tạo sẵn object.
- `ReturnPool(obj)` không cần prefab hay type. Trả hết: `ReturnAll(prefab)`. Xóa: `ClearPool(prefab)`, `ClearPoolSlowly(prefab, 20)`.
- Effect/SFX tự trả về: gắn `FastPoolDespawner` lên prefab (`lifetime`, `waitForParticles`, `waitForAudio`), không viết coroutine chờ rồi return.
- Item UI: `CreatePool(prefab, prewarmCount, keepParentOnReturn: true)` để trả về không đổi parent, Canvas không rebuild.
- Object lấy ra được set data bằng `SetInfo(...)` ngay sau `GetPool` (xem `startclass-flow`).

**Pool gameplay được quản lý tập trung tại `ObjectPool`** (`_GameBase/Scripts/Configs/ObjectPool.cs`,
asset `_GameBase/Datas/Object Pool.asset`, truy cập `GameManager.Instance.objectPool`):

- Prefab theo loại (Sword, Helmet, Enemy, Boss, Effect...) nằm trong `ObjectPool` dạng
  `Dictionary<XxxType, Xxx>` (hoặc list theo enum như `_Effects`). Không để list/field prefab riêng
  ở manager hay class gameplay.
- Class gameplay chỉ gọi `pool.InstantiateXxx(type, ...)` / `pool.DestroyXxx(go)`, **không gọi
  `VtcFastPool` trực tiếp** cho các loại này.
- Thêm loại mới thì làm theo mẫu có sẵn: một `#region Xxx` gồm dictionary + `InstantiateXxx` (trả null
  nếu thiếu prefab) + `DestroyXxx`, và một nút trong `#region Tool` dùng `AddPrefabs(sources, dict)` để
  nạp prefab theo enum từ folder.

```csharp
var pool = GameManager.Instance.objectPool;
var enemy = pool.InstantiateEnemy(data.EnemyType, pos.position, pos.rotation);
if (enemy) enemy.SetInfo(data.HpEnemy, damage);
...
pool.DestroyEnemy(enemy.gameObject);
```

## 8. Kiểu viết: tiết kiệm dòng nhưng mỗi ý một dòng

- Câu điều kiện ngắn viết trên một dòng: `if (isNoAds) return;`. Không tách `return;` xuống dòng riêng.
- Mỗi câu lệnh một dòng. Gán cho các field khác nhau thì mỗi field một dòng:
  ```csharp
  _config = config;
  _onDone = onDone;
  ```
  Không viết `_config = config; _onDone = onDone;` trên cùng một dòng.
- Quy tắc này áp dụng cả bên trong lambda: lambda có từ 2 câu lệnh trở lên (các câu cách nhau bằng `;`)
  thì viết thân `{ }` nhiều dòng, mỗi câu một dòng, kể cả câu `if (...) return;` ở đầu:
  ```csharp
  AdMobMaxController.ShowRewarded(AdsPlacement, rewarded =>
  {
      if (!rewarded) return;
      ResetInterEvent.Raise();
      Finish(true);
  });
  ```
  Không viết `rewarded => { if (!rewarded) return; ResetInterEvent.Raise(); Finish(true); }` trên một dòng.
  Lambda chỉ có 1 câu lệnh thì vẫn viết dạng `=>` trên một dòng.
- Tham số khai báo và truyền vào viết liền trên một dòng; chỉ xuống dòng khi dòng thực sự dài khó đọc,
  hoặc khi muốn tách các nhóm tham số khác nghĩa. Không xuống dòng mỗi tham số một dòng cho đủ.
- Hàm chỉ có một câu lệnh: viết dạng `=>`.
- Dòng trống chỉ để tách các khối logic khác nhau, không chèn dòng trống giữa từng câu.

```csharp
public void SetInfo(SlotData data, Action<SlotData> onClick)
{
    if (data == null) return;
    _data = data;
    _onClick = onClick;

    _icon.sprite = data.Icon;
    _txtLevel.SetText("{0}", data.Level);
}

void OnClickSlot() => _onClick?.Invoke(_data);
```

(`_onClick?.Invoke` hợp lệ vì `Action` là delegate C#, không phải object Unity.)

### Comment trên mỗi hàm

Mỗi hàm trong **class chức năng** có 1 dòng comment cực ngắn ngay phía trên, nói hàm làm gì. Mục đích:
đọc lướt file biết ngay từng hàm để làm gì. Class chức năng là mọi class của game (gameplay, player, enemy,
item, panel UI, VFX, các `XxxManager` của tính năng như `MapManager`/`OreManager`/`TranningManager`,
`XxxProfile`, tool Editor...), trừ class quản lý chung nêu bên dưới.

- Dạng `// mô tả`, tiếng Việt, chữ thường đầu câu, tối đa khoảng 10 từ, không lặp lại tên hàm.
- Đặt trên dòng khai báo hàm, trên cả attribute (`[Button]`, `[ContextMenu]`...), cùng thụt lề với hàm.
- Áp dụng cho method, constructor, hàm Unity (`OnValidate`, `OnTriggerEnter`...), override, hàm `=>`.
  Không áp dụng cho property, field, local function, lambda, khai báo trong interface.
- **Không áp dụng** cho class quản lý chung: `GameController`, `UIManager`, `GameManager` (và code
  template trong `_GameBase`). Ở các class này giữ chính sách ít comment.
- Thêm hàm mới, đổi chức năng hàm thì viết/sửa comment luôn trong cùng lần sửa.

```csharp
// bật/tắt khoá hướng nhìn theo camera
public void ToggleLockCamera() => IsLockCamera = !IsLockCamera;
```

Quy tắc này ghi đè chính sách "gần như không comment" của `unity-core:coding` cho class chức năng.

## 9. Tự kiểm trước khi báo xong

Tìm trong các file vừa sửa, mỗi mục phải ra 0 kết quả hoặc có lý do rõ:

- `GetComponent` / `TryGetComponent` / `GetComponentInChildren` ngoài `OnValidate` (trừ object chỉ biết lúc chạy như va chạm).
- `Find`, `.tag ==`, `new WaitForSeconds`, `System.Linq`, `+ "` trong Update/Tick.
- `?.` / `??` đứng sau một biến kiểu Unity Object.
- `void Update()` / `void FixedUpdate()` / `void LateUpdate()` ngoài `CustomBehaviour`.
- `PlayerPrefs`, `async void`, `Instantiate(` của object có pool, `.material` không cache.
- `using UnityEditor` không nằm trong `#if UNITY_EDITOR`.
- `Start()`/`Update()` rỗng.
- Hàm gameplay mỗi frame, input gameplay, va chạm gameplay, vòng lặp async gameplay thiếu dòng check
  `GameController.Instance.state != GameState.Playing`.
- Tween gameplay thiếu `.SetId(TweenId.GameState)`; timer gameplay dùng `UniTask.Delay` / `WaitForSeconds`.
- Hàm trong class chức năng thiếu dòng comment mô tả phía trên (mục 8).
- Nhiều câu lệnh nối bằng `;` trên cùng một dòng, kể cả trong thân lambda `{ ...; ...; }` (mục 8).
