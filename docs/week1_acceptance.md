# Week 1 验收记录 —— C++ 领域层与 Protocol v1

- 验收日期：2026-12-20
- 对应计划：`Week1_执行计划.md`（C++ 工程与领域层移植，原 W3 剩余 6 天）
- 执行环境：Windows 11 + VMware Ubuntu 20.04.6 LTS（4 vCPU / 6GB）+ VS Code Remote-SSH；
  Unity 侧为 Tuanjie 2022.3.62t5（Tuanjie 1.8.3）
- 验收结论：**通过**

## 1. 相关提交

| 提交 | 内容 |
|---|---|
| `c663945` | Week1 D1-D4：C++ 棋盘领域层移植 |
| `7e0c496` | Week1 D5：协议 v1、protoc 生成、C++ 协议工程与测试 |
| `ac5e0d4` | Week1 D5：Unity 侧 Google.Protobuf 导入与 CommandRequest 反序列化验证 |
| 本周收口提交 | D6：补充 W1 验收记录与文档收口 |

## 2. 交付物核对

| 交付物 | 状态 | 位置 |
|---|---|---|
| 协议 v1 | 完成 | `proto/merge_town.proto` |
| 双端生成脚本 | 完成 | `tools/gen_proto.sh` |
| 服务端工程 | 完成 | `server/CMakeLists.txt`、`server/src/domain/CMakeLists.txt`、`server/src/protocol/CMakeLists.txt` |
| 棋盘领域层 | 完成 | `server/src/domain/`（BoardModel / BoardSnapshot / CellModel / MergeRule / GeneratorModel / BoardStateMachine / DeterministicRandom / BoardService / Replay 等） |
| 领域与协议测试 | 完成 | `server/tests/domain/`、`server/tests/protocol/` |
| C++ 生成代码 | 完成 | `server/src/protocol/generated/merge_town.pb.h`、`merge_town.pb.cc` |
| C# 生成代码 | 完成 | `Assets/_Project/Scripts/Network/Generated/MergeTown.cs` |
| 客户端网络程序集 | 完成 | `Assets/_Project/Scripts/Network/MergeTown.Network.asmdef` |
| Google.Protobuf C# | 完成 | `Assets/Plugins/Google.Protobuf/Google.Protobuf.dll`（3.6.1） |
| Unity 反序列化验证 | 完成 | `Assets/_Project/Editor/ProtocolSmokeTest.cs` |
| 依赖与验收文档 | 完成 | `docs/dependencies.md`、`docs/week1_domain_migration.md`、本文件 |

## 3. W1 验收清单

- [x] Ubuntu 虚拟机可 SSH 连接，VS Code Remote-SSH 可用
- [x] W1 `apt` 依赖安装完成并记录版本
- [x] CMake + Ninja + GoogleTest 最小构建通过
- [x] `merge_town_domain` 库编译通过
- [x] 核心规则、状态机、生成器测试通过
- [x] 50 步棋盘测试通过
- [x] 回放最终快照一致性测试通过
- [x] C++ 确定性 PRNG 有固定 seed 测试
- [x] `.proto` 能生成 C++ 和 C# 代码
- [x] Unity 能反序列化示例消息
- [x] Google.Protobuf 版本已固定并记录
- [x] W1 没有引入 Boost / MySQL / Redis / 网络依赖
- [x] W3 UI 框架没有继续扩张（W1 未新增或修改任何已跟踪的 UI 功能；8 个未跟踪的 Day16 UI 占位文件见第 6 节）

## 4. 验证结果

### 4.1 环境

- VM：`huining@192.168.76.131`，Ubuntu 20.04.6 LTS，4 vCPU / 6GB
- CMake 3.16.3，Ninja 1.10.0，GCC 9.4.0，GTest 1.10.0
- `protoc 3.6.1`，`libprotobuf 3.6.1`
- Unity：Tuanjie 2022.3.62t5，`Google.Protobuf` C# 3.6.1（netstandard1.0 DLL）

> VM 是 Ubuntu 20.04 / CMake 3.16.3，`ctest` 不支持 `--test-dir`，在 `server/build` 目录内执行。

### 4.2 C++ 构建与测试

在 VM 的 `~/MergeTown/server/build` 执行：

```bash
ctest --output-on-failure
```

结果：

```text
Test #1: merge_town_domain_tests .............................. Passed
Test #2: ProtocolSmoke.EnvelopeWithCommandRequestRoundTrips ... Passed

100% tests passed, 0 tests failed out of 2
```

其中：

- `merge_town_domain_tests`：14 个测试套件、114 个 GoogleTest 用例，全部通过；
- `merge_town_protocol_tests`：1 个协议往返用例，通过。

50 步棋盘程序：

```bash
./merge_town_board_50_steps
```

输出摘要：

