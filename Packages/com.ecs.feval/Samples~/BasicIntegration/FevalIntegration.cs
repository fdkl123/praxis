using UnityEngine;

/// <summary>
/// Minimal Feval2 integration: copy this into any project that has com.ecs.feval.
/// Development builds and the Editor get a TCP eval service (port 9977), LAN discovery,
/// and the in-game console (backquote key / three-finger hold). Release builds with the
/// FEVAL_DISABLE define strip everything.
/// </summary>
public static class FevalIntegration
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
#if !FEVAL_DISABLE
        Ecs.Feval.Unity.FevalService.Start(new Ecs.Feval.Unity.FevalServiceConfig
        {
            InstallConsole = true,
            // Port = 9977,
            // Token = "dev-secret",          // optional auth (M5)
            // InitialUsings = new[] { "System", "UnityEngine", "MyGame" },
        });

        // project-specific result rendering (optional):
        // Ecs.Feval.Unity.FevalService.RegisterDumper(obj =>
        //     Newtonsoft.Json.JsonConvert.SerializeObject(obj, Newtonsoft.Json.Formatting.Indented));
#endif
    }
}
