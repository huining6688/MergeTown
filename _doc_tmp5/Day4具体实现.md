# Day4 具体实现 —— TimerService（集中式调度）

> 配套文档：`Week1_执行计划.md` §4、`Day3具体实现.md`（前置，必须先有 `TimerHeap`）
> 目标工期：4.5h
> 写作对象：已经写完 Day3 TimerHeap 的你自己。**先读 §0.1 和 §1~§3 再抄 §4 的代码**——今天真正的难点不是堆，是"什么时候回调、回调里还能不能改计时器"。

---

## 0. 这份文档怎么用

1. **先做 §0.1**：把 Day3 留下的 4 个问题修掉，否则今天的测试会在一个坏堆上跑，你分不清是谁的错。
2. 读 §1~§3（约 15 分钟）：搞清楚 `TimerService` 在 `TimerHeap` 之上加了什么。
3. 看 §4 逐个文件：`ITimerService` → `TimerHandle` → `TimerService`。
4. 写 §6 的 11 条测试，先红后绿。
5. §8 是排查表，红了先查它。
6. §7 是面试问答，写完代码后用自己的话复述一遍。

不要跳读 §5。那 6 条设计决策是这个模块的全部价值——面试问的就是这些。

---

## 0.1 开始之前：先修 Day3 的 4 个问题

我看了你现在的 `Assets/_Project/Scripts/Core/Timer/`，有 4 个问题会直接挡住 Day4：

| # | 文件:行 | 问题 | 怎么改 |
|---|---|---|---|
| 1 | `TimerHeap.cs:3` | `using Codice.CM.WorkspaceServer.Lock;` 是 Unity Version Control（Plastic SCM）的内部命名空间，你的 asmdef 没有引用它，Unity 里会报 `CS0246` | **整行删掉** |
| 2 | `TimerHeap.cs:92` | `int left = i * 2 - 1;` 写错了，左孩子应该是 `i * 2 + 1`。现在 `SiftDown(0)` 会访问 `_items[-1]`，删根/`Pop` 直接抛 `ArgumentOutOfRangeException` | 改成 `int left = i * 2 + 1;` |
| 3 | `TimerEntry.cs:12` | 字段名是 `CallBack`，本文档统一用 `Callback`（C# 命名规范） | 改名，并把 Day3 里所有 `CallBack` 引用一起改；不想改也行，把 §4 代码里的 `Callback` 全部替换成 `CallBack` |
| 4 | `TimerEntry.cs:2` | `using System.Data;` 用不到，且容易让人以为计时器和数据库有关 | 删掉 |

另外，`Tests/EditMode/Core/TimerHeapTests.cs` **目前不存在**——Day3 的 9 条测试还没写。强烈建议先补上（Day3 文档 §6 有完整代码）：今天 `TimerService` 的测试依赖堆是正确的，堆错了，今天的失败会全部指向错误的地方。

> 修完先跑一次 Test Runner，确认 Day3 的测试绿了，再开始 Day4。这一步大概 20 分钟，是今天最划算的 20 分钟。

---

## 1. 一句话目标

> **把 `TimerHeap` 包成一个"业务能用的计时器服务"：`Schedule` 注册、`Tick` 驱动、`Cancel` 取消、`FastForward` 离线补偿，并且保证回调里可以安全地再注册/取消。**

今天的验收：

| # | 验收项 | 判定 |
|---|---|---|
| 1 | `Schedule(1)` 后 Tick 到 1 秒触发，且只触发一次 | `TimerServiceTests` |
| 2 | `Cancel` 后不再触发 | `TimerServiceTests` |
| 3 | `Repeat` 每秒触发；回调里能 Cancel 掉自己 | `TimerServiceTests` |
| 4 | 回调抛异常，后面的计时器仍然触发 | `TimerServiceTests` |
| 5 | `FastForward` 能补离线时间；1000 个计时器 Tick < 0.5ms | `TimerServiceTests` + 打印 |

## 1.1 先建立直觉：为什么不用协程

面试真题："背包里 1000 个限时道具，每个都挂一个倒计时，怎么优化？""协程每秒减 1 可靠吗？"

| 维度 | 每个道具一个协程 | 集中式 `TimerService` |
|---|---|---|
| 1000 个计时器 | 1000 个 `IEnumerator` + 1000 个 `Coroutine` 句柄 | 1 个堆 + 1000 条 `struct` |
| 每帧成本 | 1000 次协程调度 | 1 次 `Tick`，只比较堆顶 |
| 暂停/加速 | 协程不能整体暂停/加速 | `_now` 不推进 / 加 `timeScale` 即可 |
| 离线补偿 | 做不到 | `FastForward(elapsed)` |
| 存档 | 协程不能序列化 | 存 `DueTime` 就能恢复 |
| 测试 | 要进 Play 模式 | EditMode 里直接 `Tick` |
| `timeScale` | `WaitForSeconds` 受影响 | 时间由外部传入，可自己决定 |

一句话：**协程是"每个业务自己管时间"，`TimerService` 是"把时间集中到一处，业务只登记到期要做什么"。**

## 1.2 它在项目里的位置

