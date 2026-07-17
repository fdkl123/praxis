# Feval2 — Unity Embedded C# Runtime

嵌入 Unity 运行时的 C# 执行环境。自研表达式/语句解释器（无 Roslyn、无 codegen，IL2CPP/HybridCLR 兼容），从旧内部工具 Feval 完全重写，修复其全部 11 项已知语法缺陷（`==`、括号、索引赋值、结构体写回、null 拼接等——见 `FevalFlawsRegression.cs`）。

## 能力

- **语言**：C# 表达式全集 + 语句/控制流（if/for/foreach/while/块/break/continue）+ 泛型（显式/推断）+ Lambda/委托/LINQ 方法语法 + 初始化器/命名实参/元组/插值字符串；变量跨调用持久；`vars`/`usings`/`help` 内置命令；不支持的构造给带位置的定向报错
- **四个入口**：
  1. **游戏内控制台** — 纯代码构建 uGUI 终端（无 prefab），桌面反引号 / 移动端三指按住 0.5s 唤出，`:help` `:clear` `:log on|off`
  2. **TCP 远程 + CLI** — `feval2 eval/repl/discover`（分帧 JSON 协议、UDP 局域网发现、`--scan CIDR` 兜底、`--json` 结构化输出）
  3. **Editor 窗口** — `Window/Feval Console`，本地（Play Mode 外可用）/远程双模式
  4. **MCP server** — `feval2 mcp`，AI agent 直连（见 [Docs/mcp-setup.md](Docs/mcp-setup.md)）

## 结构

- `Packages/com.ecs.feval/` — 嵌入式 UPM 包
  - `Core/` — 语言核心（纯 C#，零 Unity 依赖，241 项 NUnit 测试）
  - `Transport/` — 线协议 + TCP/UDP（纯 .NET，与 CLI 源码共享）
  - `RuntimeBridge/` — 唯一 Unity 感知层（服务宿主/主线程调度/Unity 格式化器）
  - `UI/Console/`、`Editor/`、`Tests/`、`Samples~/BasicIntegration/`
- `Tools/Feval.Cli/` — `feval2` dotnet tool（net9.0），含 MCP server
- `Tools/Feval.Core.Tests/` — 镜像 csproj：`dotnet test` 快速迭代（无需 Unity）

## 快速开始

```bash
# 单元测试（3 秒）
dotnet test Tools/Feval.Core.Tests

# CLI
dotnet build Tools/Feval.Cli/src/Feval.Cli

# Unity 2022.3.62f2 打开本工程并 Play，然后：
feval2 discover
feval2 eval 127.0.0.1:9977 -e "UnityEngine.Time.frameCount" --json
feval2 repl
```

## 集成到游戏

```csharp
#if !FEVAL_DISABLE
Ecs.Feval.Unity.FevalService.Start(new Ecs.Feval.Unity.FevalServiceConfig { InstallConsole = true });
#endif
```

发布版在 Player Settings 加 `FEVAL_DISABLE` 宏：全部四个 asmdef 通过 defineConstraints 整体剥离（有专门的 stripped 构建验证：`DevAutomation.BuildAndroidStripped`）。

## Android / IL2CPP

- `Unity.exe -batchmode -executeMethod Ecs.Feval.Editor.DevAutomation.BuildAndroid`（自动配置内嵌 SDK/NDK/JDK/Gradle）
- 解释器只用反射（无 Emit/Expression.Compile）；包内 link.xml 保自身；游戏自身类型被裁剪时绑定错误会附 link.xml 提示
- Lambda 适配器（`InterpretedFunc<>`）依赖 full generic sharing（2022+ 默认），值类型实参缺 AOT 实例化时给定向报错

## 安全

仅开发环境：非 development build 默认拒绝启动（`ForceEnable` 可覆盖，不建议）；LAN 明文协议，勿暴露公网。
