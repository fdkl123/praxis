# Praxis — 面向 Unity 的 AI 执行引擎

[English](README.md) · **简体中文** · [한국어](README.ko.md) · [日本語](README.ja.md)

**在运行中的游戏里实时执行 C# —— 来自游戏内控制台、你的终端、Unity 编辑器，或 AI 智能体。**

Praxis 是一个嵌入 Unity 的 C# 运行时：一个自研的、基于反射的解释器（不用 Roslyn、不做代码生成 —— **兼容 IL2CPP 与 HybridCLR**），针对你的实时游戏状态求值 C# 表达式与语句。检查并修改对象、运行 LINQ 与控制流、批量编辑场景，并让 AI 编码智能体在真实运行的构建里执行、观察、修正代码。

## 为什么选 Praxis

- **四种入口，同一运行时** —— 游戏内控制台、TCP + CLI、编辑器窗口，以及一个 **MCP 服务器**，让 AI 智能体（Claude Code 等）直接驱动你的游戏。
- **真正的 C#，不是玩具 DSL** —— 表达式、语句、`if`/`for`/`foreach`/`while`、泛型、Lambda、LINQ、字符串插值、元组。会话变量在多次调用间保持。
- **真机可用** —— 已在 Android/IL2CPP（ARM64）上验证。解释器只用安全反射，无 JIT。
- **为 AI 而生** —— `workspace_snapshot` 一次调用即可把整个场景/层级/状态交给智能体；`observe` 随时间流式采样某个值。协作调试：手机上的队友与笔记本上的 AI 共享同一个实时会话。

## 快速开始

```csharp
// 在你的游戏中（仅开发构建）：
#if !PRAXIS_DISABLE
Praxis.Unity.PraxisService.Start(new Praxis.Unity.PraxisServiceConfig { InstallConsole = true });
Praxis.Ui.PraxisConsole.Install();
#endif
```

打开游戏内控制台：反引号键（桌面端）、屏幕上的 `>_` 按钮，或三指长按（移动端）。输入任意 C#：

```csharp
UnityEngine.Time.frameCount
var weak = FindObjectsOfType<Enemy>().Where(e => e.hp < 10).ToList();
foreach (var e in weak) e.hp = 100;
```

从你的终端：

```bash
praxis discover                                   # 发现局域网内正在运行的游戏
praxis eval 127.0.0.1:9977 -e "UnityEngine.Time.frameCount"
praxis repl 127.0.0.1:9977                         # 交互式
```

面向 AI 智能体（MCP）：

```bash
claude mcp add praxis -- praxis mcp --default-endpoint 127.0.0.1:9977
```

## AI 智能体集成（Claude Code、Cursor、Codex、Trae 等）

Praxis 自带一份**智能体操作手册**，教会编码智能体在“调试运行中的游戏”这类任务上主动使用它并用好它：先连接（以及游戏不可达时该怎么办），用 `workspace_snapshot` 建立全局认知，形成假设，用 `observe` 随时间观察值，用 `eval` 验证/操作，并从 Praxis 的定位错误中自我修正 —— 还涵盖解释器的特性（不支持 `await`、`var x = …` 不返回值、会话持久化、需全限定或 `using` 等），避免浪费轮次。

规范的、与工具无关的手册是 [`Docs/agent-praxis-guide.md`](Docs/agent-praxis-guide.md)。它通过各主流工具原生的规则机制接入 —— 全部指向同一份手册，保证单一事实来源：

| 工具 | 入口文件（由工具自动加载） |
|---|---|
| **Claude Code** | [`.claude/skills/praxis/SKILL.md`](.claude/skills/praxis/SKILL.md)（项目技能） |
| **Cursor** | [`.cursor/rules/praxis.mdc`](.cursor/rules/praxis.mdc)（项目规则） |
| **Codex** / 通用 | [`AGENTS.md`](AGENTS.md)（仓库根目录智能体说明） |
| **Trae** | [`.trae/rules/project_rules.md`](.trae/rules/project_rules.md)（项目规则） |

**如何使用：**

1. 把智能体的 MCP 配置指向 Praxis MCP 服务器，让它拥有 `praxis_*` 工具 —— stdio 命令为 `praxis mcp --default-endpoint 127.0.0.1:9977`（Claude Code 用 `claude mcp add praxis -- praxis mcp --default-endpoint 127.0.0.1:9977`）。工具不支持 MCP？智能体可改用 `praxis` CLI —— 每个 MCP 工具都有等价的 CLI 命令。
2. 用你的工具打开本仓库 —— 上表的入口文件会被自动加载。若要在*另一个* Unity 工程里使用，把对应文件复制过去（如 `.claude/skills/praxis/`、`.cursor/rules/praxis.mdc`、`AGENTS.md` 或 `.trae/rules/`），或把 Claude 技能放到 `~/.claude/skills/` 以全局启用。
3. 然后自然地提问 —— “运行中的游戏里敌人为什么打不死？”、“现在场景里有什么？”、“观察玩家 HP 3 秒” —— 智能体就会驱动 Praxis（discover → snapshot → observe → eval），而不是靠读源码猜。

该手册需要一个**正在运行**的开发构建 / Play Mode，且服务已启动（见快速开始）；若无可达目标，智能体会告诉你缺哪个前提，而不是空转。

## 文档

见 [`Docs/`](Docs/README.md)：语言参考、架构、线协议、CLI 与 MCP 参考、集成指南。

## 目录结构

- `Packages/com.praxis.runtime/` —— UPM 包（产品本体）
  - `Core/` —— 语言核心，纯 C#，零 Unity 依赖
  - `Transport/` —— 线协议 + TCP/UDP（纯 .NET，与 CLI 源码共享）
  - `RuntimeBridge/` —— 唯一感知 Unity 的层
  - `UI/Console/`、`Editor/`、`Tests/`、`Samples~/`
- `Tools/Praxis.Cli/` —— `praxis` dotnet 工具（net9.0），内置 MCP 服务器
- `Assets/` —— 沙盒/演示工程

## 安全

Praxis 是一个开发工具：它开放一个局域网 TCP 服务，在你的进程中执行任意 C#。除非你显式选择开启，否则它**拒绝在开发构建 / 编辑器之外启动**；并提供 `PRAXIS_DISABLE` 宏，可将整个包从发行构建中剥离。没有 TLS —— 请勿暴露到不受信任的网络。详见集成指南。

## 许可证

见 [LICENSE](LICENSE)。
