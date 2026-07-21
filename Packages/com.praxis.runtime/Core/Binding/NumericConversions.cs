using System;
using System.Collections.Generic;

namespace Praxis.Binding
{
    /// <summary>
    /// The C# implicit numeric conversion table (§10.2.3) and binary numeric promotion
    /// (§12.4.7.3). Shared by overload resolution, argument coercion, and the operator
    /// engine — this single table is what fixes a naive interpreter's `longField.Equals(26124)` trap.
    /// </summary>
    public static class NumericConversions
    {
        private static readonly Dictionary<Type, Type[]> s_implicit = new Dictionary<Type, Type[]>
        {
            [typeof(sbyte)] = new[] { typeof(short), typeof(int), typeof(long), typeof(float), typeof(double), typeof(decimal) },
            [typeof(byte)] = new[] { typeof(short), typeof(ushort), typeof(int), typeof(uint), typeof(long), typeof(ulong), typeof(float), typeof(double), typeof(decimal) },
            [typeof(short)] = new[] { typeof(int), typeof(long), typeof(float), typeof(double), typeof(decimal) },
            [typeof(ushort)] = new[] { typeof(int), typeof(uint), typeof(long), typeof(ulong), typeof(float), typeof(double), typeof(decimal) },
            [typeof(int)] = new[] { typeof(long), typeof(float), typeof(double), typeof(decimal) },
            [typeof(uint)] = new[] { typeof(long), typeof(ulong), typeof(float), typeof(double), typeof(decimal) },
            [typeof(long)] = new[] { typeof(float), typeof(double), typeof(decimal) },
            [typeof(ulong)] = new[] { typeof(float), typeof(double), typeof(decimal) },
            [typeof(char)] = new[] { typeof(ushort), typeof(int), typeof(uint), typeof(long), typeof(ulong), typeof(float), typeof(double), typeof(decimal) },
            [typeof(float)] = new[] { typeof(double) },
        };

        public static bool IsNumeric(Type type)
        {
            if (type == null || !type.IsPrimitive && type != typeof(decimal)) return false;
            return type != typeof(bool) && type != typeof(IntPtr) && type != typeof(UIntPtr);
        }

        /// <summary>True when <paramref name="from"/> implicitly converts to <paramref name="to"/> numerically.</summary>
        public static bool HasImplicit(Type from, Type to)
        {
            if (from == to) return true;
            return s_implicit.TryGetValue(from, out var targets) && Array.IndexOf(targets, to) >= 0;
        }

        /// <summary>
        /// Binary numeric promotion: the common type both operands convert to, or null when
        /// the combination is invalid (e.g. ulong with a signed type, decimal with float).
        /// </summary>
        public static Type Promote(Type left, Type right)
        {
            if (!IsNumeric(left) && left != typeof(char)) return null;
            if (!IsNumeric(right) && right != typeof(char)) return null;

            if (left == typeof(decimal) || right == typeof(decimal))
            {
                var other = left == typeof(decimal) ? right : left;
                if (other == typeof(float) || other == typeof(double)) return null;
                return typeof(decimal);
            }
            if (left == typeof(double) || right == typeof(double)) return typeof(double);
            if (left == typeof(float) || right == typeof(float)) return typeof(float);
            if (left == typeof(ulong) || right == typeof(ulong))
            {
                var other = left == typeof(ulong) ? right : left;
                if (other == typeof(sbyte) || other == typeof(short) || other == typeof(int) || other == typeof(long))
                    return null; // C#: ulong with signed operand is a compile error
                return typeof(ulong);
            }
            if (left == typeof(long) || right == typeof(long)) return typeof(long);
            if (left == typeof(uint) || right == typeof(uint))
            {
                var other = left == typeof(uint) ? right : left;
                if (other == typeof(sbyte) || other == typeof(short) || other == typeof(int))
                    return typeof(long);
                return typeof(uint);
            }
            return typeof(int);
        }

        /// <summary>Converts a boxed numeric/char value to the target numeric type.</summary>
        public static object ChangeType(object value, Type target)
        {
            if (value is char c && target != typeof(char))
                value = (int)c;
            return Convert.ChangeType(value, target, System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
