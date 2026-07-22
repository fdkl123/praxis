# Integration Guide

How to add Praxis to a Unity project, plus the deployment pitfalls verified on-device that you must avoid.

## 1. Add the package

- Copy `Packages/com.praxis.runtime` into your project's `Packages/` (embedded), or publish to a UPM registry and reference it in `manifest.json`.
- Dependencies: `com.unity.nuget.newtonsoft-json`. (The console uses Unity's built-in font, so TextMeshPro is not required.)

## 2. Start the service

```csharp
#if !PRAXIS_DISABLE
Praxis.Unity.PraxisService.Start(new Praxis.Unity.PraxisServiceConfig
{
    InstallConsole = true,                        // install the in-game console
    // Port = 9977, DiscoveryPort = 9978,
    // Token = "dev-secret",                      // challenge-response auth (see §3)
    // AllowLanAccess = true,                     // bind 0.0.0.0 instead of loopback (needs a Token)
    // InitialUsings = new[] { "System", "UnityEngine", "MyGame" },
});
// If you want the console, reference it explicitly (see pitfall #4)
Praxis.Ui.PraxisConsole.Install();

// Optional: project-specific result rendering
// PraxisService.RegisterDumper(o => Newtonsoft.Json.JsonConvert.SerializeObject(o, Formatting.Indented));
#endif
```

Add the `PRAXIS_DISABLE` define to release builds (Player Settings → Scripting Define Symbols) to strip the entire package via defineConstraints.

## 3. Security {#security}

Praxis executes arbitrary C# in your process — an eval endpoint is effectively a remote shell. Four independent layers keep that contained:

1. **Build gate.** `PraxisService.Start` **refuses to start** outside the Editor / a Development Build unless `config.ForceEnable = true` (logs a warning). A forgotten service in a release build would be a root shell.
2. **`PRAXIS_DISABLE`.** Add this define to release builds to strip the entire package via `defineConstraints` — nothing to forget at runtime.
3. **Loopback by default.** The server binds `127.0.0.1`, reachable only from the same device (use `adb forward tcp:9977 tcp:9977` to reach an Android device over USB). Discovery is not announced in this mode. To debug from another machine, set `AllowLanAccess = true` — this binds `0.0.0.0`; do it only together with a `Token`. A LAN bind with no token logs a loud warning.
4. **Challenge-response token.** When `Token` is set, every message except `ping` is rejected until the client proves it: the server issues a per-connection random nonce, the client returns `HMAC-SHA256(token, nonce)`, and the token never travels the wire. Proofs are nonce-bound (no cross-connection replay) and compared in constant time; the server drops the connection after 3 failed attempts. See [protocol.md → Authentication](protocol.md#authentication).

This is authentication, not encryption — there is no TLS. The token gates access on a trusted LAN; it is not a substitute for network isolation. For anything sensitive, keep the default loopback bind and tunnel over `adb forward` / SSH.

## 4. IL2CPP / Android deployment pitfalls (verified on-device)

None of these touch the runtime core, but skipping them breaks install/run. They're handled in the sample `DevAutomation.cs` and the package `link.xml`; watch for them in your own project too:

1. **Development flag**: `EditorUserBuildSettings.development` is **ignored** when you pass an explicit `BuildPlayerOptions`; you must use `BuildOptions.Development` — otherwise the security gate blocks the service.
2. **Batch-build toolchain**: batch builds don't inherit the "use embedded SDK" preferences; set `AndroidExternalToolsSettings.sdk/ndk/jdk/gradle` explicitly.
3. **Stripped engine APIs**: IL2CPP clamps `ManagedStrippingLevel.Disabled` to a minimum, so engine APIs your game doesn't statically reference (`Time`, `GameObject.Find`, `SystemInfo`) get stripped. Preserve the `UnityEngine.*Module` assemblies you debug against with a `link.xml` (see `Assets/link.xml`).
4. **Unreferenced assemblies aren't loaded**: an assembly with no static references is never built or loaded, so its `RuntimeInitializeOnLoadMethod` auto-installer never runs. The console hit this — the fix is for the caller to **explicitly reference and call** `PraxisConsole.Install()`; link.xml alone is not enough.
5. **UI fonts**: TextMeshPro renders blank on device builds without the imported "TMP Essentials" font asset. The console uses Unity's built-in `LegacyRuntime.ttf` (zero asset dependency).
6. **Define leakage**: if a stripped build leaves `PRAXIS_DISABLE` in ProjectSettings, it compiles out your own build tooling too; restore defines in a finally block.

## 5. HybridCLR hot update

An `AppDomain.AssemblyLoad` hook keeps hot-updated assemblies flowing into `TypeContext` (version bumps, caches invalidate incrementally). To redirect metadata, layer a custom `IReflectionProvider` via `RuntimeContext.PushReflectionProvider` (HybridCLR interpreter type resolution / deobfuscation mapping).

## 6. Verifying

- Fast tests: `dotnet test Tools/Praxis.Core.Tests` (Core+Transport, no Unity needed).
- Editor compile: `Unity.exe -batchmode -quit -projectPath <proj> -logFile <log>`.
- PlayMode loopback: Unity Test Runner PlayMode (Tests/Runtime).
- End-to-end: enter Play Mode (the sample bootstrap starts the service on 9977) → `praxis eval 127.0.0.1:9977 -e "…" --json`.
- Device: serve `Builds/` over HTTP on your hotspot and scan a QR code to sideload the APK.
