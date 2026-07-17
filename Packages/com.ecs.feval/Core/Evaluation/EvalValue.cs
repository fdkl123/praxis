using System;

namespace Ecs.Feval.Evaluation
{
    /// <summary>
    /// The evaluator's value model. <see cref="StaticType"/> preserves type information
    /// when <see cref="Value"/> is null (typed nulls: `(string)null`, `var x = null`), which
    /// drives overload resolution and ?. chains. <see cref="Meta"/> marks nodes that denote
    /// a type or namespace rather than a value.
    /// </summary>
    public readonly struct EvalValue
    {
        public object Value { get; }
        public Type StaticType { get; }
        public MetaSymbol Meta { get; }

        public bool IsMeta => Meta != null;
        public bool IsNull => Meta == null && Value == null;

        /// <summary>Runtime type when there is a value, else the static type, else object.</summary>
        public Type EffectiveType => Value?.GetType() ?? StaticType ?? typeof(object);

        private EvalValue(object value, Type staticType, MetaSymbol meta)
        {
            Value = value;
            StaticType = staticType;
            Meta = meta;
        }

        public static EvalValue Of(object value, Type staticType = null) =>
            new EvalValue(value, staticType ?? value?.GetType() ?? typeof(object), null);

        public static EvalValue Null(Type staticType = null) =>
            new EvalValue(null, staticType ?? typeof(object), null);

        public static EvalValue OfType(Type type) =>
            new EvalValue(null, null, new TypeSymbol(type));

        public static EvalValue OfNamespace(string path) =>
            new EvalValue(null, null, new NamespaceSymbol(path));

        public override string ToString() =>
            Meta != null ? Meta.ToString() : Value?.ToString() ?? "null";
    }

    public abstract class MetaSymbol
    {
    }

    public sealed class TypeSymbol : MetaSymbol
    {
        public Type Type { get; }

        public TypeSymbol(Type type)
        {
            Type = type;
        }

        public override string ToString() => $"type {Type.FullName ?? Type.Name}";
    }

    public sealed class NamespaceSymbol : MetaSymbol
    {
        public string Path { get; }

        public NamespaceSymbol(string path)
        {
            Path = path;
        }

        public override string ToString() => $"namespace {Path}";
    }
}
