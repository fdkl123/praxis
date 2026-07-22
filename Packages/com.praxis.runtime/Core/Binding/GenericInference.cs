using System;
using System.Collections.Generic;
using Praxis.Evaluation;

namespace Praxis.Binding
{
    /// <summary>
    /// Structural generic type inference: unifies parameter types against argument runtime
    /// types — direct T, T[], byref, and generic interface/base positions (IEnumerable&lt;T&gt;).
    /// Depth-limited, no constraint solving (MakeGenericMethod surfaces constraint
    /// violations, wrapped into readable errors by the caller). Explicit type arguments
    /// are always the escape hatch when inference fails.
    /// </summary>
    public static class GenericInference
    {
        private const int MaxDepth = 8;

        /// <summary>
        /// Tries to close an open generic method over the given arguments.
        /// Returns null when inference is incomplete or instantiation fails.
        /// </summary>
        public static System.Reflection.MethodInfo TryInfer(
            System.Reflection.MethodInfo definition, IReadOnlyList<EvalValue> arguments)
        {
            if (!definition.IsGenericMethodDefinition)
                return definition;

            var typeParams = definition.GetGenericArguments();
            var map = new Dictionary<Type, Type>();
            var parameters = definition.GetParameters();

            var count = Math.Min(parameters.Length, arguments.Count);
            for (var i = 0; i < count; i++)
            {
                if (arguments[i].IsNull)
                    continue; // null carries no inference information
                Unify(parameters[i].ParameterType, arguments[i].EffectiveType, map, 0);
            }

            var closed = new Type[typeParams.Length];
            for (var i = 0; i < typeParams.Length; i++)
            {
                if (map.TryGetValue(typeParams[i], out closed[i]))
                    continue;

                // A type param reachable only through an interpreted lambda's RETURN position
                // (e.g. Select's TResult) carries no static type. Recover it by running the
                // selector once against the first element of the source sequence, so
                // `xs.Select(x => x * 2)` infers IEnumerable<int>, not IEnumerable<object>,
                // and downstream `Sum()` resolves. Falls back to object when unsampleable.
                closed[i] = InferFromLambdaReturn(definition, parameters, arguments, typeParams[i], map)
                            ?? typeof(object);
            }

            try
            {
                return definition.MakeGenericMethod(closed);
            }
            catch (ArgumentException)
            {
                return null; // constraint violation
            }
        }

        /// <summary>
        /// Finds a lambda argument whose delegate RETURN position mentions <paramref name="target"/>,
        /// runs its interpreted body against a sample element drawn from a source sequence
        /// argument, and recovers the target's type from the runtime result. Handles selectors
        /// whose first parameter is the source element and whose remaining parameters are concrete
        /// (e.g. the <c>int</c> index in <c>Select((x, i) =&gt; …)</c>), and return positions that
        /// merely contain the target (<c>SelectMany</c>'s <c>Func&lt;T, IEnumerable&lt;TResult&gt;&gt;</c>).
        /// Returns null when it can't sample safely.
        /// </summary>
        private static Type InferFromLambdaReturn(System.Reflection.MethodInfo definition,
            System.Reflection.ParameterInfo[] parameters, IReadOnlyList<EvalValue> arguments,
            Type target, Dictionary<Type, Type> map)
        {
            for (var i = 0; i < parameters.Length && i < arguments.Count; i++)
            {
                var pType = parameters[i].ParameterType;
                if (!pType.IsGenericType) continue;
                if (!(arguments[i].Value is Invocation.LambdaValue lambda)) continue;

                var delegateArgs = pType.GetGenericArguments();
                var ret = delegateArgs[delegateArgs.Length - 1];   // Func<...,TResult> return
                if (!Mentions(ret, target)) continue;              // TResult, or IEnumerable<TResult>, …

                var inputCount = delegateArgs.Length - 1;
                if (inputCount != lambda.ParameterCount || inputCount < 1) continue;

                // Build a sample argument for each selector input. A generic-parameter input
                // (Select's TSource, Zip's TFirst/TSecond) is sampled from a source sequence of
                // its mapped element type; a concrete input (Select's int index) gets a default.
                var sampleArgs = new object[inputCount];
                var sampleable = true;
                for (var k = 0; k < inputCount; k++)
                {
                    var inp = delegateArgs[k];
                    if (inp.IsGenericParameter)
                    {
                        var mappedType = map.TryGetValue(inp, out var m) ? m : null;
                        if (mappedType == null || !TryFirstElement(arguments, mappedType, out var s))
                        {
                            sampleable = false;
                            break;
                        }
                        sampleArgs[k] = s;
                    }
                    else
                    {
                        sampleArgs[k] = inp.IsValueType ? Activator.CreateInstance(inp) : null;
                    }
                }
                if (!sampleable) continue;

                try
                {
                    var result = lambda.Body(sampleArgs);
                    if (result == null) return typeof(object);
                    // unify the declared return shape against the concrete result so the target
                    // is recovered whether it IS the return type or sits inside it.
                    Unify(ret, result.GetType(), map, 0);
                    return map.TryGetValue(target, out var inferred) ? inferred : result.GetType();
                }
                catch
                {
                    return null; // selector threw on the sample — don't guess
                }
            }
            return null;
        }

