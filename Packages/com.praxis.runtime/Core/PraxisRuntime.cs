using System.Collections.Generic;
using System.Reflection;
using Praxis.Contexts;
using Praxis.Evaluation;
using Praxis.Pipeline;
using Praxis.Reflection;

namespace Praxis
{
    /// <summary>
    /// The embeddable runtime: one type universe + host services + a main session with its
    /// pipeline. Hosts (Unity bridge, tests, future Godot/server hosts) construct this and
    /// call <see cref="Evaluate"/>; per-connection sessions come from <see cref="CreateSession"/>.
    /// </summary>
    public sealed class PraxisRuntime
    {
        public TypeContext Types { get; }
        public RuntimeContext Runtime { get; }
        public SessionContext MainSession { get; }
        public EvaluationPipeline MainPipeline { get; }

        public PraxisRuntime(IEnumerable<Assembly> assemblies = null,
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
