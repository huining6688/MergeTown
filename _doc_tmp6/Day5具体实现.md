# Day5 具体实现 —— ObjectPool（对象池）

> 配套文档：`Week1_执行计划.md` §5、`Day3具体实现.md`（同系列格式）、`MergeTown_技术方案.md` §6.3
> 目标工期：4h
> 写作对象：已经写完 Day2 EventBus / Day3 TimerHeap 的你自己。今天第一次碰"Unity 对象"，但代码仍然放在 Core 里，**不许出现 `MonoBehaviour`**——架构测试会盯着你。

---

## 0. 这份文档怎么用

1. 先读 §0.1 和 §1~§3（约 10 分钟）：搞清楚"池到底解决什么问题、文件怎么拆"。
2. 再看 §4 逐个文件：`IPoolable` → `IObjectPool` → `ObjectPool` → `PoolManager`。
3. 写 §6 的 12 条测试，先红后绿。
4. §8 是排查表，红了先查它。
5. §7 是面试问答，写完代码后用自己的话复述一遍。

不要跳读 §5。那 7 条设计决策是这个模块的全部价值——面试问的就是这些。

## 0.1 开始之前：确认三件事

1. **Day3 的堆测试是绿的**：`TimerHeapTests` 9 条通过。今天不依赖 Timer，但周验收要一起跑。
2. **Core 里没有 `MonoBehaviour`**：`CoreAssemblyTests` 现在是绿的。今天新增的 `ObjectPool` / `PoolManager` 都是普通 C# 类，只使用 `GameObject` / `Transform` / `Object.Instantiate`，不继承 `MonoBehaviour`。
3. **在 EditMode 里测试**：`new GameObject()` 可以直接用，测试结束必须 `Object.DestroyImmediate` 清理，否则场景里会残留对象，下一次测试互相污染。

> 今天不写任何场景、Prefab 资产。测试里用 `new GameObject()` 当"Prefab"，因为 `Object.Instantiate` 对场景对象同样有效；等 W3 接 UI 时再换成真正的 Prefab。

---

## 1. 一句话目标

> **做一个"按 Prefab 复用 GameObject"的对象池：`Spawn` 取、`Despawn` 还、`Prewarm` 预热、超过上限就销毁，并且能在 EditMode 里测试。**

今天结束必须全绿：

| # | 验收项 | 判定 |
|---|---|---|
| 1 | `Spawn` 返回非 null，`CountActive == 1` | `ObjectPoolTests` |
| 2 | `Despawn` 后再 `Spawn` 返回**同一个实例** | 比较 `GetInstanceID` |
| 3 | `Prewarm(10)` 后 `CountInactive == 10` | `ObjectPoolTests` |
| 4 | 超过 `MaxSize` 的 `Despawn` 会销毁，`CountInactive` 不超上限 | `ObjectPoolTests` |
| 5 | `IPoolable.OnSpawn/OnDespawn` 各被调用一次 | `ObjectPoolTests` |
| 6 | `Clear()` 后所有对象被销毁，池为空 | `ObjectPoolTests` |
| 7 | 同一个 Prefab 在 `PoolManager` 里只对应一个池 | `ObjectPoolTests` |

## 1.1 先建立直觉：对象池是什么

把对象池想成**共享单车的停放点**：

| 现实世界 | 代码世界 |
|---|---|
| 一排可用的单车 | `Stack<GameObject> _inactive` |
| 有人骑走一辆 | `Spawn()` → 出栈、`SetActive(true)` |
| 骑完还回停放点 | `Despawn()` → `SetActive(false)`、入栈 |
| 一开始先摆 10 辆 | `Prewarm(10)` |
| 停放点最多放 100 辆 | `MaxSize`，多出来的直接报废（Destroy） |
| 车被骑走前要检查刹车 | `IPoolable.OnSpawn()` |
| 还车前要清空篮子 | `IPoolable.OnDespawn()` |

关键点：**`Instantiate` / `Destroy` 是 Unity 里最贵的操作之一**（分配内存、走序列化、触发 GC）。池把"创建/销毁"换成"激活/停用"，把成本摊到第一次。

## 1.2 它在项目里的位置

```
W3 UI 列表 / W5 棋盘格子 / 飘字 / 特效
        │ Spawn / Despawn
        ▼
   PoolManager（每个 Prefab 一个池）
        │
        ▼
   ObjectPool（今天）
        ├─ Stack<GameObject> _inactive
        ├─ HashSet<GameObject> _active
        └─ Dictionary<GameObject, IPoolable[]> 回调缓存
```

`EventBus` / `TimerService` 和对象池没有依赖关系；Day7 的 `GameBootstrap` 会创建 `PoolManager` 并注册到 `GameContext`。

---

## 2. 全貌：三张图

### 图 1：一次 Spawn 发生了什么

```
Spawn(parent)
 ├─ 1. _inactive 非空？→ Pop 一个
 │      否则 → Object.Instantiate(prefab, _poolRoot)
 ├─ 2. SetParent(parent, false)     // 不改变 localScale
 ├─ 3. SetActive(true)
 ├─ 4. _active.Add(go)；更新 _peakActive
 ├─ 5. 遍历 IPoolable[]，调用 OnSpawn()
 └─ 6. return go
```

### 图 2：一次 Despawn 发生了什么

