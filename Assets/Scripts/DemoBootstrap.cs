using Ecs.Feval.Unity;
using UnityEngine;

/// <summary>
/// Sandbox bootstrap: starts the Feval2 service and spawns a few objects to poke at.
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

        FevalService.Start();

        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = "DemoCube";
        cube.transform.position = new Vector3(0, 1, 0);
    }

    private void Update()
    {
        Counter++;
    }
}