```
Day7: GameLoop (MonoBehaviour)
        │ 每帧 Tick(unscaledDelta, scaledDelta)
        ▼
   TimerService（今天）
        │ Push / Pop / Peek / Remove
        ▼
   TimerHeap（Day3，已完成）
        ▲
        │ Schedule / Cancel
   业务代码（W2 冷却、W5 订单过期、体力恢复）
```

**只有 `GameLoop` 调 `Tick`**，业务代码永远不推进时间，只 `Schedule` / `Cancel`。这条纪律保证"时间只有一个来源"，测试里可以随便快进。

---

## 2. 全貌：三张图

### 图 1：一次 Tick 发生了什么

```
Tick(unscaledDelta, scaledDelta)
 ├─ 1. _now += scaledDelta
 ├─ 2. while (堆非空 && 堆顶.DueTime <= _now)
 │      ├─ entry = _heap.Pop()
 │      ├─ 如果是 Repeat && Interval > 0：
 │      │    entry.DueTime += Interval
 │      │    _heap.Push(entry)        ← 先重排，再回调
 │      ├─ try { entry.Callback() }
 │      └─ catch { onCallbackError(ex) }
 └─ 3. 返回
```

第 2 步里"先重排、再回调"是今天最关键的顺序，见 §5③。

### 图 2：一次 Schedule

```
Schedule(delay, callback, flags, interval)
 ├─ 校验：callback 非 null；Repeat 必须 interval > 0
 ├─ id = _nextId++
 ├─ DueTime = _now + max(0, delay)
 ├─ _heap.Push(entry)
 └─ return new TimerHandle(id, generation)
```

### 图 3：一次 Cancel

```
Cancel(handle)
 ├─ handle.IsValid ? （Id > 0）
 └─ _heap.Remove(handle.Id)     // Day3 的 id→下标索引，O(log n)
```

---

## 3. 文件清单（4 个）

| # | 路径 | 类型 | 一句话职责 | 预估 |
|---|---|---|---|---|
| 1 | `Assets/_Project/Scripts/Core/Timer/ITimerService.cs` | interface | 对外契约，业务只认它 | ~35 行 |
| 2 | `Assets/_Project/Scripts/Core/Timer/TimerHandle.cs` | readonly struct | 取消凭证（Id + Generation） | ~45 行 |
| 3 | `Assets/_Project/Scripts/Core/Timer/TimerService.cs` | class | 调度实现：`Schedule/Tick/Cancel/FastForward` | ~110 行 |
| 4 | `Assets/_Project/Tests/EditMode/Core/TimerServiceTests.cs` | 测试 | 11 条验收 | ~260 行 |

**前置文件（Day3 已写）**：`TimerFlags.cs`、`TimerEntry.cs`、`TimerHeap.cs`、`AssemblyInfo.cs`。

> Week1 的产出清单里写 `ITimerService.cs（已在）`，其实它还没建——今天建。命名空间仍然是 `MergeTown.Core.Timer`。

---

## 4. 逐个文件：为什么要有它、里面有什么、代码

### 4.1 `ITimerService.cs` —— 为什么业务只认接口

**问题**：调用方（`BoardService`、`OrderService`、UI）如果直接依赖 `TimerService` 类，以后换成"时间轮"实现就要改所有调用方；测试也没法塞假实现。

**解法**：接口只暴露 6 个成员，其中 `Tick` / `FastForward` 只给 `GameLoop` 和测试用。

| 成员 | 谁调用 | 作用 |
|---|---|---|
| `double Now` | 业务/事件 | 当前游戏时间（秒） |
| `int ActiveCount` | 测试/调试 | 还有多少个计时器 |
| `Schedule(...)` | 业务 | 注册一个计时器，返回取消凭证 |
| `Cancel(handle)` | 业务 | 取消；成功 true |
| `Tick(unscaled, scaled)` | 只有 `GameLoop` | 推进时间并触发到期回调 |
| `FastForward(elapsed)` | 启动流程/测试 | 离线补偿 |

```csharp
using System;

namespace MergeTown.Core.Timer
{
    /// <summary>
    /// 集中式计时器调度。
    /// 约定：
    /// 1) 时间由外部 Tick 驱动，不读 Time.time；
    /// 2) 所有回调都在 Tick 的调用栈上同步执行，不在别的线程；
    /// 3) 回调里允许 Schedule / Cancel。
    /// </summary>
    public interface ITimerService
    {
        /// <summary>当前游戏时间（秒），单调递增。</summary>
        double Now { get; }

        /// <summary>当前存活的计时器数量。</summary>
        int ActiveCount { get; }

        /// <summary>
        /// 注册计时器。delaySeconds <= 0 表示"下一次 Tick 立即到期"。
        /// Repeat 必须传 intervalSeconds > 0。
        /// </summary>
        TimerHandle Schedule(double delaySeconds, Action onComplete,
                             TimerFlags flags = TimerFlags.None,
                             double intervalSeconds = 0);

        /// <summary>取消计时器。已经触发/已经取消的 handle 返回 false。</summary>
        bool Cancel(TimerHandle handle);

        /// <summary>推进时间并触发所有到期回调。只有 GameLoop 调用。</summary>
        void Tick(double unscaledDelta, double scaledDelta);

        /// <summary>离线补偿：把时间推进 elapsedSeconds，并触发期间到期的回调。</summary>
        void FastForward(double elapsedSeconds);
    }
}
```

