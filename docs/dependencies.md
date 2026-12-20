# 环境依赖记录

- 日期：2026-12-20
- 宿主机：Windows 11、i7-13650HX、16GB 内存
- VM：VMware Workstation、NAT 网络、SSH `huining@192.168.76.131`
- Ubuntu：20.04.6 LTS (focal)（计划优先 24.04；沿用已配置好的现有 VM，版本偏差已记录）
- Kernel：5.4.0-216-generic
- CPU：4 vCPU
- RAM：6GB
- CMake：3.16.3（Ubuntu 20.04 apt 包 `3.16.3-1ubuntu1.20.04.1`）
- Ninja：1.10.0
- GCC/G++：9.4.0
- GTest：1.10.0（`libgtest-dev 1.10.0-2`）
- Protoc：3.6.1（`protobuf-compiler` / `libprotobuf-dev` `3.6.1.3-2ubuntu5.2`）
- Google.Protobuf C#：3.6.1（NuGet `Google.Protobuf` 3.6.1，`lib/netstandard1.0/Google.Protobuf.dll`）
- Google.Protobuf DLL SHA256：`923be9abdb271ed7766fca4c520954166ef56cdf347219f175d1b70663155563`
- Protobuf 对齐：`protoc 3.6.1` + VM `libprotobuf 3.6.1` + Unity `Google.Protobuf C# 3.6.1`
- 协议生成：`bash tools/gen_proto.sh` 生成 `server/src/protocol/generated/merge_town.pb.{h,cc}` 与 `Assets/_Project/Scripts/Network/Generated/MergeTown.cs`
- 协议验证（2026-12-20）：`merge_town_protocol_tests` 通过；Unity 菜单 `Tools > MergeTown > Protocol Smoke Test` 输出 `[ProtocolSmoke] OK, bytes=33, body=CommandRequest, Google.Protobuf=3.6.1.0`
- Python used for build: N/A (C++ only)

## 备注

- Ubuntu 20.04 自带 `protoc 3.6.1` 较旧；W1 D5 已选择同代对齐：`protoc 3.6.1` + VM
  `libprotobuf 3.6.1` + Unity `Google.Protobuf` C# 3.6.1（netstandard1.0 DLL）。
  后续如升级，必须同步升级 `protoc`、VM `libprotobuf` 和 Unity C# DLL，并重新生成两端代码。
- `ctest 3.16` 不支持 `ctest --test-dir <dir>`（该参数在 CMake 3.20 才加入）。
  在 Ubuntu 20.04 / CMake 3.16 下请使用：

  ```bash
  cd server/build
  ctest --output-on-failure
  ```

- GTest 使用系统安装的 `/usr/lib/x86_64-linux-gnu/libgtest.a` / `libgtest_main.a`；
  `find_package(GTest REQUIRED)` 可直接找到，无需再从源码编译。
- 构建命令（限制 4 线程，避免 16GB 宿主机内存吃紧）：

  ```bash
  cmake -S server -B server/build -G Ninja -DCMAKE_BUILD_TYPE=Debug
  cmake --build server/build -j4
  cd server/build && ctest --output-on-failure
  ./merge_town_board_50_steps
  ```

## W1 服务端依赖边界

W1 只引入：CMake、Ninja、GCC/G++、GTest、Protobuf。
未引入 Boost.Asio、MySQL、Redis、Docker；这些属于 W2 及以后。
