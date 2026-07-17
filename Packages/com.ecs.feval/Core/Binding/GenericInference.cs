using System;
using System.Collections.Generic;
using Ecs.Feval.Evaluation;

namespace Ecs.Feval.Binding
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
                if (!map.TryGetValue(typeParams[i], out closed[i]))
                {
                    // Pragmatic divergence from C#: type params only reachable through an
                    // interpreted-lambda argument (Select's TResult) carry no runtime type
                    // info — bind them to object. The interpreter works on runtime types,
                    // so IEnumerable<object> chains keep composing; constraints that
                    // reject object surface via the MakeGenericMethod catch below.
                    closed[i] = typeof(object);
                }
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