**注意**：`Tick` 同时收 `unscaledDelta` 和 `scaledDelta`，是为了以后支持 `TimerFlags.UnscaledTime`（W6）。W1 只推进 `scaledDelta`，见 §5⑥。

---

### 4.2 `TimerHandle.cs` —— 为什么取消不能只传 int

**问题**：如果 `Cancel(int id)`，调用方很容易把"计时器 id"和"别的什么 id"搞混；`default(int)` 是 0，也没法表达"无效"。

**解法**：`readonly struct` 包一层，语义清晰，还预留了 `Generation`。

| 成员 | 作用 |
|---|---|
| `Id` | 对应 `TimerEntry.Id`，堆里的唯一键 |
| `Generation` | 预留：将来 id 复用/回绕时区分代际 |
| `IsValid` | `Id > 0`；`default(TimerHandle)` 天然无效 |
| `Equals` / `GetHashCode` | 值语义，可做字典 key/测试断言 |

```csharp
using System;

namespace MergeTown.Core.Timer
{
    /// <summary>
    /// 计时器取消凭证。由 Schedule 返回，Cancel 时原样传回。
    /// readonly struct：值语义、不分配、不能被业务改。
    /// </summary>
    public readonly struct TimerHandle : IEquatable<TimerHandle>
    {
        public readonly int Id;
        public readonly int Generation;

        public TimerHandle(int id, int generation)
        {
            Id = id;
            Generation = generation;
        }

        /// <summary>default(TimerHandle) 的 Id 是 0，视为无效。</summary>
        public bool IsValid => Id > 0;

        public bool Equals(TimerHandle other) => Id == other.Id && Generation == other.Generation;

        public override bool Equals(object obj) => obj is TimerHandle other && Equals(other);

        public override int GetHashCode() => (Id * 397) ^ Generation;

        public override string ToString() => $"TimerHandle(Id={Id}, Gen={Generation})";
    }
}
```

**注意**：`Generation` 今天恒为 1。原因见 §5⑤——当前 `_nextId` 单调递增、永不重复，旧 handle 不可能指向新计时器；等以后做 id 池化/回绕再启用代际校验。

---

### 4.3 `TimerService.cs` —— 今天最核心的文件

**职责**：把 Day3 的 `TimerHeap` 包成业务可用的调度器。

内部字段：

| 字段 | 类型 | 作用 |
|---|---|---|
| `_heap` | `TimerHeap` | 存所有计时器，按 `(DueTime, Id)` 排序 |
| `_now` | `double` | 当前游戏时间（秒），只由 `Tick`/`FastForward` 推进 |
| `_nextId` | `int` | 下一个 id；从 1 开始，单调递增 |
| `_onCallbackError` | `Action<Exception>` | 回调异常的处理入口，默认 `Debug.LogException` |

对外方法就是 `ITimerService` 的 6 个成员。完整代码：

```csharp
using System;
using UnityEngine;

namespace MergeTown.Core.Timer
{
    /// <summary>
    /// 基于 TimerHeap 的集中式计时器。
    /// 时间由外部 Tick 注入：可暂停、可加速、可离线快进、可在 EditMode 里测。
    /// </summary>
    public sealed class TimerService : ITimerService
    {
        /// <summary>当前 id 不复用，代际恒为 1；保留字段是为了以后 id 池化时能区分。</summary>
        private const int DefaultGeneration = 1;

        private readonly TimerHeap _heap = new TimerHeap();
        private readonly Action<Exception> _onCallbackError;

        private double _now;
        private int _nextId = 1;

        /// <param name="onCallbackError">
        /// 回调抛异常时的处理。默认 Debug.LogException；
        /// 测试里传一个收集器，避免刷日志、也方便断言。
        /// </param>
        public TimerService(Action<Exception> onCallbackError = null)
        {
            _onCallbackError = onCallbackError ?? (ex => Debug.LogException(ex));
        }

        public double Now => _now;
        public int ActiveCount => _heap.Count;

        public TimerHandle Schedule(double delaySeconds, Action onComplete,
                                    TimerFlags flags = TimerFlags.None,
                                    double intervalSeconds = 0)
        {
            if (onComplete == null)
                throw new ArgumentNullException(nameof(onComplete));

            if ((flags & TimerFlags.Repeat) != 0 && intervalSeconds <= 0)
                throw new ArgumentException(
                    "Repeat 计时器必须传 intervalSeconds > 0，否则 Tick 会死循环。",
                    nameof(intervalSeconds));

            int id = _nextId++;

            _heap.Push(new TimerEntry
            {
                Id = id,
                Generation = DefaultGeneration,
                DueTime = _now + (delaySeconds > 0 ? delaySeconds : 0),
                Interval = intervalSeconds,
                Callback = onComplete,
                Flags = flags,
            });

            return new TimerHandle(id, DefaultGeneration);
        }

        public bool Cancel(TimerHandle handle)
        {
            return handle.IsValid && _heap.Remove(handle.Id);
        }

        public void Tick(double unscaledDelta, double scaledDelta)
        {
            // unscaledDelta 预留给 W6 的 UnscaledTime 时钟域；W1 只推进 scaled 时间。
            _now += scaledDelta;

            while (!_heap.IsEmpty && _heap.Peek().DueTime <= _now)
            {
                TimerEntry entry = _heap.Pop();

                // 先重排、再回调：这样回调里 Cancel(handle) 能删掉刚重排的条目。
                if ((entry.Flags & TimerFlags.Repeat) != 0 && entry.Interval > 0)
                {
                    entry.DueTime += entry.Interval;
                    _heap.Push(entry);
                }

                try
                {
                    entry.Callback?.Invoke();
                }
                catch (Exception ex)
                {
                    // 一个计时器炸了，不能影响同一帧后面到期的计时器。
                    _onCallbackError(ex);
                }
            }
        }

        public void FastForward(double elapsedSeconds)
        {
            if (elapsedSeconds <= 0) return;

            _now += elapsedSeconds;

            // 注意：这里必须 Tick(0, 0)。如果写 Tick(elapsedSeconds, elapsedSeconds)，
            // 时间会被加两次，离线补偿直接翻倍。
            Tick(0, 0);
        }
    }
}
```

