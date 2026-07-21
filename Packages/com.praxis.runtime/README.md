# com.praxis.runtime — Praxis2

嵌入 Unity 运行时的 C# 执行环境。自研表达式/语句解释器（无 Roslyn/codegen，IL2CPP/HybridCLR 兼容），四个入口：游戏内控制台、TCP 远程 + CLI、Editor 窗口、MCP server（AI agent）。

## 快速集成

```csharp
#if !PRAXIS_DISABLE
Praxis.Unity.PraxisService.Start(new Praxis.Unity.PraxisServiceConfig { InstallConsole = true });
Praxis.Ui.PraxisConsole.Install();   // 想要控制台需显式引用（IL2CPP 下零引用程序集不加载）
#endif
```

打开控制台：桌面反引号键 / 移动端右上角 `>_` 按钮 / 三指按住 0.5s。

## 结构

- `Core/` — 语言核心，纯 C#，零 Unity 依赖
- `Transport/` — 线协议 + TCP/UDP，纯 .NET，与 CLI 源码共享
- `RuntimeBridge/` — 唯一 Unity 感知层
- `UI/Console/`、`Editor/`、`Tests/`、`Samples~/`

## 文档

完整文档见工程根目录 `Docs/`：语言参考、架构、协议、CLI/MCP、集成指南。

## 安全

仅限开发环境：非 development build 默认拒绝启动；LAN 明文协议，勿暴露公网。发布版加 `PRAXIS_DISABLE` 宏整体剥离。
