# Praxis — Unity를 위한 AI 실행 엔진

[English](README.md) · [简体中文](README.zh.md) · **한국어** · [日本語](README.ja.md)

**실행 중인 게임 안에서 C#를 실시간으로 실행하세요 — 게임 내 콘솔, 터미널, Unity 에디터, 또는 AI 에이전트에서.**

Praxis는 Unity에 내장되는 C# 런타임입니다: 직접 구현한 리플렉션 기반 인터프리터로(Roslyn 없음, 코드 생성 없음 — **IL2CPP 및 HybridCLR 호환**), 살아있는 게임 상태에 대해 C# 표현식과 문장을 평가합니다. 객체를 검사·변경하고, LINQ와 제어 흐름을 실행하고, 씬을 일괄 편집하고, AI 코딩 에이전트가 실제로 실행 중인 빌드에서 코드를 실행·관찰·수정하도록 하세요.

## 왜 Praxis인가

- **네 가지 진입점, 하나의 런타임** — 게임 내 콘솔, TCP + CLI, 에디터 창, 그리고 **MCP 서버**로 AI 에이전트(Claude Code 등)가 게임을 직접 구동합니다.
- **장난감 DSL이 아닌 진짜 C#** — 표현식, 문장, `if`/`for`/`foreach`/`while`, 제네릭, 람다, LINQ, 문자열 보간, 튜플. 세션 변수는 호출 간에 유지됩니다.
- **실기기에서 동작** — Android/IL2CPP(ARM64)에서 검증됨. 인터프리터는 안전한 리플렉션만 사용하며 JIT가 없습니다.
- **AI를 위해 설계** — `workspace_snapshot`은 한 번의 호출로 전체 씬/계층/상태를 에이전트에 제공하고, `observe`는 값을 시간에 따라 스트리밍합니다. 협업 디버깅: 휴대폰의 동료와 노트북의 AI가 동일한 실시간 세션을 공유합니다.

## 빠른 시작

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

## AI 에이전트 통합 (Claude Code, Cursor, Codex, Trae 등)

Praxis는 **에이전트 플레이북**을 제공하여, 코딩 에이전트가 "실행 중인 게임 디버깅" 작업에서 Praxis를 선택하고 잘 사용하도록 가르칩니다: 먼저 연결하고(게임에 도달할 수 없을 때의 대처 포함), `workspace_snapshot`으로 전체를 파악하고, 가설을 세우고, `observe`로 값을 시간에 따라 관찰하고, `eval`로 검증·실행하고, Praxis의 위치 정보가 포함된 오류로부터 스스로 교정합니다 — 또한 인터프리터의 특성(`await` 미지원, `var x = …`는 값을 반환하지 않음, 세션 유지, 전체 한정 또는 `using` 필요 등)까지 다뤄 불필요한 왕복을 줄입니다.

규범적이고 도구 중립적인 가이드는 [`Docs/agent-praxis-guide.md`](Docs/agent-praxis-guide.md)입니다. 각 주요 에이전트 도구의 기본 규칙 메커니즘을 통해 연결되며, 모두 같은 가이드를 가리켜 단일 정보 출처를 유지합니다:

| 도구 | 진입점 (도구가 자동 로드) |
|---|---|
| **Claude Code** | [`.claude/skills/praxis/SKILL.md`](.claude/skills/praxis/SKILL.md) (프로젝트 스킬) |
| **Cursor** | [`.cursor/rules/praxis.mdc`](.cursor/rules/praxis.mdc) (프로젝트 규칙) |
| **Codex** / 일반 | [`AGENTS.md`](AGENTS.md) (저장소 루트 에이전트 지침) |
| **Trae** | [`.trae/rules/project_rules.md`](.trae/rules/project_rules.md) (프로젝트 규칙) |

**사용 방법:**

1. 에이전트의 MCP 설정을 Praxis MCP 서버로 지정하여 `praxis_*` 도구를 제공합니다 — stdio 명령은 `praxis mcp --default-endpoint 127.0.0.1:9977`입니다(Claude Code는 `claude mcp add praxis -- praxis mcp --default-endpoint 127.0.0.1:9977`). 도구가 MCP를 지원하지 않나요? 에이전트는 `praxis` CLI를 대신 사용할 수 있으며, 모든 MCP 도구에는 동등한 CLI 명령이 있습니다.
2. 사용하는 도구에서 이 저장소를 엽니다 — 위 진입점이 자동으로 로드됩니다. *다른* Unity 프로젝트에서 Praxis를 쓰려면 해당 파일을 복사하세요(예: `.claude/skills/praxis/`, `.cursor/rules/praxis.mdc`, `AGENTS.md`, `.trae/rules/`). 또는 Claude 스킬을 `~/.claude/skills/`에 두면 전역으로 활성화됩니다.
3. 그런 다음 자연스럽게 물어보세요 — "실행 중인 게임에서 적이 왜 안 죽지?", "지금 씬에 뭐가 있어?", "플레이어 HP를 3초 동안 지켜봐" — 그러면 에이전트가 소스로 추측하는 대신 Praxis를 구동합니다(discover → snapshot → observe → eval).

이 플레이북은 서비스가 시작된 **실행 중인** 개발 빌드 / Play Mode가 필요합니다(빠른 시작 참고). 도달 가능한 대상이 없으면 에이전트는 공회전하지 않고 어떤 전제 조건이 빠졌는지 알려줍니다.

## 문서

[`Docs/`](Docs/README.md) 참고: 언어 레퍼런스, 아키텍처, 와이어 프로토콜, CLI & MCP 레퍼런스, 통합 가이드.

## 구성

- `Packages/com.praxis.runtime/` — UPM 패키지 (제품 본체)
  - `Core/` — 언어 코어, 순수 C#, Unity 의존성 없음
  - `Transport/` — 와이어 프로토콜 + TCP/UDP (순수 .NET, CLI와 소스 공유)
  - `RuntimeBridge/` — Unity를 인식하는 유일한 계층
  - `UI/Console/`, `Editor/`, `Tests/`, `Samples~/`
- `Tools/Praxis.Cli/` — `praxis` dotnet 도구(net9.0), MCP 서버 내장
- `Assets/` — 샌드박스/데모 프로젝트

## 보안

Praxis는 개발 도구입니다: 프로세스 안에서 임의의 C#를 실행하는 LAN TCP 서비스를 엽니다. 명시적으로 옵트인하지 않는 한 **개발 빌드 / 에디터 외부에서는 시작을 거부**하며, 릴리스 빌드에서 패키지 전체를 제거하는 `PRAXIS_DISABLE` 정의를 제공합니다. TLS는 없습니다 — 신뢰할 수 없는 네트워크에 노출하지 마세요. 통합 가이드를 참고하세요.

## 라이선스

[LICENSE](LICENSE) 참고.