**比 Week1 骨架多做的 4 件事**（不是炫技，都有测试或 bug 对应）：

1. `Schedule` 校验 `null` 和 `Repeat + interval <= 0`：后者不挡，`Tick` 里 `DueTime += 0` 会无限循环。
2. `onCallbackError` 构造注入：测试里能收集异常、断言"隔离生效"，默认仍打日志。
3. `DefaultGeneration` 常量 + `TimerHandle` 带代际：为将来 id 复用留口子，现在不增加复杂度。
4. `unscaledDelta` 显式注释"W6 再用"：避免读代码的人以为漏了。

**新手最容易写错的四处**：

1. **`FastForward` 里调 `Tick(elapsed, elapsed)`**：`_now` 已经加过 `elapsed`，`Tick` 又加一次，离线 3 小时变成 6 小时。必须是 `Tick(0, 0)`。
2. **先回调、后重排 Repeat**：回调里 `Cancel(handle)` 时，条目已经被 `Pop` 出堆，`Remove` 找不到（返回 false）；回调结束后又 `Push` 回去，于是"取消无效"。顺序必须是"重排 → 回调"。
3. **回调不包 try/catch**：一个计时器抛异常，`Tick` 的 `while` 直接中断，同一帧后面到期的全部不触发——这种 bug 在真机上表现为"偶发少触发"，极难查。
4. **`Schedule` 的 `delaySeconds` 用了 `Time.time` 而不是 `_now`**：`Time.time` 受 `timeScale` 影响、测试里不可控；必须用服务自己的 `_now`。

---

## 5. 六个设计决策（面试就靠这一节）

### ① 为什么时间由外部 `Tick` 驱动，不读 `Time.time`

- `Time.time` 受 `timeScale` 影响：暂停时 `timeScale = 0`，计时器不走；但 UI 动画、广告倒计时可能需要不受影响的时钟。
- 读 `Time.time` 就无法"暂停/加速/离线快进"，也没法在 EditMode 测试里控制时间。
- 外部注入后，`_now` 只是一个 `double`，测试里 `Tick(0, 0.5)` 就能推进半秒，不需要 `yield return null`。

**面试怎么答**：时间基准由 `GameLoop` 注入，服务内部只维护单调时间；这样暂停、加速、离线补偿、单元测试都变成"改一个 double"，不需要改调度逻辑。

### ② 为什么存绝对到期时刻，不存"剩余秒数"

- 存剩余时间：每帧要对所有计时器减 `delta`（O(n)），浮点累加会漂移。
- 存绝对时刻：`DueTime = now + delay`；Repeat 时 `DueTime += Interval`；堆结构不用动。
- 离线快进：`_now += elapsed`，然后正常 `Tick`，所有过期的自然弹出。

**面试怎么答**：绝对时刻 + 外部时钟，离线补偿只需要把 now 往前推，不需要遍历修改每个计时器。

### ③ 为什么 Repeat 要在回调前"重排"

`Tick` 的顺序是：

```
Pop → DueTime += Interval → Push → 回调
```

如果反过来（`Pop → 回调 → Push`）：

```
回调里 Cancel(handle)
  → _heap.Remove(id) 找不到（条目已被 Pop 出堆）
  → 返回 false，"取消失败"
回调返回后
  → 又把 entry Push 回去
  → 下一次 Tick 继续触发
```

**面试怎么答**：先重排保证"堆里始终有一条该 id 的记录"，回调里的 `Cancel` 才能命中；同时堆在回调期间保持完整，回调里 `Schedule` 新计时器也安全。

### ④ 为什么回调要 try/catch，而且做成可注入

