using System;
using System.Diagnostics;
using Praxis.Transport.Discovery;
using Praxis.Transport.Protocol;
using Praxis.Transport.Tcp;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Praxis.Unity
{
    /// <summary>
    /// MonoBehaviour host: owns the embedded runtime, the framed TCP server, and the
    /// main-thread scheduler pumped from Update().
    /// </summary>
    public sealed class PraxisServiceBehaviour : MonoBehaviour
    {
        public PraxisServiceConfig Config { get; private set; }
        public PraxisRuntime Runtime { get; private set; }
        public EvalScheduler Scheduler { get; private set; }

        private EvalServer _server;
        private DiscoveryResponder _discovery;
        private HelloMessage _hello;

        internal void Configure(PraxisServiceConfig config)
        {
            Config = config;

            // SystemInfo/Application APIs are main-thread-only; capture once here —
            // the hello factory runs on socket tasks.
            _hello = new HelloMessage
            {
                Device = SystemInfo.deviceName,
                App = Application.productName,
                AppVersion = Application.version,
                UnityVersion = Application.unityVersion,
                Platform = Application.platform.ToString(),
                Pid = Process.GetCurrentProcess().Id,
                TokenRequired = !string.IsNullOrEmpty(config.Token),
            };

            Runtime = new PraxisRuntime(
                assemblies: config.Assemblies ?? AppDomain.CurrentDomain.GetAssemblies(),
                initialUsings: config.InitialUsings);

            Scheduler = new EvalScheduler(Runtime.MainPipeline)
            {
                MaxEvalsPerFrame = config.MaxEvalsPerFrame,
                FrameBudgetMs = config.FrameBudgetMs,
            };

            // late-loaded assemblies (HybridCLR hot update) stay visible
            AppDomain.CurrentDomain.AssemblyLoad += OnAssemblyLoad;

            var bindAddress = config.AllowLanAccess ? System.Net.IPAddress.Any : config.BindAddress;
            var lanExposed = !bindAddress.Equals(System.Net.IPAddress.Loopback);

            try
            {
                _server = new EvalServer(bindAddress, config.Port,
                    request => Scheduler.Enqueue(request), BuildHello, config.Token);
                _server.SetCompleteHandler(request => Scheduler.EnqueueComplete(request));
                _server.OnConnectionError += ex => Debug.LogWarning($"[Praxis] connection error: {ex.Message}");
                _server.Start();
                var reach = lanExposed ? "LAN" : "loopback-only";
                var auth = string.IsNullOrEmpty(config.Token) ? "no auth" : "token auth";
                Debug.Log($"[Praxis] eval server listening on {bindAddress}:{config.Port} ({reach}, {auth})");
                if (lanExposed && string.IsNullOrEmpty(config.Token))
                    Debug.LogWarning("[Praxis] LAN-exposed with NO token — anyone on the network can run arbitrary C#. Set FevalServiceConfig.Token.");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Praxis] failed to start eval server on port {config.Port}: {ex.Message}");
            }

            // Discovery only makes sense when reachable from other machines; a loopback-only
            // service announcing itself to the LAN would be misleading.
            if (config.EnableDiscovery && lanExposed)
            {
                try
                {
                    var announceTemplate = new AnnouncePong
                    {
                        Device = _hello.Device,
                        App = _hello.App,
                        Platform = _hello.Platform,
                        Port = config.Port,
                    };
                    _discovery = new DiscoveryResponder(config.DiscoveryPort, () => announceTemplate);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[Praxis] discovery responder failed to start on UDP {config.DiscoveryPort}: {ex.Message}");
                }
            }
        }

        private void OnAssemblyLoad(object sender, AssemblyLoadEventArgs args) =>
            Runtime?.Types.AddAssembly(args.LoadedAssembly);

        private HelloMessage BuildHello() => _hello;

        private void Update()
        {
            Scheduler?.Pump();
        }

        private void OnDestroy()
        {
            AppDomain.CurrentDomain.AssemblyLoad -= OnAssemblyLoad;
            _server?.Dispose();
            _server = null;
            _discovery?.Dispose();
            _discovery = null;
        }
    }
}