```
Despawn(go)
 ├─ 1. go == null？→ return
 ├─ 2. _active.Remove(go) 失败？→ return（防重复归还 / 别的池的对象）
 ├─ 3. 遍历 IPoolable[]，调用 OnDespawn()   // 此时还 active，能访问组件
 ├─ 4. SetActive(false)
 ├─ 5. SetParent(_poolRoot, false)
 ├─ 6. _inactive.Count >= MaxSize？
 │      是 → 销毁（Destroy / DestroyImmediate）
 │      否 → _inactive.Push(go)
 └─ 7. return
```

### 图 3：PoolManager 的结构

```
PoolManager
 ├─ __PoolRoot (GameObject, HideFlags.DontSave)
 └─ Dictionary<int, IObjectPool>
       key = prefab.GetInstanceID()

GetOrCreate(prefab)
 ├─ 有池 → 直接返回
 └─ 没有 → new ObjectPool(prefab, __PoolRoot, maxSize)
```

---

## 3. 文件清单（6 个）

| # | 路径 | 类型 | 一句话职责 | 预估 |
|---|---|---|---|---|
| 1 | `Assets/_Project/Scripts/Core/Pool/IPoolable.cs` | interface | 池对象的生命周期回调 | ~15 行 |
| 2 | `Assets/_Project/Scripts/Core/Pool/IObjectPool.cs` | interface | 池的对外契约/统计 | ~35 行 |
| 3 | `Assets/_Project/Scripts/Core/Pool/ObjectPool.cs` | class | 单个 Prefab 的池 | ~150 行 |
| 4 | `Assets/_Project/Scripts/Core/Pool/PoolManager.cs` | class | 多池管理 + `__PoolRoot` | ~80 行 |
| 5 | `Assets/_Project/Tests/EditMode/Core/TestPoolable.cs` | MonoBehaviour | 测试专用回调计数器 | ~20 行 |
| 6 | `Assets/_Project/Tests/EditMode/Core/ObjectPoolTests.cs` | 测试 | 12 条验收 | ~260 行 |

**要新建的目录**：

```
Assets/_Project/Scripts/Core/Pool/
```

`Tests/EditMode/Core/` 已存在。

> `TestPoolable` 放在测试程序集里，不污染 Core；`IPoolable` 是接口，业务组件自己实现。

命名空间：

```
MergeTown.Core.Pool     ← 1~4 号文件
MergeTown.Tests.Core    ← 5~6 号文件
```

---

## 4. 逐个文件：为什么要有它、里面有什么、代码

### 4.1 `IPoolable.cs` —— 池对象怎么"重置自己"

**问题**：池不知道你的对象是血条、飘字还是棋盘格子，它没法在 `Spawn` 时帮你把血条回满、把动画归零。

**解法**：业务组件实现 `IPoolable`，池只负责在正确的时机调用 `OnSpawn` / `OnDespawn`。

| 方法 | 调用时机 | 典型用途 |
|---|---|---|
| `OnSpawn()` | `SetActive(true)` 之后 | 重置血量/文字/动画、订阅事件 |
| `OnDespawn()` | `SetActive(false)` 之前 | 停止协程/动画、退订事件、清空数据 |

```csharp
namespace MergeTown.Core.Pool
{
    /// <summary>
    /// 池对象的生命周期回调。
    /// 由挂在对象根节点上的 MonoBehaviour 实现；池不关心具体类型。
    /// </summary>
    public interface IPoolable
    {
        /// <summary>从池里取出、激活之后调用。在这里重置状态。</summary>
        void OnSpawn();

        /// <summary>归还、停用之前调用。在这里清理状态/退订。</summary>
        void OnDespawn();
    }
}
```

**注意**：

1. 回调只能挂在**对象根节点**的组件上（池只查根节点，不递归子节点）；需要子节点也重置的话，在根组件的 `OnSpawn` 里自己往下传。
2. 不要在 `OnSpawn` 里 `Despawn` 自己；这会让 `Spawn` 返回一个已经回池的对象。
3. 回调里抛异常会中断 `Spawn`/`Despawn`，池的状态可能不一致——业务回调保持简单，别做重活。

---

### 4.2 `IObjectPool.cs` —— 对外只暴露必要的统计

**问题**：调用方（UI、棋盘）只想要 `Spawn`/`Despawn`；但测试和 W7 性能面板需要 `CountActive`/`PeakActive`。

**解法**：接口只放"业务 + 统计"，不暴露 `Stack` / `HashSet` 这些内部结构。

| 成员 | 作用 |
|---|---|
| `Prefab` | 这个池对应的 Prefab（调试用） |
| `CountActive` | 正在使用的数量 |
| `CountInactive` | 停放点里的数量 |
| `CountTotal` | active + inactive |
| `PeakActive` | 历史峰值（W7 性能面板用） |
| `MaxSize` | inactive 缓存上限 |
| `Prewarm(int)` | 预热 |
| `Spawn(Transform)` | 取一个 |
| `Despawn(GameObject)` | 还一个 |
| `Clear()` | 全部销毁（场景切换） |

```csharp
using UnityEngine;

namespace MergeTown.Core.Pool
{
    /// <summary>
    /// 单个 Prefab 的对象池。
    /// 约定：Spawn/Despawn 只在主线程调用；Despawn 必须归还本池 Spawn 出来的实例。
    /// </summary>
    public interface IObjectPool
    {
        GameObject Prefab { get; }

        int CountActive { get; }
        int CountInactive { get; }
        int CountTotal { get; }
        int PeakActive { get; }
        int MaxSize { get; }

        /// <summary>预热 count 个，放到 inactive 栈里；不会超过 MaxSize。</summary>
        void Prewarm(int count);

        /// <summary>取一个实例；池空则 Instantiate。parent 可为 null。</summary>
        GameObject Spawn(Transform parent = null);

        /// <summary>归还一个实例；重复归还/非本池实例会被忽略。</summary>
        void Despawn(GameObject instance);

        /// <summary>销毁池里所有对象（包括 active），只在场景切换/退出时调用。</summary>
        void Clear();
    }
}
```

