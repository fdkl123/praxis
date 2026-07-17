using System.Collections.Generic;
using System.Reflection;
using Ecs.Feval.Contexts;
using Ecs.Feval.Evaluation;
using Ecs.Feval.Pipeline;
using Ecs.Feval.Reflection;

namespace Ecs.Feval
{
    /// <summary>
    /// The embeddable runtime: one type universe + host services + a main session with its
    /// pipeline. Hosts (Unity bridge, tests, future Godot/server hosts) construct this and
    /// call <see cref="Evaluate"/>; per-connection sessions come from <see cref="CreateSession"/>.
    /// </summary>
    public sealed class FevalRuntime
    {
        public TypeContext Types { get; }
        public RuntimeContext Runtime { get; }
        public SessionContext MainSession { get; }
        public EvaluationPipeline MainPipeline { get; }

        public FevalRuntime(IEnumerable<Assembly> assemblies = null,
            IEnumerable<string> initialUsings = null,
            IReflectionProvider reflectionProvider = null)
        {
            Runtime = new RuntimeContext(reflectionProvider);
            Types = new TypeContext(Runtime.ReflectionProvider, assemblies);
            MainSession = new SessionContext(Types, Runtime, initialUsings ?? new[] { "System" });
            MainPipeline = new EvaluationPipeline(MainSession);
        }

        public EvaluationResult Evaluate(string input, EvaluationOptions options = null) =>
            MainPipeline.Evaluate(input, options);

        public (SessionContext Session, EvaluationPipeline Pipeline) CreateSession(string name)
        {
            var session = MainSession.CreateChild(name);
            return (session, new EvaluationPipeline(session));
        }
    }
}
