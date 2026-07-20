# feval2 CLI 与 MCP 参考

`feval2` 是 net9.0 dotnet global tool（包 `Ecs.Feval.Cli`），MCP server 内嵌为 `feval2 mcp` 子命令——单二进制同时提供命令行和 AI agent 接入。纯 stdio、永不弹窗。

## 安装

```bash
cd Tools/Feval.Cli/src/Feval.Cli
dotnet pack -c Release
dotnet tool install --global Ecs.Feval.Cli --add-source ./nupkg
# 开发期也可直接用 bin/Debug/net9.0/feval2.exe
```

## CLI 命令

```
feval2 eval <host:port> -e "expr" [-e ...] [--json] [--timeout ms] [--token X]
feval2 eval <host:port> -f script.fx        # 每行一条；# 注释；BOM 容忍
feval2 eval <host:port> -                    # 从 stdin 读
feval2 repl [<host:port>]                    # 交互式，默认 127.0.0.1:9977
feval2 discover [--json] [--timeout ms] [--scan CIDR]
feval2 mcp [--default-endpoint host:port]
```

- `eval` 无 `--json` 时：每条结果一行到 stdout，错误到 stderr，**exit code = 失败表达式数**（0 = 全成功）。
- `--json` 时：stdout 仅输出一个结构化对象 `{ok, endpoint, server, results:[{expr, ok, hasReturn, result, resultType, elapsedMs, error}]}`。
- 启动即设 `Console.OutputEncoding = UTF8`（Windows 下中文正常）。

### 示例

```bash
feval2 discover                                    # 找局域网内的 Unity
feval2 eval 127.0.0.1:9977 -e "UnityEngine.Time.frameCount"
feval2 eval 192.168.1.5:9977 -e "using System.Linq" \
  -e "UnityEngine.Object.FindObjectsOfType<Enemy>().Count(e => e.hp < 10)" --json
```

## MCP server

```bash
claude mcp add feval2 -- feval2 mcp --default-endpoint 127.0.0.1:9977
```

手写 JSON-RPC over stdio（无第三方 SDK 依赖），支持 `initialize` / `tools/list` / `tools/call` / `ping`。连接按端点缓存 + keep-alive + 透明重连；每工具硬超时 + 结构化 `isError`。

### 工具

| 工具 | 参数 | 返回 |
|---|---|---|
| `feval_eval` | `expressions: string[]`, `endpoint?`, `timeout_ms?` | 每条 `{expr, ok, hasReturn, result, resultType, elapsedMs, error}` |
| `feval_discover` | `timeout_ms?` | 设备列表 `{endpoint, device, app, platform}` |
| `feval_context_info` | `endpoint?` | app/设备/Unity 版本/平台/协议版本 |
| `feval_workspace_snapshot` | `endpoint?`, `max_objects?` | 一次拿全：帧/时间/场景/根对象层级/变量/内存 |
| `feval_observe` | `expression`, `interval_ms?`, `duration_ms?`, `endpoint?` | 时间序列采样 `samples[]{seq, ok, result, elapsedMs}` |

### AI agent 典型工作流

1. `feval_discover` → 找到设备
2. `feval_workspace_snapshot` → 一眼掌握场景/层级/变量（无需逐条摸索）
3. `feval_eval` → 执行/修改：
   ```csharp
   using System.Linq
   var enemies = UnityEngine.Object.FindObjectsOfType<Enemy>().Where(e => e.hp < 10).ToList();
   foreach (var e in enemies) { e.hp = 100; }
   ```
4. `feval_observe "player.hp" interval_ms=200 duration_ms=3000` → 观察一段时间内的变化

## 取代旧 feval-runtime-debug skill

旧 skill 用约 1100 行 Python 通过 Win32 `AttachConsole`/`ReadConsoleOutputCharacterW` 抓取控制台窗口来驱动旧 feval.exe。feval2 MCP 从设计上消灭其三大存在理由：

| 旧痛点 | feval2 |
|---|---|
| `--no-console-fallback` 防弹窗 | 纯 stdio，永不创建窗口 |
| 无结构化输出，靠屏幕抓取解析 | 每个结果都是 JSON（含错误码/位置） |
| 无超时，卡死需人工干预 | 每工具硬超时 + 结构化 isError |

旧 skill 记录的语法陷阱（`==` 无效、无括号、索引赋值静默失败等）在 feval2 中全部不存在。
