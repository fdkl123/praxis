using System;
using System.IO;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using Praxis.Transport.Protocol;
using Praxis.Transport.Tcp;
using NUnit.Framework;

namespace Praxis.Tests
{
    /// <summary>Wire framing + full loopback server/client round trips (no Unity needed).</summary>
    public sealed class TransportTests
    {
        // ---------------------------------------------------------------- framing

        [Test]
        public void Frame_RoundTrip()
        {
            var stream = new MemoryStream();
            FrameCodec.WriteAsync(stream, "{\"t\":\"ping\"}").GetAwaiter().GetResult();
            stream.Position = 0;
            Assert.AreEqual("{\"t\":\"ping\"}", FrameCodec.ReadAsync(stream).GetAwaiter().GetResult());
        }

        [Test]
        public void Frame_MultipleSequentialFrames()
        {
            var stream = new MemoryStream();
            FrameCodec.WriteAsync(stream, "first").GetAwaiter().GetResult();
            FrameCodec.WriteAsync(stream, "第二帧").GetAwaiter().GetResult();
            stream.Position = 0;
            Assert.AreEqual("first", FrameCodec.ReadAsync(stream).GetAwaiter().GetResult());
            Assert.AreEqual("第二帧", FrameCodec.ReadAsync(stream).GetAwaiter().GetResult());
            Assert.IsNull(FrameCodec.ReadAsync(stream).GetAwaiter().GetResult()); // clean EOF
        }

        [Test]
        public void Frame_OneMegabytePayload()
        {
            // the old protocol corrupted large results — framing must not
            var payload = new string('x', 1024 * 1024);
            var stream = new MemoryStream();
            FrameCodec.WriteAsync(stream, payload).GetAwaiter().GetResult();
            stream.Position = 0;
            var read = FrameCodec.ReadAsync(stream).GetAwaiter().GetResult();
            Assert.AreEqual(payload.Length, read.Length);
            Assert.AreEqual(payload, read);
        }

        [Test]
        public void Frame_RejectsOversize()
        {
            var payload = new string('x', ProtocolConstants.MaxFrameLength + 1);
            Assert.Throws<InvalidOperationException>(() => FrameCodec.Encode(payload));
        }

        [Test]
        public void Frame_TruncatedPayload_Throws()
        {
            var stream = new MemoryStream();
            FrameCodec.WriteAsync(stream, "hello world").GetAwaiter().GetResult();
            var truncated = new MemoryStream(stream.ToArray(), 0, (int)stream.Length - 3);
            Assert.Throws<IOException>(() =>
                FrameCodec.ReadAsync(truncated).GetAwaiter().GetResult());
        }

        // ---------------------------------------------------------------- loopback

        private static EvalServer StartEchoServer(out int port)
        {
            EvalServer server = null;
            // retry a few ports to avoid collisions in CI
            for (var candidate = 19977; candidate < 19997; candidate++)
            {
                try
                {
                    server = new EvalServer(IPAddress.Loopback, candidate,
                        request => Task.FromResult(new ResultMessage
                        {
                            Id = request.Id,
                            Ok = true,
                            HasReturn = true,
                            Result = "echo:" + request.Expression,
                            ResultType = "System.String",
                        }),
                        () => new HelloMessage { Device = "test", App = "loopback", Platform = "Test" });
                    server.Start();
                    port = candidate;
                    return server;
                }
                catch (Exception)
                {
                    server?.Dispose();
                }
            }
            throw new InvalidOperationException("no free port for loopback test");
        }

        [Test]
        public void Loopback_HelloAndEval()
        {
            using var server = StartEchoServer(out var port);
            using var client = new PraxisClient();
            client.ConnectAsync("127.0.0.1", port).GetAwaiter().GetResult();

            Assert.AreEqual("loopback", client.ServerHello.App);
            Assert.AreEqual(ProtocolConstants.Version, client.ServerHello.Version);

            var result = client.EvaluateAsync("1+1").GetAwaiter().GetResult();
            Assert.IsTrue(result.Ok);
            Assert.AreEqual("echo:1+1", result.Result);
        }

        [Test]
        public void Loopback_Ping()
        {
            using var server = StartEchoServer(out var port);
            using var client = new PraxisClient();
            client.ConnectAsync("127.0.0.1", port).GetAwaiter().GetResult();
            Assert.IsTrue(client.PingAsync().GetAwaiter().GetResult());
        }