- 一个业务回调抛异常，不能让同一帧后面的计时器全部不触发。
- 但不能"吞掉"异常：默认 `Debug.LogException` 保留堆栈。
- 注入 `Action<Exception>` 让测试能断言"异常被捕获、后续计时器仍触发"，也避免测试输出一堆红字。

**面试怎么答**：调度器是"基础设施"，不能因为一个业务回调的 bug 拖垮整个计时系统；异常必须隔离并上报，而不是中断 Tick 循环。

### ⑤ 为什么 Repeat 复用同一个 `Id`，以及 `Generation` 为什么先不启用

- Repeat 重排时**不换 Id**：这样业务手里的 `TimerHandle` 从头到尾有效，回调里 `Cancel` 自己、外部取消都能命中。
- 如果每次重排都换新 Id，业务拿不到新 handle，就永远取消不了。
- `Generation` 现在恒为 1：因为 `_nextId` 单调递增、从不复用，旧 handle 的 Id 不可能指向新计时器，所以"按 Id 取消"是安全的。
- 将来如果做 id 池化/回绕，需要给 `TimerHeap` 加 `TryGet(id, out entry)`，`Cancel` 时比对 `entry.Generation == handle.Generation`；这是预留，不是现在必须。

**面试怎么答**：Id 是"计时器的身份"，Repeat 只是"同一个计时器再次到期"，不能换身份；Generation 是"身份被回收后再分配"时才需要的代际号，当前 id 不复用，所以先不引入。

### ⑥ 为什么 `UnscaledTime` / `SuspendInBackground` 先不实现

这两个标志要真正生效，需要**两个时钟域**：

- `scaled` 时钟：`_now += scaledDelta`，受 `timeScale` 影响；
- `unscaled` 时钟：`_now += unscaledDelta`，不受影响。

一个堆只能按一个时间轴排序，所以要么两个堆、要么每个条目存"属于哪个时钟域"并分开处理。W1 的目标是"跑通集中式调度"，这两个标志留给 W6（后台/暂停/广告）再实现。

现在的 `Tick` 只用 `scaledDelta`，但签名保留 `unscaledDelta`，就是为了 W6 不改接口。

**面试怎么答**：我知道 `UnscaledTime` 需要独立的时钟域，但当前项目没有"暂停时仍要走"的计时器，所以不在 W1 引入第二套堆；接口先留好，W6 按需求加。

---

## 6. 测试文件：11 条用例，逐条说明

路径：`Assets/_Project/Tests/EditMode/Core/TimerServiceTests.cs`。

