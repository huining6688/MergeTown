# Week 1 领域层移植记录（C# → C++）

- 日期：2026-12-20
- 执行环境：Ubuntu 20.04.6 虚拟机（VS Code Remote-SSH 连接到 `~/MergeTown`）
- 目标：把 Day8~14 的 Unity C# 棋盘领域层迁移为可独立编译、可独立测试的 C++17 领域库。

## 1. 迁移映射

| C# 资产（Unity 客户端） | C++ 目标（`server/src/domain/`） | 状态 |
|---|---|---|
| `Data/Models/CellModel.cs` | `CellModel.h` | 已迁移（值语义、`Empty()`、状态枚举） |
| `Data/Models/BoardModel.cs` | `BoardModel.h/.cpp` | 已迁移（越界/脏标记/深拷贝快照） |
| `Data/Models/BoardSnapshot.cs` | `BoardSnapshot.h/.cpp` | 已迁移（值相等、按值拷贝） |
| `Gameplay/Board/MergeRule.cs` | `MergeRule.h/.cpp` | 已迁移 |
| `Gameplay/Board/MergeResult.cs` | `MergeResult.h` | 已迁移（错误码数值与 C# 一致） |
| `Gameplay/Board/GeneratorModel.cs` | `GeneratorModel.h/.cpp` | 已迁移（充能/冷却/Refresh） |
| `Gameplay/Board/BoardStateMachine.cs` | `BoardStateMachine.h/.cpp` | 已迁移（Idle/Dragging/Resolving/Refilling） |
| `Gameplay/Board/BoardService.cs` | `BoardService.h/.cpp` | 已迁移（Merge / Spawn / Refill 规则路径） |
| `Gameplay/Board/BufferedRandom.cs` | `DeterministicRandom.h/.cpp` | 替换为 C++ SplitMix64 确定性 PRNG |
| `Gameplay/Board/Replay/*.cs` | `Replay.h/.cpp` | 已迁移（录制/重放/失败定位） |
| `Data/Events/BoardChangedEvent.cs` | `BoardEvent.h` | 已迁移（服务端回调，不依赖 Unity 事件系统） |
| `Gameplay/Board/IClock.cs` / `SystemClock.cs` | `IClock.h` / `SystemClock.h/.cpp` | 已迁移（可注入时钟，便于测试） |
| `Config/*.cs`（Item/Generator/Refill） | `Config.h` | 已迁移为纯数据结构 |

领域层中已去除 `UnityEngine`、`UnityEditor`、`Codice`、`MonoBehaviour` 等客户端依赖；
`BoardService` 通过 `std::function` 注入物品/生成器配置查询，时钟与随机源显式注入。

## 2. 测试迁移

C# EditMode 棋盘测试已迁移到 `server/tests/domain/`，对应关系：

| C# 测试 | C++ 测试文件 | C++ 用例数 |
|---|---|---:|
| `BoardModelTests.cs` | `BoardModelTests.cpp` + `BoardSnapshotTests.cpp` + `CellModelTests.cpp` | 24 |
| `MergeRuleTests.cs` | `MergeRuleTests.cpp`（含 `MergeResultTests`） | 11 |
| `GeneratorModelTests.cs` | `GeneratorModelTests.cpp` | 11 |
| `BufferedRandomTests.cs` | `DeterministicRandomTests.cpp` | 9 |
| `BoardStateMachineTests.cs` | `BoardStateMachineTests.cpp` | 11 |
| `BoardServiceTests.cs` | `BoardServiceTests.cpp` | 13 |
| `BoardBusyTests.cs` | `BoardBusyTests.cpp` | 6 |
| `BoardRefillTests.cs` | `BoardRefillTests.cpp` | 8 |
| `BoardBoundaryTests.cs` | `BoardBoundaryTests.cpp` | 4 |
| `BoardGeneratorTests.cs` | `BoardGeneratorTests.cpp` | 8 |
| `ReplayTests.cs` | `ReplayTests.cpp` | 9 |

合计 **14 个测试套件、114 个 GoogleTest 用例**，`ctest` 全绿。
其中包含：
- 50 条命令（25 次 Merge + 25 次 Refill）回放测试：
  `ReplayTests.ReplayFiftyCommandsReproduceFinalSnapshot`
- 回放最终快照与实时棋盘一致性、非法命令定位、生成器冷却回放、空回放恢复初始棋盘等。

## 3. 本地 50 步可执行程序

`server/tools/board_50_steps.cpp` → 可执行文件 `merge_town_board_50_steps`：

```bash
./server/build/merge_town_board_50_steps
```

实际运行输出摘要（seed=12345，7×9 棋盘，全程 50 步）：

```text
steps executed: 50
final snapshot hash: 0xb7af7687d76f9bec
replay matched: yes
```

## 4. 与 C# 参考实现的有意差异

1. **随机算法**：`BufferedRandom`（`System.Random`）替换为 C++ SplitMix64 的
   `DeterministicRandom`。在线模式由服务端决定随机结果，不要求跨 C#/C++ 序列逐位一致；
   测试只验证固定种子可复现、范围与权重等规则，不照搬旧随机期望值。
2. **随机/时钟注入**：`BoardService` 的时钟、随机源、状态机必须显式传入（C# 可传 null 用默认值），
   测试中统一使用 `FakeClock` 与固定种子 PRNG。
3. **Refill 配置校验**：C++ 对 `ItemIds`/`Weights` 长度不一致和空配置直接返回 false
   （C# 原条件 `itemIds.Length==0&&itemIds.Length!=weight.Length` 是笔误）；规则行为不变。
4. **事件系统**：不移植 Unity 的 C# `event`，改为 `SetChangedCallback` 回调，便于后续接协议层。
5. **快照 `IsDirty`**：服务端快照不需要客户端脏标记，未移植（与 Week1 D2 计划一致）。

## 5. 构建与测试命令

```bash
cd ~/MergeTown
cmake -S server -B server/build -G Ninja -DCMAKE_BUILD_TYPE=Debug
cmake --build server/build -j4
cd server/build && ctest --output-on-failure
./merge_town_board_50_steps
```

> 注意：VM 是 Ubuntu 20.04 / CMake 3.16.3，`ctest` 不支持 `--test-dir` 参数，
> 需要先 `cd server/build` 再执行 `ctest`。

## 6. W1 剩余事项（已由 D5 完成）

- [x] `proto/merge_town.proto`（协议 v1：登录、心跳、快照、命令、订单、错误）
- [x] `tools/gen_proto.sh` 生成 C++/C# 代码
- [x] `Assets/Plugins/Google.Protobuf/` 固定版本 DLL 与 Unity 最小反序列化验证
- [x] 在 `docs/dependencies.md` 中补充最终 Google.Protobuf C# 版本

D5 已固定同代版本：`protoc 3.6.1` + VM `libprotobuf 3.6.1` + Unity `Google.Protobuf` C# 3.6.1。
完整验收记录见 `docs/week1_acceptance.md`。
