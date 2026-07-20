using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Threading.Tasks;
using Ecs.Feval.Completion;
using Ecs.Feval.Errors;
using Ecs.Feval.Pipeline;
using Ecs.Feval.Transport.Protocol;

namespace Ecs.Feval.Unity
{
    /// <summary>
    /// Main-thread job queue. Socket tasks enqueue eval/complete jobs; the host pumps
    /// <see cref="Pump"/> once per frame, which drains up to the dual budget (MaxEvalsPerFrame
    /// AND FrameBudgetMs — several cheap jobs may run in one frame, a slow one still can't
    /// stall two). Eval jobs that sat queued past their timeout are failed without running.
    /// </summary>
    public sealed class EvalScheduler
    {
        private sealed class WorkItem
        {
            public long EnqueuedAtMs;
            public int TimeoutMs;
            public Action<bool> Run; // arg: true when the queued-timeout already elapsed
        }

        private readonly EvaluationPipeline _pipeline;
        private readonly ConcurrentQueue<WorkItem> _queue = new ConcurrentQueue<WorkItem>();
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private CompletionProvider _completion;

        public int MaxEvalsPerFrame { get; set; } = 1;
        public float FrameBudgetMs { get; set; } = 4f;

        public EvalScheduler(EvaluationPipeline pipeline)
        {
            _pipeline = pipeline ?? throw new ArgumentNullException(nameof(pipeline));
        }

        /// <summary>Called from socket tasks (any thread).</summary>
        public Task<ResultMessage> Enqueue(EvalRequest request)
        {
            var tcs = new TaskCompletionSource<ResultMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
            var timeoutMs = request.Options?.TimeoutMs ?? 10000;
            _queue.Enqueue(new WorkItem
            {
                EnqueuedAtMs = _clock.ElapsedMilliseconds,
                TimeoutMs = timeoutMs,
                Run = expired =>
                {
                    if (expired)
                        tcs.TrySetResult(new ResultMessage
                        {
                            Id = request.Id,
                            Ok = false,
                            Error = new ErrorInfo
                            {
                                Kind = ErrorKinds.Timeout,
                                Message = $"request waited in the eval queue longer than its {timeoutMs} ms timeout",
                            },
                        });
                    else
                        tcs.TrySetResult(Execute(request, timeoutMs));
                },
            });
            return tcs.Task;
        }

        /// <summary>Completion runs on the main thread (it may evaluate the receiver expression).</summary>
        public Task<CompleteResultMessage> EnqueueComplete(CompleteRequest request)
        {
            var tcs = new TaskCompletionSource<CompleteResultMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
            _queue.Enqueue(new WorkItem
            {
                EnqueuedAtMs = _clock.ElapsedMilliseconds,
                TimeoutMs = 0, // completion is cheap and best-effort; never queue-timeout it
                Run = _ => tcs.TrySetResult(CompleteNow(request)),
            });
            return tcs.Task;
        }

        /// <summary>Called on the host main thread once per frame.</summary>
        public void Pump()
        {
            var executed = 0;
            var frameStart = _clock.ElapsedMilliseconds;

            while (executed < MaxEvalsPerFrame &&
                   _clock.ElapsedMilliseconds - frameStart < FrameBudgetMs &&
                   _queue.TryDequeue(out var item))
            {
                var expired = item.TimeoutMs > 0 && _clock.ElapsedMilliseconds - item.EnqueuedAtMs > item.TimeoutMs;
                item.Run(expired);
                executed++;
            }
        }

        private CompleteResultMessage CompleteNow(CompleteRequest request)
        {
            _completion ??= new CompletionProvider(_pipeline.Session);
            var items = new System.Collections.Generic.List<CompletionItemDto>();
            try
            {
                foreach (var item in _completion.Complete(request.Text ?? "", request.Limit))
                    items.Add(new CompletionItemDto
                    {
                        Label = item.Label,
                        Kind = item.Kind.ToString(),
                        Insert = item.Insert,
                    });
            }
            catch (Exception)
            {
                // completion is best-effort — a receiver that throws yields no items, not an error
            }
            return new CompleteResultMessage { Id = request.Id, Items = items };
        }

        private ResultMessage Execute(EvalRequest request, int timeoutMs)
        {
            var response = new ResultMessage { Id = request.Id };
            try
            {
                var result = _pipeline.Evaluate(request.Expression, new EvaluationOptions
                {
                    TimeoutMs = timeoutMs,
                });

                response.Ok = true;
                response.HasReturn = result.HasValue;
                response.ElapsedMs = result.ElapsedMs;
                if (result.HasValue)
                {
                    var text = result.Formatted ?? "";
                    var maxChars = request.Options?.MaxResultChars ?? 65536;
                    if (maxChars > 0 && text.Length > maxChars)
                        text = text.Substring(0, maxChars) + $"… [truncated, {text.Length} chars total]";
                    response.Result = text;
                    response.ResultType = result.Type?.FullName;
                }
            }
            catch (FevalParseException ex)
            {
                response.Ok = false;
                response.Error = ToErrorInfo(ex, ErrorKinds.SyntaxError);
            }
            catch (FevalBindException ex)
            {
                response.Ok = false;
                response.Error = ToErrorInfo(ex, ErrorKinds.BindError);
            }
            catch (FevalRuntimeException ex)
            {
                response.Ok = false;
                var kind = ex.Code == ErrorCodes.EvaluationTimeout ? ErrorKinds.Timeout : ErrorKinds.EvalError;
                response.Error = ToErrorInfo(ex, kind);
                response.Error.Stack = ex.InnerException?.StackTrace;
            }
            catch (Exception ex)
            {
                response.Ok = false;
                response.Error = new ErrorInfo
                {
                    Kind = ErrorKinds.Internal,
                    Message = $"{ex.GetType().Name}: {ex.Message}",
                    Stack = ex.StackTrace,
                };
            }
            return response;
        }

        private static ErrorInfo ToErrorInfo(FevalException ex, string kind) => new ErrorInfo
        {
            Kind = kind,
            Message = $"{ex.Code}: {ex.Message}",
            Position = ex.Span.Start,
        };
    }
}
