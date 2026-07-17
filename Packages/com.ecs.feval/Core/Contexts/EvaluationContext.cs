using System;
using System.Diagnostics;
using System.Threading;
using Ecs.Feval.Errors;
using Ecs.Feval.Text;

namespace Ecs.Feval.Contexts
{
    /// <summary>
    /// Per-evaluation transient state: the source text, timeout budget, cancellation,
    /// and the iteration counter that guards loops against freezing the host main thread.
    /// </summary>
    public sealed class EvaluationContext
    {
        public SessionContext Session { get; }
        public SourceText Source { get; }
        public CancellationToken Cancellation { get; }

        private readonly Stopwatch _stopwatch;
        private readonly long _timeoutMs;
        private long _iterations;

        /// <summary>Maximum loop iterations per evaluation (all loops combined).</summary>
        public long IterationLimit { get; }

        public EvaluationContext(SessionContext session, SourceText source,
            long timeoutMs = 0, long iterationLimit = 100_000, CancellationToken cancellation = default)
        {
            Session = session;
            Source = source;
            Cancellation = cancellation;
            IterationLimit = iterationLimit;
            _timeoutMs = timeoutMs;
            _stopwatch = Stopwatch.StartNew();
        }

        public double ElapsedMs => _stopwatch.Elapsed.TotalMilliseconds;

        /// <summary>Called once per loop iteration; throws when a budget is exhausted.</summary>
        public void OnIteration(TextSpan loopSpan)
        {
            _iterations++;
            if (IterationLimit > 0 && _iterations > IterationLimit)
                throw new FevalRuntimeException(ErrorCodes.IterationLimitExceeded,
                    $"loop exceeded the iteration limit ({IterationLimit}); raise EvaluationOptions.IterationLimit if intentional",
                    loopSpan);
            if ((_iterations & 0x3FF) == 0)
                CheckBudget(loopSpan);
        }

        public void CheckBudget(TextSpan span)
        {
            if (Cancellation.IsCancellationRequested)
                throw new FevalRuntimeException(ErrorCodes.EvaluationTimeout, "evaluation was cancelled", span);
            if (_timeoutMs > 0 && _stopwatch.ElapsedMilliseconds > _timeoutMs)
                throw new FevalRuntimeException(ErrorCodes.EvaluationTimeout,
                    $"evaluation exceeded the {_timeoutMs} ms timeout", span);
        }
    }
}
