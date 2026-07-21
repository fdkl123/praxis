using UnityEngine;

/// <summary>
/// Minimal Praxis2 integration: copy this into any project that has com.praxis.runtime.
/// Development builds and the Editor get a TCP eval service (port 9977), LAN discovery,
/// and the in-game console (backquote key / three-finger hold). Release builds with the
/// PRAXIS_DISABLE define strip everything.
/// </summary>
public static class PraxisIntegration
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
#if !PRAXIS_DISABLE
        Praxis.Unity.PraxisService.Start(new Praxis.Unity.PraxisServiceConfig
        {
            InstallConsole = true,
            // Port = 9977,
            // Token = "dev-secret",          // optional auth (M5)
            // InitialUsings = new[] { "System", "UnityEngine", "MyGame" },
        });

        // project-specific result rendering (optional):
        // Praxis.Unity.PraxisService.RegisterDumper(obj =>
        //     Newtonsoft.Json.JsonConvert.SerializeObject(obj, Newtonsoft.Json.Formatting.Indented));
#endif
    }
}