```csharp
using System;
using System.Collections.Generic;
using System.Diagnostics;
using MergeTown.Core.Timer;
using NUnit.Framework;

namespace MergeTown.Tests.Core
{
    public sealed class TimerServiceTests
    {
        // 所有测试都注入一个空错误处理器，避免默认 Debug.LogException 刷屏。
        private static TimerService NewService()
        {
            return new TimerService(_ => { });
        }

        // 1. 一次性计时器：到点触发一次，之后不再触发
        [Test]
        public void Schedule_Fires_Once_When_Time_Reaches_Due()
        {
            var svc = NewService();
            int fired = 0;

            svc.Schedule(1.0, () => fired++);

            svc.Tick(0, 0.5);
            Assert.AreEqual(0, fired, "0.5 秒时不应该触发");

            svc.Tick(0, 0.6);
            Assert.AreEqual(1, fired, "1.1 秒时应该触发一次");

            svc.Tick(0, 1.0);
            Assert.AreEqual(1, fired, "一次性计时器不应该再触发");
            Assert.AreEqual(0, svc.ActiveCount);
        }

        // 2. Cancel：取消后不触发，重复取消返回 false
        [Test]
        public void Cancel_Prevents_Firing()
        {
            var svc = NewService();
            int fired = 0;

            TimerHandle handle = svc.Schedule(1.0, () => fired++);

            Assert.IsTrue(svc.Cancel(handle));
            Assert.IsFalse(svc.Cancel(handle), "重复取消应该返回 false");

            svc.Tick(0, 2.0);
            Assert.AreEqual(0, fired);
            Assert.AreEqual(0, svc.ActiveCount);
        }

        // 3. Repeat：每 1 秒触发一次
        [Test]
        public void Repeat_Fires_At_Each_Interval()
        {
            var svc = NewService();
            int fired = 0;

            svc.Schedule(1.0, () => fired++, TimerFlags.Repeat, 1.0);

            svc.Tick(0, 3.5);
            Assert.AreEqual(3, fired, "1s/2s/3s 各触发一次");
            Assert.AreEqual(1, svc.ActiveCount, "还剩一个 4s 的条目");

            svc.Tick(0, 0.6);
            Assert.AreEqual(4, fired);
        }

        // 4. Repeat 回调里 Cancel 自己：只触发一次，且堆清空
        [Test]
        public void Repeat_Can_Cancel_Itself_Inside_Callback()
        {
            var svc = NewService();
            int fired = 0;
            TimerHandle handle = default;

            handle = svc.Schedule(1.0, () =>
            {
                fired++;
                svc.Cancel(handle);
            }, TimerFlags.Repeat, 1.0);

            svc.Tick(0, 10.0);

            Assert.AreEqual(1, fired, "第一次回调里取消后，不应该再触发");
            Assert.AreEqual(0, svc.ActiveCount);
        }

        // 5. 回调里 Schedule 新计时器：本轮不触发，下一轮触发
        [Test]
        public void Schedule_Inside_Callback_Takes_Effect_Next_Tick()
        {
            var svc = NewService();
            int secondFired = 0;

            svc.Schedule(1.0, () => svc.Schedule(0.5, () => secondFired++));

            svc.Tick(0, 1.0);
            Assert.AreEqual(0, secondFired, "新计时器到期时间是 1.5s，本轮还没到");

            svc.Tick(0, 0.6);
            Assert.AreEqual(1, secondFired);
        }

        // 6. 回调里取消另一个计时器：被取消的不会触发
        [Test]
        public void Cancel_Another_Timer_Inside_Callback()
        {
            var svc = NewService();
            int victimFired = 0;
            TimerHandle victim = default;

            svc.Schedule(1.0, () => svc.Cancel(victim));
            victim = svc.Schedule(2.0, () => victimFired++);

            svc.Tick(0, 3.0);

            Assert.AreEqual(0, victimFired, "1s 时被取消，2s 不应该触发");
        }

        // 7. 回调抛异常：异常被收集，后面的计时器仍然触发
        [Test]
        public void Callback_Exception_Does_Not_Stop_Other_Timers()
        {
            var errors = new List<Exception>();
            var svc = new TimerService(errors.Add);
            int secondFired = 0;

            svc.Schedule(1.0, () => throw new InvalidOperationException("boom"));
            svc.Schedule(1.0, () => secondFired++);

            Assert.DoesNotThrow(() => svc.Tick(0, 1.0));

            Assert.AreEqual(1, errors.Count);
            Assert.AreEqual(1, secondFired, "第一个回调抛异常，第二个仍应触发");
        }

        // 8. 参数校验：null 回调、Repeat 间隔 <= 0
        [Test]
        public void Schedule_Validates_Arguments()
        {
            var svc = NewService();

            Assert.Throws<ArgumentNullException>(() => svc.Schedule(1.0, null));
            Assert.Throws<ArgumentException>(() =>
                svc.Schedule(1.0, () => { }, TimerFlags.Repeat, 0));
        }

        // 9. FastForward：一次性计时器按离线时间补偿
        [Test]
        public void FastForward_Fires_Overdue_Timer()
        {
            var svc = NewService();
            int fired = 0;

            svc.Schedule(10.0, () => fired++);

            svc.FastForward(5.0);
            Assert.AreEqual(0, fired);

            svc.FastForward(6.0);
            Assert.AreEqual(1, fired);
            Assert.AreEqual(11.0, svc.Now, 1e-9);
        }

        // 10. 离线 3 小时恢复体力：业务在回调里截断到上限
        [Test]
        public void FastForward_Repeat_With_Business_Cap()
        {
            var svc = NewService();
            int stamina = 0;
            const int cap = 20;
            TimerHandle handle = default;

            handle = svc.Schedule(1.0, () =>
            {
                stamina++;
                if (stamina >= cap) svc.Cancel(handle);
            }, TimerFlags.Repeat, 1.0);

            svc.FastForward(3 * 3600);

            Assert.AreEqual(cap, stamina, "每秒恢复 1 点，3 小时应该刚好到上限 20");
            Assert.AreEqual(0, svc.ActiveCount);
        }

        // 11. 性能 sanity：1000 个计时器，每帧只 Peek
        [Test]
        public void Tick_With_1000_Timers_Is_Fast_Enough()
        {
            var svc = NewService();
            for (int i = 0; i < 1000; i++) svc.Schedule(10.0, () => { });

            // 热身，让 JIT 和堆扩容就绪
            svc.Tick(0, 0.016);

            const int ticks = 100;
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < ticks; i++) svc.Tick(0, 0.001);
            sw.Stop();

            double avgMs = sw.Elapsed.TotalMilliseconds / ticks;
            TestContext.WriteLine(
                $"[TimerService] 1000 个计时器，平均每 Tick {avgMs:F4} ms（目标 < 0.5ms）");

            Assert.Less(avgMs, 1.0,
                "平均每 Tick 超过 1ms，检查 Tick 里是不是遍历了所有计时器");
        }
    }
}
```

### 每条测试在防什么

| # | 用例 | 如果它红了，说明 |
|---|---|---|
| 1 | 一次性到点触发 | `_now` 没推进 / 比较符号反了 / `DueTime` 算错 |
| 2 | Cancel 生效 | `Remove` 没删对 / handle 无效 / `ActiveCount` 没更新 |
| 3 | Repeat 每秒触发 | 重排时 `DueTime += Interval` 写错，或 flags 判断错 |
| 4 | 回调里取消自己 | 先回调后重排，导致 `Cancel` 找不到条目 |
| 5 | 回调里注册新计时器 | 新条目用了 `Time.time`，或 `_now` 没更新 |
| 6 | 回调里取消别人 | `Remove` 的索引表错位，或顺序问题 |
| 7 | 异常隔离 | 没 try/catch，或异常把 `Tick` 的 while 中断 |
| 8 | 参数校验 | Repeat 间隔 0 会让 Tick 死循环，必须挡 |
| 9 | FastForward 一次性 | 时间加两次 / 没调 Tick |
| 10 | 离线体力恢复 | Repeat 不重排，或取消不生效，会跑 10800 次 |
| 11 | 1000 计时器性能 | `Tick` 里遍历了全部条目，而不是只看堆顶 |