**注意**：`Spawn` 的 `parent` 默认 `null`，表示放到场景根节点；UI 一定要传 Canvas 下的父节点，否则层级会乱。

---

### 4.3 `ObjectPool.cs` —— 今天最核心的文件

**职责**：维护一个 Prefab 的 active / inactive 集合，负责实例化、激活、归还、销毁、回调。

内部字段：

| 字段 | 类型 | 作用 |
|---|---|---|
| `_prefab` | `GameObject` | 模板 |
| `_poolRoot` | `Transform` | inactive 对象的父节点（`__PoolRoot`） |
| `_inactive` | `Stack<GameObject>` | 可用实例，LIFO |
| `_active` | `HashSet<GameObject>` | 正在使用的实例，防重复归还 |
| `_poolableCache` | `Dictionary<GameObject, IPoolable[]>` | 每个实例的回调缓存，避免每次 `GetComponents` 分配 |
| `_peakActive` | `int` | 峰值 |
| `_maxSize` | `int` | inactive 上限 |
| `_destroy` | `Action<GameObject>` | 销毁策略（Play 用 `Destroy`，测试注入 `DestroyImmediate`） |

方法：

| 方法 | 复杂度 | 作用 |
|---|---|---|
| `Prewarm(n)` | O(n) | 预热，最多到 `MaxSize` |
| `Spawn(parent)` | O(1) 摊销 | 出栈或实例化、激活、回调 |
| `Despawn(go)` | O(1) 摊销 | 回调、停用、入栈或销毁 |
| `Clear()` | O(n) | 全部销毁 |

```csharp
using System;
using System.Collections.Generic;
using UnityEngine;

namespace MergeTown.Core.Pool
{
    /// <summary>
    /// 单个 Prefab 的对象池。
    /// 只使用 GameObject / Transform / Object，不继承 MonoBehaviour——
    /// Core 的架构测试会拒绝任何 MonoBehaviour。
    /// </summary>
    public sealed class ObjectPool : IObjectPool
    {
        private readonly GameObject _prefab;
        private readonly Transform _poolRoot;
        private readonly Stack<GameObject> _inactive = new Stack<GameObject>(16);
        private readonly HashSet<GameObject> _active = new HashSet<GameObject>();
        private readonly Dictionary<GameObject, IPoolable[]> _poolableCache =
            new Dictionary<GameObject, IPoolable[]>();

        private readonly int _maxSize;
        private readonly Action<GameObject> _destroy;

        private int _peakActive;

        /// <param name="destroy">
        /// 销毁策略。Play 模式默认 Object.Destroy；
        /// EditMode 测试必须注入 Object.DestroyImmediate，否则对象会残留到帧末。
        /// </param>
        public ObjectPool(GameObject prefab, Transform poolRoot, int maxSize = 100,
                          Action<GameObject> destroy = null)
        {
            if (prefab == null) throw new ArgumentNullException(nameof(prefab));
            if (poolRoot == null) throw new ArgumentNullException(nameof(poolRoot));
            if (maxSize <= 0) throw new ArgumentOutOfRangeException(nameof(maxSize));

            _prefab = prefab;
            _poolRoot = poolRoot;
            _maxSize = maxSize;
            _destroy = destroy ?? (go => UnityEngine.Object.Destroy(go));
        }

        public GameObject Prefab => _prefab;
        public int CountActive => _active.Count;
        public int CountInactive => _inactive.Count;
        public int CountTotal => _active.Count + _inactive.Count;
        public int PeakActive => _peakActive;
        public int MaxSize => _maxSize;

        public void Prewarm(int count)
        {
            if (count <= 0) return;

            // MaxSize 限制的是 inactive 缓存；预热不能把它撑爆。
            int target = Math.Min(count, _maxSize - _inactive.Count);
            for (int i = 0; i < target; i++)
            {
                var go = UnityEngine.Object.Instantiate(_prefab, _poolRoot);
                go.SetActive(false);
                _inactive.Push(go);
            }
        }

        public GameObject Spawn(Transform parent = null)
        {
            GameObject go;

            if (_inactive.Count > 0)
            {
                go = _inactive.Pop();
            }
            else
            {
                go = UnityEngine.Object.Instantiate(_prefab, _poolRoot);
            }

            // false：保持 localScale / localPosition，不被父节点缩放影响。
            go.transform.SetParent(parent, false);
            go.SetActive(true);

            _active.Add(go);
            if (_active.Count > _peakActive) _peakActive = _active.Count;

            InvokeCallbacks(go, true);
            return go;
        }

        public void Despawn(GameObject instance)
        {
            if (instance == null) return;

            // Remove 失败 = 重复归还，或者这个对象不是本池 Spawn 出来的。
            if (!_active.Remove(instance)) return;

            // 先回调：此时对象还是 active 的，组件可以正常访问。
            InvokeCallbacks(instance, false);

            instance.SetActive(false);
            instance.transform.SetParent(_poolRoot, false);

            if (_inactive.Count >= _maxSize)
            {
                _poolableCache.Remove(instance);
                _destroy(instance);
                return;
            }

            _inactive.Push(instance);
        }

        public void Clear()
        {
            foreach (var go in _inactive)
            {
                _poolableCache.Remove(go);
                _destroy(go);
            }

            foreach (var go in _active)
            {
                _poolableCache.Remove(go);
                _destroy(go);
            }

            _inactive.Clear();
            _active.Clear();
            _poolableCache.Clear();
            _peakActive = 0;
        }

        private void InvokeCallbacks(GameObject instance, bool onSpawn)
        {
            var poolables = GetPoolables(instance);
            for (int i = 0; i < poolables.Length; i++)
            {
                if (onSpawn) poolables[i].OnSpawn();
                else poolables[i].OnDespawn();
            }
        }

        /// <summary>
        /// 每个实例只查一次组件，结果缓存。
        /// 不在每次 Spawn/Despawn 调 GetComponents，是为了避免每次分配一个数组——
        /// 对象池本身不能成为新的 GC 来源。
        /// </summary>
        private IPoolable[] GetPoolables(GameObject instance)
        {
            if (_poolableCache.TryGetValue(instance, out var cached)) return cached;

            var behaviours = instance.GetComponents<MonoBehaviour>();
            var list = new List<IPoolable>(behaviours.Length);
            for (int i = 0; i < behaviours.Length; i++)
            {
                if (behaviours[i] is IPoolable poolable) list.Add(poolable);
            }

            var result = list.Count == 0 ? Array.Empty<IPoolable>() : list.ToArray();
            _poolableCache[instance] = result;
            return result;
        }
    }
}
```

