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
- Google.Protobuf C#：待 W1 D5 固定版本并补充（必须与最终使用的 `protoc` 对齐）
- Python used for build: N/A (C++ only)

## 备注

- Ubuntu 20.04 自带 `protoc 3.6.1` 较旧；W1 D5 做 Unity 侧 Protobuf 验证时，要么固定同代
  `Google.Protobuf` C# 运行时，要么在 VM 中安装并锁定更新的官方 `protoc` 发行版后再选择对应的
  `Google.Protobuf` NuGet 版本，最终版本必须写入本文件。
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
