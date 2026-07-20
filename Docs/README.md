# Feval2 文档

| 文档 | 内容 |
|---|---|
| [language-reference.md](language-reference.md) | 支持的 C# 语法全览、语义、错误模型、旧 Feval 缺陷对照 |
| [architecture.md](architecture.md) | 分层设计、程序集依赖铁律、Core 执行分层、Pipeline、Context、IL2CPP |
| [protocol.md](protocol.md) | 线协议 v2：分帧、握手、消息、发现、认证、观察机制 |
| [cli-and-mcp.md](cli-and-mcp.md) | `feval2` CLI 命令、MCP server 工具、AI agent 工作流 |
| [integration-guide.md](integration-guide.md) | 接入 Unity 工程的步骤 + IL2CPP/Android 部署坑清单 |
| [mcp-setup.md](mcp-setup.md) | MCP 注册与取代旧 feval-runtime-debug skill |

顶层 [README](../README.md) 是快速上手；[CHANGELOG](../CHANGELOG.md) 是版本记录。

## 一句话定位

Feval2 是嵌入 Unity 运行时的 C# 执行环境，四个入口（游戏内控制台 / CLI+TCP / Editor 窗口 / MCP），自研解释器修复了旧 Feval 全部已知缺陷，IL2CPP/HybridCLR 兼容，面向日常调试、运行时自动化，以及作为 AI agent 的执行后端。
