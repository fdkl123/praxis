using System;
using System.Diagnostics;
using Ecs.Feval.Transport.Discovery;
using Ecs.Feval.Transport.Protocol;
using Ecs.Feval.Transport.Tcp;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Ecs.Feval.Unity
{
    /// <summary>
    /// MonoBehaviour host: owns the embedded runtime, the framed TCP server, and the
    /// main-thread scheduler pumped from Update().
    /// </summary>
    public sealed class FevalServiceBehaviour : MonoBehaviour
    {
        public FevalServiceConfig Config { get; private set; }
        public FevalRuntime Runtime { get; private set; }
        public EvalScheduler Scheduler { get; private set; }

        private EvalServer _server;
        private DiscoveryResponder _discovery;
        private HelloMessage _hello;

        internal void Configure(FevalServiceConfig config)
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

            Runtime = new FevalRuntime(
                assemblies: config.Assemblies ?? AppDomain.CurrentDomain.GetAssemblies(),
                initialUsings: config.InitialUsings);

            Scheduler = new EvalScheduler(Runtime.MainPipeline)
            {
                MaxEvalsPerFrame = config.MaxEvalsPerFrame,
                FrameBudgetMs = config.FrameBudgetMs,
            };

            // late-loaded assemblies (HybridCLR hot update) stay visible
            AppDomain.CurrentDomain.AssemblyLoad += OnAssemblyLoad;

            try
            {
                _server = new EvalServer(config.BindAddress, config.Port,
                    request => Scheduler.Enqueue(request), BuildHello, config.Token);
                _server.SetCompleteHandler(request => Scheduler.EnqueueComplete(request));
                _server.OnConnectionError += ex => Debug.LogWarning($"[Feval2] connection error: {ex.Message}");
                _server.Start();
                Debug.Log($"[Feval2] eval server listening on {config.BindAddress}:{config.Port}");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Feval2] failed to start eval server on port {config.Port}: {ex.Message}");
            }

            if (config.EnableDiscovery)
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
                    Debug.LogWarning($"[Feval2] discovery responder failed to start on UDP {config.DiscoveryPort}: {ex.Message}");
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
