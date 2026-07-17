using UnityEngine;

namespace Ecs.Feval.Unity
{
    /// <summary>
    /// MonoBehaviour host for the embedded runtime.
    /// M0 skeleton: the TCP server and scheduler land with the M1 slice.
    /// </summary>
    public sealed class FevalServiceBehaviour : MonoBehaviour
    {
        public FevalServiceConfig Config { get; private set; }

        internal void Configure(FevalServiceConfig config)
        {
            Config = config;
            Debug.Log($"[Feval2] Service skeleton up (port {config.Port}, discovery {(config.EnableDiscovery ? config.DiscoveryPort.ToString() : "off")}).");
        }
    }
}
