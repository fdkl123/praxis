# 集成指南

把 `com.ecs.feval` 接入一个 Unity 工程的完整步骤，以及真机验证过程中踩过、务必避开的部署坑。

## 1. 引入包

- 拷贝 `Packages/com.ecs.feval` 到目标工程的 `Packages/`（嵌入式），或发布到内部 UPM registry 后在 `manifest.json` 引用。
- 依赖：`com.unity.nuget.newtonsoft-json`、`com.unity.textmeshpro`（控制台已改用内置字体，TMP 仅历史依赖，可按需移除）。

## 2. 启动服务

```csharp
#if !FEVAL_DISABLE
Ecs.Feval.Unity.FevalService.Start(new Ecs.Feval.Unity.FevalServiceConfig
{
    InstallConsole = true,                       // 装游戏内控制台
    // Port = 9977, DiscoveryPort = 9978,
    // Token = "dev-secret",                     // 可选认证
    // InitialUsings = new[] { "System", "UnityEngine", "MyGame" },
});
// 想要控制台：必须显式引用一次（见坑 #4）
Ecs.Feval.Ui.FevalConsole.Install();

// 可选：项目自定义结果渲染
// FevalService.RegisterDumper(o => Newtonsoft.Json.JsonConvert.SerializeObject(o, Formatting.Indented));
#endif
```

发布版在 Player Settings 加 `FEVAL_DISABLE` 宏 → 四个 asmdef 经 defineConstraints 整体剥离（有 stripped 构建验证脚本 `DevAutomation.BuildAndroidStripped`）。

## 3. 安全默认

`FevalService.Start` 在非 development build 且非 Editor 时**默认拒绝启动**（打 Warning）。通行条件三选一：Editor / Development Build / `config.ForceEnable = true`。理由：feval2 本质是「局域网内任何人都能在你游戏进程里执行任意 C#」的后门，明文无 TLS，发布包忘关等于挂了 root shell。`FEVAL_DISABLE` + 安全门构成两道保护。

## 4. IL2CPP / Android 部署坑（真机验证所得）

这些坑运行时内核都不涉及，但不避开就装不上/跑不通。全部已在 `DevAutomation.cs` 与包 `link.xml` 中处理好，接入自有工程时同样注意：

1. **Development 标记**：`EditorUserBuildSettings.development` 传入显式 `BuildPlayerOptions` 时**被忽略**，必须用 `BuildOptions.Development`——否则安全门拦截服务。
2. **batch 构建工具链**：批处理不继承「用内嵌 SDK」偏好，需显式设 `AndroidExternalToolsSettings.sdk/ndk/jdk/gradle`（见 `ConfigureAndroidToolchain`）。
3. **引擎 API 被裁**：IL2CPP 会把 `ManagedStrippingLevel.Disabled` 钳制到最低级，`Time`/`GameObject.Find`/`SystemInfo` 等未被游戏静态引用的 API 会被裁掉。用 `link.xml` 保留要调试的 `UnityEngine.*Module` 程序集（示例见 `Assets/link.xml`）。
4. **零引用程序集不加载**：完全没有代码静态引用的程序集不会进构建、也不会被 CLR 加载，其 `RuntimeInitializeOnLoadMethod` 自启动钩子永不执行。控制台就栽在这——修法是调用方**显式引用并调用** `FevalConsole.Install()`，光靠 link.xml 不够。
5. **UI 字体**：TextMeshPro 在未导入 "TMP Essentials" 字体资源的设备包上渲染全空白。控制台已改用引擎内置 `LegacyRuntime.ttf`（零资源依赖）。
6. **FEVAL_DISABLE 泄漏**：stripped 构建若把该宏留在 ProjectSettings，会把 `DevAutomation` 工具类自己也编译掉，导致后续 `-executeMethod` 找不到类。构建脚本在 finally 里恢复 define。

## 5. HybridCLR 热更

`AppDomain.AssemblyLoad` 挂钩使热更程序集持续进入 `TypeContext`（版本号自增、缓存增量失效）。需要重定向元数据时，用 `RuntimeContext.PushReflectionProvider` 叠加自定义 `IReflectionProvider`（HybridCLR 解释器类型解析 / 反混淆映射）。

## 6. 验证

- 快速单测：`dotnet test Tools/Feval.Core.Tests`（Core+Transport，无需 Unity，269 tests）。
- Editor 编译：`Unity.exe -batchmode -quit -projectPath <proj> -logFile <log>`。
- PlayMode 回环：Unity Test Runner PlayMode（Tests/Runtime）。
- 端到端：`DevAutomation.EnterPlay` 起 Play Mode（DemoBootstrap 自动在 9977 起服务）→ `feval2 eval 127.0.0.1:9977 -e "…" --json`。
- 设备侧发放：`python -m http.server 8000 --bind 0.0.0.0` 托管 `Builds/` + 二维码扫码 sideload（adb 无线在此设备连不上，扫码可行）。
