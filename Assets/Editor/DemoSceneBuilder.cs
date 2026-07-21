using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Sandbox-only: builds the demo scene. Lives in Assembly-CSharp-Editor so it can reference
/// DemoTarget; not part of the shippable package.
/// Run: Unity -batchmode -executeMethod DemoSceneBuilder.CreateDemoScene
/// </summary>
public static class DemoSceneBuilder
{
    public static void CreateDemoScene()
    {
        const string path = "Assets/Scenes/Demo.unity";
        System.IO.Directory.CreateDirectory("Assets/Scenes");

        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = "PraxisDemo";
        cube.transform.position = new Vector3(0, 1, 0);
        cube.AddComponent<DemoTarget>();

        var cam = UnityEngine.Object.FindObjectOfType<Camera>();
        if (cam != null)
        {
            cam.transform.position = new Vector3(0, 2, -5);
            cam.transform.LookAt(cube.transform);
        }

        EditorSceneManager.SaveScene(scene, path);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(path, true) };
        Console.WriteLine($"[PraxisBuild] demo scene created at {path}");
        if (Application.isBatchMode)
            EditorApplication.Exit(0);
    }
}