**新手最容易写错的四处**：

1. **`Despawn` 不先移除 `_active`**：同一个对象被 `Despawn` 两次，会两次入栈，之后两个 `Spawn` 拿到同一个实例。必须用 `_active.Remove` 做幂等。
2. **先 `SetActive(false)` 再回调 `OnDespawn`**：组件在 inactive 对象上仍然能访问，但如果回调里要播"消失动画"或读 `activeSelf`，语义就反了。顺序必须是"先回调、再停用"。
3. **`Spawn` 忘了 `SetParent`**：从池里取出的对象还挂在 `__PoolRoot` 下，UI 会跑到看不见的地方。每次 `Spawn` 都要 `SetParent(parent, false)`。
4. **每次 `Spawn` 都 `GetComponents<IPoolable>()`**：这会产生一个数组分配，池就失去了"零分配"的意义。用 `_poolableCache` 缓存。

---

### 4.4 `PoolManager.cs` —— 按 Prefab 分池

**职责**：维护 `Prefab → 池` 的映射，并创建 inactive 对象的根节点 `__PoolRoot`。

| 成员 | 作用 |
|---|---|
| `_pools` | `Dictionary<int, IObjectPool>`，key = `prefab.GetInstanceID()` |
| `_root` | `__PoolRoot` 的 Transform |
| `GetOrCreate(prefab, maxSize)` | 有池返回，没有创建 |
| `ClearAll()` | 清空所有池 |
| `Dispose()` | `ClearAll` + 销毁 `__PoolRoot` |

```csharp
using System;
using System.Collections.Generic;
using UnityEngine;

namespace MergeTown.Core.Pool
{
    /// <summary>
    /// 多池管理器：一个 Prefab 一个池。
    /// 不是 MonoBehaviour，由 GameBootstrap 创建并注册到 GameContext。
    /// </summary>
    public sealed class PoolManager : IDisposable
    {
        private readonly Dictionary<int, IObjectPool> _pools =
            new Dictionary<int, IObjectPool>();
        private readonly Action<GameObject> _destroy;

        private Transform _root;

        public PoolManager(Action<GameObject> destroy = null, string rootName = "__PoolRoot")
        {
            _destroy = destroy ?? (go => UnityEngine.Object.Destroy(go));

            var rootGo = new GameObject(rootName);
            rootGo.hideFlags = HideFlags.DontSave;   // 不写进场景文件
            _root = rootGo.transform;
        }

        public Transform Root => _root;

        public IObjectPool GetOrCreate(GameObject prefab, int maxSize = 100)
        {
            if (prefab == null) throw new ArgumentNullException(nameof(prefab));

            int key = prefab.GetInstanceID();
            if (_pools.TryGetValue(key, out var existing)) return existing;

            var created = new ObjectPool(prefab, _root, maxSize, _destroy);
            _pools.Add(key, created);
            return created;
        }

        public void ClearAll()
        {
            foreach (var pool in _pools.Values) pool.Clear();
            _pools.Clear();
        }

        public void Dispose()
        {
            ClearAll();

            if (_root != null)
            {
                _destroy(_root.gameObject);
                _root = null;
            }
        }
    }
}
```

**注意**：

1. `GetInstanceID()` 在运行期对每个已加载对象唯一；不要用 `prefab.name` 当 key（重名会串池）。
2. `GetOrCreate` 已存在的池会忽略新的 `maxSize`；池的容量在第一次创建时定死，避免运行中反复改。
3. `Dispose` 会销毁 `__PoolRoot` 和所有 active/inactive 对象，只能在退出/切场景时调；之后不要再 `Spawn`。

---

## 5. 七个设计决策（面试就靠这一节）

### ① 为什么用 `Stack`，不用 `Queue` 或 `List`

- `Stack.Push/Pop` 都是 O(1)，`List.RemoveAt(0)` 是 O(n)。
- 池的取出顺序**没有业务语义**——先拿最近归还的，缓存局部性反而更好（刚用过的对象还在 CPU cache 里）。
- `Queue` 也能 O(1)，但池不需要 FIFO；`Stack` 的"后进先出"更符合"刚还回来先复用"。

