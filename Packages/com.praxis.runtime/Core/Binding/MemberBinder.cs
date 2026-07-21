using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Praxis.Errors;
using Praxis.Reflection;
using Praxis.Text;

namespace Praxis.Binding
{
    /// <summary>
    /// Member lookup over the reflection provider. Instance and Static are always combined
    /// (fixing a naive interpreter's Instance-XOR-Static trap: statics are reachable through instance
    /// chains), and bind errors carry candidates plus did-you-mean suggestions.
    /// </summary>
    public sealed class MemberBinder
    {
        private const BindingFlags AllMembers =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        private readonly IReflectionProvider _provider;

        public MemberBinder(IReflectionProvider provider)
        {
            _provider = provider;
        }

        public FieldInfo FindField(Type type, string name) => _provider.GetField(type, name, AllMembers);
        public PropertyInfo FindProperty(Type type, string name) => _provider.GetProperty(type, name, AllMembers);
        public List<MethodInfo> FindMethods(Type type, string name) =>
            _provider.GetMethods(type, name, AllMembers).ToList();
        public List<ConstructorInfo> FindConstructors(Type type) => _provider.GetConstructors(type).ToList();
        public List<PropertyInfo> FindIndexers(Type type) => _provider.GetIndexers(type).ToList();

        public bool HasAnyMember(Type type, string name) =>
            FindProperty(type, name) != null || FindField(type, name) != null || FindMethods(type, name).Count > 0;

        /// <summary>Member-not-found with suggestions (case-insensitive first, then edit distance).</summary>
        public PraxisBindException MemberNotFound(Type type, string name, TextSpan span, bool isIl2Cpp = false)
        {
            var allNames = CollectMemberNames(type);
            var suggestions = Suggest(name, allNames);
            var message = $"'{type.FullName ?? type.Name}' has no member '{name}'";
            if (suggestions.Count > 0)
                message += $" — did you mean {string.Join(" / ", suggestions)}?";
            if (isIl2Cpp)
                message += " (on IL2CPP the member may have been stripped; add it to link.xml or [Preserve])";
            return new PraxisBindException(ErrorCodes.MemberNotFound, message, span, suggestions);
        }

        public PraxisBindException MethodUsedAsValue(Type type, string name, TextSpan span) =>
            new PraxisBindException(ErrorCodes.MethodUsedAsValue,
                $"'{name}' is a method — write {name}(...) to invoke it, or use typeof({type.Name}).GetMethod(\"{name}\") for a MethodInfo",
                span);

        private HashSet<string> CollectMemberNames(Type type)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            for (var current = type; current != null; current = current.BaseType)
            {
                foreach (var member in current.GetMembers(AllMembers | BindingFlags.DeclaredOnly))
                    names.Add(member.Name);
            }
            return names;
        }

        private static List<string> Suggest(string name, HashSet<string> candidates)
        {
            var suggestions = new List<string>();

            foreach (var candidate in candidates)
                if (string.Equals(candidate, name, StringComparison.OrdinalIgnoreCase) && candidate != name)
                    suggestions.Add(candidate);

            if (suggestions.Count == 0)
            {
                foreach (var candidate in candidates)
                {
                    if (Math.Abs(candidate.Length - name.Length) > 2) continue;
                    if (EditDistanceAtMost2(name, candidate))
                        suggestions.Add(candidate);
                    if (suggestions.Count >= 3) break;
                }
            }
            return suggestions;
        }

        private static bool EditDistanceAtMost2(string a, string b)
        {
            var lenA = a.Length;
            var lenB = b.Length;
            if (Math.Abs(lenA - lenB) > 2) return false;

            var previous = new int[lenB + 1];
            var current = new int[lenB + 1];
            for (var j = 0; j <= lenB; j++) previous[j] = j;

            for (var i = 1; i <= lenA; i++)
            {
                current[0] = i;
                var rowMin = current[0];
                for (var j = 1; j <= lenB; j++)
                {
                    var cost = char.ToLowerInvariant(a[i - 1]) == char.ToLowerInvariant(b[j - 1]) ? 0 : 1;
                    current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + cost);
                    rowMin = Math.Min(rowMin, current[j]);
                }
                if (rowMin > 2) return false;
                (previous, current) = (current, previous);
            }
            return previous[lenB] <= 2;
        }
    }
}
