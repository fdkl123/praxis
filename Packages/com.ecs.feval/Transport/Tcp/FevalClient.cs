using System;
using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Ecs.Feval.Transport.Protocol;

namespace Ecs.Feval.Transport.Tcp
{
    /// <summary>
    /// Framed TCP eval client, shared by the CLI, the Editor window's remote mode, and the
    /// MCP server. Request/response correlation is by id; timeouts are enforced client-side.
    /// </summary>
    public sealed class FevalClient : IDisposable
    {
        private TcpClient _tcp;
        private System.IO.Stream _stream;
        private readonly SemaphoreSlim _writeLock = new SemaphoreSlim(1, 1);
        private readonly ConcurrentDictionary<string, TaskCompletionSource<ResultMessage>> _pending =
            new ConcurrentDictionary<string, TaskCompletionSource<ResultMessage>>();
        private readonly CancellationTokenSource _shutdown = new CancellationTokenSource();
        private int _nextId;

        public HelloMessage ServerHello { get; private set; }
        public bool IsConnected => _tcp?.Connected == true;

        public event Action<Exception> OnConnectionLost;

        public async Task ConnectAsync(string host, int port, int timeoutMs = 5000)
        {
            _tcp = new TcpClient { NoDelay = true };

            using (var timeoutCts = new CancellationTokenSource(timeoutMs))
            {
                var connectTask = _tcp.ConnectAsync(host, port);
                var completed = await Task.WhenAny(connectTask, Task.Delay(timeoutMs, timeoutCts.Token))
                    .ConfigureAwait(false);
                if (completed != connectTask)
                    throw new TimeoutException($"connecting to {host}:{port} timed out after {timeoutMs} ms");
                await connectTask.ConfigureAwait(false); // propagate connect errors
            }

            _stream = _tcp.GetStream();

            // server pushes hello first
            var helloJson = await FrameCodec.ReadAsync(_stream, _shutdown.Token).ConfigureAwait(false);
            if (helloJson == null || MessageSerializer.PeekType(helloJson) != MessageTypes.Hello)
                throw new System.IO.IOException("server did not send a hello frame — not a feval2 endpoint?");
            ServerHello = MessageSerializer.Deserialize<HelloMessage>(helloJson);
            if (ServerHello.Version != ProtocolConstants.Version)
                throw new System.IO.IOException(
                    $"protocol version mismatch: server v{ServerHello.Version}, client v{ProtocolConstants.Version} — update the older side");

            _ = ReadLoopAsync();
        }

        private async Task ReadLoopAsync()
        {
            try
            {
                while (!_shutdown.IsCancellationRequested)
                {
                    var json = await FrameCodec.ReadAsync(_stream, _shutdown.Token).ConfigureAwait(false);
                    if (json == null)
                        break;

                    var type = MessageSerializer.PeekType(json);
                    switch (type)
                    {
                        case MessageTypes.Result:
                        {
                            var result = MessageSerializer.Deserialize<ResultMessage>(json);
                            if (result.Id != null && _pending.TryRemove(result.Id, out var tcs))
                                tcs.TrySetResult(result);
                            break;
                        }
                        case MessageTypes.Pong:
                        {
                            var pong = MessageSerializer.Deserialize<PongMessage>(json);
                            if (pong.Id != null && _pending.TryRemove(pong.Id, out var tcs))
                                tcs.TrySetResult(new ResultMessage { Id = pong.Id, Ok = true });
                            break;
                        }
                        // log / other events arrive with later milestones
                    }
                }
            }
            catch (Exception ex) when (!_shutdown.IsCancellationRequested)
            {
                OnConnectionLost?.Invoke(ex);
            }
            finally
            {
                FailAllPending(new System.IO.IOException("connection closed"));
            }
        }

        private void FailAllPending(Exception reason)
        {
            foreach (var key in _pending.Keys)
                if (_pending.TryRemove(key, out var tcs))
                    tcs.TrySetException(reason);
        }

        /// <summary>Evaluates one expression; throws TimeoutException when the deadline passes.</summary>
        public async Task<ResultMessage> EvaluateAsync(string expression, int timeoutMs = 10000)
        {
            var id = "c" + Interlocked.Increment(ref _nextId);
            var request = new EvalRequest
            {
                Id = id,
                Expression = expression,
                Options = new EvalOptions { TimeoutMs = timeoutMs },
            };
            return await SendAndWaitAsync(id, MessageSerializer.Serialize(request), timeoutMs).ConfigureAwait(false);
        }

        public async Task<bool> PingAsync(int timeoutMs = 3000)
        {
            var id = "p" + Interlocked.Increment(ref _nextId);
            try
            {
                var result = await SendAndWaitAsync(id,
                    MessageSerializer.Serialize(new PingMessage { Id = id }), timeoutMs).ConfigureAwait(false);
                return result.Ok;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private async Task<ResultMessage> SendAndWaitAsync(string id, string json, int timeoutMs)
        {
            var tcs = new TaskCompletionSource<ResultMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
            _pending[id] = tcs;

            await _writeLock.WaitAsync().ConfigureAwait(false);
            try
            {
                await FrameCodec.WriteAsync(_stream, json, _shutdown.Token).ConfigureAwait(false);
            }
            finally
            {
                _writeLock.Release();
            }

            var completed = await Task.WhenAny(tcs.Task, Task.Delay(timeoutMs)).ConfigureAwait(false);
            if (completed != tcs.Task)
            {
                _pending.TryRemove(id, out _);
                throw new TimeoutException($"request {id} timed out after {timeoutMs} ms");
            }
            return await tcs.Task.ConfigureAwait(false);
        }

        public void Dispose()
        {
            _shutdown.Cancel();
            FailAllPending(new ObjectDisposedException(nameof(FevalClient)));
            try { _stream?.Dispose(); } catch { /* already closed */ }
            try { _tcp?.Close(); } catch { /* already closed */ }
        }
    }
}