        [Test]
        public void Loopback_LargeResult()
        {
            var big = new string('y', 512 * 1024);
            using var server = new ServerScope(request => Task.FromResult(new ResultMessage
            {
                Id = request.Id,
                Ok = true,
                HasReturn = true,
                Result = big,
            }));
            using var client = new PraxisClient();
            client.ConnectAsync("127.0.0.1", server.Port).GetAwaiter().GetResult();
            var result = client.EvaluateAsync("big", timeoutMs: 15000).GetAwaiter().GetResult();
            Assert.AreEqual(big.Length, result.Result.Length);
        }

        [Test]
        public void Loopback_ConcurrentRequests_CorrelateById()
        {
            using var server = new ServerScope(async request =>
            {
                if (request.Expression == "slow")
                    await Task.Delay(200);
                return new ResultMessage { Id = request.Id, Ok = true, HasReturn = true, Result = request.Expression };
            });
            using var client = new PraxisClient();
            client.ConnectAsync("127.0.0.1", server.Port).GetAwaiter().GetResult();

            var slow = client.EvaluateAsync("slow", timeoutMs: 5000);
            var fast = client.EvaluateAsync("fast", timeoutMs: 5000);
            Task.WaitAll(slow, fast);
            Assert.AreEqual("slow", slow.Result.Result);
            Assert.AreEqual("fast", fast.Result.Result);
        }

        private sealed class ServerScope : IDisposable
        {
            public int Port { get; }
            public EvalServer Server => _server;
            private readonly EvalServer _server;

            public ServerScope(EvalServer.EvalHandler handler, string token = null)
            {
                for (var candidate = 20077; candidate < 20097; candidate++)
                {
                    try
                    {
                        _server = new EvalServer(IPAddress.Loopback, candidate, handler,
                            () => new HelloMessage { Device = "test", App = "scope", Platform = "Test",
                                TokenRequired = !string.IsNullOrEmpty(token) },
                            token);
                        _server.Start();
                        Port = candidate;
                        return;
                    }
                    catch (Exception)
                    {
                        _server?.Dispose();
                        _server = null;
                    }
                }
                throw new InvalidOperationException("no free port");
            }

            public void Dispose() => _server?.Dispose();
        }

        // ---------------------------------------------------------------- token auth

        private static ResultMessage EchoOk(EvalRequest r) => new ResultMessage
        {
            Id = r.Id, Ok = true, HasReturn = true, Result = "ok:" + r.Expression,
        };

        [Test]
        public void Auth_CorrectToken_Succeeds()
        {
            using var server = new ServerScope(r => Task.FromResult(EchoOk(r)), token: "secret");
            using var client = new PraxisClient();
            client.ConnectAsync("127.0.0.1", server.Port, token: "secret").GetAwaiter().GetResult();
            Assert.IsTrue(client.ServerHello.TokenRequired);
            var result = client.EvaluateAsync("1").GetAwaiter().GetResult();
            Assert.IsTrue(result.Ok);
        }

        [Test]
        public void Auth_WrongToken_ConnectThrows()
        {
            using var server = new ServerScope(r => Task.FromResult(EchoOk(r)), token: "secret");
            using var client = new PraxisClient();
            var ex = Assert.Throws<IOException>(() =>
                client.ConnectAsync("127.0.0.1", server.Port, token: "wrong").GetAwaiter().GetResult());
            StringAssert.Contains("authentication failed", ex.Message);
        }

        [Test]
        public void Auth_MissingToken_ConnectThrows()
        {
            using var server = new ServerScope(r => Task.FromResult(EchoOk(r)), token: "secret");
            using var client = new PraxisClient();
            Assert.Throws<IOException>(() =>
                client.ConnectAsync("127.0.0.1", server.Port).GetAwaiter().GetResult());
        }

        // ---------------------------------------------------------------- complete op

        [Test]
        public void Complete_RoundTrip()
        {
            using var server = new ServerScope(r => Task.FromResult(EchoOk(r)));
            server.Server.SetCompleteHandler(req => Task.FromResult(new CompleteResultMessage
            {
                Id = req.Id,
                Items = new System.Collections.Generic.List<CompletionItemDto>
                {
                    new CompletionItemDto { Label = "health", Kind = "Field", Insert = "health" },
                    new CompletionItemDto { Label = "Heal", Kind = "Method", Insert = "Heal(" },
                },
            }));
            using var client = new PraxisClient();
            client.ConnectAsync("127.0.0.1", server.Port).GetAwaiter().GetResult();

            var result = client.CompleteAsync("player.hea").GetAwaiter().GetResult();
            Assert.AreEqual(2, result.Items.Count);
            Assert.AreEqual("health", result.Items[0].Label);
            Assert.AreEqual("Heal(", result.Items[1].Insert);
        }

