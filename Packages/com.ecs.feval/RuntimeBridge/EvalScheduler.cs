using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Threading.Tasks;
using Ecs.Feval.Errors;
using Ecs.Feval.Pipeline;
using Ecs.Feval.Transport.Protocol;

namespace Ecs.Feval.Unity
{
    /// <summary>
    /// Main-thread eval queue. Socket tasks enqueue requests; the host pumps
    /// <see cref="Pump"/> once per frame, which drains items under the dual budget
    /// (MaxEvalsPerFrame AND FrameBudgetMs — several cheap evals may run in one frame,
    /// a slow one still can't stall two). Requests that sat queued past their timeout
    /// are answered with a Timeout error without evaluating.
    /// </summary>
    public sealed class EvalScheduler
    {
        private sealed class WorkItem
        {
            public EvalRequest Request;
            public TaskCompletionSource<ResultMessage> Completion;
            public long EnqueuedAtMs;
        }

        private readonly EvaluationPipeline _pipeline;
        private readonly ConcurrentQueue<WorkItem> _queue = new ConcurrentQueue<WorkItem>();
        private readonly Stopwatch _clock = Stopwatch.StartNew();

        public int MaxEvalsPerFrame { get; set; } = 1;
        public float FrameBudgetMs { get; set; } = 4f;

        public EvalScheduler(EvaluationPipeline pipeline)
        {
            _pipeline = pipeline ?? throw new ArgumentNullException(nameof(pipeline));
        }

        /// <summary>Called from socket tasks (any thread).</summary>
        public Task<ResultMessage> Enqueue(EvalRequest request)
        {
            var item = new WorkItem
            {
                Request = request,
                Completion = new TaskCompletionSource<ResultMessage>(TaskCreationOptions.RunContinuationsAsynchronously),
                EnqueuedAtMs = _clock.ElapsedMilliseconds,
            };
            _queue.Enqueue(item);
            return item.Completion.Task;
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
                var timeoutMs = item.Request.Options?.TimeoutMs ?? 10000;
                if (timeoutMs > 0 && _clock.ElapsedMilliseconds - item.EnqueuedAtMs > timeoutMs)
                {
                    item.Completion.TrySetResult(new ResultMessage
                    {
                        Id = item.Request.Id,
                        Ok = false,
                        Error = new ErrorInfo
                        {
                            Kind = ErrorKinds.Timeout,
                            Message = $"request waited in the eval queue longer than its {timeoutMs} ms timeout",
                        },
                    });
                    continue;
                }

                item.Completion.TrySetResult(Execute(item.Request, timeoutMs));
                executed++;
            }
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