```text
steps executed: 50
final snapshot hash: 0xb7af7687d76f9bec
replay matched: yes
```

### 4.3 协议生成与 Unity 验证

- `bash tools/gen_proto.sh` 使用 `protoc 3.6.1` 生成 C++ 与 C# 代码；
- 重新生成的 C++/C# 文件与仓库版本逐字节一致；
- Unity Editor 中点击 `Tools > MergeTown > Protocol Smoke Test` 后，Console 输出：

```text
[ProtocolSmoke] OK, bytes=33, body=CommandRequest, Google.Protobuf=3.6.1.0
```

- Tuanjie 重新编译后没有新的 C# 编译错误。

### 4.4 依赖边界

- 服务端 W1 只使用 CMake、Ninja、GCC/G++、GTest、Protobuf；
- `merge_town_domain` 不依赖 Protobuf、Unity、Boost、MySQL、Redis；
- `merge_town_protocol` 只额外依赖 `protobuf::libprotobuf`；
- 未引入 Boost.Asio、MySQL、Redis、Docker 或网络实现。

## 5. 关键决策与已知差异

详见 `docs/week1_domain_migration.md` 第 4 节，验收时确认的有意差异包括：

1. `BufferedRandom`（`System.Random`）替换为 SplitMix64 的 `DeterministicRandom`；
   规则测试与随机测试分离，不照搬旧随机期望值。
2. Unity 的 C# 事件系统不移植；服务端改用 `SetChangedCallback` 回调。
3. `BoardSnapshot.IsDirty` 不移植；服务端快照不需要客户端脏标记。
4. C++ 修正了 Refill 配置长度校验的原 C# 笔误，规则行为不变。
5. Protobuf 版本固定为同代对齐：`protoc 3.6.1` + `libprotobuf 3.6.1` + C# `Google.Protobuf 3.6.1`。
6. `MergeTown.cs` 是生成文件，不允许手工编辑；命名空间由 proto 的
   `option csharp_namespace = "MergeTown.Network.Protocol";` 决定。

## 6. 遗留事项与 UI 冻结

### 6.1 UI 占位文件

以下 8 个 Day16 UI 占位文件目前仍为**未跟踪**状态，未纳入 W1 提交；按周计划冻结 UI，W1 不继续扩展，留待 W1 后决定去留：

```text
Assets/_Project/Scripts/UI/Framework/IAssetLoader.cs
Assets/_Project/Scripts/UI/Framework/IAssetLoader.cs.meta
Assets/_Project/Scripts/UI/Framework/ResourcesAssetLoader.cs
Assets/_Project/Scripts/UI/Framework/ResourcesAssetLoader.cs.meta
Assets/_Project/Scripts/UI/Framework/UIManager.cs
Assets/_Project/Scripts/UI/Framework/UIManager.cs.meta
Assets/_Project/Tests/EditMode/UI/UIManagerTests.cs
Assets/_Project/Tests/EditMode/UI/UIManagerTests.cs.meta
```

### 6.2 未迁移的 C# 测试

W1 只迁移棋盘领域相关测试；Unity 侧非棋盘测试（Core / Architecture / UI 等）继续保留在
`Assets/_Project/Tests/EditMode/`，不属于 W1 范围，也未迁入 C++。

### 6.3 协议 v1 的后续实现

- 订单、钱包等消息已在 v1 中定义，但业务实现属于 W4；
- `generator_ready_at_ms` 目前按服务端绝对时间（Unix 毫秒）定义，C++ 领域层的
  `GeneratorReadyAt` 是服务端相对秒，W2/W3 接快照时统一转换；
- W2 只实现 `LoginRequest`、`Heartbeat`、`GetSnapshot` 和 `Error`，其他消息应返回
  `NOT_IMPLEMENTED`，不要静默丢弃。

## 7. W2 前置事项

1. 环境 ready：VM 可 SSH，仓库已同步到 `main`；
2. W2 先安装服务端新依赖（Boost.Asio、MySQL C API、spdlog、nlohmann/json 等），
   并在 VM 内准备 Docker Engine + MySQL 8；
3. 代码 ready：`merge_town_protocol` 可编译，协议生成脚本可重复执行；
4. Unity 侧保持 `Google.Protobuf` 3.6.1 和 `MergeTown.Network.asmdef`；
   如需升级 `protoc`，必须同步升级 VM `libprotobuf` 与 Unity C# DLL 后重新生成两端代码；
5. W2 从最短主干开始：长度前缀帧 → Protobuf 路由 → 登录会话 → MySQL 最小持久化 → 返回快照。

## 8. 结论

W1 的全部验收项已通过，领域层、协议 v1 双端生成和 Unity 最小反序列化验证均已完成。
D6 已确认全量测试通过、文档收口，并保持 UI 冻结。下周从 W2 的 TCP 主干开始。
