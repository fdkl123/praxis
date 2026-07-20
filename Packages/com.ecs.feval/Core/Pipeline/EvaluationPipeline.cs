using System;
using System.Collections.Generic;
using Ecs.Feval.Contexts;
using Ecs.Feval.Evaluation;
using Ecs.Feval.Syntax;
using Ecs.Feval.Text;

namespace Ecs.Feval.Pipeline
{
    /// <summary>Options for one evaluation run.</summary>
    public sealed class EvaluationOptions
    {
        public long TimeoutMs = 0;
        public long IterationLimit = 100_000;
        public System.Threading.CancellationToken Cancellation = default;

        public static readonly EvaluationOptions Default = new EvaluationOptions();
    }

    /// <summary>Mutable carrier flowing through the pipeline stages.</summary>
    public sealed class PipelineData
    {
        public string Input;
        public SourceText Source;
        public SubmissionSyntax Syntax;
        public SessionContext Session;
        public EvaluationOptions Options;
        public EvaluationContext Evaluation;
        public EvaluationResult Result;
    }

    /// <summary>One middleware link. Stages may transform input, syntax, or the result.</summary>
    public interface IPipelineStage
    {
        string Name { get; }
        void Run(PipelineData data);
    }

    /// <summary>
    /// The execution spine: Preprocess → Parse (AST-cached) → Bind → Optimize → Execute →
    /// Format. Hosts insert plugins (macro/alias expansion, telemetry, tracing, AI rewrite)
    /// without touching the evaluator. Bind/Optimize are identity placeholders today —
    /// their slots (and cache keying by TypeContext.Version) exist from day one.
    /// </summary>
    public sealed class EvaluationPipeline
    {
        private readonly List<IPipelineStage> _preprocessors = new List<IPipelineStage>();
        private readonly List<IPipelineStage> _postprocessors = new List<IPipelineStage>();
        private readonly AstCache _astCache = new AstCache();

        public SessionContext Session { get; }

        public EvaluationPipeline(SessionContext session)
        {
            Session = session ?? throw new ArgumentNullException(nameof(session));
            _preprocessors.Add(new AliasStage()); // no-op until the session defines aliases
        }

        /// <summary>Inserts a preprocessing plugin (runs on raw input, e.g. alias/macro expansion).</summary>
        public void AddPreprocessor(IPipelineStage stage) => _preprocessors.Add(stage);

        /// <summary>Inserts a postprocessing plugin (runs on the result, e.g. telemetry).</summary>
        public void AddPostprocessor(IPipelineStage stage) => _postprocessors.Add(stage);

        public EvaluationResult Evaluate(string input, EvaluationOptions options = null)
        {
            var data = new PipelineData
            {
                Input = input ?? string.Empty,
                Session = Session,
                Options = options ?? EvaluationOptions.Default,
            };

            foreach (var stage in _preprocessors)
                stage.Run(data);

            // Parse (with AST cache — `transform.position` polled thousands of times parses once)
            data.Source = new SourceText(data.Input);
            data.Syntax = _astCache.GetOrParse(data.Input, data.Source);

            // Execute
            data.Evaluation = new EvaluationContext(Session, data.Source,
                data.Options.TimeoutMs, data.Options.IterationLimit, data.Options.Cancellation);
            var evaluator = new ExpressionEvaluator(data.Evaluation);
            data.Result = evaluator.Run(data.Syntax, Session.Globals);
            data.Result.ElapsedMs = data.Evaluation.ElapsedMs;

            foreach (var stage in _postprocessors)
                stage.Run(data);

            return data.Result;
        }
    }

    /// <summary>Source-text-keyed AST cache. Syntax is immutable, so entries never invalidate.</summary>
    public sealed class AstCache
    {
        private const int MaxEntries = 256;
        private readonly Dictionary<string, SubmissionSyntax> _entries =
            new Dictionary<string, SubmissionSyntax>(StringComparer.Ordinal);
        private readonly Queue<string> _order = new Queue<string>();
        private readonly object _gate = new object();

        public SubmissionSyntax GetOrParse(string input, SourceText source)
        {
            lock (_gate)
            {
                if (_entries.TryGetValue(input, out var cached))
                    return cached;
            }

            var parsed = Parser.Parse(source);

            lock (_gate)
            {
                if (_entries.ContainsKey(input))
                    return _entries[input];
                _entries[input] = parsed;
                _order.Enqueue(input);
                if (_order.Count > MaxEntries)
                    _entries.Remove(_order.Dequeue());
            }
            return parsed;
        }
    }
}