**面试怎么答**：对象池不关心顺序，只关心 O(1) 存取；Stack 的 LIFO 还能让最近使用的对象优先被复用。

### ② 为什么 inactive 要挂到 `__PoolRoot`，还要 `SetActive(false)`

- 不挂到统一根节点：场景切换/查找时，几千个 inactive 对象散落在 Canvas 下，Hierarchy 会失控。
- 不 `SetActive(false)`：inactive 对象仍然参与渲染/Update（如果组件没停），池就白做了。
- `SetParent(parent, false)` 的 `false` 是 `worldPositionStays`：不因为父节点缩放/位移改变 localScale，UI 尤其重要。

**面试怎么答**：inactive 对象统一挂 `__PoolRoot` 并停用，既保持层级干净，又确保它们不参与渲染和 Update；active 时再挂回业务父节点。

### ③ `MaxSize` 到底限制什么，为什么超出要 Destroy

- 这里限制的是 **inactive 缓存**：峰值过后，池不需要把所有实例永远留着。
- 不限制 active：业务同时需要 200 个飘字时，池不能拒绝 `Spawn`；它只控制"闲置库存"。
- 超出上限直接 `Destroy`：否则一次大峰值会把几百个对象永久占住内存，池变成内存泄漏。

**面试怎么答**：MaxSize 是"闲置库存上限"，不是并发上限；超出部分销毁，避免峰值过后内存降不下来。

### ④ 为什么 key 用 `prefab.GetInstanceID()`，不用名字

- 两个不同 Prefab 可以同名（`Enemy(Clone)`），名字会串池。
- `GetInstanceID` 在运行期对每个已加载对象唯一，字典 O(1)。
- 缺点：不同场景重新加载后 ID 可能变，所以 `PoolManager` 的生命周期跟着场景/`GameBootstrap` 走，切场景时 `Dispose` 重建。

**面试怎么答**：池的 key 必须唯一标识资源实例，名字不保证唯一；InstanceID 在运行期唯一且 O(1)。切场景时整个 PoolManager 重建，避免旧 ID 悬挂。

### ⑤ 为什么用 `IPoolable` 回调，而不是池里写业务判断

- 池是通用基础设施，不应该知道"血条""飘字""格子"这些类型。
- 业务组件实现 `IPoolable`，池只负责在正确时机调用；新增对象类型不需要改池。
- 顺序很重要：`Spawn` 先激活再 `OnSpawn`（组件能访问场景）；`Despawn` 先 `OnDespawn` 再停用（组件还能读自身状态）。

**面试怎么答**：池只负责生命周期，业务重置由对象自己实现 `IPoolable`；这样池对业务零依赖，新增对象类型不用改池。

### ⑥ 为什么 Core 里不能出现 `MonoBehaviour`

- Core 是 L0，设计上不依赖场景；`MonoBehaviour` 一旦出现，`CoreAssemblyTests` 会红。
- `ObjectPool` / `PoolManager` 只使用 `GameObject` / `Transform` / `Object.Instantiate`，是普通类，可以在 EditMode 里 `new`、可以注入销毁策略。
- 只有业务组件（UI、棋盘格子）才继承 `MonoBehaviour` 并实现 `IPoolable`。

**面试怎么答**：Core 保持"纯逻辑 + 最小 Unity API"，不挂脚本；这样 Core 测试不需要进 Play 模式，也守住了分层。

### ⑦ 为什么要缓存 `IPoolable[]`

- 每次 `Spawn` 调 `GetComponents<MonoBehaviour>()` 会分配一个数组；池的卖点就是减少分配，不能自己制造 GC。
- 每个实例的组件在生命周期内不会变，第一次查询后缓存；`Clear`/销毁时移除。
- 代价：运行期不能给池对象动态加/删 `IPoolable` 组件（业务上也不应该）。

**面试怎么答**：池对象第一次 Spawn 时查一次组件并缓存，后续 O(1) 查字典；避免每次 Spawn 都分配数组。

---

## 6. 测试：12 条用例，逐条说明

### 6.1 `TestPoolable.cs`（测试辅助）

```csharp
using MergeTown.Core.Pool;
using UnityEngine;

namespace MergeTown.Tests.Core
{
    /// <summary>
    /// 测试专用：实现 IPoolable，记录回调次数。
    /// 必须单独一个文件、类名和文件名一致，Unity 才能正常 AddComponent。
    /// </summary>
    public sealed class TestPoolable : MonoBehaviour, IPoolable
    {
        public int SpawnCount;
        public int DespawnCount;

        public void OnSpawn() => SpawnCount++;
        public void OnDespawn() => DespawnCount++;
    }
}
```

### 6.2 `ObjectPoolTests.cs`

