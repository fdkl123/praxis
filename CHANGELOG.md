# Changelog

本项目遵循语义化版本。日期为开发日。

## [0.1.0] — 2026-07 (未发布)

首个功能完整版本：从零自研的 Unity Embedded C# Runtime，取代内部闭源 Feval，修复其全部 11 项已知语法缺陷。

### 语言核心（Ecs.Feval.Core，纯 C#，零 Unity 依赖）
- 完整 Lexer + 三层 Parser（语句 / 表达式 Pratt / 类型），带泛型-小于、强转-分组两个 Roslyn 式消歧。
- 表达式全集：全运算符（短路 / 三元 / `??` / `?.` / `?[]`）、C 强转、is/as、typeof/nameof/default、new + 对象/集合初始化器、索引读写、插值字符串、元组。
- 语句与控制流：if/else、for、foreach、while、块 `{}`、break/continue、`;` 多语句、块级作用域、迭代上限防死循环。
- 泛型（嵌套显式实参 + 结构化推断）、解释执行 Lambda（`InterpretedFunc<>` 适配器）、扩展方法、LINQ 方法语法、命名实参。
- ConversionEngine（隐式数值/引用/装箱/nullable/enum/用户 op）独立于重载决策；LValue 协议含**结构体写回链**。
- Execution Pipeline（Preprocess→Parse(AstCache)→Bind→Optimize→Execute→Format）+ AliasStage（别名/`$*` 宏）。
- Context 六件套；IReflectionProvider + MemberCache 五缓存 + Composite 链（HybridCLR 接缝）。
- 内置命令 vars/usings/help；补全 provider（成员 + 前缀）；ValueTuple；Task 互操作（不解释 await）。
- 269 项 NUnit 测试，含 `FevalFlawsRegression`（旧版每条缺陷一条回归）。

### 传输（Ecs.Feval.Transport，纯 .NET，与 CLI 源码共享）
- 线协议 v2：4 字节长度分帧 + UTF-8 JSON（修复旧协议无分帧致大结果损坏）。
- TCP 求值服务 + FevalClient；UDP 广播/组播发现 + `--scan CIDR` 兜底。
- Token 认证；remote `complete` op；watch/observe 流式 sample 事件。

### Unity 集成（Ecs.Feval.UnityBridge）
- `FevalService` 门面；主线程 EvalScheduler（帧预算双限，eval/complete/watch 统一编组）。
- dev-only 安全门；`FEVAL_DISABLE` 整体剥离；UnityObjectFormatter；HybridCLR AssemblyLoad 挂钩。

### 产品形态
- **游戏内控制台**：纯代码 uGUI 终端（内置字体，零资源依赖），常驻唤起按钮 + 三指手势 + 反引号；`:clear :log :alias :help`。
- **Editor 窗口** `Window/Feval Console`：本地 + 远程双模式，主机发现，历史持久化。
- **CLI** `feval2`：eval/repl/discover，纯 stdio + `--json`。
- **MCP server** `feval2 mcp`：feval_eval / discover / context_info / workspace_snapshot / observe。

### 真机验证
- vivo（Android 12，IL2CPP ARM64）：四形态全部通过——CLI 远程求值（结构体写回 / LINQ / 控制流）、游戏内控制台键盘输入、MCP、协同调试（远程读手机控制台 + 共享会话）。
- IL2CPP 部署坑全部解决（见 `Docs/integration-guide.md`）。

### 文档
- `Docs/`：语言参考、架构、协议、CLI/MCP、集成指南、MCP 设置。
