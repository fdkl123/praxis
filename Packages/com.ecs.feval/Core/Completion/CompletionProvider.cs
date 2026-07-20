using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Ecs.Feval.Binding;
using Ecs.Feval.Contexts;
using Ecs.Feval.Evaluation;
using Ecs.Feval.Syntax;
using Ecs.Feval.Text;

namespace Ecs.Feval.Completion
{
    public enum CompletionKind
    {
        Keyword,
        Variable,
        Type,
        Namespace,
        Field,
        Property,
        Method,
    }

    public readonly struct CompletionItem
    {
        public string Label { get; }
        public CompletionKind Kind { get; }
        /// <summary>Text to insert, replacing the partial word (usually == Label).</summary>
        public string Insert { get; }

        public CompletionItem(string label, CompletionKind kind, string insert = null)
        {
            Label = label;
            Kind = kind;
            Insert = insert ?? label;
        }

        public override string ToString() => $"{Label} ({Kind})";
    }

    /// <summary>
    /// Aggregated completion for the console, Editor window, protocol `complete` op, and
    /// future AI hints. Two modes: after a '.' it lists members of the resolved receiver
    /// (evaluating the receiver expression is side-effect-bearing, so completion is opt-in
    /// and runs on the eval thread); otherwise it prefix-matches variables, imported types,
    /// namespaces, and keywords.
    /// </summary>
    public sealed class CompletionProvider
    {
        private static readonly string[] s_keywords =
        {
            "var", "new", "typeof", "nameof", "default", "is", "as", "true", "false", "null",
            "if", "else", "for", "foreach", "while", "break", "continue", "using", "in",
            "int", "long", "float", "double", "bool", "string", "char", "byte", "object", "decimal",
        };

        private readonly SessionContext _session;
        private readonly MemberBinder _binder;

        public CompletionProvider(SessionContext session)
        {
            _session = session;
            _binder = new MemberBinder(session.Runtime.ReflectionProvider);
        }

        /// <summary>
        /// Completes at the END of <paramref name="text"/> (caret assumed at end).
        /// Returns up to <paramref name="limit"/> items, most relevant first.
        /// </summary>
        public IReadOnlyList<CompletionItem> Complete(string text, int limit = 50)
        {
            text ??= string.Empty;
            var (receiver, partial, isMember) = SplitAtCaret(text);

            var items = isMember
                ? CompleteMembers(receiver, partial)
                : CompletePrefix(partial);

            return items
                .Where(i => i.Label.StartsWith(partial, StringComparison.OrdinalIgnoreCase))
                .OrderBy(i => i.Label.StartsWith(partial, StringComparison.Ordinal) ? 0 : 1)
                .ThenBy(i => i.Kind)
                .ThenBy(i => i.Label, StringComparer.Ordinal)
                .Take(limit)
                .ToList();
        }

        /// <summary>
        /// Splits trailing input into (receiverExpr, partialWord, isMemberAccess). For
        /// "player.transform.pos" → ("player.transform", "pos", true); for "pla" → ("", "pla", false).
        /// </summary>
        internal static (string Receiver, string Partial, bool IsMember) SplitAtCaret(string text)
        {
            var i = text.Length;
            while (i > 0 && (char.IsLetterOrDigit(text[i - 1]) || text[i - 1] == '_'))
                i--;
            var partial = text.Substring(i);

            if (i > 0 && text[i - 1] == '.')
            {
                // walk back over the receiver expression (identifiers, dots, and () [] pairs)
                var start = ReceiverStart(text, i - 1);
                return (text.Substring(start, i - 1 - start), partial, true);
            }
            return (string.Empty, partial, false);
        }

        private static int ReceiverStart(string text, int dotIndex)
        {
            // a string literal receiver: "hello".Sub → receiver is the whole "hello"
            if (dotIndex > 0 && text[dotIndex - 1] == '"')
            {
                var j = dotIndex - 2;
                while (j >= 0 && !(text[j] == '"' && (j == 0 || text[j - 1] != '\\')))
                    j--;
                return j >= 0 ? j : dotIndex;
            }

            var depth = 0;
            var i = dotIndex;
            while (i > 0)
            {
                var c = text[i - 1];
                if (c == ')' || c == ']') depth++;
                else if (c == '(' || c == '[') { if (depth == 0) break; depth--; }
                else if (depth == 0 && !(char.IsLetterOrDigit(c) || c == '_' || c == '.')) break;
                i--;
            }
            return i;
        }

        // ---------------------------------------------------------------- prefix completion

