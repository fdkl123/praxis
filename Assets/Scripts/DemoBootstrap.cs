using System;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using UnityEngine;

/// <summary>
/// Sandbox bootstrap: starts the Praxis service (with the in-game console) and spawns
/// a few objects to poke at. Renders service status + device IPs on screen so smoke
/// tests on devices need no adb/logcat.
/// </summary>
public sealed class DemoBootstrap : MonoBehaviour
{
    public static DemoBootstrap Instance { get; private set; }

    public int Counter;
    public string PlayerName = "Hero";

    private string _status = "booting…";
    private string _error;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (Instance != null) return;
        var go = new GameObject(nameof(DemoBootstrap));
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<DemoBootstrap>();
        Instance.StartService();

        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = "DemoCube";
        cube.transform.position = new Vector3(0, 1, 0);
    }

    private void StartService()
    {
#if !PRAXIS_DISABLE
        try
        {
            var service = Praxis.Unity.PraxisService.Start(new Praxis.Unity.PraxisServiceConfig
            {
                InstallConsole = true,
            });
            // Explicit reference so the console assembly is part of the build graph and
            // gets loaded (an assembly nothing references is never included, so its
            // RuntimeInitializeOnLoadMethod auto-installer would never run).
            Praxis.Ui.PraxisConsole.Install();
            _status = service != null
                ? $"Praxis {Praxis.PraxisRuntimeInfo.Version}  tcp:9977 (loopback — adb forward tcp:9977 tcp:9977)  [{LocalIps()}]"
                : "Praxis REFUSED (non-development build?)";
        }
        catch (Exception ex)
        {
            _status = "Praxis START FAILED";
            _error = ex.ToString();
        }
#else
        _status = "Praxis stripped (PRAXIS_DISABLE)";
#endif
    }

    private static string LocalIps()
    {
        try
        {
            return string.Join(", ", Dns.GetHostEntry(Dns.GetHostName()).AddressList
                .Where(a => a.AddressFamily == AddressFamily.InterNetwork)
                .Select(a => a.ToString()));
        }
        catch (Exception)
        {
            return "ip-unknown";
        }
    }

    private void Update()
    {
        Counter++;
    }

    private void OnGUI()
    {
        var style = new GUIStyle(GUI.skin.label)
        {
            fontSize = Mathf.Max(24, Screen.height / 40),
            wordWrap = true,
        };
        style.normal.textColor = _error == null ? Color.green : Color.red;
        GUILayout.BeginArea(new Rect(20, 20, Screen.width - 40, Screen.height - 40));
        GUILayout.Label(_status, style);
        GUILayout.Label("三指按住 0.5s 打开控制台", style);
        if (_error != null)
            GUILayout.Label(_error, style);
        GUILayout.EndArea();
    }
}
