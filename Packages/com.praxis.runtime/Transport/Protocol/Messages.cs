using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Praxis.Transport.Protocol
{
    public static class MessageTypes
    {
        public const string Hello = "hello";
        public const string Eval = "eval";
        public const string Result = "result";
        public const string Ping = "ping";
        public const string Pong = "pong";
        public const string Info = "info";
        public const string InfoResult = "infoResult";
        public const string Auth = "auth";
        public const string AuthResult = "authResult";
        public const string Complete = "complete";
        public const string CompleteResult = "completeResult";
        public const string Watch = "watch";
        public const string Unwatch = "unwatch";
        public const string Sample = "sample";
        // reserved for later milestones: command, subscribe, log, waitUntil, snapshot
    }

    public static class ErrorKinds
    {
        public const string SyntaxError = "SyntaxError";
        public const string BindError = "BindError";
        public const string EvalError = "EvalError";
        public const string Timeout = "Timeout";
        public const string AuthRequired = "AuthRequired";
        public const string Internal = "Internal";
    }

    /// <summary>Pushed by the server immediately on connect.</summary>
    public sealed class HelloMessage
    {
        [JsonProperty("t")] public string T = MessageTypes.Hello;
        [JsonProperty("v")] public int Version = ProtocolConstants.Version;
        [JsonProperty("device")] public string Device;
        [JsonProperty("app")] public string App;
        [JsonProperty("appVersion")] public string AppVersion;
        [JsonProperty("unity")] public string UnityVersion;
        [JsonProperty("platform")] public string Platform;
        [JsonProperty("pid")] public int Pid;
        [JsonProperty("token_required")] public bool TokenRequired;
        /// <summary>Per-connection challenge nonce; present only when a token is required.</summary>
        [JsonProperty("nonce")] public string Nonce;

        public HelloMessage Clone() => (HelloMessage)MemberwiseClone();
    }

    public sealed class EvalOptions
    {
        [JsonProperty("timeoutMs")] public int TimeoutMs = 10000;
        [JsonProperty("maxResultChars")] public int MaxResultChars = 65536;
        [JsonProperty("scope")] public string Scope; // reserved: per-connection sessions
    }

    public sealed class EvalRequest
    {
        [JsonProperty("t")] public string T = MessageTypes.Eval;
        [JsonProperty("id")] public string Id;
        [JsonProperty("expr")] public string Expression;
        [JsonProperty("options")] public EvalOptions Options;
    }

    public sealed class ErrorInfo
    {
        [JsonProperty("kind")] public string Kind;
        [JsonProperty("message")] public string Message;
        [JsonProperty("position")] public int? Position;
        [JsonProperty("stack")] public string Stack;
    }

    public sealed class ResultMessage
    {
        [JsonProperty("t")] public string T = MessageTypes.Result;
        [JsonProperty("id")] public string Id;
        [JsonProperty("ok")] public bool Ok;
        [JsonProperty("hasReturn")] public bool HasReturn;
        [JsonProperty("result")] public string Result;
        [JsonProperty("resultType")] public string ResultType;
        [JsonProperty("elapsedMs")] public double ElapsedMs;
        [JsonProperty("error")] public ErrorInfo Error;
    }

    public sealed class PingMessage
    {
        [JsonProperty("t")] public string T = MessageTypes.Ping;
        [JsonProperty("id")] public string Id;
    }

    public sealed class PongMessage
    {
        [JsonProperty("t")] public string T = MessageTypes.Pong;
        [JsonProperty("id")] public string Id;
    }

    public sealed class AuthMessage
    {
        [JsonProperty("t")] public string T = MessageTypes.Auth;
        [JsonProperty("id")] public string Id;
        /// <summary>HMAC-SHA256(token, hello.nonce) as hex — the token itself is never sent.</summary>
        [JsonProperty("proof")] public string Proof;
    }

    public sealed class AuthResultMessage
    {
        [JsonProperty("t")] public string T = MessageTypes.AuthResult;
        [JsonProperty("id")] public string Id;
        [JsonProperty("ok")] public bool Ok;
        [JsonProperty("message")] public string Message;
    }

    public sealed class CompleteRequest
    {
        [JsonProperty("t")] public string T = MessageTypes.Complete;
        [JsonProperty("id")] public string Id;
        [JsonProperty("text")] public string Text;
        [JsonProperty("limit")] public int Limit = 50;
    }

    public sealed class CompletionItemDto
    {
        [JsonProperty("label")] public string Label;
        [JsonProperty("kind")] public string Kind;
        [JsonProperty("insert")] public string Insert;
    }

    public sealed class CompleteResultMessage
    {
        [JsonProperty("t")] public string T = MessageTypes.CompleteResult;
        [JsonProperty("id")] public string Id;
        [JsonProperty("items")] public System.Collections.Generic.List<CompletionItemDto> Items;
    }

    /// <summary>Start observing an expression: re-evaluated every intervalMs, pushed as sample events.</summary>
    public sealed class WatchRequest
    {
        [JsonProperty("t")] public string T = MessageTypes.Watch;
        [JsonProperty("id")] public string Id;
        [JsonProperty("expr")] public string Expression;
        [JsonProperty("intervalMs")] public int IntervalMs = 250;
        [JsonProperty("durationMs")] public int DurationMs = 5000;
    }

    public sealed class UnwatchRequest
    {
        [JsonProperty("t")] public string T = MessageTypes.Unwatch;
        [JsonProperty("id")] public string Id;
    }

    /// <summary>Server → client observation event; correlates to the watch id.</summary>
    public sealed class SampleMessage
    {
        [JsonProperty("t")] public string T = MessageTypes.Sample;
        [JsonProperty("id")] public string Id;
        [JsonProperty("seq")] public int Seq;
        [JsonProperty("ok")] public bool Ok;
        [JsonProperty("result")] public string Result;
        [JsonProperty("elapsedMs")] public double ElapsedMs;
        [JsonProperty("error")] public ErrorInfo Error;
        [JsonProperty("final")] public bool Final; // last sample (duration elapsed / unwatched)
    }

    public static class MessageSerializer
    {
        private static readonly JsonSerializerSettings s_settings = new JsonSerializerSettings
        {
            NullValueHandling = NullValueHandling.Ignore,
        };

        public static string Serialize(object message) => JsonConvert.SerializeObject(message, s_settings);

        public static string PeekType(string json)
        {
            var jo = JObject.Parse(json);
            return jo.Value<string>("t");
        }

        public static T Deserialize<T>(string json) => JsonConvert.DeserializeObject<T>(json, s_settings);
    }
}
