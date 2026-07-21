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
        public string Token = null;
        public IPAddress BindAddress = IPAddress.Any;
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