```csharp
using System;
using System.Collections.Generic;
using MergeTown.Core.Pool;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MergeTown.Tests.Core
{
    public sealed class ObjectPoolTests
    {
        private GameObject _prefab;
        private GameObject _root;
        private ObjectPool _pool;
        private readonly List<GameObject> _extra = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            _prefab = new GameObject("PoolPrefab");
            _prefab.AddComponent<TestPoolable>();

            _root = new GameObject("PoolRoot");
            _pool = null;
        }

        [TearDown]
        public void TearDown()
        {
            if (_pool != null)
            {
                _pool.Clear();
                _pool = null;
            }

            for (int i = 0; i < _extra.Count; i++)
            {
                if (_extra[i] != null) Object.DestroyImmediate(_extra[i]);
            }
            _extra.Clear();

            if (_prefab != null) Object.DestroyImmediate(_prefab);
            if (_root != null) Object.DestroyImmediate(_root);
        }

        private ObjectPool CreatePool(int maxSize = 100, Action<GameObject> destroy = null)
        {
            // EditMode 里必须用 DestroyImmediate，否则对象要等帧末才销毁，测试互相污染。
            _pool = new ObjectPool(_prefab, _root.transform, maxSize,
                destroy ?? (go => Object.DestroyImmediate(go)));
            return _pool;
        }

        // 1. Spawn 返回非 null，active +1
        [Test]
        public void Spawn_Increments_Active()
        {
            var pool = CreatePool();

            var go = pool.Spawn();

            Assert.IsNotNull(go);
            Assert.AreEqual(1, pool.CountActive);
            Assert.AreEqual(0, pool.CountInactive);
        }

        // 2. Despawn 后再 Spawn 复用同一个实例
        [Test]
        public void Despawn_Then_Spawn_Reuses_Same_Instance()
        {
            var pool = CreatePool();

            var first = pool.Spawn();
            int id = first.GetInstanceID();

            pool.Despawn(first);
            var second = pool.Spawn();

            Assert.AreEqual(id, second.GetInstanceID());
            Assert.AreEqual(1, pool.CountActive);
            Assert.AreEqual(0, pool.CountInactive);
        }

        // 3. Prewarm 创建 inactive，不增加 active
        [Test]
        public void Prewarm_Creates_Inactive_Instances()
        {
            var pool = CreatePool();

            pool.Prewarm(10);

            Assert.AreEqual(10, pool.CountInactive);
            Assert.AreEqual(0, pool.CountActive);
            Assert.AreEqual(10, pool.CountTotal);

            pool.Spawn();
            Assert.AreEqual(9, pool.CountInactive);
            Assert.AreEqual(1, pool.CountActive);
        }

        // 4. 超过 MaxSize 的归还直接销毁，inactive 不超上限
        [Test]
        public void Despawn_Over_MaxSize_Destroys_Instance()
        {
            int destroyed = 0;
            var pool = CreatePool(2, go =>
            {
                destroyed++;
                Object.DestroyImmediate(go);
            });

            var a = pool.Spawn();
            var b = pool.Spawn();
            var c = pool.Spawn();

            pool.Despawn(a);
            pool.Despawn(b);
            pool.Despawn(c);

            Assert.AreEqual(2, pool.CountInactive);
            Assert.AreEqual(0, pool.CountActive);
            Assert.AreEqual(1, destroyed);
            Assert.AreEqual(2, pool.CountTotal);
        }

        // 5. OnSpawn / OnDespawn 各调用一次，复用后再次调用 OnSpawn
        [Test]
        public void Spawn_And_Despawn_Invoke_Poolable_Callbacks()
        {
            var pool = CreatePool();

            var go = pool.Spawn();
            var poolable = go.GetComponent<TestPoolable>();

            Assert.AreEqual(1, poolable.SpawnCount);
            Assert.AreEqual(0, poolable.DespawnCount);

            pool.Despawn(go);
            Assert.AreEqual(1, poolable.DespawnCount);

            var again = pool.Spawn();
            Assert.AreSame(go, again);
            Assert.AreEqual(2, poolable.SpawnCount);
            Assert.AreEqual(1, poolable.DespawnCount);
        }

        // 6. 重复 Despawn 被忽略，不会被入栈两次
        [Test]
        public void Double_Despawn_Is_Ignored()
        {
            var pool = CreatePool();
            var go = pool.Spawn();

            pool.Despawn(go);
            pool.Despawn(go);

            Assert.AreEqual(1, pool.CountInactive);
            Assert.AreEqual(1, go.GetComponent<TestPoolable>().DespawnCount);
        }

        // 7. Spawn 会挂到调用方指定的父节点下
        [Test]
        public void Spawn_Sets_Parent()
        {
            var parent = new GameObject("Parent");
            _extra.Add(parent);

            var go = CreatePool().Spawn(parent.transform);

            Assert.AreSame(parent.transform, go.transform.parent);
        }

        // 8. Clear 销毁 active + inactive
        [Test]
        public void Clear_Destroys_All_Instances()
        {
            var pool = CreatePool();

            var active = pool.Spawn();
            pool.Prewarm(2);

            Assert.AreEqual(1, pool.CountActive);
            Assert.AreEqual(2, pool.CountInactive);

            pool.Clear();

            Assert.AreEqual(0, pool.CountActive);
            Assert.AreEqual(0, pool.CountInactive);
            Assert.AreEqual(0, pool.CountTotal);
            Assert.IsTrue(active == null, "active 对象应该已经被销毁");
        }

        // 9. PoolManager 对同一个 Prefab 复用同一个池
        [Test]
        public void PoolManager_Reuses_Pool_For_Same_Prefab()
        {
            using (var manager = new PoolManager(go => Object.DestroyImmediate(go)))
            {
                var first = manager.GetOrCreate(_prefab);
                var second = manager.GetOrCreate(_prefab);

                Assert.AreSame(first, second);
            }
        }

        // 10. 不同 Prefab 得到不同的池
        [Test]
        public void PoolManager_Creates_Separate_Pools_For_Different_Prefabs()
        {
            var other = new GameObject("OtherPrefab");
            _extra.Add(other);

            using (var manager = new PoolManager(go => Object.DestroyImmediate(go)))
            {
                var first = manager.GetOrCreate(_prefab);
                var second = manager.GetOrCreate(other);

                Assert.AreNotSame(first, second);
            }
        }

        // 11. PoolManager.ClearAll 清空所有池
        [Test]
        public void PoolManager_ClearAll_Resets_Pools()
        {
            using (var manager = new PoolManager(go => Object.DestroyImmediate(go)))
            {
                var pool = manager.GetOrCreate(_prefab);
                pool.Spawn();
                pool.Prewarm(2);

                manager.ClearAll();

                Assert.AreEqual(0, pool.CountActive);
                Assert.AreEqual(0, pool.CountInactive);
            }
        }

        // 12. 非法参数
        [Test]
        public void Constructor_Validates_Arguments()
        {
            Assert.Throws<ArgumentNullException>(() => new ObjectPool(null, _root.transform));
            Assert.Throws<ArgumentNullException>(() => new ObjectPool(_prefab, null));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ObjectPool(_prefab, _root.transform, 0));
        }
    }
}
```

