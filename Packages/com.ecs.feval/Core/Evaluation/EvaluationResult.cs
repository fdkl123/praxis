using System;

namespace Ecs.Feval.Evaluation
{
    /// <summary>Final outcome of one submission — the Core↔host contract.</summary>
    public sealed class EvaluationResult
    {
        /// <summary>False when the submission ended in a void call or a pure statement.</summary>
        public bool HasValue { get; }
        public object Value { get; }
        /// <summary>Runtime type of the value (static type for typed nulls); null when HasValue is false.</summary>
        public Type Type { get; }
        /// <summary>Result rendered through the formatter chain.</summary>
        public string Formatted { get; }
        public double ElapsedMs { get; internal set; }

        private EvaluationResult(bool hasValue, object value, Type type, string formatted)
        {
            HasValue = hasValue;
            Value = value;
            Type = type;
            Formatted = formatted;
        }

        public static EvaluationResult WithValue(object value, Type type, string formatted) =>
            new EvaluationResult(true, value, type, formatted);

        public static EvaluationResult Void() =>
            new EvaluationResult(false, null, null, null);
    }
}
