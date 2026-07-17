using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Ecs.Feval.Errors;
using Ecs.Feval.Evaluation;
using Ecs.Feval.Text;

namespace Ecs.Feval.Binding
{
    /// <summary>
    /// Applicability filtering + scoring over method/constructor candidates, and argument
    /// coercion before Invoke. Scoring: identity > implicit numeric widening > boxing/
    /// reference conversion; ambiguity is an error listing the candidates, never first-wins.
    /// (Params-array expansion and generic inference land in later milestones.)
    /// </summary>
    public sealed class OverloadResolver
    {
        private enum ConversionKind
        {
            None = -1,
            Identity = 0,
            Numeric = 1,
            Reference = 2,
        }

        public sealed class Match<T> where T : MethodBase
        {
            public T Method;
            public object[] CoercedArguments;
            internal int Score;
        }

        /// <summary>
        /// Picks the best applicable candidate for the given argument values, coercing
        /// arguments to parameter types (the coercion is what fixes Equals(int) on a long).
        /// </summary>
        public Match<T> Resolve<T>(IReadOnlyList<T> candidates, IReadOnlyList<EvalValue> arguments,
            string displayName, TextSpan span) where T : MethodBase
        {
            var applicable = new List<Match<T>>();

            foreach (var candidate in candidates)
            {
                var resolved = candidate;
                var inferencePenalty = 0;

                if (candidate.ContainsGenericParameters)
                {
                    // close open generic methods by structural inference from the arguments
                    if (!(candidate is MethodInfo definition))
                        continue;
                    var closed = GenericInference.TryInfer(definition, arguments);
                    if (closed == null)
                        continue;
                    resolved = (T)(MethodBase)closed;
                    inferencePenalty = 1; // C#: non-generic wins on an otherwise equal tie
                }

                var match = TryMatch(resolved, resolved.GetParameters(), arguments);
                if (match != null)
                {
                    match.Score += inferencePenalty;
                    applicable.Add(match);
                }
            }

            if (applicable.Count == 0)
            {
                var signatures = candidates.Select(Signature).ToList();
                var argTypes = string.Join(", ", arguments.Select(a => a.IsNull ? "null" : a.EffectiveType.Name));
                var message = candidates.Count == 0
                    ? $"'{displayName}' has no overloads"
                    : $"no overload of '{displayName}' matches ({argTypes}); candidates:\n  " + string.Join("\n  ", signatures);
                throw new FevalBindException(ErrorCodes.NoOverloadMatches, message, span, signatures);
            }

            applicable.Sort((a, b) => a.Score.CompareTo(b.Score));
            if (applicable.Count > 1 && applicable[0].Score == applicable[1].Score &&
                !SameMethod(applicable[0].Method, applicable[1].Method))
            {
                var tied = applicable.Where(m => m.Score == applicable[0].Score)
                    .Select(m => Signature(m.Method)).ToList();
                throw new FevalBindException(ErrorCodes.AmbiguousOverload,
                    $"call to '{displayName}' is ambiguous between:\n  " + string.Join("\n  ", tied), span, tied);
            }
            return applicable[0];
        }

        private static bool SameMethod(MethodBase a, MethodBase b) => a == b;

        private Match<T> TryMatch<T>(T candidate, ParameterInfo[] parameters, IReadOnlyList<EvalValue> arguments)
            where T : MethodBase
        {
            // arity: allow trailing optional parameters to be filled from defaults
            if (arguments.Count > parameters.Length)
                return null;
            for (var i = arguments.Count; i < parameters.Length; i++)
                if (!parameters[i].HasDefaultValue)
                    return null;

            var coerced = new object[parameters.Length];
            var score = 0;

            for (var i = 0; i < parameters.Length; i++)
            {
                if (i >= arguments.Count)
                {
                    coerced[i] = parameters[i].DefaultValue;
                    score += 1; // prefer overloads with fewer defaulted params
                    continue;
                }

                var kind = Classify(arguments[i], parameters[i].ParameterType);
                if (kind == ConversionKind.None)
                    return null;
                score += (int)kind * 10;
                coerced[i] = Coerce(arguments[i], parameters[i].ParameterType, kind);
            }

            return new Match<T> { Method = candidate, CoercedArguments = coerced, Score = score };
        }

        private static ConversionKind Classify(EvalValue argument, Type parameterType)
        {
            if (parameterType.IsByRef)
            {
                parameterType = parameterType.GetElementType();
                // out/ref placeholder: the runtime fills the slot, any element type accepted
                if (argument.IsNull)
                    return ConversionKind.Identity;
            }

            if (argument.IsNull)
                return !parameterType.IsValueType || Nullable.GetUnderlyingType(parameterType) != null
                    ? ConversionKind.Identity
                    : ConversionKind.None;

            var argType = argument.EffectiveType;
            if (argType == parameterType)
                return ConversionKind.Identity;
            if (NumericConversions.IsNumeric(argType) || argType == typeof(char))
            {
                var target = Nullable.GetUnderlyingType(parameterType) ?? parameterType;
                if (NumericConversions.HasImplicit(argType, target))
                    return ConversionKind.Numeric;
            }
            if (parameterType.IsAssignableFrom(argType))
                return ConversionKind.Reference;
            var underlying = Nullable.GetUnderlyingType(parameterType);
            if (underlying != null && underlying == argType)
                return ConversionKind.Numeric;
            return ConversionKind.None;
        }

        private static object Coerce(EvalValue argument, Type parameterType, ConversionKind kind)
        {
            if (parameterType.IsByRef)
                parameterType = parameterType.GetElementType();
            if (argument.IsNull || kind != ConversionKind.Numeric)
                return argument.Value;
            var target = Nullable.GetUnderlyingType(parameterType) ?? parameterType;
            return NumericConversions.ChangeType(argument.Value, target);
        }

        public static string Signature(MethodBase method)
        {
            var parameters = string.Join(", ", method.GetParameters()
                .Select(p => $"{FriendlyName(p.ParameterType)} {p.Name}"));
            var returnType = method is MethodInfo mi ? FriendlyName(mi.ReturnType) + " " : "";
            var declaring = method.DeclaringType != null ? method.DeclaringType.Name + "." : "";
            var name = method.IsConstructor ? "new " + method.DeclaringType?.Name : declaring + method.Name;
            return $"{returnType}{name}({parameters})";
        }

        public static string FriendlyName(Type type)
        {
            if (type == null) return "?";
            if (type == typeof(int)) return "int";
            if (type == typeof(long)) return "long";
            if (type == typeof(float)) return "float";
            if (type == typeof(double)) return "double";
            if (type == typeof(bool)) return "bool";
            if (type == typeof(string)) return "string";
            if (type == typeof(object)) return "object";
            if (type == typeof(void)) return "void";
            if (type.IsArray) return FriendlyName(type.GetElementType()) + "[]";
            if (type.IsGenericType)
            {
                var name = type.Name;
                var tick = name.IndexOf('`');
                if (tick > 0) name = name.Substring(0, tick);
                return $"{name}<{string.Join(",", type.GetGenericArguments().Select(FriendlyName))}>";
            }
            return type.Name;
        }
    }
}
