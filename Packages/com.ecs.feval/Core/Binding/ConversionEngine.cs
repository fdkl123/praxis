using System;
using System.Linq;
using System.Reflection;
using Ecs.Feval.Errors;
using Ecs.Feval.Evaluation;
using Ecs.Feval.Text;

namespace Ecs.Feval.Binding
{
    /// <summary>
    /// All conversion logic in one place (mirroring Roslyn's separation from overload
    /// resolution): identity / reference / boxing / unboxing / numeric (implicit and
    /// explicit-truncating) / enum ↔ integral / Nullable wrap-unwrap / user-defined
    /// op_Implicit + op_Explicit. Cast semantics are unchecked (C# default): (int)3.9 == 3,
    /// (byte)300 == 44.
    /// </summary>
    public static class ConversionEngine
    {
        /// <summary>Explicit cast `(T)value` with full C# semantics.</summary>
        public static EvalValue Cast(EvalValue value, Type target, TextSpan span)
        {
            if (value.IsNull)
            {
                if (target.IsValueType && Nullable.GetUnderlyingType(target) == null)
                    throw new FevalRuntimeException(ErrorCodes.InvalidCast,
                        $"cannot cast null to the value type {OverloadResolver.FriendlyName(target)}", span);
                return EvalValue.Null(target);
            }

            var source = value.Value.GetType();
            var underlyingTarget = Nullable.GetUnderlyingType(target) ?? target;

            // identity / reference up-cast
            if (underlyingTarget.IsAssignableFrom(source))
                return EvalValue.Of(value.Value, target);

            // numeric / char (unchecked truncation like C#)
            if (IsNumericOrChar(source) && IsNumericOrChar(underlyingTarget))
                return EvalValue.Of(NumericCastUnchecked(value.Value, underlyingTarget), target);

            // enum ↔ integral / enum ↔ enum
            if (source.IsEnum && (underlyingTarget.IsEnum || IsNumericOrChar(underlyingTarget)))
            {
                var raw = Convert.ChangeType(value.Value, Enum.GetUnderlyingType(source));
                return EvalValue.Of(underlyingTarget.IsEnum
                    ? Enum.ToObject(underlyingTarget, NumericCastUnchecked(raw, Enum.GetUnderlyingType(underlyingTarget)))
                    : NumericCastUnchecked(raw, underlyingTarget), target);
            }
            if (underlyingTarget.IsEnum && IsNumericOrChar(source))
            {
                var raw = NumericCastUnchecked(value.Value, Enum.GetUnderlyingType(underlyingTarget));
                return EvalValue.Of(Enum.ToObject(underlyingTarget, raw), target);
            }

            // user-defined conversions on either side
            var userMethod = FindUserConversion(source, underlyingTarget, implicitOnly: false);
            if (userMethod != null)
                return EvalValue.Of(userMethod.Invoke(null, new[] { CoerceForUser(value.Value, userMethod) }), target);

            // reference down-cast: runtime-checked
            if (!source.IsValueType && !underlyingTarget.IsValueType)
            {
                if (underlyingTarget.IsInstanceOfType(value.Value))
                    return EvalValue.Of(value.Value, target);
                throw new FevalRuntimeException(ErrorCodes.InvalidCast,
                    $"InvalidCastException: cannot cast {OverloadResolver.FriendlyName(source)} to {OverloadResolver.FriendlyName(underlyingTarget)}",
                    span);
            }

            // unboxing to exact value type
            if (underlyingTarget.IsValueType && source == typeof(object))
                return EvalValue.Of(value.Value, target);

            throw new FevalRuntimeException(ErrorCodes.InvalidCast,
                $"no conversion from {OverloadResolver.FriendlyName(source)} to {OverloadResolver.FriendlyName(target)}", span);
        }

        /// <summary>
        /// Implicit conversion for assignment/argument positions; null when none exists.
        /// </summary>
        public static bool TryImplicit(EvalValue value, Type target, out object converted)
        {
            converted = null;
            if (value.IsNull)
            {
                if (target.IsValueType && Nullable.GetUnderlyingType(target) == null)
                    return false;
                return true;
            }

            // interpreted lambda → concrete delegate (Func/Action/Predicate/Comparison/…)
            if (value.Value is Invocation.LambdaValue lambda)
            {
                if (!Invocation.DelegateBinder.IsCompatible(lambda, target))
                    return false;
                converted = Invocation.DelegateBinder.Bind(lambda, target);
                return true;
            }

            var source = value.Value.GetType();
            var underlyingTarget = Nullable.GetUnderlyingType(target) ?? target;

            if (underlyingTarget.IsAssignableFrom(source))
            {
                converted = value.Value;
                return true;
            }
            if (IsNumericOrChar(source) && IsNumericOrChar(underlyingTarget) &&
                NumericConversions.HasImplicit(source, underlyingTarget))
            {
                converted = NumericConversions.ChangeType(value.Value, underlyingTarget);
                return true;
            }
            var userMethod = FindUserConversion(source, underlyingTarget, implicitOnly: true);
            if (userMethod != null)
            {
                converted = userMethod.Invoke(null, new[] { CoerceForUser(value.Value, userMethod) });
                return true;
            }
            return false;
        }

