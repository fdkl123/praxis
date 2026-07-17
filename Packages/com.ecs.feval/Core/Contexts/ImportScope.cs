using System;
using System.Collections.Generic;

namespace Ecs.Feval.Contexts
{
    /// <summary>Session-level `using` namespace list, ordered, deduplicated.</summary>
    public sealed class ImportScope
    {
        private readonly List<string> _usings = new List<string>();
        private readonly HashSet<string> _set = new HashSet<string>(StringComparer.Ordinal);

        public ImportScope(IEnumerable<string> initial = null)
        {
            if (initial != null)
                foreach (var ns in initial)
                    Add(ns);
        }

        public IReadOnlyList<string> Usings => _usings;

        public bool Add(string ns)
        {
            if (string.IsNullOrEmpty(ns) || !_set.Add(ns))
                return false;
            _usings.Add(ns);
            return true;
        }
    }
}
