using System;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Praxis.Transport.Protocol;

namespace Praxis.Transport.Tcp
{
    /// <summary>
    /// Framed TCP eval server. Transport only: eval requests are handed to
    /// <see cref="EvalHandler"/> (the host schedules them onto its main thread);
    /// ping is answered inline on the socket task.
    /// </summary>
    public sealed class EvalServer : IDisposable
    {
        /// <summary>Host callback: runs an eval request and completes with the response.</summary>
        public delegate Task<ResultMessage> EvalHandler(EvalRequest request);

        /// <summary>Host callback: computes completion candidates (optional).</summary>
        public delegate Task<CompleteResultMessage> CompleteHandler(CompleteRequest request);

        private readonly TcpListener _listener;
        private readonly EvalHandler _handler;
        private readonly Func<HelloMessage> _helloFactory;
        private readonly string _token;
        private CompleteHandler _completeHandler;
        private readonly CancellationTokenSource _shutdown = new CancellationTokenSource();
        private readonly ConcurrentDictionary<Guid, TcpClient> _clients = new ConcurrentDictionary<Guid, TcpClient>();

        public int Port { get; }
        public bool IsListening { get; private set; }

        /// <summary>Raised for unexpected per-connection failures (informational).</summary>
        public event Action<Exception> OnConnectionError;

        /// <summary>When <paramref name="token"/> is non-empty, clients must send a matching auth message before eval.</summary>
        public EvalServer(IPAddress bindAddress, int port, EvalHandler handler, Func<HelloMessage> helloFactory,
            string token = null)
        {
            _listener = new TcpListener(bindAddress ?? IPAddress.Any, port);
            _handler = handler ?? throw new ArgumentNullException(nameof(handler));
            _helloFactory = helloFactory ?? throw new ArgumentNullException(nameof(helloFactory));
            _token = string.IsNullOrEmpty(token) ? null : token;
            Port = port;
        }

        /// <summary>Registers the optional completion handler; if unset, complete requests return no items.</summary>
        public void SetCompleteHandler(CompleteHandler handler) => _completeHandler = handler;

        public void Start()
        {
            _listener.Start();
            IsListening = true;
            _ = AcceptLoopAsync();
        }

        private async Task AcceptLoopAsync()
        {
            while (!_shutdown.IsCancellationRequested)
            {
                TcpClient client;
                try
                {
                    client = await _listener.AcceptTcpClientAsync().ConfigureAwait(false);
                }
                catch (Exception) when (_shutdown.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception ex)
                {
                    OnConnectionError?.Invoke(ex);
                    continue;
                }

                var id = Guid.NewGuid();
                _clients[id] = client;
                _ = ServeClientAsync(id, client);
            }
        }

        private async Task ServeClientAsync(Guid id, TcpClient client)
        {
            var watches = new ConcurrentDictionary<string, CancellationTokenSource>();
            try
            {
                client.NoDelay = true;
                var stream = client.GetStream();
                var writeLock = new SemaphoreSlim(1, 1);

                // per-connection challenge: the token itself never travels the wire
                var nonce = _token != null ? AuthCrypto.GenerateNonce() : null;
                var hello = _helloFactory().Clone();
                hello.Nonce = nonce;
                await SendAsync(stream, writeLock, MessageSerializer.Serialize(hello)).ConfigureAwait(false);

                var authenticated = _token == null;
                var authFailures = 0;

                while (!_shutdown.IsCancellationRequested)
                {
                    var json = await FrameCodec.ReadAsync(stream, _shutdown.Token).ConfigureAwait(false);
                    if (json == null)
                        return; // clean disconnect

                    var type = MessageSerializer.PeekType(json);

                    if (type == MessageTypes.Auth)
                    {
                        var auth = MessageSerializer.Deserialize<AuthMessage>(json);
                        var expected = AuthCrypto.ComputeProof(_token, nonce);
                        authenticated = _token != null && AuthCrypto.FixedTimeEquals(auth.Proof, expected);
                        await SendAsync(stream, writeLock, MessageSerializer.Serialize(new AuthResultMessage
                        {
                            Id = auth.Id,
                            Ok = authenticated,
                            Message = authenticated ? null : "invalid token",
                        })).ConfigureAwait(false);
                        if (!authenticated && ++authFailures >= 3)
                            return; // lockout: drop the connection after repeated failures
                        continue;
                    }

                    // ping is always allowed (liveness probing needs no auth); everything else gates
                    if (!authenticated && type != MessageTypes.Ping)
                    {
                        var denied = new ResultMessage
                        {
                            Id = MessageSerializer.Deserialize<EvalRequest>(json).Id,
                            Ok = false,
                            Error = new ErrorInfo { Kind = ErrorKinds.AuthRequired, Message = "authentication required: send an auth message with the token first" },
                        };
                        await SendAsync(stream, writeLock, MessageSerializer.Serialize(denied)).ConfigureAwait(false);
                        continue;
                    }

                    switch (type)
                    {
                        case MessageTypes.Ping:
                        {
                            var ping = MessageSerializer.Deserialize<PingMessage>(json);
                            await SendAsync(stream, writeLock,
                                MessageSerializer.Serialize(new PongMessage { Id = ping.Id })).ConfigureAwait(false);
                            break;
                        }
                        case MessageTypes.Eval:
                        {
                            var request = MessageSerializer.Deserialize<EvalRequest>(json);
                            // fire-and-forget so a slow eval doesn't block reading pings
                            _ = RunEvalAsync(stream, writeLock, request);
                            break;
                        }
                        case MessageTypes.Complete:
                        {
                            var request = MessageSerializer.Deserialize<CompleteRequest>(json);
                            _ = RunCompleteAsync(stream, writeLock, request);
                            break;
                        }
                        case MessageTypes.Watch:
                        {
                            var request = MessageSerializer.Deserialize<WatchRequest>(json);
                            var cts = CancellationTokenSource.CreateLinkedTokenSource(_shutdown.Token);
                            watches[request.Id] = cts;
                            _ = RunWatchLoopAsync(stream, writeLock, request, cts.Token,
                                () => watches.TryRemove(request.Id, out _));
                            break;
                        }
                        case MessageTypes.Unwatch:
                        {
                            var request = MessageSerializer.Deserialize<UnwatchRequest>(json);
                            if (watches.TryRemove(request.Id, out var cts))
                                cts.Cancel();
                            break;
                        }
                        default:
                        {
                            var error = new ResultMessage
                            {
                                Ok = false,
                                Error = new ErrorInfo
                                {
                                    Kind = ErrorKinds.Internal,
                                    Message = $"unknown message type '{type}' (protocol v{ProtocolConstants.Version})",
                                },
                            };
                            await SendAsync(stream, writeLock, MessageSerializer.Serialize(error)).ConfigureAwait(false);
                            break;
                        }
                    }
                }
            }
            catch (Exception ex) when (!(ex is OperationCanceledException))
            {
                OnConnectionError?.Invoke(ex);
            }
            finally
            {
                foreach (var cts in watches.Values)
                    try { cts.Cancel(); } catch { /* disposed */ }
                _clients.TryRemove(id, out _);
                try { client.Close(); } catch { /* already closed */ }
            }
        }

