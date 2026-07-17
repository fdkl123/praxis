using System;
using System.Collections.Generic;
using System.Linq;
using Ecs.Feval.Contexts;
using Ecs.Feval.Errors;
using Ecs.Feval.Syntax;
using Ecs.Feval.Text;

namespace Ecs.Feval.Binding
{
    /// <summary>
    /// Resolves TypeSyntax → System.Type against the session's usings and the type registry.
    /// Ambiguity across usings is an error listing all matches — never first-wins.
    /// </summary>
    public sealed class TypeResolver
    {
        private readonly TypeContext _types;
        private readonly ImportScope _imports;

        public TypeResolver(TypeContext types, ImportScope imports)
        {
            _types = types;
            _imports = imports;
        }

        public Type Resolve(TypeSyntax syntax)
        {
            switch (syntax)
            {
                case PredefinedTypeSyntax predefined:
                    return predefined.Type;

                case NullableTypeSyntax nullable:
                {
                    var element = Resolve(nullable.ElementType);
                    if (!element.IsValueType)
                        throw new FevalBindException(ErrorCodes.UnknownType,
                            $"'{element.Name}?' is invalid: only value types can be nullable", nullable.Span);
                    return typeof(Nullable<>).MakeGenericType(element);
                }

                case ArrayTypeSyntax array:
                {
                    var element = Resolve(array.ElementType);
                    return array.Rank == 1 ? element.MakeArrayType() : element.MakeArrayType(array.Rank);
                }

                case NameTypeSyntax name:
                    return ResolveName(name);

                default:
                    throw new FevalBindException(ErrorCodes.UnknownType,
                        $"unsupported type syntax '{syntax.GetType().Name}'", syntax.Span);
            }
        }

        private Type ResolveName(NameTypeSyntax name)
        {
            var arity = name.TypeArguments.Count;
            var definition = ResolveNameDefinition(name, arity);

            if (arity == 0)
                return definition;

            var args = new Type[arity];
            for (var i = 0; i < arity; i++)
                args[i] = Resolve(name.TypeArguments[i]);
            try
            {
                return definition.MakeGenericType(args);
            }
            catch (ArgumentException ex)
            {
                throw new FevalBindException(ErrorCodes.UnknownType,
                    $"cannot construct {definition.Name}<{string.Join(",", args.Select(a => a.Name))}>: {ex.Message}",
                    name.Span);
            }
        }

        private Type ResolveNameDefinition(NameTypeSyntax name, int arity)
        {
            var dotted = name.DottedName;

            // Qualified name: as-is, then under each using, then outer-type + nested chain.
            if (name.Segments.Count > 1)
            {
                var direct = LookupWithArity(dotted, arity);
                if (direct != null) return direct;

                var qualifiedMatches = CollectUsingMatches(dotted, arity);
                if (qualifiedMatches.Count == 1) return qualifiedMatches[0];
                if (qualifiedMatches.Count > 1) throw Ambiguous(name.Span, dotted, qualifiedMatches);

                var nested = TryResolveNested(name.Segments, arity);
                if (nested != null) return nested;

                throw NotFound(name.Span, dotted, arity);
            }

            // Simple name: registry candidates filtered to usings/global namespaces.
            var simple = name.Segments[0];
            var candidates = _types.LookupSimpleName(simple)
                .Where(t => GenericArity(t) == arity)
                .Where(t => t.Namespace == null || _imports.Usings.Contains(t.Namespace))
                .Distinct()
                .ToList();

            if (candidates.Count == 1) return candidates[0];
            if (candidates.Count > 1) throw Ambiguous(name.Span, simple, candidates);

            // Fall back to treating the simple name as namespace-less full name.
            var global = LookupWithArity(simple, arity);
            if (global != null) return global;

            throw NotFound(name.Span, simple, arity);
        }

        /// <summary>
        /// Outer.Inner(.Deeper) chains: resolve the longest leading prefix to a type
        /// (via full name or usings), then walk nested types for the remaining segments.
        /// </summary>
        private Type TryResolveNested(IReadOnlyList<string> segments, int arity)
        {
            for (var split = segments.Count - 1; split >= 1; split--)
            {
                var prefix = string.Join(".", segments.Take(split));
                var outer = LookupWithArity(prefix, 0);
                if (outer == null)
                {
                    var viaUsings = CollectUsingMatches(prefix, 0);
                    if (viaUsings.Count == 1)
                        outer = viaUsings[0];
                }
                if (outer == null)
                {
                    // simple-name prefix via usings (e.g. `LambdaLinqTests.Config`)
                    if (split == 1)
                    {
                        var candidates = _types.LookupSimpleName(segments[0])
                            .Where(t => !t.IsGenericTypeDefinition)
                            .Where(t => t.Namespace == null || _imports.Usings.Contains(t.Namespace))
                            .Distinct().ToList();
                        if (candidates.Count == 1)
                            outer = candidates[0];
                    }
                    if (outer == null)
                        continue;
                }

                var current = outer;
                for (var i = split; i < segments.Count && current != null; i++)
                {
                    var isLast = i == segments.Count - 1;
                    var nestedName = isLast && arity > 0 ? $"{segments[i]}`{arity}" : segments[i];
                    current = current.GetNestedType(nestedName,
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                }
                if (current != null)
                    return current;
            }
            return null;
        }

        private List<Type> CollectUsingMatches(string dotted, int arity)
        {
            var matches = new List<Type>();
            foreach (var ns in _imports.Usings)
            {
                var candidate = LookupWithArity(ns + "." + dotted, arity);
                if (candidate != null)
                    matches.Add(candidate);
            }
            return matches.Distinct().ToList();
        }

        private Type LookupWithArity(string fullName, int arity)
        {
            if (arity == 0)
            {
                var type = _types.LookupFullName(fullName);
                return type != null && !type.IsGenericTypeDefinition ? type : null;
            }
            return _types.LookupGeneric(fullName, arity);
        }

        private static int GenericArity(Type type) =>
            type.IsGenericTypeDefinition ? type.GetGenericArguments().Length : 0;

        private FevalBindException Ambiguous(TextSpan span, string name, IReadOnlyList<Type> candidates) =>
            new FevalBindException(ErrorCodes.AmbiguousType,
                $"'{name}' is ambiguous between: {string.Join(", ", candidates.Select(c => c.FullName))} — qualify the name or adjust usings",
                span, candidates.Select(c => c.FullName).ToList());

        private FevalBindException NotFound(TextSpan span, string name, int arity)
        {
            var display = arity > 0 ? $"{name}<{new string(',', arity - 1)}>" : name;
            return new FevalBindException(ErrorCodes.UnknownType,
                $"type '{display}' not found — check spelling, usings, and referenced assemblies", span);
        }
    }
}
