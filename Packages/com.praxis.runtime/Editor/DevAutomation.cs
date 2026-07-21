using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;

namespace Praxis.Editor
{
    /// <summary>Headless dev hooks: `Unity -batchmode -executeMethod Praxis.Editor.DevAutomation.<Method>`.</summary>
    public static class DevAutomation
    {
        public static void EnterPlay()
        {
            EditorApplication.EnterPlaymode();
        }

        /// <summary>
        /// Batch mode doesn't inherit the per-user "use embedded SDK/NDK/JDK" preferences —
        /// point the toolchain at the editor-bundled copies explicitly.
        /// </summary>
        private static void ConfigureAndroidToolchain()
        {
            var playbackEngines = System.IO.Path.Combine(
                EditorApplication.applicationContentsPath, "PlaybackEngines", "AndroidPlayer");
            UnityEditor.Android.AndroidExternalToolsSettings.sdkRootPath =
                System.IO.Path.Combine(playbackEngines, "SDK");
            UnityEditor.Android.AndroidExternalToolsSettings.ndkRootPath =
                System.IO.Path.Combine(playbackEngines, "NDK");
            UnityEditor.Android.AndroidExternalToolsSettings.jdkRootPath =
                System.IO.Path.Combine(playbackEngines, "OpenJDK");
            UnityEditor.Android.AndroidExternalToolsSettings.gradlePath =
                System.IO.Path.Combine(playbackEngines, "Tools", "gradle");
        }

        /// <summary>IL2CPP Android build of the sandbox (M3 verification).</summary>
        public static void BuildAndroid()
        {
            ConfigureAndroidToolchain();
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetApiCompatibilityLevel(BuildTargetGroup.Android, ApiCompatibilityLevel.NET_Standard);
            PlayerSettings.applicationIdentifier = "com.praxis.runtime2.sandbox";
            // "Auto" may miss raw-socket usage under IL2CPP stripping → no INTERNET permission
            PlayerSettings.Android.forceInternetPermission = true;
            // A debug/eval build wants the whole engine API surface reachable by reflection;
            // default High stripping removes everything game code doesn't statically reference.
            PlayerSettings.SetManagedStrippingLevel(BuildTargetGroup.Android, ManagedStrippingLevel.Disabled);

            RunBuild("Builds/praxis-sandbox.apk", BuildTarget.Android, stripPraxis: false, development: true);
        }

        /// <summary>Android build with PRAXIS_DISABLE — verifies the package strips completely.</summary>
        public static void BuildAndroidStripped()
        {
            ConfigureAndroidToolchain();
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;

            RunBuild("Builds/praxis-stripped.apk", BuildTarget.Android, stripPraxis: true, development: false);
        }

        /// <summary>Creates the sandbox scene on first use (camera + light; DemoBootstrap self-installs).</summary>
        private static string EnsureDemoScene()
        {
            const string path = "Assets/Scenes/Demo.unity";
            if (System.IO.File.Exists(path))
                return path;

            var scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(
                UnityEditor.SceneManagement.NewSceneSetup.DefaultGameObjects,
                UnityEditor.SceneManagement.NewSceneMode.Single);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene, path);
            return path;
        }

        private static void RunBuild(string outputPath, BuildTarget target, bool stripPraxis, bool development)
        {
            var group = BuildPipeline.GetBuildTargetGroup(target);
            var originalDefines = PlayerSettings.GetScriptingDefineSymbolsForGroup(group);
            var defines = originalDefines
                .Split(';').Where(d => d.Length > 0 && d != "PRAXIS_DISABLE").ToList();
            if (stripPraxis)
                defines.Add("PRAXIS_DISABLE");
            PlayerSettings.SetScriptingDefineSymbolsForGroup(group, string.Join(";", defines));

            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0)
                scenes = new[] { EnsureDemoScene() };

            try
            {
                // EditorUserBuildSettings.development is IGNORED with explicit
                // BuildPlayerOptions — Development must go through options
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = outputPath,
                    target = target,
                    options = development ? BuildOptions.Development : BuildOptions.None,
                });

                var summary = report.summary;
                Console.WriteLine($"[Praxis2Build] result={summary.result} size={summary.totalSize} errors={summary.totalErrors} output={outputPath}");
                if (summary.result != BuildResult.Succeeded)
                    EditorApplication.Exit(1);
            }
            finally
            {
                // a leaked PRAXIS_DISABLE would compile this very class out of existence,
                // making every later -executeMethod fail with "class could not be found"
                PlayerSettings.SetScriptingDefineSymbolsForGroup(group,
                    string.Join(";", originalDefines.Split(';').Where(d => d.Length > 0 && d != "PRAXIS_DISABLE")));
            }
            EditorApplication.Exit(0);
        }
    }
}
