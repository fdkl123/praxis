using System;
using System.Collections.Generic;

namespace Ecs.Feval.Contexts
{
    /// <summary>
    /// One evaluation session: variables + usings + history + aliases/macros.
    /// The default host exposes a single shared session (agents rely on `var x` persisting
    /// across calls); per-connection sessions are created via <see cref="CreateChild"/>.
    /// </summary>
    public sealed class SessionContext
    {
        public string Name { get; }
        public TypeContext Types { get; }
        public RuntimeContext Runtime { get; }
        public VariableScope Globals { get; }
        public ImportScope Imports { get; }
        public List<string> History { get; } = new List<string>();

        /// <summary>
        /// Text aliases/macros expanded by the pipeline's preprocess stage. A macro whose
        /// expansion contains "$*" splices the caller's trailing argument text at that point;
        /// otherwise a bare alias name is replaced by its expansion.
        /// </summary>
        public Dictionary<string, string> Aliases { get; } =
            new Dictionary<string, string>(StringComparer.Ordinal);

        public SessionContext(TypeContext types, RuntimeContext runtime,
            IEnumerable<string> initialUsings = null, string name = "main")
        {
            Name = name;
            Types = types;
            Runtime = runtime;
            Globals = new VariableScope();
            Imports = new ImportScope(initialUsings);
        }

        private SessionContext(SessionContext parent, string name)
        {
            Name = name;
            Types = parent.Types;
            Runtime = parent.Runtime;
            Globals = new VariableScope(parent.Globals);
            Imports = new ImportScope(parent.Imports.Usings);
            foreach (var pair in parent.Aliases)
                Aliases[pair.Key] = pair.Value;
        }

        /// <summary>Child session: own variables/usings, reads through to the parent's globals.</summary>
        public SessionContext CreateChild(string name) => new SessionContext(this, name);
    }
}