        private IEnumerable<CompletionItem> CompletePrefix(string partial)
        {
            foreach (var name in _session.Globals.AllNames())
                yield return new CompletionItem(name, CompletionKind.Variable);

            foreach (var keyword in s_keywords)
                yield return new CompletionItem(keyword, CompletionKind.Keyword);

            if (partial.Length >= 1)
            {
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var ns in _session.Imports.Usings)
                {
                    // types in imported namespaces whose simple name starts with the prefix
                    foreach (var type in TypesInNamespace(ns))
                        if (seen.Add(type.Name))
                            yield return new CompletionItem(StripArity(type.Name), CompletionKind.Type);
                }
            }
        }

        private IEnumerable<Type> TypesInNamespace(string ns)
        {
            foreach (var assembly in _session.Types.Assemblies)
            {
                Type[] types;
                try { types = _session.Types.Provider.GetTypes(assembly).ToArray(); }
                catch { continue; }
                foreach (var type in types)
                    if ((type.IsPublic || type.IsNestedPublic) && type.Namespace == ns)
                        yield return type;
            }
        }

        // ---------------------------------------------------------------- member completion

        private IEnumerable<CompletionItem> CompleteMembers(string receiverExpr, string partial)
        {
            if (string.IsNullOrWhiteSpace(receiverExpr))
                return Array.Empty<CompletionItem>();

            Type type;
            bool staticContext;
            try
            {
                (type, staticContext) = ResolveReceiverType(receiverExpr);
            }
            catch (Exception)
            {
                return Array.Empty<CompletionItem>();
            }
            if (type == null)
                return Array.Empty<CompletionItem>();

            var flags = BindingFlags.Public |
                        (staticContext ? BindingFlags.Static : BindingFlags.Instance | BindingFlags.Static) |
                        BindingFlags.FlattenHierarchy;

            var items = new List<CompletionItem>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var member in type.GetMembers(flags))
            {
                if (member.Name.StartsWith("get_") || member.Name.StartsWith("set_") ||
                    member.Name.StartsWith("op_") || member.Name.StartsWith("add_") ||
                    member.Name.StartsWith("remove_") || member.Name.Contains('.'))
                    continue;
                if (!seen.Add(member.Name))
                    continue;
                var kind = member switch
                {
                    FieldInfo _ => CompletionKind.Field,
                    PropertyInfo _ => CompletionKind.Property,
                    MethodInfo _ => CompletionKind.Method,
                    _ => CompletionKind.Field,
                };
                var insert = kind == CompletionKind.Method ? member.Name + "(" : member.Name;
                items.Add(new CompletionItem(member.Name, kind, insert));
            }
            return items;
        }

        /// <summary>
        /// Determines the receiver's type. A bare identifier is checked against session
        /// variables (instance) and then imported types (static); a dotted chain is
        /// evaluated (read-only-ish — same caveat as any eval) to get the runtime type.
        /// </summary>
        private (Type Type, bool Static) ResolveReceiverType(string receiverExpr)
        {
            receiverExpr = receiverExpr.Trim();

            // bare variable → its runtime/static type (instance members)
            if (IsSimpleIdentifier(receiverExpr) &&
                _session.Globals.TryGet(receiverExpr, out var value, out var staticType))
                return (value?.GetType() ?? staticType, false);

            // bare type name in a using → static members
            if (IsSimpleIdentifier(receiverExpr) || receiverExpr.Contains('.'))
            {
                var resolver = new TypeResolver(_session.Types, _session.Imports);
                var typeSyntax = TryParseType(receiverExpr);
                if (typeSyntax != null)
                {
                    try
                    {
                        var t = resolver.Resolve(typeSyntax);
                        if (t != null) return (t, true);
                    }
                    catch (Exception) { /* not a type — fall through to eval */ }
                }
            }

            // general expression → evaluate for its runtime type (instance members)
            var pipeline = new Pipeline.EvaluationPipeline(_session);
            var result = pipeline.Evaluate(receiverExpr);
            return (result.Type, false);
        }

        private static TypeSyntax TryParseType(string text)
        {
            try
            {
                // reuse the parser: `typeof(<text>)` yields the TypeSyntax cleanly
                var expr = Parser.ParseExpressionText(new SourceText($"typeof({text})"));
                return expr is TypeOfSyntax typeOf ? typeOf.Type : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static bool IsSimpleIdentifier(string text)
        {
            if (text.Length == 0) return false;
            if (!(char.IsLetter(text[0]) || text[0] == '_')) return false;
            for (var i = 1; i < text.Length; i++)
                if (!(char.IsLetterOrDigit(text[i]) || text[i] == '_'))
                    return false;
            return true;
        }

        private static string StripArity(string name)
        {
            var tick = name.IndexOf('`');
            return tick < 0 ? name : name.Substring(0, tick);
        }
    }
}
