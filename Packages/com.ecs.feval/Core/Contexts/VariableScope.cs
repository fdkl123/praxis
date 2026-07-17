using System;
using System.Collections.Generic;

namespace Ecs.Feval.Contexts
{
    /// <summary>
    /// Variable storage with parent chaining (session globals ← block scopes).
    /// Writes go to the scope that declared the variable; declarations go to this scope.
    /// </summary>
    public sealed class VariableScope
    {
        public const string AnswerVariable = "ans";

        private readonly Dictionary<string, Slot> _slots = new Dictionary<string, Slot>(StringComparer.Ordinal);

        private sealed class Slot
        {
            public object Value;
            /// <summary>Declared static type; typeof(object) for var-with-null.</summary>
            public Type Type;
        }

        public VariableScope Parent { get; }

        public VariableScope(VariableScope parent = null)
        {
            Parent = parent;
        }

        public bool IsDeclaredLocally(string name) => _slots.ContainsKey(name);

        public bool TryGet(string name, out object value, out Type staticType)
        {
            for (var scope = this; scope != null; scope = scope.Parent)
            {
                if (scope._slots.TryGetValue(name, out var slot))
                {
                    value = slot.Value;
                    staticType = slot.Type;
                    return true;
                }
            }
            value = null;
            staticType = null;
            return false;
        }

        /// <summary>Declares (or redeclares) a variable in THIS scope.</summary>
        public void Declare(string name, object value, Type staticType)
        {
            _slots[name] = new Slot { Value = value, Type = staticType ?? value?.GetType() ?? typeof(object) };
        }

        /// <summary>Assigns an existing variable wherever it was declared; false if undeclared.</summary>
        public bool TryAssign(string name, object value)
        {
            for (var scope = this; scope != null; scope = scope.Parent)
            {
                if (scope._slots.TryGetValue(name, out var slot))
                {
                    slot.Value = value;
                    if (value != null && slot.Type == typeof(object))
                        slot.Type = value.GetType();
                    return true;
                }
            }
            return false;
        }

        /// <summary>Names declared in this scope only (not parents).</summary>
        public IEnumerable<string> LocalNames => _slots.Keys;

        public IEnumerable<string> AllNames()
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (var scope = this; scope != null; scope = scope.Parent)
                foreach (var name in scope._slots.Keys)
                    if (seen.Add(name))
                        yield return name;
        }
    }
}
