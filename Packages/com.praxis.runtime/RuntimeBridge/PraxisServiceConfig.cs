using System.Collections.Generic;
using System.Net;
using System.Reflection;

namespace Praxis.Unity
{
    /// <summary>Configuration for <see cref="PraxisService"/>.</summary>
    public sealed class PraxisServiceConfig
    {
        public int Port = Transport.Protocol.ProtocolConstants.DefaultTcpPort;
        public bool EnableDiscovery = true;
        public int DiscoveryPort = Transport.Protocol.ProtocolConstants.DefaultDiscoveryPort;
        /// <summary>Optional shared secret. When set, clients must pass an HMAC challenge (the token itself never travels the wire).</summary>
        public string Token = null;

        /// <summary>
        /// Bind address. Defaults to loopback — the service is reachable only from the same
        /// machine (Editor / local Play Mode). To debug a device over the LAN, opt in with
        /// <see cref="AllowLanAccess"/> (or set this to a specific/Any address); doing so
        /// exposes an arbitrary-code-execution endpoint, so pair it with a Token.
        /// </summary>
        public IPAddress BindAddress = IPAddress.Loopback;

        /// <summary>Convenience: bind to all interfaces (LAN). Overrides BindAddress to Any when true.</summary>
        public bool AllowLanAccess = false;
        public int MaxEvalsPerFrame = 1;
        public float FrameBudgetMs = 4f;
        /// <summary>Allow running outside development builds/Editor. Discouraged.</summary>
        public bool ForceEnable = false;
        /// <summary>Assemblies visible to the evaluator; null = AppDomain.CurrentDomain.GetAssemblies().</summary>
        public IEnumerable<Assembly> Assemblies = null;
        public string[] InitialUsings = { "System", "UnityEngine" };
        /// <summary>Also install the in-game console overlay.</summary>
        public bool InstallConsole = false;
    }
}