        /// <summary>True if <paramref name="target"/> is <paramref name="type"/> or appears within its generic arguments.</summary>
        private static bool Mentions(Type type, Type target)
        {
            if (type == target) return true;
            if (!type.IsGenericType) return false;
            foreach (var arg in type.GetGenericArguments())
                if (Mentions(arg, target)) return true;
            return false;
        }

        /// <summary>First element of a source-sequence argument whose element is compatible with the selector input.</summary>
        private static bool TryFirstElement(IReadOnlyList<EvalValue> arguments, Type inputType, out object first)
        {
            first = null;
            foreach (var arg in arguments)
            {
                if (arg.IsNull || !(arg.Value is System.Collections.IEnumerable seq) || arg.Value is string)
                    continue;
                foreach (var item in seq)
                {
                    if (item == null || inputType.IsInstanceOfType(item))
                    {
                        first = item;
                        return item != null; // a null first element gives no type info
                    }
                    break; // element type doesn't match this selector's input; try next arg
                }
            }
            return false;
        }

        private static void Unify(Type parameter, Type argument, Dictionary<Type, Type> map, int depth)
        {
            if (depth > MaxDepth || parameter == null || argument == null)
                return;

            if (parameter.IsByRef)
            {
                Unify(parameter.GetElementType(), argument, map, depth + 1);
                return;
            }

            if (parameter.IsGenericParameter)
            {
                // first binding wins; numeric widening between candidate bindings not attempted
                if (!map.ContainsKey(parameter))
                    map[parameter] = argument;
                return;
            }

            if (parameter.IsArray && argument.IsArray)
            {
                Unify(parameter.GetElementType(), argument.GetElementType(), map, depth + 1);
                return;
            }

            if (!parameter.IsGenericType)
                return;

            var definition = parameter.GetGenericTypeDefinition();

            // exact constructed match on the argument type or one of its bases/interfaces
            foreach (var candidate in SelfBasesAndInterfaces(argument))
            {
                if (candidate.IsGenericType && candidate.GetGenericTypeDefinition() == definition)
                {
                    var parameterArgs = parameter.GetGenericArguments();
                    var candidateArgs = candidate.GetGenericArguments();
                    for (var i = 0; i < parameterArgs.Length && i < candidateArgs.Length; i++)
                        Unify(parameterArgs[i], candidateArgs[i], map, depth + 1);
                    return;
                }
            }

            // arrays implement IEnumerable<T>/IList<T>
            if (argument.IsArray && (definition == typeof(IEnumerable<>) ||
                                     definition == typeof(IList<>) ||
                                     definition == typeof(IReadOnlyList<>) ||
                                     definition == typeof(ICollection<>) ||
                                     definition == typeof(IReadOnlyCollection<>)))
            {
                Unify(parameter.GetGenericArguments()[0], argument.GetElementType(), map, depth + 1);
            }
        }

        private static IEnumerable<Type> SelfBasesAndInterfaces(Type type)
        {
            for (var current = type; current != null; current = current.BaseType)
                yield return current;
            foreach (var iface in type.GetInterfaces())
                yield return iface;
        }
    }
}
