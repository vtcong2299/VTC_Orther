# Pool

## VtcFastPool

- `GetPool<T>(prefab.gameObject, parent)` or `GetPool<T>(prefab.gameObject, pos, rot)`: takes a `GameObject`, so a prefab declared as
  a component type is passed as `.gameObject`. Creates the pool if there is none yet.
- Set data with `SetInfo(...)` right after `GetPool` (see the `startclass-flow` skill).
- `ReturnPool(obj)` needs no prefab or type. Return all: `ReturnAll(prefab)`. Delete: `ClearPool(prefab)`,
  `ClearPoolSlowly(prefab, 20)`.
- Reset state in `IPoolable.OnSpawn` / `OnReturn`.
- `CreatePool(prefab, prewarmCount)` is only for prewarming. UI items add `keepParentOnReturn: true` so returning does not change the
  parent and the Canvas does not rebuild.
- Effects/SFX that return themselves: put `FastPoolDespawner` on the prefab (`lifetime`, `waitForParticles`, `waitForAudio`); do not
  write a wait-then-return coroutine.

## ObjectPool (gameplay prefabs)

`_GameBase/Scripts/Configs/ObjectPool.cs`, asset `_GameBase/Datas/Object Pool.asset`, accessed through
`GameManager.Instance.objectPool`. Prefabs by type are in a `Dictionary<XxxType, Xxx>` (or a list indexed by enum, like `_Effects`).

```csharp
var pool = GameManager.Instance.objectPool;
var enemy = pool.InstantiateEnemy(data.EnemyType, pos.position, pos.rotation);
if (enemy) enemy.SetInfo(data.HpEnemy, damage);
...
pool.DestroyEnemy(enemy.gameObject);
```

Add a new type following the pattern already in the file:

1. `#region Xxx`: dictionary + `InstantiateXxx` (returns null if the prefab is missing) + `DestroyXxx`.
2. A button in `#region Tool` that uses `AddPrefabs(sources, dict)` to load prefabs by enum from a folder.