        [Test]
        public void Complete_NoHandler_ReturnsEmpty()
        {
            using var server = new ServerScope(r => Task.FromResult(EchoOk(r)));
            using var client = new PraxisClient();
            client.ConnectAsync("127.0.0.1", server.Port).GetAwaiter().GetResult();
            var result = client.CompleteAsync("x.").GetAwaiter().GetResult();
            Assert.IsEmpty(result.Items);
        }

        // ---------------------------------------------------------------- watch/observe

        [Test]
        public void Watch_StreamsSamplesThenFinal()
        {
            var counter = 0;
            using var server = new ServerScope(r => Task.FromResult(new ResultMessage
            {
                Id = r.Id, Ok = true, HasReturn = true, Result = (counter++).ToString(),
            }));
            using var client = new PraxisClient();
            client.ConnectAsync("127.0.0.1", server.Port).GetAwaiter().GetResult();

            var samples = client.WatchAsync("counter", intervalMs: 60, durationMs: 240).GetAwaiter().GetResult();
            Assert.GreaterOrEqual(samples.Count, 3, "expected several samples over the window");
            Assert.IsTrue(samples[samples.Count - 1].Final, "last sample must be marked final");
            Assert.IsTrue(samples.TrueForAll(s => s.Ok));
        }

        [Test]
        public void Auth_EvalBeforeAuth_Denied()
        {
            using var server = new ServerScope(r => Task.FromResult(EchoOk(r)), token: "secret");
            // hand-drive a raw client that skips auth: connect, read hello, send eval
            using var tcp = new System.Net.Sockets.TcpClient();
            tcp.Connect("127.0.0.1", server.Port);
            var stream = tcp.GetStream();
            FrameCodec.ReadAsync(stream).GetAwaiter().GetResult(); // hello
            FrameCodec.WriteAsync(stream, MessageSerializer.Serialize(
                new EvalRequest { Id = "x", Expression = "1" })).GetAwaiter().GetResult();
            var reply = FrameCodec.ReadAsync(stream).GetAwaiter().GetResult();
            var result = MessageSerializer.Deserialize<ResultMessage>(reply);
            Assert.IsFalse(result.Ok);
            Assert.AreEqual(ErrorKinds.AuthRequired, result.Error.Kind);
        }

        // ---------------------------------------------------------------- challenge-response

        [Test]
        public void Auth_HelloCarriesNonce_WhenTokenRequired()
        {
            using var server = new ServerScope(r => Task.FromResult(EchoOk(r)), token: "secret");
            using var tcp = new System.Net.Sockets.TcpClient();
            tcp.Connect("127.0.0.1", server.Port);
            var hello = MessageSerializer.Deserialize<HelloMessage>(
                FrameCodec.ReadAsync(tcp.GetStream()).GetAwaiter().GetResult());
            Assert.IsTrue(hello.TokenRequired);
            Assert.IsFalse(string.IsNullOrEmpty(hello.Nonce), "challenge nonce must be present");
        }

        [Test]
        public void Auth_TokenNeverTravelsWire()
        {
            const string token = "super-secret-token";
            using var server = new ServerScope(r => Task.FromResult(EchoOk(r)), token: token);
            using var tcp = new System.Net.Sockets.TcpClient();
            tcp.Connect("127.0.0.1", server.Port);
            var stream = tcp.GetStream();
            var hello = MessageSerializer.Deserialize<HelloMessage>(
                FrameCodec.ReadAsync(stream).GetAwaiter().GetResult());

            var proof = AuthCrypto.ComputeProof(token, hello.Nonce);
            var authJson = MessageSerializer.Serialize(new AuthMessage { Id = "a", Proof = proof });
            Assert.IsFalse(authJson.Contains(token), "the auth message must not contain the raw token");

            FrameCodec.WriteAsync(stream, authJson).GetAwaiter().GetResult();
            var authResult = MessageSerializer.Deserialize<AuthResultMessage>(
                FrameCodec.ReadAsync(stream).GetAwaiter().GetResult());
            Assert.IsTrue(authResult.Ok);
        }

