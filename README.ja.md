# Praxis — Unity 向け AI 実行エンジン

[English](README.md) · [简体中文](README.zh.md) · [한국어](README.ko.md) · **日本語**

**実行中のゲーム内で C# をライブ実行 — ゲーム内コンソール、ターミナル、Unity エディター、または AI エージェントから。**

Praxis は Unity に組み込む C# ランタイムです。自作のリフレクションベースのインタープリター（Roslyn なし、コード生成なし — **IL2CPP と HybridCLR に対応**）で、ライブのゲーム状態に対して C# の式と文を評価します。オブジェクトの検査・変更、LINQ と制御フローの実行、シーンの一括編集ができ、AI コーディングエージェントが実際に動作中のビルドでコードを実行・観察・修正できます。

## Praxis を選ぶ理由

- **4 つの入口、1 つのランタイム** — ゲーム内コンソール、TCP + CLI、エディターウィンドウ、そして **MCP サーバー**により AI エージェント（Claude Code など）がゲームを直接操作します。
- **おもちゃの DSL ではなく本物の C#** — 式、文、`if`/`for`/`foreach`/`while`、ジェネリック、ラムダ、LINQ、文字列補間、タプル。セッション変数は呼び出し間で保持されます。
- **実機で動作** — Android/IL2CPP（ARM64）で検証済み。インタープリターは安全なリフレクションのみを使用し、JIT はありません。
- **AI のために設計** — `workspace_snapshot` は 1 回の呼び出しでシーン/階層/状態全体をエージェントに渡し、`observe` は値を時間経過とともにストリーミングします。協調デバッグ：スマホ上の仲間とノート PC 上の AI が同じライブセッションを共有します。

## クイックスタート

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

## AI エージェント連携（Claude Code、Cursor、Codex、Trae など）

Praxis は**エージェント用プレイブック**を同梱しており、コーディングエージェントが「実行中のゲームをデバッグする」タスクで Praxis を選び、うまく使えるよう導きます：まず接続し（ゲームに到達できない場合の対処も含む）、`workspace_snapshot` で全体を把握し、仮説を立て、`observe` で値を時間経過とともに観察し、`eval` で検証・操作し、Praxis の位置情報付きエラーから自己修正します — さらにインタープリターの癖（`await` 非対応、`var x = …` は値を返さない、セッション永続化、完全修飾または `using` が必要 など）まで扱い、無駄なやり取りを減らします。

正規かつツール非依存のガイドは [`Docs/agent-praxis-guide.md`](Docs/agent-praxis-guide.md) です。各主要エージェントツールのネイティブなルール機構を通じて接続され、いずれも同じガイドを指すため、信頼できる唯一の情報源が保たれます：

| ツール | エントリポイント（ツールが自動読み込み） |
|---|---|
| **Claude Code** | [`.claude/skills/praxis/SKILL.md`](.claude/skills/praxis/SKILL.md)（プロジェクトスキル） |
| **Cursor** | [`.cursor/rules/praxis.mdc`](.cursor/rules/praxis.mdc)（プロジェクトルール） |
| **Codex** / 汎用 | [`AGENTS.md`](AGENTS.md)（リポジトリルートのエージェント指示） |
| **Trae** | [`.trae/rules/project_rules.md`](.trae/rules/project_rules.md)（プロジェクトルール） |

**使い方：**

1. エージェントの MCP 設定を Praxis MCP サーバーに向けて `praxis_*` ツールを利用可能にします — stdio コマンドは `praxis mcp --default-endpoint 127.0.0.1:9977` です（Claude Code は `claude mcp add praxis -- praxis mcp --default-endpoint 127.0.0.1:9977`）。ツールが MCP 非対応ですか？ エージェントは代わりに `praxis` CLI を使えます。すべての MCP ツールには同等の CLI コマンドがあります。
2. 使用するツールでこのリポジトリを開きます — 上記のエントリポイントが自動的に読み込まれます。*別の* Unity プロジェクトで Praxis を使うには、該当ファイルをコピーします（例：`.claude/skills/praxis/`、`.cursor/rules/praxis.mdc`、`AGENTS.md`、`.trae/rules/`）。あるいは Claude スキルを `~/.claude/skills/` に置けばグローバルに有効化できます。
3. あとは自然に尋ねるだけ — 「実行中のゲームで敵が死なないのはなぜ？」「今シーンに何がある？」「プレイヤーの HP を 3 秒間見て」 — するとエージェントはソースから推測せず Praxis を操作します（discover → snapshot → observe → eval）。

このプレイブックには、サービスが開始された**実行中の**開発ビルド / Play Mode が必要です（クイックスタート参照）。到達可能な対象がなければ、エージェントは空回りせず、どの前提条件が欠けているかを伝えます。

## ドキュメント

[`Docs/`](Docs/README.md) を参照：言語リファレンス、アーキテクチャ、ワイヤープロトコル、CLI & MCP リファレンス、統合ガイド。

## 構成

- `Packages/com.praxis.runtime/` — UPM パッケージ（製品本体）
  - `Core/` — 言語コア、純粋な C#、Unity 依存なし
  - `Transport/` — ワイヤープロトコル + TCP/UDP（純粋な .NET、CLI とソース共有）
  - `RuntimeBridge/` — Unity を認識する唯一の層
  - `UI/Console/`、`Editor/`、`Tests/`、`Samples~/`
- `Tools/Praxis.Cli/` — `praxis` dotnet ツール（net9.0）、MCP サーバー内蔵
- `Assets/` — サンドボックス/デモプロジェクト

## セキュリティ

Praxis は開発ツールです：プロセス内で任意の C# を実行する LAN TCP サービスを開きます。明示的にオプトインしない限り**開発ビルド / エディター以外では起動を拒否**し、リリースビルドからパッケージ全体を除去する `PRAXIS_DISABLE` 定義を同梱しています。TLS はありません — 信頼できないネットワークに公開しないでください。統合ガイドを参照してください。

## ライセンス

[LICENSE](LICENSE) を参照。
