# LithoControl — 半导体光刻机上位机

基于 **雷赛 EtherCAT 运动控制卡** 的半导体光刻机上位机，技术栈 **WPF + Prism**，模块化可解耦，分阶段落地。覆盖半导体设备软件三大核心：**精密运动控制**、**设备状态机 + Recipe 管理**、**SECS/GEM 通信**。

> 设计理念：半导体设备不允许「死机」；不仅要「能控制轴动」，更要「理解控制质量」。

## 技术栈

| 类别 | 选型 |
|---|---|
| 框架 | .NET 10 · WPF · Prism 9.0.537（DryIoc 容器）|
| 日志 | Serilog（控制台 + 按天滚动文件）|
| 数据库 | SQLite（Microsoft.Data.Sqlite，不可变版本化 Recipe）|
| SECS/GEM | Secs4Net 3.1.0（HSMS/E37 + SECS-II/E5 + GEM/E30）|
| 运动控制 | 雷赛 DMC-E3032 EtherCAT 总线卡（`LTDMC.dll`，`dmc_` 前缀函数）|
| 测试 | xUnit 2.9.3 |

## 解决方案结构

```
LithoControl.slnx
├── src/
│   ├── Core/Litho.Core                领域核心（接口/枚举/事件/纯逻辑，零外部依赖）
│   │   ├── Motion/                    IMotionController、MotionProfile、前馈、13 轴角色
│   │   ├── Equipment/                 设备状态机、报警、命令
│   │   ├── Recipe/                    Recipe 模型、仓储接口、SHA256 哈希
│   │   ├── SecsGem/                   GEM 配置、通信/控制状态、服务接口
│   │   └── Events/                    Prism 事件（轴/状态/报警/SECS 报文）
│   ├── Infrastructure/
│   │   ├── Litho.Infrastructure       仿真运动、设备控制器、SQLite 配方、SECS/GEM 实现
│   │   └── Litho.Motion.Leadshine     雷赛卡适配器（SDK 抽象 + 真实 P/Invoke）
│   ├── Modules/                       Prism 模块（Shell / Motion / Equipment / SecsGem UI）
│   └── Apps/
│       ├── Litho.Host                 主应用（PrismApplication + DI + 模块装配）
│       └── Litho.Simulator            运动控制卡独立仿真软件（控制质量可视化）
└── tests/Litho.Tests                 单元/集成测试（29 项）
```

## 三大核心

### 1. 精密运动控制（Phase 1 / 4 / 5）
- **PLCopen 语义**：`IMotionController` 对齐 CiA 402（使能/回零/点位/速度/Jog/插补/前馈）
- **轨迹规划**：梯形速度规划 + `MotionProfile`（Vel/Acc/Dec/Jerk）
- **前馈**：`FeedforwardConfig`（KffV 速度前馈 / KffA 加速度前馈），降低跟随误差
- **双实现**：`SimulatedMotionController`（进程内仿真）/ `LeadshineMotionController`（真实雷赛卡）
- **SDK 隔离**：`ILeadshineSdk` 抽象，`LtdmcSdk`（真实 P/Invoke）/ `SimulatedLeadshineSdk`（内存模拟）

### 2. 设备状态机 + Recipe（Phase 2）
- **状态机**：手写转换表（Idle / Running / Pause / Error），Error → 安全停止所有轴
- **看门狗**：Running/Pause 监测运动心跳，超时自动 Fault（防「死机」）
- **Recipe**：SQLite 不可变版本化 + SHA256 内容哈希 + 审计日志 + 激活版本

### 3. SECS/GEM（Phase 3）
- **传输**：HSMS（E37），Secs4Net 承载，断链 Spooling 缓存
- **报文路由**（E5）：S1F1/S1F13/S1F15/S1F17/S2F17/S2F41/S7
- **主动上报**：S5F1/S5F17（报警）、S6F11（事件）、S7F3/S7F5（Recipe）
- **状态桥接**：设备状态 → 事件上报；报警 → S5F1/S5F17

## 快速开始

### 运行主应用（仿真运动）
```bash
dotnet run --project src/Apps/Litho.Host
```
默认使用 `SimulatedMotionController`，SECS/GEM 被动监听 `127.0.0.1:5000`。

### 运行运动控制卡仿真软件
```bash
dotnet run --project src/Apps/Litho.Simulator
```
选择轴 → 使能 → 点位定位，拖动前馈滑块实时观察跟随误差曲线。

### 运行测试
```bash
dotnet test tests/Litho.Tests
```

## 接入真实雷赛卡

1. 安装雷赛驱动，用 Motion 软件配置 EtherCAT 从站、下载配置文件、标定单位（`_unit` 函数用物理单位）
2. `App.xaml.cs` 中切换注册：
   ```csharp
   containerRegistry.RegisterSingleton<IMotionController, LeadshineMotionController>();
   containerRegistry.RegisterSingleton<ILeadshineSdk, LtdmcSdk>();
   ```
3. `LTDMC.dll`（64 位）已随 `Litho.Motion.Leadshine` 输出，无需额外配置

> 真实 SDK 头文件全文参考：`.tmp/sdk/header/头文件更新20231218/C#/LTDMC.cs`（官方 2023-12-18 版）。

## 开发进度

- [x] Phase 0：项目骨架（Prism 9 模块化）
- [x] Phase 1：运动控制抽象 + 仿真轴
- [x] Phase 2：状态机 + Recipe（SQLite）
- [x] Phase 3：SECS/GEM（Secs4Net）
- [x] Phase 4：雷赛 EtherCAT 适配器（DMC-E3032）
- [x] Phase 5：运动控制卡独立仿真软件
- [x] Phase 6：集成测试 + 文档

## 关键设计决策

- **Prism 9 适配**：regions 命名空间为 `Prism.Navigation.Regions`，`App` 继承 `Prism.DryIoc.PrismApplication`
- **防死机**：全局异常兜底（`AppDomain`/`Dispatcher`/`TaskScheduler`）+ 设备看门狗
- **SQLite 连接池关闭**（`Pooling=false`）：避免测试清理时文件句柄不释放
- **SECS/GEM 默认通信禁止**：需操作员显式「使能通信」后才接受 S1F13
