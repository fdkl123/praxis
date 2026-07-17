namespace Ecs.Feval.Transport.Protocol
{
    public static class ProtocolConstants
    {
        public const int Version = 1;
        public const int DefaultTcpPort = 9977;
        public const int DefaultDiscoveryPort = 9978;
        /// <summary>Maximum frame payload size in bytes (8 MB).</summary>
        public const int MaxFrameLength = 8 * 1024 * 1024;
        public const string DiscoveryMulticastAddress = "239.255.99.77";
    }
}
