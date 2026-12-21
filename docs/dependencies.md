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

## W2 依赖（2026-12-21）

- 安装环境：Ubuntu 20.04.6 LTS，W2 apt 依赖
  - `libboost-dev`：1.71.0.0ubuntu2
  - `libmysqlclient-dev`：8.0.42-0ubuntu0.20.04.1
  - `libhiredis-dev`：0.14.0-6（已安装，W2 不接 Redis）
  - `libspdlog-dev`：1:1.5.0-1
  - `nlohmann-json3-dev`：3.7.3-1
- Docker Engine：28.1.1（`docker-ce 5:28.1.1-1~ubuntu.20.04~focal`，Docker 官方 apt 源）
  - `containerd.io`：1.7.27-1
  - `docker-buildx-plugin`：0.23.0-1~ubuntu.20.04~focal
- Docker Compose：v2.35.1（`docker compose` 插件，`docker-compose-plugin 2.35.1-1~ubuntu.20.04~focal`；
  未安装 standalone `docker-compose`）
- Docker 服务：`active`
- Registry Mirrors：`https://docker.m.daocloud.io/`、`https://docker.1ms.run/`
  - 说明：当前 VM 直连 Docker Hub 不可达，改用上述镜像源拉取 `mysql:8.0`
- MySQL 镜像：`mysql:8.0`，image id
  `sha256:6cd09145362dfe6831b14545de3d5fd6cc75c37cfd6ef8561429c1fc73518b39`
- MySQL Server：8.0.46
- 容器：`mt-mysql`，状态 `running`，端口 `127.0.0.1:3306 -> 3306/tcp`，
  数据卷 `mt-mysql-data -> /var/lib/mysql`
- 数据库：`mergetown`，字符集 `utf8mb4`，排序规则 `utf8mb4_0900_ai_ci`
- 启动命令：

  ```bash
  docker volume create mt-mysql-data
  docker run -d \
    --name mt-mysql \
    --restart unless-stopped \
    -e MYSQL_ROOT_PASSWORD=mergetown_dev \
    -e MYSQL_DATABASE=mergetown \
    -p 127.0.0.1:3306:3306 \
    -v mt-mysql-data:/var/lib/mysql \
    mysql:8.0
  ```

- 验证结果（2026-12-21）：
  - `docker ps --filter "name=mt-mysql"`：容器 Up，端口仅绑定 `127.0.0.1:3306`
  - `SHOW DATABASES`：包含 `mergetown`
  - `SELECT VERSION()`：`8.0.46`
  - `SELECT @@character_set_server, @@collation_server`：`utf8mb4` / `utf8mb4_0900_ai_ci`
- 备注：`mergetown_dev` 仅用于本地开发；MySQL 只绑定 VM 回环地址；W2 不接 Redis，
  W2 D1 尚未创建业务表（`players` / `boards` 由 D5 创建）。
