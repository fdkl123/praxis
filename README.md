# Feval2 — Unity Embedded C# Runtime

嵌入 Unity 运行时的 C# 执行环境，用于日常开发调试。自研表达式/语句解释器（无 Roslyn、无 codegen，IL2CPP/HybridCLR 兼容），四个产品形态：

1. **游戏内悬浮控制台** — 真机可用的终端界面
2. **TCP 远程服务 + CLI（feval2）** — 局域网发现 + 远程求值
3. **Unity Editor 窗口** — `Window/Feval Console`，本地/远程双模式
4. **MCP server** — `feval2 mcp`，供 Claude Code 等 AI agent 在运行中的游戏里执行、验证、观察代码

## 结构

- `Packages/com.ecs.feval/` — 嵌入式 UPM 包（唯一交付物）
  - `Core/` — 语言核心（纯 C#，零 Unity 依赖）：Lexer → Parser → Binder → Invocation → 反射
  - `Transport/` — 线协议 + TCP/UDP（纯 .NET，与 CLI 源码共享）
  - `RuntimeBridge/` — 唯一知道 Unity 的运行时层（服务宿主/主线程调度/Unity 格式化器）
  - `UI/Console/` — 游戏内控制台（uGUI+TMP，纯代码构建）
  - `Editor/` — Editor 窗口
- `Tools/Feval.Cli/` — `feval2` dotnet tool（net9.0），含 MCP server
- `Assets/` — 开发/演示沙盒

## 快速开始（开发）

```bash
# CLI
dotnet build Tools/Feval.Cli/src/Feval.Cli

# Unity: 用 2022.3.62f2 打开本目录，Play 后：
feval2 eval 127.0.0.1:9977 -e "UnityEngine.Time.frameCount"
```

## 集成到游戏

```csharp
#if !FEVAL_DISABLE
Ecs.Feval.Unity.FevalService.Start();
#endif
```

发布版在 Player Settings 加 `FEVAL_DISABLE` 宏可整体剥离。

## 安全

仅限开发环境：非 development build 需显式 `ForceEnable`；可选 Token 认证；无 TLS，勿暴露公网。