### 每条测试在防什么

| # | 用例 | 如果它红了，说明 |
|---|---|---|
| 1 | Spawn 计数 | `Spawn` 没有加入 `_active`，或返回了 null |
| 2 | 复用实例 | `Despawn` 没入栈，或 `Spawn` 又 Instantiate 了新的 |
| 3 | Prewarm | 预热没有真正实例化/入栈，或 active 计数算错 |
| 4 | MaxSize | 超出上限没有销毁，或 `CountTotal` 没扣减 |
| 5 | 回调 | `IPoolable` 没查根节点，或回调顺序错了 |
| 6 | 重复归还 | 没有 `_active.Remove` 幂等保护，会一物两栈 |
| 7 | 父节点 | `Spawn` 忘了 `SetParent`，或 `worldPositionStays` 用错 |
| 8 | Clear | 只清了 inactive，active 泄漏；或字典没清 |
| 9 | 同 Prefab 同池 | key 用了名字/每次 new 池 |
| 10 | 不同 Prefab 分池 | key 冲突（名字相同）或字典写错 |
| 11 | ClearAll | 只清了字典，没有调用每个池的 `Clear` |
| 12 | 参数校验 | null Prefab / 0 容量会让后面炸得莫名其妙 |

> 第 6 条是对象池最容易出的线上 bug：重复归还导致"同一辆车同时被两个人骑"，表现为两个 UI 元素内容互相覆盖。必须用 `_active` 集合做幂等。

---

## 7. 面试问答速记

### 30 秒版本（背下来）

> "我用 Stack 存空闲实例、HashSet 记录正在使用的实例，Spawn 时出栈或 Instantiate，Despawn 时先回调 `IPoolable.OnDespawn` 再停用入栈；超过 MaxSize 的闲置实例直接销毁，避免峰值后内存不降。PoolManager 用 `prefab.GetInstanceID()` 分池，inactive 统一挂 `__PoolRoot`。Core 里不出现 MonoBehaviour，测试用 DestroyImmediate 注入。"

### Q1：对象池解决什么问题？

A：`Instantiate`/`Destroy` 会分配内存、触发序列化和 GC，频繁创建 UI/飘字/特效会造成卡顿。池把"创建/销毁"换成"激活/停用"，把成本压到第一次。

### Q2：为什么用 Stack 而不是 List？

A：Stack 的 Push/Pop 都是 O(1)，List 从头部取是 O(n)；池不关心顺序，LIFO 还能优先复用最近用过的对象。

### Q3：MaxSize 限制的是什么？

A：inactive 缓存上限，不是并发上限。active 可以超过 MaxSize；超出上限的归还直接 Destroy，防止峰值后内存不降。

### Q4：为什么 Despawn 要先回调再 SetActive(false)？

A：`OnDespawn` 里可能要读组件状态、停协程、退订事件；先停用会让这些逻辑读到 inactive 状态。先回调、再停用、再挂回池根。

### Q5：重复 Despawn 会怎样？

A：用 `_active.Remove` 做幂等；第二次 Remove 失败直接 return，不会二次入栈。否则两个 Spawn 可能拿到同一个实例。

### Q6：PoolManager 的 key 为什么用 InstanceID？

A：Prefab 名字可能重复，会串池；InstanceID 在运行期唯一，字典 O(1)。切场景时整个 PoolManager 重建，避免旧 ID。

### Q7：IPoolable 为什么需要？

A：池是通用设施，不能知道血条/飘字/格子的业务；对象自己实现 `OnSpawn`/`OnDespawn` 重置状态，池只负责时机。

### Q8：为什么 inactive 要挂 `__PoolRoot`？

A：保持 Hierarchy 干净，场景切换/查找时不被几千个闲置对象干扰；同时统一停用，避免参与渲染和 Update。

### Q9：对象池本身会产生 GC 吗？

A：正常 Spawn/Despawn 不分配；`IPoolable[]` 每个实例只查一次并缓存；`HashSet`/`Stack` 扩容只在增长时发生。测试/编辑器注入的 `DestroyImmediate` 不产生托管分配。

### Q10：为什么 Core 里不能写 MonoBehaviour？

A：Core 是 L0，纯逻辑、可 EditMode 测试；`MonoBehaviour` 会破坏分层，`CoreAssemblyTests` 会红。池只使用 GameObject/Transform，业务组件才继承 MonoBehaviour。

### Q11：池对象在 `Spawn` 时怎么重置？

A：实现 `IPoolable.OnSpawn`：回满血、清文字、重置动画、重新订阅事件；`OnDespawn` 里停协程、退订。池不碰业务字段。