        /// <summary>`expr is T` / the type test half of `expr is T name`.</summary>
        public static bool IsInstance(EvalValue value, Type target)
        {
            if (value.IsNull) return false;
            var underlying = Nullable.GetUnderlyingType(target) ?? target;
            return underlying.IsInstanceOfType(value.Value);
        }

        /// <summary>`expr as T` — reference/nullable conversions only, null on failure.</summary>
        public static EvalValue As(EvalValue value, Type target, TextSpan span)
        {
            if (target.IsValueType && Nullable.GetUnderlyingType(target) == null)
                throw new FevalBindException(ErrorCodes.NoConversion,
                    $"'as' requires a reference or nullable type; {OverloadResolver.FriendlyName(target)} is a value type — use a cast",
                    span);
            if (value.IsNull || !IsInstance(value, target))
                return EvalValue.Null(target);
            return EvalValue.Of(value.Value, target);
        }

        public static object DefaultOf(Type type) =>
            type.IsValueType && Nullable.GetUnderlyingType(type) == null
                ? Activator.CreateInstance(type)
                : null;

        // ---------------------------------------------------------------- internals

        private static bool IsNumericOrChar(Type type) =>
            NumericConversions.IsNumeric(type) || type == typeof(char);

        /// <summary>Unchecked numeric conversion matching C# cast semantics.</summary>
        public static object NumericCastUnchecked(object value, Type target)
        {
            if (value is char ch) value = (int)ch;

            // to char via integral round-trip
            if (target == typeof(char))
                return (char)(ushort)ToUInt64Truncating(value);

            if (target == typeof(float)) return Convert.ToSingle(ToDoubleLossless(value));
            if (target == typeof(double)) return ToDoubleLossless(value);
            if (target == typeof(decimal)) return Convert.ToDecimal(value, System.Globalization.CultureInfo.InvariantCulture);

            var bits = ToUInt64Truncating(value);
            if (target == typeof(sbyte)) return unchecked((sbyte)bits);
            if (target == typeof(byte)) return unchecked((byte)bits);
            if (target == typeof(short)) return unchecked((short)bits);
            if (target == typeof(ushort)) return unchecked((ushort)bits);
            if (target == typeof(int)) return unchecked((int)bits);
            if (target == typeof(uint)) return unchecked((uint)bits);
            if (target == typeof(long)) return unchecked((long)bits);
            if (target == typeof(ulong)) return bits;
            throw new InvalidOperationException($"not a numeric target: {target}");
        }

        private static double ToDoubleLossless(object value) => value switch
        {
            double d => d,
            float f => f,
            decimal m => (double)m,
            ulong ul => ul,
            long l => l,
            uint u => u,
            int i => i,
            ushort us => us,
            short s => s,
            byte b => b,
            sbyte sb => sb,
            _ => Convert.ToDouble(value, System.Globalization.CultureInfo.InvariantCulture),
        };

        private static ulong ToUInt64Truncating(object value) => value switch
        {
            double d => unchecked((ulong)(long)d),
            float f => unchecked((ulong)(long)f),
            decimal m => unchecked((ulong)(long)m),
            ulong ul => ul,
            long l => unchecked((ulong)l),
            uint u => u,
            int i => unchecked((ulong)(long)i),
            ushort us => us,
            short s => unchecked((ulong)(long)s),
            byte b => b,
            sbyte sb => unchecked((ulong)(long)sb),
            _ => Convert.ToUInt64(value, System.Globalization.CultureInfo.InvariantCulture),
        };

        private static MethodInfo FindUserConversion(Type source, Type target, bool implicitOnly)
        {
            foreach (var owner in new[] { source, target })
            {
                var methods = owner.GetMethods(BindingFlags.Public | BindingFlags.Static)
                    .Where(m => (m.Name == "op_Implicit" || (!implicitOnly && m.Name == "op_Explicit")) &&
                                m.ReturnType == target &&
                                m.GetParameters().Length == 1 &&
                                m.GetParameters()[0].ParameterType.IsAssignableFrom(source));
                var method = methods.FirstOrDefault();
                if (method != null)
                    return method;
            }
            return null;
        }

        private static object CoerceForUser(object value, MethodInfo conversion)
        {
            var parameterType = conversion.GetParameters()[0].ParameterType;
            if (value.GetType() != parameterType && NumericConversions.IsNumeric(value.GetType()) &&
                NumericConversions.IsNumeric(parameterType))
                return NumericConversions.ChangeType(value, parameterType);
            return value;
        }
    }
}