> 第 4 条和第 10 条是同一个知识点：**"先重排、再回调"**。把这两条写出来，你就不会在面试时只说"我会用堆"。

---

## 7. 面试问答速记

### 30 秒版本（背下来）

> "我用最小堆做集中式计时器，堆顶是最早到期的；`Schedule`/`Cancel` 都是 O(log n)，每帧 `Tick` 只 `Peek` 堆顶 O(1)。时间是外部注入的绝对值，所以能暂停、加速、离线 `FastForward`。重复计时器在回调前先重排并复用同一个 Id，这样回调里 `Cancel` 能生效；回调异常用注入的 handler 隔离，一个坏计时器不会中断整轮。"

### Q1：为什么不用协程？

A：每个协程 = `IEnumerator` + `Coroutine` 句柄，1000 个道具就是 1000 个分配 + 1000 次调度；协程不能整体暂停/加速，不能离线快进，不能序列化，`WaitForSeconds` 还受 `timeScale` 影响。集中式调度把这些成本压到一次 `Tick`。

### Q2：为什么 `Tick` 由外部调用？

A：时间基准只有一个来源，才能保证"暂停/加速/离线/测试"都只改一个 double；如果服务内部读 `Time.time`，这些能力全部失去。

### Q3：为什么存绝对到期时刻？

A：剩余时间每帧要 O(n) 扣减且浮点会漂移；绝对时刻只在 `Schedule` 和 Repeat 时算一次，堆排序稳定。

### Q4：`Tick` 里为什么先 `Pop` 再回调？

A：Pop 之后堆里不再有这条记录，回调里 `Schedule`/`Cancel` 不会和"正在遍历的条目"打架；同时 Repeat 先重排回堆，保证 `Cancel(handle)` 能命中。

### Q5：Repeat 怎么实现？为什么复用同一个 Id？

A：`Pop → DueTime += Interval → Push → 回调`。复用 Id 是因为"同一个计时器再次到期"不该换身份；换了 Id，业务手里的旧 handle 就永远取消不了。

### Q6：`Cancel` 为什么是 O(log n)？

A：Day3 的 `TimerHeap` 里有 `Dictionary<int,int>` 记录 id→下标；`Remove(id)` 先 O(1) 定位，再 `RemoveAt` 的 sift O(log n)。没有索引表就要线性扫堆。

### Q7：回调里能 `Schedule` / `Cancel` 吗？

A：能。`Tick` 的循环是"取堆顶—弹出—重排—回调"，回调期间堆是完整的；`Schedule` 只是 Push，`Cancel` 只是 Remove。测试 4/5/6 就是验证这个。

### Q8：回调抛异常怎么办？

A：`try/catch` 包住单个回调，异常交给注入的 `onCallbackError`（默认 `Debug.LogException`），继续处理同一帧后面的计时器。调度器不能因为一个业务 bug 停摆。

### Q9：`FastForward` 为什么调 `Tick(0,0)`？

A：`_now` 已经加过 `elapsed`；`Tick(0,0)` 只触发到期，不再推进时间。如果写 `Tick(elapsed, elapsed)`，时间加两次，离线补偿翻倍。

### Q10：1000 个计时器每帧多少开销？

A：`Tick` 只 `Peek` 一次堆顶，O(1)；只有到期才 `Pop`，O(log n)。1000 个堆高约 10，所以每帧成本几乎为零；真正的成本在到期回调本身。

### Q11：为什么业务只依赖 `ITimerService`，不直接拿 `TimerHeap`？

A：封装调度语义（时间源、Repeat、异常隔离），以后换成时间轮实现时调用方不改；测试也能塞假实现。`TimerHeap` 只是内部数据结构。

### Q12：`UnscaledTime` 为什么没实现？

A：它需要独立的时钟域（第二个 `_now` + 第二个堆），W1 没有"暂停时仍要走"的需求；接口保留 `unscaledDelta`，W6 接后台/广告时再加，不破坏现有调用方。

### Q13（加分）：和 Day2 EventBus 有什么共同点？

A：都是"回调执行期间，容器可能被改"的问题。EventBus 用**快照**（buffer）解决遍历时订阅/退订；TimerService 用**先弹出/先重排**解决回调里 Schedule/Cancel。核心原则一样：**不要在遍历容器时让回调直接改容器**。

---

## 8. 常见错误排查表