### Q12：如果同一个 Prefab 需要两个不同配置的池怎么办？

A：PoolManager 的 key 可以扩展成 `(prefabId, variant)`，或者为变体建不同的 Prefab；当前项目没有这个需求，不为假设设计。

### Q13（加分）：和 EventBus/TimerService 有什么共同点？

A：都是"用一层索引/缓存把 O(n) 或分配挡在热路径外"：EventBus 用槽位 + 快照，Timer 用 id→堆下标，Pool 用 Stack + 回调缓存。共同原则是**热路径不做查找/分配**。

---

## 8. 常见错误排查表

| 现象 | 最可能的原因 | 怎么办 |
|---|---|---|
| EditMode 测试报 "Destroy may not be called from edit mode" | 用了默认 `Object.Destroy` | 构造池时注入 `go => Object.DestroyImmediate(go)` |
| 测试之间对象残留 / 下次测试拿到旧对象 | TearDown 没 `Clear` + `DestroyImmediate` | 按 §6 的 TearDown 清理 |
| 两个 UI 显示同一份数据 | 重复 `Despawn` 导致同一实例被入栈两次 | 检查 `_active.Remove` 幂等 |
| Spawn 出来的 UI 在屏幕外/层级错 | `Spawn` 没传 parent，或忘了 `SetParent` | UI 传 Canvas 下的父节点；确认 `SetParent(parent, false)` |
| `OnSpawn` 没被调用 | `IPoolable` 挂在子节点；或组件是后来动态加的 | 回调挂在根节点；池对象不要运行期加组件 |
| 池越用越大，内存不降 | MaxSize 太大或没设；Despawn 没调用 | 设合理上限；确认归还路径 |
| 同一 Prefab 建了多个池 | key 用了名字/每次 new PoolManager | 用 InstanceID；PoolManager 单例/注册到 GameContext |
| 切场景后报 "object has been destroyed" | PoolManager 被销毁后还拿着旧池 Spawn | 切场景时 `Dispose`，重新 `GetOrCreate` |
| 预热数量不对 | `Prewarm` 被 MaxSize 截断 | 正常行为；需要更多就提高 MaxSize |
| `Spawn` 返回 null | `_prefab` 为 null 或已被销毁 | 校验 Prefab 生命周期；不要销毁模板 |

**排查顺序**：先看 TearDown 有没有清理 → 再看 `_active` 是否幂等 → 再看 key/Parent → 最后才怀疑回调。

---

## 9. 抄完之后的验收步骤

1. **编译**：Console 无 `error CS`；Core 里没有 `MonoBehaviour`。
2. **Test Runner → EditMode → Run All**：`ObjectPoolTests` 12 条全绿，且 `CoreAssemblyTests` 仍然绿。
3. **看 Hierarchy**：跑完测试后场景里不应残留 `PoolPrefab(Clone)` / `PoolRoot`（TearDown 会清理）。
4. **看统计**：随便写个临时测试打印
   `CountActive / CountInactive / CountTotal / PeakActive`，确认和预期一致。
5. **提交**：

```powershell
git add -A
git commit -m "feat(core): object pool with prewarm, max size and poolable callbacks"
```

---

## 10. 今日产出与时间盒（4h）

```
Scripts/Core/Pool/IPoolable.cs
Scripts/Core/Pool/IObjectPool.cs
Scripts/Core/Pool/ObjectPool.cs
Scripts/Core/Pool/PoolManager.cs
Tests/EditMode/Core/TestPoolable.cs
Tests/EditMode/Core/ObjectPoolTests.cs
```

| 阶段 | 时间 |
|---|---|
| `IPoolable` + `IObjectPool` | 30min |
| `ObjectPool` 的字段/构造/Prewarm | 40min |
| `ObjectPool` 的 Spawn/Despawn 幂等 | 50min |
| `PoolManager` | 30min |
| 12 条测试（先红后绿） | 75min |
| 清理 + 复盘 + commit | 15min |

超时的话按这个顺序砍：

1. 先砍第 10/11 条 `PoolManager` 测试（功能已由第 9 条覆盖）；
2. 再砍第 7 条 parent 测试；
3. **不能砍**：第 4 条（MaxSize）、第 6 条（重复归还）、第 8 条（Clear）——这三条是对象池最容易出线上 bug 的地方。

---

## 11. 和 Day6 / Day7 的衔接

1. **Day6 的 SaveService 和今天独立**，可以先写存档；`PoolManager` 不依赖存档。
2. **Day7 的 `GameBootstrap`** 创建 `PoolManager` 并注册：

   ```csharp
   var pool = new PoolManager();
   context.Register(pool);
   ```

   退出/切场景时 `pool.Dispose()`。
3. **Day7 的 `GameLoop`** 只负责 `Timer.Tick`，和池无关；不要在 `Update` 里遍历池做清理。
4. **W3 的 UI 列表 / W5 的棋盘格子 / 飘字 / 特效**统一走 `PoolManager.GetOrCreate(prefab)`，业务组件实现 `IPoolable` 重置状态。
5. **W7 的性能面板**直接读每个池的 `CountActive / CountInactive / PeakActive`，做"池化前后 Instantiate 次数"对比；这就是面试时的量化证据。

面试串联：**EventBus 用快照避免遍历时改容器，TimerService 用"先弹出再回调"避免回调改堆，ObjectPool 用 Stack + 回调缓存把创建/销毁和分配挡在热路径外。** 三个模块的共同主题是"热路径零分配、零 O(n) 查找"。
