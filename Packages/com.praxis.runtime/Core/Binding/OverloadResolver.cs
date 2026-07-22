using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Praxis.Errors;
using Praxis.Evaluation;
using Praxis.Text;

namespace Praxis.Binding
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
        /// <paramref name="argumentNames"/> carries named-argument names (null entries =
        /// positional); positional arguments may not follow named ones.
        /// </summary>
        public Match<T> Resolve<T>(IReadOnlyList<T> candidates, IReadOnlyList<EvalValue> arguments,
            string displayName, TextSpan span, IReadOnlyList<string> argumentNames = null) where T : MethodBase
        {
            _argumentNames = argumentNames;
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
                throw new PraxisBindException(ErrorCodes.NoOverloadMatches, message, span, signatures);
            }

            applicable.Sort((a, b) => a.Score.CompareTo(b.Score));
            if (applicable.Count > 1 && applicable[0].Score == applicable[1].Score &&
                !SameMethod(applicable[0].Method, applicable[1].Method))
            {
                var tied = applicable.Where(m => m.Score == applicable[0].Score).ToList();

                // tie-break 1: most-derived declaring type wins (shadowed base members lose)
                var mostDerived = tied.Where(m => tied.All(other =>
                    other.Method.DeclaringType == m.Method.DeclaringType ||
                    !m.Method.DeclaringType!.IsAssignableFrom(other.Method.DeclaringType))).ToList();
                if (mostDerived.Count == 1)
                    return mostDerived[0];
                if (mostDerived.Count > 0)
                    tied = mostDerived;

                // tie-break 2: candidates that differ only at parameters receiving interpreted
                // lambdas (Sum's ten selector overloads). The adapter can coerce the body to any
                // of them, so first prefer the overload whose delegate return type matches the
                // lambda's actual result (xs.Sum(x => x * x) must pick Func<int,int>→int, not
                // Func<int,decimal>); otherwise pick deterministically.
                if (TiedOnlyAtLambdaParameters(tied, arguments))
                {
                    var byReturn = PreferByLambdaReturnType(tied, arguments);
                    return byReturn ?? tied.OrderBy(m => Signature(m.Method), StringComparer.Ordinal).First();
                }

                // tie-break 3: C# "better function member" — when the coarse score ties (e.g.
                // both FromMinutes(long) and FromMinutes(double) are numeric matches for an int),
                // pick the one whose parameter types are the better conversion targets:
                // int→long beats int→double because long→double exists but not the reverse.
                var better = BestByConversion(tied, arguments);
                if (better != null)
                    return better;

                var signatures = tied.Select(m => Signature(m.Method)).ToList();
                throw new PraxisBindException(ErrorCodes.AmbiguousOverload,
                    $"call to '{displayName}' is ambiguous between:\n  " + string.Join("\n  ", signatures), span, signatures);
            }
            return applicable[0];
        }

        private static bool SameMethod(MethodBase a, MethodBase b) => a == b;

        /// <summary>
        /// Among candidates tied only at lambda parameters, prefer the one whose delegate return
        /// type equals the lambda body's actual runtime type (sampled against a source element).
        /// This is what makes selector overloads like Sum/Max/Min bind to the numeric type the
        /// selector really produces. Returns null when it can't sample or find a unique match.
        /// </summary>
        private Match<T> PreferByLambdaReturnType<T>(List<Match<T>> tied, IReadOnlyList<EvalValue> arguments)
            where T : MethodBase
        {
            // locate a single-parameter lambda argument and its slot
            var lambdaIndex = -1;
            Invocation.LambdaValue lambda = null;
            for (var i = 0; i < arguments.Count; i++)
            {
                if (arguments[i].Value is Invocation.LambdaValue lv)
                {
                    if (lambdaIndex >= 0) return null; // more than one lambda — don't guess
                    lambdaIndex = i;
                    lambda = lv;
                }
            }
            if (lambda == null || lambda.ParameterCount != 1) return null;

            // sample the selector against the first element of a source sequence argument
            if (!TryFirstSequenceElement(arguments, lambdaIndex, out var sample)) return null;
            Type resultType;
            try
            {
                var result = lambda.Body(new[] { sample });
                if (result == null) return null;
                resultType = result.GetType();
            }
            catch
            {
                return null;
            }

            var matches = new List<Match<T>>();
            foreach (var candidate in tied)
            {
                var parameters = candidate.Method.GetParameters();
                if (lambdaIndex >= parameters.Length) return null;
                var pType = parameters[lambdaIndex].ParameterType;
                if (!typeof(Delegate).IsAssignableFrom(pType) && !pType.IsGenericType) continue;
                var invoke = pType.GetMethod("Invoke");
                if (invoke == null || invoke.ReturnType != resultType) continue;
                matches.Add(candidate);
            }
            // several overloads may share the winning return type (e.g. Max's specific and fully
            // generic forms both yield int) — they produce the same-typed result, so any is
            // correct; pick deterministically. No match → let the caller fall back.
            return matches.Count == 0 ? null
                : matches.OrderBy(m => Signature(m.Method), StringComparer.Ordinal).First();
        }

        /// <summary>First element of any sequence argument other than the lambda itself.</summary>
        private static bool TryFirstSequenceElement(IReadOnlyList<EvalValue> arguments, int skipIndex, out object first)
        {
            first = null;
            for (var i = 0; i < arguments.Count; i++)
            {
                if (i == skipIndex || arguments[i].IsNull) continue;
                if (arguments[i].Value is string || !(arguments[i].Value is System.Collections.IEnumerable seq)) continue;
                foreach (var item in seq)
                {
                    first = item;
                    return item != null;
                }
            }
            return false;
        }

        /// <summary>
        /// C# "better function member" tie-break (§ Better conversion from expression). Returns the
        /// unique candidate that is better than every other — better at some argument and worse at
        /// none — comparing parameter types as conversion targets. Conservative: only positional,
        /// same-arity candidates; returns null (stay ambiguous) if there's no unique winner.
        /// </summary>
        private Match<T> BestByConversion<T>(List<Match<T>> tied, IReadOnlyList<EvalValue> arguments)
            where T : MethodBase
        {
            if (_argumentNames != null) return null;
            var arity = tied[0].Method.GetParameters().Length;
            if (arity != arguments.Count) return null;
            foreach (var m in tied)
                if (m.Method.GetParameters().Length != arity) return null;

            foreach (var candidate in tied)
            {
                var wins = true;
                foreach (var other in tied)
                {
                    if (ReferenceEquals(candidate, other)) continue;
                    if (!IsBetterFunctionMember(candidate.Method, other.Method, arguments))
                    {
                        wins = false;
                        break;
                    }
                }
                if (wins)
                    return candidate;
            }
            return null;
        }

        private static bool IsBetterFunctionMember(MethodBase a, MethodBase b, IReadOnlyList<EvalValue> arguments)
        {
            var pa = a.GetParameters();
            var pb = b.GetParameters();
            var anyBetter = false;
            for (var i = 0; i < arguments.Count; i++)
            {
                if (arguments[i].IsNull || arguments[i].Value is Invocation.LambdaValue)
                    continue; // no ranking signal from these
                var cmp = CompareConversionTarget(arguments[i].EffectiveType,
                    pa[i].ParameterType, pb[i].ParameterType);
                if (cmp < 0) return false;   // a is worse somewhere → not better overall
                if (cmp > 0) anyBetter = true;
            }
            return anyBetter;
        }

        /// <summary>+1 if t1 is the better target for argType, -1 if t2 is, 0 if neither dominates.</summary>
        private static int CompareConversionTarget(Type argType, Type t1, Type t2)
        {
            if (t1 == t2) return 0;
            if (argType == t1) return 1;   // exact match is unbeatable
            if (argType == t2) return -1;

            var n1 = Nullable.GetUnderlyingType(t1) ?? t1;
            var n2 = Nullable.GetUnderlyingType(t2) ?? t2;
            var numeric1 = NumericConversions.IsNumeric(n1) && NumericConversions.HasImplicit(argType, n1);
            var numeric2 = NumericConversions.IsNumeric(n2) && NumericConversions.HasImplicit(argType, n2);
            if (numeric1 && numeric2)
            {
                // the smaller target (t1 implicitly converts to t2) is the better one
                var oneToTwo = NumericConversions.HasImplicit(n1, n2);
                var twoToOne = NumericConversions.HasImplicit(n2, n1);
                if (oneToTwo && !twoToOne) return 1;
                if (twoToOne && !oneToTwo) return -1;
            }
            return 0;
        }

        private static bool TiedOnlyAtLambdaParameters<T>(List<Match<T>> tied, IReadOnlyList<EvalValue> arguments)
            where T : MethodBase
        {
            var reference = tied[0].Method.GetParameters();
            foreach (var match in tied)
            {
                var parameters = match.Method.GetParameters();
                if (parameters.Length != reference.Length)
                    return false;
                for (var i = 0; i < parameters.Length; i++)
                {
                    if (parameters[i].ParameterType == reference[i].ParameterType)
                        continue;
                    // positions that differ must all have received a lambda argument
                    var argIndex = arguments.Count == parameters.Length ? i : i - (parameters.Length - arguments.Count);
                    if (argIndex < 0 || argIndex >= arguments.Count ||
                        !(arguments[argIndex].Value is Invocation.LambdaValue))
                        return false;
                }
            }
            return true;
        }

        private IReadOnlyList<string> _argumentNames;

        private Match<T> TryMatch<T>(T candidate, ParameterInfo[] parameters, IReadOnlyList<EvalValue> arguments)
            where T : MethodBase
        {
            // Prefer the normal (unexpanded) form; if it doesn't apply and the method ends in a
            // params array, try the expanded form (packing trailing args into that array).
            var normal = TryMatchNormal(candidate, parameters, arguments);
            if (normal != null)
                return normal;
            return HasParamArray(parameters) ? TryMatchExpanded(candidate, parameters, arguments) : null;
        }

        private static bool HasParamArray(ParameterInfo[] parameters) =>
            parameters.Length > 0 && parameters[parameters.Length - 1].IsDefined(typeof(ParamArrayAttribute), false);

        /// <summary>
        /// Expanded params form: the fixed leading parameters bind one arg each, and every
        /// remaining positional arg is coerced into the trailing params array. Carries a penalty
        /// so the normal form and non-params overloads always win a tie (C# § expanded form).
        /// </summary>
        private Match<T> TryMatchExpanded<T>(T candidate, ParameterInfo[] parameters, IReadOnlyList<EvalValue> arguments)
            where T : MethodBase
        {
            if (_argumentNames != null)
                for (var i = 0; i < _argumentNames.Count; i++)
                    if (_argumentNames[i] != null)
                        return null; // named args + params expansion: not supported

            var paramsIndex = parameters.Length - 1;
            if (arguments.Count < paramsIndex)
                return null; // not enough args to fill the fixed parameters

            var elementType = parameters[paramsIndex].ParameterType.GetElementType();
            var coerced = new object[parameters.Length];
            var score = 0;

            // fixed leading parameters
            for (var i = 0; i < paramsIndex; i++)
            {
                var kind = Classify(arguments[i], parameters[i].ParameterType);
                if (kind == ConversionKind.None)
                    return null;
                score += (int)kind * 10;
                coerced[i] = Coerce(arguments[i], parameters[i].ParameterType, kind);
            }

            // remaining args → the params array
            var extra = arguments.Count - paramsIndex;
            var array = Array.CreateInstance(elementType, extra);
            for (var j = 0; j < extra; j++)
            {
                var arg = arguments[paramsIndex + j];
                var kind = Classify(arg, elementType);
                if (kind == ConversionKind.None)
                    return null;
                score += (int)kind * 10;
                array.SetValue(Coerce(arg, elementType, kind), j);
            }
            coerced[paramsIndex] = array;
            score += 1000; // expansion penalty: normal-form / non-params overloads win ties

            return new Match<T> { Method = candidate, CoercedArguments = coerced, Score = score };
        }

        private Match<T> TryMatchNormal<T>(T candidate, ParameterInfo[] parameters, IReadOnlyList<EvalValue> arguments)
            where T : MethodBase
        {
            // map each argument to a parameter slot (positional first, then by name)
            var slotOf = new int[arguments.Count];
            var sawNamed = false;
            for (var i = 0; i < arguments.Count; i++)
            {
                var name = _argumentNames != null && i < _argumentNames.Count ? _argumentNames[i] : null;
                if (name == null)
                {
                    if (sawNamed || i >= parameters.Length)
                        return null; // positional after named, or too many args
                    slotOf[i] = i;
                }
                else
                {
                    sawNamed = true;
                    var slot = Array.FindIndex(parameters, p => p.Name == name);
                    if (slot < 0)
                        return null;
                    slotOf[i] = slot;
                }
            }

            var coerced = new object[parameters.Length];
            var filled = new bool[parameters.Length];
            var score = 0;

            for (var i = 0; i < arguments.Count; i++)
            {
                var slot = slotOf[i];
                if (filled[slot])
                    return null; // same parameter twice
                var kind = Classify(arguments[i], parameters[slot].ParameterType);
                if (kind == ConversionKind.None)
                    return null;
                score += (int)kind * 10;
                coerced[slot] = Coerce(arguments[i], parameters[slot].ParameterType, kind);
                filled[slot] = true;
            }

            for (var slot = 0; slot < parameters.Length; slot++)
            {
                if (filled[slot])
                    continue;
                if (!parameters[slot].HasDefaultValue)
                    return null;
                coerced[slot] = parameters[slot].DefaultValue;
                score += 1; // prefer overloads with fewer defaulted params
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

            // interpreted lambda against a delegate-typed parameter: arity compatibility
            if (argument.Value is Invocation.LambdaValue lambda)
                return Invocation.DelegateBinder.IsCompatible(lambda, parameterType)
                    ? ConversionKind.Identity
                    : ConversionKind.None;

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
            if (argument.Value is Invocation.LambdaValue lambda)
                return Invocation.DelegateBinder.Bind(lambda, parameterType);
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
