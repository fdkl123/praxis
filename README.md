<a id="top"></a>

# Praxis — AI Execution Engine for Unity

🌐 **Language / 语言 / 言語 / 언어 / Ngôn ngữ / ภาษา:**
[English](#english) · [中文](#chinese) · [日本語](#japanese) · [한국어](#korean) · [Tiếng Việt](#vietnamese) · [ไทย](#thai)

> Click a language below to expand it. English is open by default.

---

<a id="english"></a>
<details open>
<summary><b>🌐 English</b></summary>

**Run C# live inside your running game — from the in-game console, your terminal, the Unity Editor, or an AI agent.**

Praxis is an embedded C# runtime for Unity: a self-built, reflection-based interpreter (no Roslyn, no codegen — **IL2CPP & HybridCLR compatible**) that evaluates C# expressions and statements against your live game state. Inspect and mutate objects, run LINQ and control flow, batch-edit the scene, and let AI coding agents execute, observe, and fix code in the actual running build.

### Why Praxis

- **Four ways in, one runtime** — in-game console, TCP + CLI, Editor window, and an **MCP server** so AI agents (Claude Code, etc.) drive your game directly.
- **Real C#, not a toy DSL** — expressions, statements, `if`/`for`/`foreach`/`while`, generics, lambdas, LINQ, string interpolation, tuples. Session variables persist across calls.
- **Works on device** — verified on Android/IL2CPP (ARM64). The interpreter uses only safe reflection; no JIT.
- **Built for AI** — `workspace_snapshot` gives an agent the whole scene/hierarchy/state in one call; `observe` streams a value over time. Collaborative debugging: a teammate on the phone and an AI on a laptop share the same live session.

### Quick start

```csharp
// In your game (development builds only):
#if !PRAXIS_DISABLE
Praxis.Unity.PraxisService.Start(new Praxis.Unity.PraxisServiceConfig { InstallConsole = true });
Praxis.Ui.PraxisConsole.Install();
#endif
```

Open the in-game console: backquote key (desktop), the on-screen `>_` button, or a three-finger hold (mobile). Type any C#:

```csharp
UnityEngine.Time.frameCount
var weak = FindObjectsOfType<Enemy>().Where(e => e.hp < 10).ToList();
foreach (var e in weak) e.hp = 100;
```

From your terminal:

```bash
praxis discover                                   # find running games on the LAN
praxis eval 127.0.0.1:9977 -e "UnityEngine.Time.frameCount"
praxis repl 127.0.0.1:9977                         # interactive
```

For AI agents (MCP):

```bash
claude mcp add praxis -- praxis mcp --default-endpoint 127.0.0.1:9977
```

### AI agent integration (Claude Code, Cursor, Codex, Trae, …)

Praxis ships an **agent playbook** that teaches a coding agent to reach for it on "debug the running game" tasks and to use it well: connect first, orient with a `workspace_snapshot`, form a hypothesis, `observe` values over time, `eval` to verify/act, and self-correct from Praxis's positioned errors — plus the interpreter's quirks (no `await`, `var x = …` returns nothing, session persistence, fully-qualify or `using`, …) so it doesn't waste turns.

The canonical, tool-agnostic guide is [`Docs/agent-praxis-guide.md`](Docs/agent-praxis-guide.md). It's wired into each major agent tool through that tool's native rules mechanism — all pointing at the same guide:

| Tool | Entry point (auto-loaded by the tool) |
|---|---|
| **Claude Code** | [`.claude/skills/praxis/SKILL.md`](.claude/skills/praxis/SKILL.md) (project skill) |
| **Cursor** | [`.cursor/rules/praxis.mdc`](.cursor/rules/praxis.mdc) (project rule) |
| **Codex** / generic | [`AGENTS.md`](AGENTS.md) (repo-root agent instructions) |
| **Trae** | [`.trae/rules/project_rules.md`](.trae/rules/project_rules.md) (project rules) |

Point your tool's MCP config at `praxis mcp --default-endpoint 127.0.0.1:9977` (stdio); no MCP support? The agent can use the `praxis` CLI instead — every MCP tool has a CLI equivalent. The playbook needs a **running** dev build / Play Mode with the service started.

### Documentation

See [`Docs/`](Docs/README.md): language reference, architecture, wire protocol, CLI & MCP reference, and the integration guide.

### Security

Praxis is a development tool: it opens a LAN TCP service that executes arbitrary C# in your process. It **refuses to start outside development builds / the Editor** unless you explicitly opt in, and ships a `PRAXIS_DISABLE` define that strips the entire package from release builds. There is no TLS — do not expose it to untrusted networks. See the integration guide.

### License

See [LICENSE](LICENSE).

<p align="right"><a href="#top">↑ back to top</a></p>
</details>

---

<a id="chinese"></a>
<details>
<summary><b>🌐 中文</b></summary>

**在运行中的游戏里实时执行 C# —— 来自游戏内控制台、你的终端、Unity 编辑器，或 AI 智能体。**

Praxis 是一个嵌入 Unity 的 C# 运行时：一个自研的、基于反射的解释器（不用 Roslyn、不做代码生成 —— **兼容 IL2CPP 与 HybridCLR**），针对你的实时游戏状态求值 C# 表达式与语句。检查并修改对象、运行 LINQ 与控制流、批量编辑场景，并让 AI 编码智能体在真实运行的构建里执行、观察、修正代码。

### 为什么选 Praxis

- **四种入口，同一运行时** —— 游戏内控制台、TCP + CLI、编辑器窗口，以及一个 **MCP 服务器**，让 AI 智能体（Claude Code 等）直接驱动你的游戏。
- **真正的 C#，不是玩具 DSL** —— 表达式、语句、`if`/`for`/`foreach`/`while`、泛型、Lambda、LINQ、字符串插值、元组。会话变量在多次调用间保持。
- **真机可用** —— 已在 Android/IL2CPP（ARM64）上验证。解释器只用安全反射，无 JIT。
- **为 AI 而生** —— `workspace_snapshot` 一次调用即可把整个场景/层级/状态交给智能体；`observe` 随时间流式采样某个值。协作调试：手机上的队友与笔记本上的 AI 共享同一个实时会话。

### 快速开始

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

### AI 智能体集成（Claude Code、Cursor、Codex、Trae 等）

Praxis 自带一份**智能体操作手册**，教会编码智能体在“调试运行中的游戏”这类任务上主动使用它：先连接，用 `workspace_snapshot` 建立全局认知，形成假设，用 `observe` 随时间观察值，用 `eval` 验证/操作，并从 Praxis 的定位错误中自我修正 —— 还涵盖解释器的特性（不支持 `await`、`var x = …` 不返回值、会话持久化、需全限定或 `using` 等），避免浪费轮次。

规范的、与工具无关的手册是 [`Docs/agent-praxis-guide.md`](Docs/agent-praxis-guide.md)，通过各主流工具原生的规则机制接入 —— 全部指向同一份手册：

| 工具 | 入口文件（由工具自动加载） |
|---|---|
| **Claude Code** | [`.claude/skills/praxis/SKILL.md`](.claude/skills/praxis/SKILL.md)（项目技能） |
| **Cursor** | [`.cursor/rules/praxis.mdc`](.cursor/rules/praxis.mdc)（项目规则） |
| **Codex** / 通用 | [`AGENTS.md`](AGENTS.md)（仓库根目录说明） |
| **Trae** | [`.trae/rules/project_rules.md`](.trae/rules/project_rules.md)（项目规则） |

把工具的 MCP 配置指向 `praxis mcp --default-endpoint 127.0.0.1:9977`（stdio）；不支持 MCP？智能体可改用 `praxis` CLI —— 每个 MCP 工具都有等价的 CLI 命令。该手册需要一个**正在运行**、已启动服务的开发构建 / Play Mode。

### 文档

见 [`Docs/`](Docs/README.md)：语言参考、架构、线协议、CLI 与 MCP 参考、集成指南。

### 安全

Praxis 是一个开发工具：它开放一个局域网 TCP 服务，在你的进程中执行任意 C#。除非你显式开启，否则它**拒绝在开发构建 / 编辑器之外启动**；并提供 `PRAXIS_DISABLE` 宏，可将整个包从发行构建中剥离。没有 TLS —— 请勿暴露到不受信任的网络。详见集成指南。

### 许可证

见 [LICENSE](LICENSE)。

<p align="right"><a href="#top">↑ 回到顶部</a></p>
</details>

---

<a id="japanese"></a>
<details>
<summary><b>🌐 日本語</b></summary>

**実行中のゲーム内で C# をライブ実行 — ゲーム内コンソール、ターミナル、Unity エディター、または AI エージェントから。**

Praxis は Unity に組み込む C# ランタイムです。自作のリフレクションベースのインタープリター（Roslyn なし、コード生成なし — **IL2CPP と HybridCLR に対応**）で、ライブのゲーム状態に対して C# の式と文を評価します。オブジェクトの検査・変更、LINQ と制御フローの実行、シーンの一括編集ができ、AI コーディングエージェントが実際に動作中のビルドでコードを実行・観察・修正できます。

### Praxis を選ぶ理由

- **4 つの入口、1 つのランタイム** — ゲーム内コンソール、TCP + CLI、エディターウィンドウ、そして **MCP サーバー**により AI エージェント（Claude Code など）がゲームを直接操作します。
- **おもちゃの DSL ではなく本物の C#** — 式、文、`if`/`for`/`foreach`/`while`、ジェネリック、ラムダ、LINQ、文字列補間、タプル。セッション変数は呼び出し間で保持されます。
- **実機で動作** — Android/IL2CPP（ARM64）で検証済み。インタープリターは安全なリフレクションのみを使用し、JIT はありません。
- **AI のために設計** — `workspace_snapshot` は 1 回の呼び出しでシーン/階層/状態全体を渡し、`observe` は値を時間経過とともにストリーミングします。協調デバッグ：スマホ上の仲間とノート PC 上の AI が同じライブセッションを共有します。

### クイックスタート

```csharp
// ゲーム内で（開発ビルドのみ）:
#if !PRAXIS_DISABLE
Praxis.Unity.PraxisService.Start(new Praxis.Unity.PraxisServiceConfig { InstallConsole = true });
Praxis.Ui.PraxisConsole.Install();
#endif
```

ゲーム内コンソールを開く：バッククォートキー（デスクトップ）、画面上の `>_` ボタン、または 3 本指の長押し（モバイル）。任意の C# を入力：

```csharp
UnityEngine.Time.frameCount
var weak = FindObjectsOfType<Enemy>().Where(e => e.hp < 10).ToList();
foreach (var e in weak) e.hp = 100;
```

ターミナルから：

```bash
praxis discover                                   # LAN 上の実行中ゲームを検出
praxis eval 127.0.0.1:9977 -e "UnityEngine.Time.frameCount"
praxis repl 127.0.0.1:9977                         # 対話モード
```

AI エージェント向け（MCP）：

```bash
claude mcp add praxis -- praxis mcp --default-endpoint 127.0.0.1:9977
```

### AI エージェント連携（Claude Code、Cursor、Codex、Trae など）

Praxis は**エージェント用プレイブック**を同梱し、コーディングエージェントが「実行中のゲームをデバッグする」タスクで Praxis を選び、うまく使えるよう導きます：まず接続し、`workspace_snapshot` で全体を把握し、仮説を立て、`observe` で値を時間経過とともに観察し、`eval` で検証・操作し、位置情報付きエラーから自己修正します — さらにインタープリターの癖（`await` 非対応、`var x = …` は値を返さない、セッション永続化、完全修飾または `using` が必要 など）まで扱います。

正規かつツール非依存のガイドは [`Docs/agent-praxis-guide.md`](Docs/agent-praxis-guide.md) で、各主要エージェントツールのネイティブなルール機構を通じて接続され、いずれも同じガイドを指します：

| ツール | エントリポイント（自動読み込み） |
|---|---|
| **Claude Code** | [`.claude/skills/praxis/SKILL.md`](.claude/skills/praxis/SKILL.md)（プロジェクトスキル） |
| **Cursor** | [`.cursor/rules/praxis.mdc`](.cursor/rules/praxis.mdc)（プロジェクトルール） |
| **Codex** / 汎用 | [`AGENTS.md`](AGENTS.md)（リポジトリルートの指示） |
| **Trae** | [`.trae/rules/project_rules.md`](.trae/rules/project_rules.md)（プロジェクトルール） |

ツールの MCP 設定を `praxis mcp --default-endpoint 127.0.0.1:9977`（stdio）に向けます。MCP 非対応の場合はエージェントが `praxis` CLI を使えます（すべての MCP ツールに同等の CLI があります）。このプレイブックには、サービスが開始された**実行中の**開発ビルド / Play Mode が必要です。

### ドキュメント

[`Docs/`](Docs/README.md) を参照：言語リファレンス、アーキテクチャ、ワイヤープロトコル、CLI & MCP リファレンス、統合ガイド。

### セキュリティ

Praxis は開発ツールです：プロセス内で任意の C# を実行する LAN TCP サービスを開きます。明示的にオプトインしない限り**開発ビルド / エディター以外では起動を拒否**し、リリースビルドからパッケージ全体を除去する `PRAXIS_DISABLE` 定義を同梱しています。TLS はありません — 信頼できないネットワークに公開しないでください。統合ガイドを参照してください。

### ライセンス

[LICENSE](LICENSE) を参照。

<p align="right"><a href="#top">↑ トップに戻る</a></p>
</details>

---

<a id="korean"></a>
<details>
<summary><b>🌐 한국어</b></summary>

**실행 중인 게임 안에서 C#를 실시간으로 실행하세요 — 게임 내 콘솔, 터미널, Unity 에디터, 또는 AI 에이전트에서.**

Praxis는 Unity에 내장되는 C# 런타임입니다: 직접 구현한 리플렉션 기반 인터프리터로(Roslyn 없음, 코드 생성 없음 — **IL2CPP 및 HybridCLR 호환**), 살아있는 게임 상태에 대해 C# 표현식과 문장을 평가합니다. 객체를 검사·변경하고, LINQ와 제어 흐름을 실행하고, 씬을 일괄 편집하고, AI 코딩 에이전트가 실제로 실행 중인 빌드에서 코드를 실행·관찰·수정하도록 하세요.

### 왜 Praxis인가

- **네 가지 진입점, 하나의 런타임** — 게임 내 콘솔, TCP + CLI, 에디터 창, 그리고 **MCP 서버**로 AI 에이전트(Claude Code 등)가 게임을 직접 구동합니다.
- **장난감 DSL이 아닌 진짜 C#** — 표현식, 문장, `if`/`for`/`foreach`/`while`, 제네릭, 람다, LINQ, 문자열 보간, 튜플. 세션 변수는 호출 간에 유지됩니다.
- **실기기에서 동작** — Android/IL2CPP(ARM64)에서 검증됨. 인터프리터는 안전한 리플렉션만 사용하며 JIT가 없습니다.
- **AI를 위해 설계** — `workspace_snapshot`은 한 번의 호출로 전체 씬/계층/상태를 제공하고, `observe`는 값을 시간에 따라 스트리밍합니다. 협업 디버깅: 휴대폰의 동료와 노트북의 AI가 동일한 실시간 세션을 공유합니다.

### 빠른 시작

```csharp
// 게임 안에서 (개발 빌드에서만):
#if !PRAXIS_DISABLE
Praxis.Unity.PraxisService.Start(new Praxis.Unity.PraxisServiceConfig { InstallConsole = true });
Praxis.Ui.PraxisConsole.Install();
#endif
```

게임 내 콘솔 열기: 백쿼트 키(데스크톱), 화면의 `>_` 버튼, 또는 세 손가락 길게 누르기(모바일). 아무 C#나 입력하세요:

```csharp
UnityEngine.Time.frameCount
var weak = FindObjectsOfType<Enemy>().Where(e => e.hp < 10).ToList();
foreach (var e in weak) e.hp = 100;
```

터미널에서:

```bash
praxis discover                                   # LAN에서 실행 중인 게임 검색
praxis eval 127.0.0.1:9977 -e "UnityEngine.Time.frameCount"
praxis repl 127.0.0.1:9977                         # 대화형
```

AI 에이전트용 (MCP):

```bash
claude mcp add praxis -- praxis mcp --default-endpoint 127.0.0.1:9977
```

### AI 에이전트 통합 (Claude Code, Cursor, Codex, Trae 등)

Praxis는 **에이전트 플레이북**을 제공하여, 코딩 에이전트가 "실행 중인 게임 디버깅" 작업에서 Praxis를 선택하고 잘 사용하도록 가르칩니다: 먼저 연결하고, `workspace_snapshot`으로 전체를 파악하고, 가설을 세우고, `observe`로 값을 시간에 따라 관찰하고, `eval`로 검증·실행하고, 위치 정보가 포함된 오류로부터 스스로 교정합니다 — 또한 인터프리터의 특성(`await` 미지원, `var x = …`는 값을 반환하지 않음, 세션 유지, 전체 한정 또는 `using` 필요 등)까지 다룹니다.

규범적이고 도구 중립적인 가이드는 [`Docs/agent-praxis-guide.md`](Docs/agent-praxis-guide.md)이며, 각 주요 에이전트 도구의 기본 규칙 메커니즘을 통해 연결되어 모두 같은 가이드를 가리킵니다:

| 도구 | 진입점 (자동 로드) |
|---|---|
| **Claude Code** | [`.claude/skills/praxis/SKILL.md`](.claude/skills/praxis/SKILL.md) (프로젝트 스킬) |
| **Cursor** | [`.cursor/rules/praxis.mdc`](.cursor/rules/praxis.mdc) (프로젝트 규칙) |
| **Codex** / 일반 | [`AGENTS.md`](AGENTS.md) (저장소 루트 지침) |
| **Trae** | [`.trae/rules/project_rules.md`](.trae/rules/project_rules.md) (프로젝트 규칙) |

도구의 MCP 설정을 `praxis mcp --default-endpoint 127.0.0.1:9977`(stdio)로 지정하세요. MCP 미지원이면 에이전트가 `praxis` CLI를 사용할 수 있습니다(모든 MCP 도구에 동등한 CLI가 있음). 이 플레이북에는 서비스가 시작된 **실행 중인** 개발 빌드 / Play Mode가 필요합니다.

### 문서

[`Docs/`](Docs/README.md) 참고: 언어 레퍼런스, 아키텍처, 와이어 프로토콜, CLI & MCP 레퍼런스, 통합 가이드.

### 보안

Praxis는 개발 도구입니다: 프로세스 안에서 임의의 C#를 실행하는 LAN TCP 서비스를 엽니다. 명시적으로 옵트인하지 않는 한 **개발 빌드 / 에디터 외부에서는 시작을 거부**하며, 릴리스 빌드에서 패키지 전체를 제거하는 `PRAXIS_DISABLE` 정의를 제공합니다. TLS는 없습니다 — 신뢰할 수 없는 네트워크에 노출하지 마세요. 통합 가이드를 참고하세요.

### 라이선스

[LICENSE](LICENSE) 참고.

<p align="right"><a href="#top">↑ 맨 위로</a></p>
</details>

---

<a id="vietnamese"></a>
<details>
<summary><b>🌐 Tiếng Việt</b></summary>

**Chạy C# trực tiếp bên trong game đang chạy — từ console trong game, terminal của bạn, Unity Editor, hoặc một AI agent.**

Praxis là một runtime C# nhúng cho Unity: một trình thông dịch tự xây dựng dựa trên reflection (không Roslyn, không sinh mã — **tương thích IL2CPP & HybridCLR**), đánh giá các biểu thức và câu lệnh C# trên trạng thái game đang chạy. Kiểm tra và thay đổi đối tượng, chạy LINQ và luồng điều khiển, chỉnh sửa hàng loạt trong scene, và để các AI coding agent thực thi, quan sát và sửa mã ngay trong bản build đang chạy thực tế.

### Vì sao chọn Praxis

- **Bốn lối vào, một runtime** — console trong game, TCP + CLI, cửa sổ Editor, và một **MCP server** để các AI agent (Claude Code, v.v.) điều khiển trực tiếp game của bạn.
- **C# thật, không phải DSL đồ chơi** — biểu thức, câu lệnh, `if`/`for`/`foreach`/`while`, generic, lambda, LINQ, nội suy chuỗi, tuple. Biến của phiên (session) được giữ qua các lần gọi.
- **Chạy trên thiết bị** — đã kiểm chứng trên Android/IL2CPP (ARM64). Trình thông dịch chỉ dùng reflection an toàn; không JIT.
- **Xây cho AI** — `workspace_snapshot` đưa toàn bộ scene/phân cấp/trạng thái cho agent trong một lệnh gọi; `observe` truyền một giá trị theo thời gian. Gỡ lỗi cộng tác: một đồng đội trên điện thoại và một AI trên laptop dùng chung một phiên trực tiếp.

### Bắt đầu nhanh

```csharp
// Trong game của bạn (chỉ development build):
#if !PRAXIS_DISABLE
Praxis.Unity.PraxisService.Start(new Praxis.Unity.PraxisServiceConfig { InstallConsole = true });
Praxis.Ui.PraxisConsole.Install();
#endif
```

Mở console trong game: phím backquote (máy tính), nút `>_` trên màn hình, hoặc giữ ba ngón tay (di động). Gõ bất kỳ C# nào:

```csharp
UnityEngine.Time.frameCount
var weak = FindObjectsOfType<Enemy>().Where(e => e.hp < 10).ToList();
foreach (var e in weak) e.hp = 100;
```

Từ terminal của bạn:

```bash
praxis discover                                   # tìm các game đang chạy trong LAN
praxis eval 127.0.0.1:9977 -e "UnityEngine.Time.frameCount"
praxis repl 127.0.0.1:9977                         # tương tác
```

Cho AI agent (MCP):

```bash
claude mcp add praxis -- praxis mcp --default-endpoint 127.0.0.1:9977
```

### Tích hợp AI agent (Claude Code, Cursor, Codex, Trae, …)

Praxis đi kèm một **playbook cho agent** hướng dẫn agent lập trình chọn dùng Praxis cho các tác vụ "gỡ lỗi game đang chạy" và dùng đúng cách: kết nối trước, định hướng bằng `workspace_snapshot`, đặt giả thuyết, `observe` giá trị theo thời gian, `eval` để xác minh/hành động, và tự sửa từ các lỗi có kèm vị trí của Praxis — cùng những đặc điểm của trình thông dịch (không `await`, `var x = …` không trả về gì, phiên được giữ, cần đủ tên hoặc `using`, …).

Hướng dẫn chuẩn, không phụ thuộc công cụ là [`Docs/agent-praxis-guide.md`](Docs/agent-praxis-guide.md), được nối vào từng công cụ agent lớn qua cơ chế rule bản địa của công cụ đó — tất cả trỏ về cùng một hướng dẫn:

| Công cụ | Điểm vào (tự động nạp) |
|---|---|
| **Claude Code** | [`.claude/skills/praxis/SKILL.md`](.claude/skills/praxis/SKILL.md) (project skill) |
| **Cursor** | [`.cursor/rules/praxis.mdc`](.cursor/rules/praxis.mdc) (project rule) |
| **Codex** / chung | [`AGENTS.md`](AGENTS.md) (chỉ dẫn ở gốc repo) |
| **Trae** | [`.trae/rules/project_rules.md`](.trae/rules/project_rules.md) (project rules) |

Trỏ cấu hình MCP của công cụ tới `praxis mcp --default-endpoint 127.0.0.1:9977` (stdio); không hỗ trợ MCP? Agent có thể dùng CLI `praxis` — mọi công cụ MCP đều có lệnh CLI tương đương. Playbook cần một development build / Play Mode **đang chạy** với dịch vụ đã khởi động.

### Tài liệu

Xem [`Docs/`](Docs/README.md): tham chiếu ngôn ngữ, kiến trúc, giao thức truyền, tham chiếu CLI & MCP, và hướng dẫn tích hợp.

### Bảo mật

Praxis là công cụ phát triển: nó mở một dịch vụ TCP trong LAN thực thi C# tùy ý trong tiến trình của bạn. Nó **từ chối khởi động ngoài development build / Editor** trừ khi bạn chủ động bật, và đi kèm định nghĩa `PRAXIS_DISABLE` để loại bỏ toàn bộ gói khỏi bản release. Không có TLS — đừng phơi ra mạng không tin cậy. Xem hướng dẫn tích hợp.

### Giấy phép

Xem [LICENSE](LICENSE).

<p align="right"><a href="#top">↑ về đầu trang</a></p>
</details>

---

<a id="thai"></a>
<details>
<summary><b>🌐 ไทย</b></summary>

**รัน C# แบบสดภายในเกมที่กำลังทำงาน — จากคอนโซลในเกม, เทอร์มินัลของคุณ, Unity Editor, หรือ AI agent**

Praxis คือ C# runtime แบบฝังตัวสำหรับ Unity: อินเทอร์พรีเตอร์ที่สร้างเองโดยอิงรีเฟลกชัน (ไม่ใช้ Roslyn ไม่มีการสร้างโค้ด — **รองรับ IL2CPP และ HybridCLR**) ประเมินนิพจน์และคำสั่ง C# กับสถานะเกมที่กำลังทำงานจริง ตรวจสอบและแก้ไขอ็อบเจกต์ รัน LINQ และโฟลว์ควบคุม แก้ไขซีนเป็นชุด และให้ AI coding agent รัน สังเกต และแก้โค้ดในบิลด์ที่กำลังทำงานจริง

### ทำไมต้อง Praxis

- **สี่ทางเข้า หนึ่งรันไทม์** — คอนโซลในเกม, TCP + CLI, หน้าต่าง Editor, และ **เซิร์ฟเวอร์ MCP** เพื่อให้ AI agent (Claude Code ฯลฯ) ขับเคลื่อนเกมของคุณโดยตรง
- **C# จริง ไม่ใช่ DSL ของเล่น** — นิพจน์, คำสั่ง, `if`/`for`/`foreach`/`while`, เจเนอริก, แลมบ์ดา, LINQ, การแทรกสตริง, ทูเพิล ตัวแปรของเซสชันคงอยู่ข้ามการเรียกใช้
- **ทำงานบนอุปกรณ์จริง** — ยืนยันแล้วบน Android/IL2CPP (ARM64) อินเทอร์พรีเตอร์ใช้เฉพาะรีเฟลกชันที่ปลอดภัย ไม่มี JIT
- **สร้างมาเพื่อ AI** — `workspace_snapshot` ให้ทั้งซีน/ลำดับชั้น/สถานะแก่ agent ในการเรียกครั้งเดียว; `observe` สตรีมค่าตามเวลา การดีบักร่วมกัน: เพื่อนร่วมทีมบนมือถือและ AI บนแล็ปท็อปใช้เซสชันสดเดียวกัน

### เริ่มต้นอย่างรวดเร็ว

```csharp
// ในเกมของคุณ (เฉพาะ development build):
#if !PRAXIS_DISABLE
Praxis.Unity.PraxisService.Start(new Praxis.Unity.PraxisServiceConfig { InstallConsole = true });
Praxis.Ui.PraxisConsole.Install();
#endif
```

เปิดคอนโซลในเกม: ปุ่ม backquote (เดสก์ท็อป), ปุ่ม `>_` บนหน้าจอ, หรือแตะค้างสามนิ้ว (มือถือ) พิมพ์ C# อะไรก็ได้:

```csharp
UnityEngine.Time.frameCount
var weak = FindObjectsOfType<Enemy>().Where(e => e.hp < 10).ToList();
foreach (var e in weak) e.hp = 100;
```

จากเทอร์มินัลของคุณ:

```bash
praxis discover                                   # ค้นหาเกมที่กำลังทำงานใน LAN
praxis eval 127.0.0.1:9977 -e "UnityEngine.Time.frameCount"
praxis repl 127.0.0.1:9977                         # โต้ตอบ
```

สำหรับ AI agent (MCP):

```bash
claude mcp add praxis -- praxis mcp --default-endpoint 127.0.0.1:9977
```

### การผสานรวม AI agent (Claude Code, Cursor, Codex, Trae, …)

Praxis มาพร้อม **playbook สำหรับ agent** ที่สอนให้ coding agent เลือกใช้ Praxis กับงาน "ดีบักเกมที่กำลังทำงาน" และใช้อย่างถูกต้อง: เชื่อมต่อก่อน, ตั้งหลักด้วย `workspace_snapshot`, ตั้งสมมติฐาน, `observe` ค่าตามเวลา, `eval` เพื่อยืนยัน/ดำเนินการ, และแก้ไขตนเองจากข้อผิดพลาดที่ระบุตำแหน่งของ Praxis — รวมถึงข้อจำกัดของอินเทอร์พรีเตอร์ (ไม่มี `await`, `var x = …` ไม่คืนค่า, เซสชันคงอยู่, ต้องระบุชื่อเต็มหรือ `using`, …)

คู่มือมาตรฐานที่ไม่ขึ้นกับเครื่องมือคือ [`Docs/agent-praxis-guide.md`](Docs/agent-praxis-guide.md) ซึ่งเชื่อมเข้ากับเครื่องมือ agent หลักแต่ละตัวผ่านกลไก rule ดั้งเดิมของเครื่องมือนั้น — ทั้งหมดชี้ไปที่คู่มือเดียวกัน:

| เครื่องมือ | จุดเข้า (โหลดอัตโนมัติ) |
|---|---|
| **Claude Code** | [`.claude/skills/praxis/SKILL.md`](.claude/skills/praxis/SKILL.md) (project skill) |
| **Cursor** | [`.cursor/rules/praxis.mdc`](.cursor/rules/praxis.mdc) (project rule) |
| **Codex** / ทั่วไป | [`AGENTS.md`](AGENTS.md) (คำสั่งที่รากของ repo) |
| **Trae** | [`.trae/rules/project_rules.md`](.trae/rules/project_rules.md) (project rules) |

ตั้งค่า MCP ของเครื่องมือให้ชี้ไปที่ `praxis mcp --default-endpoint 127.0.0.1:9977` (stdio); ไม่รองรับ MCP? agent ใช้ CLI `praxis` แทนได้ — ทุกเครื่องมือ MCP มีคำสั่ง CLI ที่เทียบเท่า playbook ต้องการ development build / Play Mode ที่ **กำลังทำงาน** และเริ่มบริการแล้ว

### เอกสาร

ดู [`Docs/`](Docs/README.md): การอ้างอิงภาษา, สถาปัตยกรรม, โปรโตคอลสื่อสาร, การอ้างอิง CLI & MCP, และคู่มือการผสานรวม

### ความปลอดภัย

Praxis เป็นเครื่องมือสำหรับการพัฒนา: มันเปิดบริการ TCP บน LAN ที่รัน C# ใดก็ได้ในโปรเซสของคุณ มันจะ **ปฏิเสธการเริ่มทำงานนอก development build / Editor** เว้นแต่คุณจะเปิดใช้อย่างชัดเจน และมาพร้อมนิยาม `PRAXIS_DISABLE` ที่ตัดแพ็กเกจทั้งหมดออกจากบิลด์รีลีส ไม่มี TLS — อย่าเปิดสู่เครือข่ายที่ไม่น่าเชื่อถือ ดูคู่มือการผสานรวม

### สัญญาอนุญาต

ดู [LICENSE](LICENSE)

<p align="right"><a href="#top">↑ กลับขึ้นด้านบน</a></p>
</details>

---

## How Praxis compares

Command consoles, Mono/Roslyn REPLs, hot-reload tools, runtime inspectors, and Editor-side AI
each cover part of the loop — but each misses one essential piece. Praxis is the combination.

![Praxis vs the field — capability matrix](Docs/marketing/png/comparison.png)

Full write-up, category by category (and an honest "when to use something else"):
[`Docs/landscape.md`](Docs/landscape.md).

---

## Repository layout

- `Packages/com.praxis.runtime/` — the UPM package (the product)
  - `Core/` — language core, pure C#, zero Unity dependency
  - `Transport/` — wire protocol + TCP/UDP (pure .NET, shared with the CLI by source)
  - `RuntimeBridge/` — the only Unity-aware layer
  - `UI/Console/`, `Editor/`, `Tests/`, `Samples~/`
- `Tools/Praxis.Cli/` — the `praxis` dotnet tool (net9.0), with the MCP server built in
- `Assets/` — the sandbox/demo project