        [Test]
        public void Auth_ProofIsNonceBound_NoReplayAcrossConnections()
        {
            const string token = "secret";
            using var server = new ServerScope(r => Task.FromResult(EchoOk(r)), token: token);

            string StealProof()
            {
                using var tcp = new System.Net.Sockets.TcpClient();
                tcp.Connect("127.0.0.1", server.Port);
                var hello = MessageSerializer.Deserialize<HelloMessage>(
                    FrameCodec.ReadAsync(tcp.GetStream()).GetAwaiter().GetResult());
                return AuthCrypto.ComputeProof(token, hello.Nonce);
            }

            // a proof captured from one connection must not authenticate a fresh one
            var stolen = StealProof();
            using var tcp2 = new System.Net.Sockets.TcpClient();
            tcp2.Connect("127.0.0.1", server.Port);
            var stream = tcp2.GetStream();
            var hello2 = MessageSerializer.Deserialize<HelloMessage>(
                FrameCodec.ReadAsync(stream).GetAwaiter().GetResult());
            Assert.AreNotEqual(stolen, AuthCrypto.ComputeProof(token, hello2.Nonce),
                "each connection issues a distinct nonce, so proofs differ");

            FrameCodec.WriteAsync(stream, MessageSerializer.Serialize(
                new AuthMessage { Id = "a", Proof = stolen })).GetAwaiter().GetResult();
            var replayResult = MessageSerializer.Deserialize<AuthResultMessage>(
                FrameCodec.ReadAsync(stream).GetAwaiter().GetResult());
            Assert.IsFalse(replayResult.Ok, "a stolen proof bound to another nonce must be rejected");
        }

        [Test]
        public void Auth_ThreeFailures_DropsConnection()
        {
            using var server = new ServerScope(r => Task.FromResult(EchoOk(r)), token: "secret");
            using var tcp = new System.Net.Sockets.TcpClient();
            tcp.Connect("127.0.0.1", server.Port);
            var stream = tcp.GetStream();
            FrameCodec.ReadAsync(stream).GetAwaiter().GetResult(); // hello

            for (var attempt = 0; attempt < 3; attempt++)
            {
                FrameCodec.WriteAsync(stream, MessageSerializer.Serialize(
                    new AuthMessage { Id = attempt.ToString(), Proof = "deadbeef" })).GetAwaiter().GetResult();
                var reply = MessageSerializer.Deserialize<AuthResultMessage>(
                    FrameCodec.ReadAsync(stream).GetAwaiter().GetResult());
                Assert.IsFalse(reply.Ok);
            }

            // after the third failure the server drops the socket → next read hits clean EOF
            Assert.IsNull(FrameCodec.ReadAsync(stream).GetAwaiter().GetResult(),
                "connection must be closed after the lockout threshold");
        }

        // ---------------------------------------------------------------- AuthCrypto primitives

        [Test]
        public void AuthCrypto_NonceIsUniqueAndHex()
        {
            var a = AuthCrypto.GenerateNonce();
            var b = AuthCrypto.GenerateNonce();
            Assert.AreNotEqual(a, b, "nonces must not repeat");
            Assert.AreEqual(32, a.Length, "128-bit nonce = 32 hex chars");
            StringAssert.IsMatch("^[0-9a-f]+$", a);
        }

        [Test]
        public void AuthCrypto_ProofIsDeterministic_AndTokenSensitive()
        {
            Assert.AreEqual(
                AuthCrypto.ComputeProof("t", "nonce"),
                AuthCrypto.ComputeProof("t", "nonce"));
            Assert.AreNotEqual(
                AuthCrypto.ComputeProof("t1", "nonce"),
                AuthCrypto.ComputeProof("t2", "nonce"));
            Assert.AreNotEqual(
                AuthCrypto.ComputeProof("t", "nonce1"),
                AuthCrypto.ComputeProof("t", "nonce2"));
        }

        [Test]
        public void AuthCrypto_FixedTimeEquals()
        {
            Assert.IsTrue(AuthCrypto.FixedTimeEquals("abc", "abc"));
            Assert.IsFalse(AuthCrypto.FixedTimeEquals("abc", "abd"));
            Assert.IsFalse(AuthCrypto.FixedTimeEquals("abc", "abcd"));
            Assert.IsFalse(AuthCrypto.FixedTimeEquals(null, "abc"));
            Assert.IsFalse(AuthCrypto.FixedTimeEquals("abc", null));
        }
    }
}
