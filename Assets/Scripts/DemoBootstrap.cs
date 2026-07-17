using UnityEngine;

/// <summary>
/// Sandbox bootstrap: starts the Feval2 service (with the in-game console) and spawns
/// a few objects to poke at. Wrapped in FEVAL_DISABLE so the strip check compiles.
/// </summary>
public sealed class DemoBootstrap : MonoBehaviour
{
    public static DemoBootstrap Instance { get; private set; }

    public int Counter;
    public string PlayerName = "Hero";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (Instance != null) return;
        var go = new GameObject(nameof(DemoBootstrap));
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<DemoBootstrap>();

#if !FEVAL_DISABLE
        Ecs.Feval.Unity.FevalService.Start(new Ecs.Feval.Unity.FevalServiceConfig
        {
            InstallConsole = true,
        });
#endif

        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = "DemoCube";
        cube.transform.position = new Vector3(0, 1, 0);
    }

    private void Update()
    {
        Counter++;
    }
}
