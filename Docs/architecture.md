# Feval2 架构

Feval2 = 嵌入 Unity 运行时的 C# 执行环境。分层设计的核心原则：**Core 零 Unity 认知**，只有 RuntimeBridge 知道 Unity，从而 Core 可复用到 Godot / 服务端 / 任意 .NET 宿主。

```
                       Feval2 (Unity Embedded C# Runtime)
              ┌───────────┴───────────┐
        Language Core          Execution Pipeline
   Lexer/Parsers/Binder/      Preprocess→Parse→Bind→
   Invocation/Interpreter     Optimize→Execute→Format
              └───────────┬───────────┘   (+ Cache / Alias / 插件位)
                  Runtime Abstraction
          IReflectionProvider / IRuntimeHost
            CLR默认 │ UnityBridge │ HybridCLR
                          │
                   Transport Layer
              Tcp / Discovery / Protocol（纯 .NET）
                          │
                 Tooling Ecosystem
     Console UI / Editor 窗口 / CLI / MCP / Completion / Formatter
```

## 程序集与依赖铁律

| asmdef | 依赖 | 说明 |
|---|---|---|
| `Ecs.Feval.Core` | 无（noEngineReferences，netstandard2.1） | 语言核心，纯 C#，零 Unity |
| `Ecs.Feval.Transport` | Core（noEngineReferences） | 线协议 + TCP/UDP，与 CLI 源码共享 |
| `Ecs.Feval.UnityBridge` | Core + Transport | **唯一** 引用 UnityEngine 的运行时层 |
| `Ecs.Feval.Console` | Core + UnityBridge + uGUI | 游戏内控制台 |
| `Ecs.Feval.Editor` | 全部（Editor 平台） | Editor 窗口 |

`Transport/Protocol` 与 `Transport/Tcp`（含 FevalClient）**零 UnityEngine 引用**，同一份源码经 `<Compile Include>` 同时编进 Unity asmdef 和 `Tools/Feval.Cli` 的 csproj——协议单份、无漂移。

## Core 执行分层

```
StatementInterpreter / ExpressionEvaluator
        → Binder (→ ConversionEngine → 重载评分 → 选择)
        → IInvoker（Method/Field/Property/Indexer/Constructor 五类 + LValue）
        → IReflectionProvider（+ MemberCache 五缓存）
        → CLR
```

- **ExpressionEvaluator / StatementInterpreter**：tree-walking visitor，只经 Binder/Invoker，从不直接反射。
- **ConversionEngine**：所有转换（隐式数值/引用/装箱/nullable/enum/用户 op_Implicit）独立于重载决策（对齐 Roslyn 分层）。
- **IReflectionProvider**：绑定层唯一的反射入口，可用 `CompositeReflectionProvider` 叠加 HybridCLR 热更程序集解析、反混淆映射；`MemberCache` 按 `TypeContext.Version` 失效。

## Execution Pipeline

```
Input → Preprocess(Alias/Macro/…) → Parse(AstCache) → Bind → Optimize → Execute → Format
```

`IPipelineStage` 中间件模式，宿主可插 Telemetry/Tracing/AI 重写等，全程不改 Evaluator。`AstCache` 按源文本哈希缓存 AST（`transform.position` 每天几千次不重复解析）。当前已实现的插件：`AliasStage`（别名/宏展开）。

## Context 六件套

| 组件 | 职责 | 生命周期 |
|---|---|---|
| TypeContext | 程序集 + 类型注册表 + 版本号（AssemblyLoad/HybridCLR 增量刷新） | 进程级共享 |
| RuntimeContext | ReflectionProvider / Formatter 链 | 宿主级 |
| VariableScope | 变量 + `ans`（父子链） | 会话级 |
| ImportScope | usings | 会话级 |
| SessionContext | 变量+导入+历史+别名（+ 未来 workspace/watch） | 每连接/每控制台 |
| EvaluationContext | 单次求值瞬态（超时/取消/迭代计数） | 每次求值 |

默认全局单会话（agent 依赖 `var x` 跨调用持久）；`CreateChild` 生成 per-connection 子会话（协议 `options.scope` 预留）。

## RuntimeBridge（唯一 Unity 层）

- `FevalService.Start(config)` → DontDestroyOnLoad GameObject + `FevalServiceBehaviour`。
- socket 收发在后台线程；`EvalScheduler` 主线程队列，`Update()` 每帧按 `MaxEvalsPerFrame` + `FrameBudgetMs` 双限消费；eval / complete / watch 都经此主线程编组。
- `UnityObjectFormatter` 友好渲染 Vector3/GameObject/Transform/Color 等；`AppDomain.AssemblyLoad` 挂钩使 HybridCLR 热更程序集持续可见。

## IL2CPP / HybridCLR

- 解释器只用安全反射（无 Emit / Expression.Compile / JIT）。
- 包内 `link.xml` 保 Core/Transport/UnityBridge/Console 程序集全部保留。
- **集成要点**（真机验证所得，见 `integration-guide.md`）：零引用的程序集不进构建也不加载；调试目标类型需游戏侧 link.xml 或 `[Preserve]`。
