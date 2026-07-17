using Newtonsoft.Json;

namespace Ecs.Feval.Transport.Protocol
{
    /// <summary>Client → broadcast/multicast :9978.</summary>
    public sealed class DiscoverPing
    {
        public const string Type = "feval2-discover";

        [JsonProperty("t")] public string T = Type;
        [JsonProperty("v")] public int Version = ProtocolConstants.Version;
    }

    /// <summary>Server → unicast reply to the ping's source endpoint.</summary>
    public sealed class AnnouncePong
    {
        public const string Type = "feval2-announce";

        [JsonProperty("t")] public string T = Type;
        [JsonProperty("v")] public int Version = ProtocolConstants.Version;
        [JsonProperty("device")] public string Device;
        [JsonProperty("ip")] public string Ip;
        [JsonProperty("port")] public int Port;
        [JsonProperty("app")] public string App;
        [JsonProperty("platform")] public string Platform;
    }
}
