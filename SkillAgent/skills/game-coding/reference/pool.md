# Pool

## VtcFastPool

- `GetPool<T>(prefab.gameObject, parent)` hoặc `GetPool<T>(prefab.gameObject, pos, rot)`: nhận `GameObject`, nên prefab
  khai báo kiểu component thì truyền `.gameObject`. Tự tạo pool khi chưa có.
- Set data bằng `SetInfo(...)` ngay sau `GetPool` (xem skill `startclass-flow`).
- `ReturnPool(obj)` không cần prefab hay type. Trả hết: `ReturnAll(prefab)`. Xoá: `ClearPool(prefab)`,
  `ClearPoolSlowly(prefab, 20)`.
- Reset state trong `IPoolable.OnSpawn` / `OnReturn`.
- `CreatePool(prefab, prewarmCount)` chỉ để tạo sẵn object. Item UI thêm `keepParentOnReturn: true` để trả về không đổi
  parent, Canvas không rebuild.
- Effect/SFX tự trả về: gắn `FastPoolDespawner` lên prefab (`lifetime`, `waitForParticles`, `waitForAudio`), không viết
  coroutine chờ rồi return.

## ObjectPool (prefab gameplay)

`_GameBase/Scripts/Configs/ObjectPool.cs`, asset `_GameBase/Datas/Object Pool.asset`, truy cập
`GameManager.Instance.objectPool`. Prefab theo loại nằm trong `Dictionary<XxxType, Xxx>` (hoặc list theo enum như `_Effects`).

```csharp
var pool = GameManager.Instance.objectPool;
var enemy = pool.InstantiateEnemy(data.EnemyType, pos.position, pos.rotation);
if (enemy) enemy.SetInfo(data.HpEnemy, damage);
...
pool.DestroyEnemy(enemy.gameObject);
```

Thêm loại mới theo mẫu có sẵn trong file:

1. `#region Xxx`: dictionary + `InstantiateXxx` (trả null nếu thiếu prefab) + `DestroyXxx`.
2. Nút trong `#region Tool` dùng `AddPrefabs(sources, dict)` để nạp prefab theo enum từ folder.
