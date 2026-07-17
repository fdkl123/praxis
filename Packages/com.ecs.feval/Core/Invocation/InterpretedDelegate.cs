using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Ecs.Feval.Contexts;
using Ecs.Feval.Evaluation;
using Ecs.Feval.Syntax;

namespace Ecs.Feval.Invocation
{
    /// <summary>
    /// A lambda expression captured with its scope, awaiting a target delegate type.
    /// Produced by evaluating LambdaSyntax; converted to a real delegate by
    /// <see cref="DelegateBinder"/> at call sites / assignments.
    /// </summary>
    public sealed class LambdaValue
    {
        public LambdaSyntax Syntax { get; }
        public VariableScope CapturedScope { get; }
        /// <summary>Evaluates the body: (arguments) → result. Provided by the evaluator.</summary>
        public Func<object[], object> Body { get; }

        public LambdaValue(LambdaSyntax syntax, VariableScope capturedScope, Func<object[], object> body)
        {
            Syntax = syntax;
            CapturedScope = capturedScope;
            Body = body;
        }

        public int ParameterCount => Syntax.Parameters.Count;

        public override string ToString() =>
            $"lambda ({string.Join(", ", Syntax.Parameters)}) => …";
    }

    /// <summary>
    /// Pre-compiled generic adapter classes hosting interpreted lambda bodies. Each
    /// concrete instantiation (InterpretedFunc&lt;Player,bool&gt;) is AOT-instantiable via
    /// IL2CPP full generic sharing (Unity 2022+); Delegate.CreateDelegate binds their
    /// Invoke to the exact target delegate type (Func/Action/Predicate/Comparison/...).
    /// </summary>
    public abstract class InterpretedAdapter
    {
        protected readonly Func<object[], object> Body;
        protected InterpretedAdapter(Func<object[], object> body) => Body = body;
    }

    public sealed class InterpretedFunc<TResult> : InterpretedAdapter
    {
        public InterpretedFunc(Func<object[], object> body) : base(body) { }
        public TResult Invoke() => Coerce<TResult>.From(Body(Array.Empty<object>()));
    }

    public sealed class InterpretedFunc<T1, TResult> : InterpretedAdapter
    {
        public InterpretedFunc(Func<object[], object> body) : base(body) { }
        public TResult Invoke(T1 a) => Coerce<TResult>.From(Body(new object[] { a }));
    }

    public sealed class InterpretedFunc<T1, T2, TResult> : InterpretedAdapter
    {
        public InterpretedFunc(Func<object[], object> body) : base(body) { }
        public TResult Invoke(T1 a, T2 b) => Coerce<TResult>.From(Body(new object[] { a, b }));
    }

    public sealed class InterpretedFunc<T1, T2, T3, TResult> : InterpretedAdapter
    {
        public InterpretedFunc(Func<object[], object> body) : base(body) { }
        public TResult Invoke(T1 a, T2 b, T3 c) => Coerce<TResult>.From(Body(new object[] { a, b, c }));
    }

    public sealed class InterpretedAction : InterpretedAdapter
    {
        public InterpretedAction(Func<object[], object> body) : base(body) { }
        public void Invoke() => Body(Array.Empty<object>());
    }

    public sealed class InterpretedAction<T1> : InterpretedAdapter
    {
        public InterpretedAction(Func<object[], object> body) : base(body) { }
        public void Invoke(T1 a) => Body(new object[] { a });
    }

    public sealed class InterpretedAction<T1, T2> : InterpretedAdapter
    {
        public InterpretedAction(Func<object[], object> body) : base(body) { }
        public void Invoke(T1 a, T2 b) => Body(new object[] { a, b });
    }

    public sealed class InterpretedAction<T1, T2, T3> : InterpretedAdapter
    {
        public InterpretedAction(Func<object[], object> body) : base(body) { }
        public void Invoke(T1 a, T2 b, T3 c) => Body(new object[] { a, b, c });
    }

    /// <summary>Return-value coercion with implicit numeric widening (body returns int, TResult is long…).</summary>
    internal static class Coerce<T>
    {
        public static T From(object value)
        {
            if (value is T typed) return typed;
            if (value == null) return default;
            if (Binding.NumericConversions.IsNumeric(typeof(T)))
                return (T)Binding.NumericConversions.ChangeType(value, typeof(T));
            return (T)value;
        }
    }

    /// <summary>Builds a concrete delegate of an arbitrary target type over a LambdaValue.</summary>
    public static class DelegateBinder
    {
        public static bool IsDelegateType(Type type) =>
            typeof(Delegate).IsAssignableFrom(type) && type != typeof(Delegate) && type != typeof(MulticastDelegate);

        /// <summary>Arity + returnability compatibility check (cheap, used by overload filtering).</summary>
        public static bool IsCompatible(LambdaValue lambda, Type delegateType)
        {
            if (!IsDelegateType(delegateType)) return false;
            var invoke = delegateType.GetMethod("Invoke");
            return invoke != null && invoke.GetParameters().Length == lambda.ParameterCount &&
                   lambda.ParameterCount <= 3;
        }

        /// <summary>Creates the delegate; throws on AOT-missing instantiations with a targeted message.</summary>
        public static Delegate Bind(LambdaValue lambda, Type delegateType)
        {
            var invoke = delegateType.GetMethod("Invoke")
                ?? throw new ArgumentException($"{delegateType} is not a delegate type");
            var parameters = invoke.GetParameters().Select(p => p.ParameterType).ToArray();
            var returnsVoid = invoke.ReturnType == typeof(void);

            Type adapterDefinition = returnsVoid
                ? parameters.Length switch
                {
                    0 => typeof(InterpretedAction),
                    1 => typeof(InterpretedAction<>),
                    2 => typeof(InterpretedAction<,>),
                    3 => typeof(InterpretedAction<,,>),
                    _ => throw new NotSupportedException($"lambdas with {parameters.Length} parameters are not supported (max 3)"),
                }
                : parameters.Length switch
                {
                    0 => typeof(InterpretedFunc<>),
                    1 => typeof(InterpretedFunc<,>),
                    2 => typeof(InterpretedFunc<,,>),
                    3 => typeof(InterpretedFunc<,,,>),
                    _ => throw new NotSupportedException($"lambdas with {parameters.Length} parameters are not supported (max 3)"),
                };

            var typeArgs = returnsVoid ? parameters : parameters.Append(invoke.ReturnType).ToArray();
            Type adapterType;
            try
            {
                adapterType = adapterDefinition.IsGenericTypeDefinition
                    ? adapterDefinition.MakeGenericType(typeArgs)
                    : adapterDefinition;
            }
            catch (NotSupportedException ex)
            {
                throw new NotSupportedException(
                    $"AOT instantiation missing for interpreted lambda adapter over ({string.Join(", ", typeArgs.Select(t => t.Name))}) — add it to AOTGenericReferences or use a HybridCLR interpreter assembly",
                    ex);
            }

            var adapter = Activator.CreateInstance(adapterType, lambda.Body);
            var adapterInvoke = adapterType.GetMethod("Invoke", BindingFlags.Public | BindingFlags.Instance);
            return Delegate.CreateDelegate(delegateType, adapter, adapterInvoke);
        }
    }
}