        /// <summary>
        /// Periodically re-evaluates the watched expression (reusing the eval handler, so it
        /// runs on the host main thread) and pushes sample events until the duration elapses,
        /// the client unwatches, or the connection drops. A final sample marks the end.
        /// </summary>
        private async Task RunWatchLoopAsync(System.IO.Stream stream, SemaphoreSlim writeLock,
            WatchRequest request, CancellationToken cancel, Action onDone)
        {
            var interval = Math.Max(50, request.IntervalMs);
            var deadline = DateTime.UtcNow.AddMilliseconds(Math.Max(interval, request.DurationMs));
            var seq = 0;
            try
            {
                while (!cancel.IsCancellationRequested)
                {
                    var isFinal = DateTime.UtcNow >= deadline;
                    var evalResult = await _handler(new EvalRequest
                    {
                        Id = request.Id + ":" + seq,
                        Expression = request.Expression,
                        Options = new EvalOptions { TimeoutMs = interval },
                    }).ConfigureAwait(false);

                    var sample = new SampleMessage
                    {
                        Id = request.Id,
                        Seq = seq++,
                        Ok = evalResult.Ok,
                        Result = evalResult.Result,
                        ElapsedMs = evalResult.ElapsedMs,
                        Error = evalResult.Error,
                        Final = isFinal,
                    };
                    await SendAsync(stream, writeLock, MessageSerializer.Serialize(sample)).ConfigureAwait(false);
                    if (isFinal)
                        break;

                    try { await Task.Delay(interval, cancel).ConfigureAwait(false); }
                    catch (OperationCanceledException)
                    {
                        // unwatched — send a final marker so the client's collector completes
                        await SendAsync(stream, writeLock, MessageSerializer.Serialize(new SampleMessage
                        {
                            Id = request.Id, Seq = seq, Ok = true, Final = true,
                        })).ConfigureAwait(false);
                        break;
                    }
                }
            }
            catch (Exception ex) when (!(ex is OperationCanceledException))
            {
                OnConnectionError?.Invoke(ex);
            }
            finally
            {
                onDone();
            }
        }

        private async Task RunEvalAsync(System.IO.Stream stream, SemaphoreSlim writeLock, EvalRequest request)
        {
            ResultMessage response;
            try
            {
                response = await _handler(request).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                response = new ResultMessage
                {
                    Id = request.Id,
                    Ok = false,
                    Error = new ErrorInfo { Kind = ErrorKinds.Internal, Message = ex.Message, Stack = ex.StackTrace },
                };
            }

            try
            {
                await SendAsync(stream, writeLock, MessageSerializer.Serialize(response)).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                OnConnectionError?.Invoke(ex);
            }
        }

        private async Task RunCompleteAsync(System.IO.Stream stream, SemaphoreSlim writeLock, CompleteRequest request)
        {
            CompleteResultMessage response;
            try
            {
                response = _completeHandler != null
                    ? await _completeHandler(request).ConfigureAwait(false)
                    : new CompleteResultMessage { Id = request.Id, Items = new System.Collections.Generic.List<CompletionItemDto>() };
            }
            catch (Exception)
            {
                response = new CompleteResultMessage { Id = request.Id, Items = new System.Collections.Generic.List<CompletionItemDto>() };
            }

            try
            {
                await SendAsync(stream, writeLock, MessageSerializer.Serialize(response)).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                OnConnectionError?.Invoke(ex);
            }
        }

        private static async Task SendAsync(System.IO.Stream stream, SemaphoreSlim writeLock, string json)
        {
            await writeLock.WaitAsync().ConfigureAwait(false);
            try
            {
                await FrameCodec.WriteAsync(stream, json).ConfigureAwait(false);
            }
            finally
            {
                writeLock.Release();
            }
        }

        public void Dispose()
        {
            _shutdown.Cancel();
            IsListening = false;
            try { _listener.Stop(); } catch { /* already stopped */ }
            foreach (var client in _clients.Values)
                try { client.Close(); } catch { /* already closed */ }
            _clients.Clear();
        }
    }
}
