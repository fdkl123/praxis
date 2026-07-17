# Feval2 MCP — 让 AI agent 在运行中的 Unity 里执行 C#

## 安装

```bash
# 打包并安装 CLI（含 MCP server）
cd Tools/Feval.Cli/src/Feval.Cli
dotnet pack -c Release
dotnet tool install --global Ecs.Feval.Cli --add-source ./nupkg
# 或开发期直接用构建产物: Tools/Feval.Cli/src/Feval.Cli/bin/Debug/net9.0/feval2.exe
```

## 注册到 Claude Code

```bash
claude mcp add feval2 -- feval2 mcp --default-endpoint 127.0.0.1:9977
```

## 工具

| 工具 | 参数 | 用途 |
|---|---|---|
| `feval_eval` | `expressions: string[]`, `endpoint?`, `timeout_ms?` | 在运行中的 Unity 里执行 C#（表达式/语句/控制流/LINQ/lambda，变量跨调用持久） |
| `feval_discover` | `timeout_ms?` | UDP 广播发现局域网内的 Unity Editor/真机 |
| `feval_context_info` | `endpoint?` | 端点信息：app/设备/Unity 版本/平台 |

## 典型 agent 工作流

1. `feval_discover` → 找到设备（如 `172.20.160.102:9977`）
2. `feval_context_info` → 确认 app 与版本
3. `feval_eval`：
   ```csharp
   using System.Linq
   var enemies = UnityEngine.Object.FindObjectsOfType<Enemy>().Where(e => e.hp < 10).ToList(); enemies.Count
   foreach (var e in enemies) { e.hp = 100; }
   ```

## 取代旧 feval-runtime-debug skill

旧 skill 用 1100 行 Python 通过 Win32 API 抓取控制台窗口驱动旧版 feval.exe。feval2 的 MCP 从设计上消灭了它的三个存在理由：

| 旧痛点 | feval2 MCP |
|---|---|
| `--no-console-fallback` 防弹窗 | 纯 stdio，永不创建窗口 |
| 无结构化输出，靠屏幕抓取解析 | 每个结果都是 JSON（ok/result/resultType/elapsedMs/error{kind,message,position}） |
| 无超时，卡死要人工干预 | 每工具硬超时 + 连接失败结构化 isError |

旧 skill 的语法陷阱清单（`==` 无效、无括号、索引赋值静默失败等）在 feval2 中**全部不存在**——按真实 C# 语义自研实现，231 项回归测试保障。

## 安全

仅开发环境使用：非 development build 默认拒绝启动；LAN 明文协议，勿暴露公网。