| 现象 | 最可能的原因 | 怎么办 |
|---|---|---|
| `CS0246: Codice.CM...` | `TimerHeap.cs` 第 3 行误加了 Plastic SCM 的 using | 删掉整行 |
| 删根/`Pop` 抛 `ArgumentOutOfRangeException` | `SiftDown` 的 `left = i * 2 - 1` 写错 | 改成 `i * 2 + 1` |
| 计时器永远不触发 | 没调 `Tick` / `GameLoop` 没注册 / delay 把毫秒当秒 | 检查 `GameLoop.Update`；`Schedule(1)` 是 1 秒 |
| 只在第一次 Tick 触发一次 | Repeat 没传 `TimerFlags.Repeat`，或 `intervalSeconds` 是 0 | 传 `Repeat` 且 interval > 0 |
| 回调里 `Cancel` 自己无效 | 先回调后重排 | 改成"先重排、再回调" |
| 一个回调异常后全部停 | 没 try/catch 包住单个回调 | 按 §4.3 的 `try { Callback() } catch { onError }` |
| `FastForward` 后时间翻倍 | `Tick(elapsed, elapsed)` 又加了一次 | 必须 `Tick(0, 0)` |
| 离线 3 小时卡死 | Repeat 间隔极小且没业务上限 | 业务回调里到上限 `Cancel`；间隔必须 > 0 |
| 1000 计时器 Tick 很慢 | `Tick` 里遍历所有条目 / 每帧多次 `Tick` | 只 `Peek`；`GameLoop` 只调一次 `Tick` |
| 性能测试偶发红 | 没热身 / 机器抖动 / 阈值太紧 | 先跑一次热身，阈值放宽到 1ms，打印实测值 |
| 测试里一堆 `Debug.LogException` | 没注入 `onCallbackError` | 测试统一 `new TimerService(_ => { })` |

**排查顺序**：先确认 Day3 的堆测试绿（不然一切免谈）→ 再看 `Tick` 有没有被调用、`_now` 有没有变 → 再看 Repeat 重排顺序 → 最后才怀疑测试。

---

## 9. 抄完之后的验收步骤

1. **编译**：Console 无 `error CS`；`TimerHeap.cs` 的 `Codice` using 和 `SiftDown` 已修。
2. **Day3 测试**：`TimerHeapTests` 9 条全绿（如果还没写，先补）。
3. **Day4 测试**：`TimerServiceTests` 11 条全绿。
4. **看性能输出**：Console 里应有
   `[TimerService] 1000 个计时器，平均每 Tick X.XXXX ms（目标 < 0.5ms）`
   把数字记到 README 的"性能数据"一节。
5. **架构测试**：`CoreAssemblyTests` 仍然绿（`TimerService` 用了 `UnityEngine.Debug`，但没有 `MonoBehaviour`，允许）。
6. **提交**：

```powershell
git add -A
git commit -m "feat(core): timer service with repeat, cancel and fast-forward"
```

---

## 10. 今日产出与时间盒（4.5h）

```
Scripts/Core/Timer/ITimerService.cs
Scripts/Core/Timer/TimerHandle.cs
Scripts/Core/Timer/TimerService.cs
Tests/EditMode/Core/TimerServiceTests.cs
```

| 阶段 | 时间 |
|---|---|
| 修 Day3 的 4 个问题 + 补跑 Day3 测试 | 30min |
| `ITimerService` + `TimerHandle` | 30min |
| `TimerService` 的 `Schedule` / `Cancel` | 40min |
| `Tick` 的重排 + 异常隔离 | 50min |
| `FastForward` | 20min |
| 11 条测试（先红后绿） | 90min |
| 性能测试 + 复盘 + commit | 30min |

超时的话按这个顺序砍：

1. 先砍第 11 条性能测试（不影响正确性）；
2. 再砍第 10 条离线体力恢复（W2 还会再写一次）；
3. **不能砍**：第 4 条（回调里取消自己）、第 7 条（异常隔离）、第 9 条（FastForward）——这三条是"调度器写对了"的证据。

---

## 11. 和 Day5 / Day7 的衔接

1. **Day5 的 ObjectPool 和今天独立**，可以先写池；但 `GameLoop` 还没建，`Tick` 暂时没有真实调用方。
2. **Day7 的 `GameLoop` 是全项目唯一调 `Tick` 的地方**：

   ```csharp
   private void Update()
   {
       _timer.Tick(Time.unscaledDeltaTime, Time.deltaTime);
   }
   ```

   不要在业务里再调 `Tick`，否则时间会被推进多次（这是排查表里"计时器跑得比现实快"的根因）。

3. **Day7 的 `GameBootstrap`** 注册 `ITimerService`，并在启动完成时 `Publish(new AppStartedEvent(_timer.Now))`——Day2 的 EventBus 和今天终于连起来。
4. **W2 的冷却 / W5 的订单过期**都会用 `Schedule`；**体力恢复**用 `Repeat` + 回调里到上限 `Cancel`（就是测试 10 的写法）。
5. **W6 接后台/暂停**时再实现 `UnscaledTime` / `SuspendInBackground`：那时需要第二个时钟域（第二个 `_now` + 第二个堆），接口不用改。

面试串联：**EventBus 用快照解决"遍历时改容器"，TimerService 用"先弹出/先重排"解决同一类问题；TimerHeap 用索引表把取消降到 O(log n)。** 这三句话能把 W1 的基建串成一个故事。
