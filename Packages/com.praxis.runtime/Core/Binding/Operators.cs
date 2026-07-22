using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Praxis.Errors;
using Praxis.Evaluation;
using Praxis.Syntax;
using Praxis.Text;

namespace Praxis.Binding
{
    /// <summary>
    /// Operator semantics following C#: binary numeric promotion, null-safe string
    /// concatenation ("a" + null == "a"), enum handling, and user-defined operator
    /// fallback. Comparisons/logical/bitwise complete the set in Core-B.
    /// </summary>
    public static class Operators
    {
        public static EvalValue Unary(UnaryOperator op, EvalValue operand, TextSpan span)
        {
            switch (op)
            {
                case UnaryOperator.Plus:
                    RequireNumeric(operand, "+", span);
                    return operand;

                case UnaryOperator.Minus:
                {
                    if (TryUserUnary(operand, "op_UnaryNegation", out var user))
                        return user;
                    RequireNumeric(operand, "-", span);
                    var type = PromoteUnary(operand.EffectiveType);
                    var value = NumericConversions.ChangeType(operand.Value, type);
                    return EvalValue.Of(NegateCore(value, type, span), type);
                }

                case UnaryOperator.LogicalNot:
                {
                    if (operand.Value is bool b)
                        return EvalValue.Of(!b);
                    throw OperandError("!", operand, span);
                }

                case UnaryOperator.BitwiseNot:
                {
                    RequireNumeric(operand, "~", span);
                    var type = PromoteUnary(operand.EffectiveType);
                    var value = NumericConversions.ChangeType(operand.Value, type);
                    object result = value switch
                    {
                        int i => ~i,
                        uint u => ~u,
                        long l => ~l,
                        ulong ul => ~ul,
                        _ => throw OperandError("~", operand, span),
                    };
                    return EvalValue.Of(result, result.GetType());
                }

                default:
                    throw new PraxisBindException(ErrorCodes.OperatorNotDefined,
                        $"unary operator '{op}' is not implemented yet", span);
            }
        }

        private static object NegateCore(object value, Type type, TextSpan span)
        {
            if (type == typeof(int)) return -(int)value;
            if (type == typeof(long)) return -(long)value;
            if (type == typeof(float)) return -(float)value;
            if (type == typeof(double)) return -(double)value;
            if (type == typeof(decimal)) return -(decimal)value;
            if (type == typeof(uint)) return -(long)(uint)value; // C#: -uint yields long
            throw new PraxisBindException(ErrorCodes.OperatorNotDefined,
                $"cannot negate a value of type {type.Name}", span);
        }

        private static Type PromoteUnary(Type type)
        {
            if (type == typeof(sbyte) || type == typeof(byte) || type == typeof(short) ||
                type == typeof(ushort) || type == typeof(char))
                return typeof(int);
            return type;
        }

        public static EvalValue Binary(BinaryOperator op, EvalValue left, EvalValue right, TextSpan span)
        {
            // Lifted Nullable<T> operators: when an operand is null in a numeric-nullable context,
            // arithmetic/bitwise/shift yield null and relational yields false — matching C#.
            // (String concat, ==/!=, and ??/&&/|| are handled by their own paths.)
            if ((left.IsNull || right.IsNull) && IsNumericNullableLift(op, left, right)
                && TryLiftedNull(op, left, right, out var lifted))
                return lifted;

            switch (op)
            {
                case BinaryOperator.Add:
                    // string concat treats null as empty (real C# semantics, a naive interpreter threw)
                    if (left.Value is string || right.Value is string ||
                        (left.EffectiveType == typeof(string) && right.IsNull) ||
                        (right.EffectiveType == typeof(string) && left.IsNull))
                        return EvalValue.Of(string.Concat(ToConcatString(left), ToConcatString(right)));
                    return Arithmetic(op, left, right, span);

                case BinaryOperator.Subtract:
                case BinaryOperator.Multiply:
                case BinaryOperator.Divide:
                case BinaryOperator.Modulo:
                    return Arithmetic(op, left, right, span);

                case BinaryOperator.Equal:
                    return EvalValue.Of(AreEqual(left, right, span));
                case BinaryOperator.NotEqual:
                    return EvalValue.Of(!AreEqual(left, right, span));

                case BinaryOperator.LessThan:
                case BinaryOperator.GreaterThan:
                case BinaryOperator.LessThanOrEqual:
                case BinaryOperator.GreaterThanOrEqual:
                    return Relational(op, left, right, span);

                case BinaryOperator.BitwiseAnd:
                case BinaryOperator.BitwiseOr:
                case BinaryOperator.BitwiseXor:
                    return Bitwise(op, left, right, span);

                case BinaryOperator.LeftShift:
                case BinaryOperator.RightShift:
                    return Shift(op, left, right, span);

                // && / || / ?? short-circuit in the evaluator (RHS must stay unevaluated)
                default:
                    throw new PraxisBindException(ErrorCodes.OperatorNotDefined,
                        $"operator '{Symbol(op)}' must be handled by the evaluator", span);
            }
        }

        // ---------------------------------------------------------------- nullable lifting

        /// <summary>Numeric operand for lifting: a numeric value, or a (possibly null) nullable-numeric.</summary>
        private static bool NumericNullableOperand(EvalValue v)
        {
            if (!v.IsNull)
                return IsNumericLike(v.EffectiveType);
            var underlying = v.StaticType != null ? Nullable.GetUnderlyingType(v.StaticType) : null;
            return underlying != null && IsNumericLike(underlying);
        }

        /// <summary>
        /// True when <paramref name="op"/> lifts over nullable numerics and both operands are
        /// numeric-nullable (so an untyped `null + 5` still falls through to the normal error).
        /// </summary>
        private static bool IsNumericNullableLift(BinaryOperator op, EvalValue left, EvalValue right)
        {
            switch (op)
            {
                case BinaryOperator.Add:
                    // string concat takes priority over numeric lifting
                    if (left.Value is string || right.Value is string ||
                        (left.EffectiveType == typeof(string) && right.IsNull) ||
                        (right.EffectiveType == typeof(string) && left.IsNull))
                        return false;
                    break;
                case BinaryOperator.Subtract:
                case BinaryOperator.Multiply:
                case BinaryOperator.Divide:
                case BinaryOperator.Modulo:
                case BinaryOperator.BitwiseAnd:
                case BinaryOperator.BitwiseOr:
                case BinaryOperator.BitwiseXor:
                case BinaryOperator.LeftShift:
                case BinaryOperator.RightShift:
                case BinaryOperator.LessThan:
                case BinaryOperator.GreaterThan:
                case BinaryOperator.LessThanOrEqual:
                case BinaryOperator.GreaterThanOrEqual:
                    break;
                default:
                    return false; // ==/!=, ??, &&, || handled elsewhere
            }
            return NumericNullableOperand(left) && NumericNullableOperand(right);
        }

        private static bool TryLiftedNull(BinaryOperator op, EvalValue left, EvalValue right, out EvalValue result)
        {
            // relational against null is always false (C#: (int?)null < 5 is false)
            if (op == BinaryOperator.LessThan || op == BinaryOperator.GreaterThan ||
                op == BinaryOperator.LessThanOrEqual || op == BinaryOperator.GreaterThanOrEqual)
            {
                result = EvalValue.Of(false);
                return true;
            }

            var lu = UnderlyingNumeric(left);
            var ru = UnderlyingNumeric(right);
            var promoted = lu != null && ru != null ? NumericConversions.Promote(lu, ru) : null;
            result = EvalValue.Null(promoted != null ? typeof(Nullable<>).MakeGenericType(promoted) : typeof(object));
            return true;
        }

        private static Type UnderlyingNumeric(EvalValue v) =>
            v.IsNull ? (v.StaticType != null ? Nullable.GetUnderlyingType(v.StaticType) : null)
                     : v.EffectiveType;

        // ---------------------------------------------------------------- equality

        private static bool AreEqual(EvalValue left, EvalValue right, TextSpan span)
        {
            // null comparisons work for everything (a naive interpreter dropped '==' entirely)
            if (left.IsNull || right.IsNull)
                return left.IsNull && right.IsNull;

            var leftType = left.EffectiveType;
            var rightType = right.EffectiveType;

            // numeric promotion compare: 1 == 1.0 is true, long 26124 == int 26124 is true
            if (IsNumericLike(leftType) && IsNumericLike(rightType))
            {
                var promoted = NumericConversions.Promote(leftType, rightType);
                if (promoted != null)
                    return NumericConversions.ChangeType(left.Value, promoted)
                        .Equals(NumericConversions.ChangeType(right.Value, promoted));
            }

            // enum vs enum / enum vs its underlying numeric
            if (leftType.IsEnum || rightType.IsEnum)
            {
                var l = leftType.IsEnum ? Convert.ChangeType(left.Value, Enum.GetUnderlyingType(leftType)) : left.Value;
                var r = rightType.IsEnum ? Convert.ChangeType(right.Value, Enum.GetUnderlyingType(rightType)) : right.Value;
                var promoted = NumericConversions.Promote(l.GetType(), r.GetType());
                if (promoted != null)
                    return NumericConversions.ChangeType(l, promoted).Equals(NumericConversions.ChangeType(r, promoted));
            }

            if (TryUserEquality(left, right, out var userResult))
                return userResult;

            if (leftType == rightType)
                return left.Value.Equals(right.Value);

            // reference equality for unrelated reference types
            if (!leftType.IsValueType && !rightType.IsValueType)
                return ReferenceEquals(left.Value, right.Value);

            return false;
        }

        private static bool TryUserEquality(EvalValue left, EvalValue right, out bool result)
        {
            result = false;
            foreach (var owner in OperatorOwners(left, right))
            {
                var method = owner.GetMethods(BindingFlags.Public | BindingFlags.Static)
                    .FirstOrDefault(m => m.Name == "op_Equality" && m.GetParameters().Length == 2 &&
                                         Accepts(m.GetParameters()[0].ParameterType, left) &&
                                         Accepts(m.GetParameters()[1].ParameterType, right));
                if (method != null)
                {
                    result = (bool)method.Invoke(null, new[]
                    {
                        CoerceOperand(left, method.GetParameters()[0].ParameterType),
                        CoerceOperand(right, method.GetParameters()[1].ParameterType),
                    });
                    return true;
                }
            }
            return false;
        }

        private static bool IsNumericLike(Type type) =>
            NumericConversions.IsNumeric(type) || type == typeof(char);

        // ---------------------------------------------------------------- relational

        private static readonly Dictionary<BinaryOperator, string> s_relationalNames =
            new Dictionary<BinaryOperator, string>
            {
                [BinaryOperator.LessThan] = "op_LessThan",
                [BinaryOperator.GreaterThan] = "op_GreaterThan",
                [BinaryOperator.LessThanOrEqual] = "op_LessThanOrEqual",
                [BinaryOperator.GreaterThanOrEqual] = "op_GreaterThanOrEqual",
            };

        private static EvalValue Relational(BinaryOperator op, EvalValue left, EvalValue right, TextSpan span)
        {
            if (!left.IsNull && !right.IsNull &&
                IsNumericLike(left.EffectiveType) && IsNumericLike(right.EffectiveType))
            {
                var promoted = NumericConversions.Promote(left.EffectiveType, right.EffectiveType);
                if (promoted != null)
                {
                    var l = (IComparable)NumericConversions.ChangeType(left.Value, promoted);
                    var r = NumericConversions.ChangeType(right.Value, promoted);
                    var cmp = l.CompareTo(r);
                    var result = op switch
                    {
                        BinaryOperator.LessThan => cmp < 0,
                        BinaryOperator.GreaterThan => cmp > 0,
                        BinaryOperator.LessThanOrEqual => cmp <= 0,
                        _ => cmp >= 0,
                    };
                    return EvalValue.Of(result);
                }
            }

            // user-defined relational operators (Vector magnitude comparisons etc. don't exist,
            // but DateTime/TimeSpan/decimal-style types define these)
            if (!left.IsNull && !right.IsNull)
            {
                var methodName = s_relationalNames[op];
                foreach (var owner in OperatorOwners(left, right))
                {
                    var method = owner.GetMethods(BindingFlags.Public | BindingFlags.Static)
                        .FirstOrDefault(m => m.Name == methodName && m.GetParameters().Length == 2 &&
                                             Accepts(m.GetParameters()[0].ParameterType, left) &&
                                             Accepts(m.GetParameters()[1].ParameterType, right));
                    if (method != null)
                        return EvalValue.Of(method.Invoke(null, new[]
                        {
                            CoerceOperand(left, method.GetParameters()[0].ParameterType),
                            CoerceOperand(right, method.GetParameters()[1].ParameterType),
                        }));
                }

                // same-type IComparable fallback (string, enum ordering) — pragmatic for a debug tool
                if (left.EffectiveType == right.EffectiveType && left.Value is IComparable comparable)
                {
                    var cmp = comparable.CompareTo(right.Value);
                    var result = op switch
                    {
                        BinaryOperator.LessThan => cmp < 0,
                        BinaryOperator.GreaterThan => cmp > 0,
                        BinaryOperator.LessThanOrEqual => cmp <= 0,
                        _ => cmp >= 0,
                    };
                    return EvalValue.Of(result);
                }
            }

            throw OperandsError(op, left, right, span);
        }

        // ---------------------------------------------------------------- bitwise & shifts

        private static EvalValue Bitwise(BinaryOperator op, EvalValue left, EvalValue right, TextSpan span)
        {
            // bool & | ^ (non-short-circuit)
            if (left.Value is bool lb && right.Value is bool rb)
            {
                var result = op switch
                {
                    BinaryOperator.BitwiseAnd => lb & rb,
                    BinaryOperator.BitwiseOr => lb | rb,
                    _ => lb ^ rb,
                };
                return EvalValue.Of(result);
            }

            // enum flags: same enum type (C# rule)
            if (!left.IsNull && !right.IsNull && left.EffectiveType.IsEnum &&
                left.EffectiveType == right.EffectiveType)
            {
                var underlying = Enum.GetUnderlyingType(left.EffectiveType);
                var l = Convert.ToUInt64(left.Value);
                var r = Convert.ToUInt64(right.Value);
                var bits = op switch
                {
                    BinaryOperator.BitwiseAnd => l & r,
                    BinaryOperator.BitwiseOr => l | r,
                    _ => l ^ r,
                };
                return EvalValue.Of(Enum.ToObject(left.EffectiveType,
                    ConversionEngine.NumericCastUnchecked(bits, underlying)), left.EffectiveType);
            }

            if (left.IsNull || right.IsNull)
                throw OperandsError(op, left, right, span);

            var promoted = NumericConversions.Promote(left.EffectiveType, right.EffectiveType);
            if (promoted == null || promoted == typeof(float) || promoted == typeof(double) || promoted == typeof(decimal))
                throw OperandsError(op, left, right, span);

            var lv = NumericConversions.ChangeType(left.Value, promoted);
            var rv = NumericConversions.ChangeType(right.Value, promoted);
            object bitsResult = promoted == typeof(int) ? IntBits(op, (int)lv, (int)rv)
                : promoted == typeof(uint) ? UIntBits(op, (uint)lv, (uint)rv)
                : promoted == typeof(long) ? LongBits(op, (long)lv, (long)rv)
                : (object)ULongBits(op, (ulong)lv, (ulong)rv);
            return EvalValue.Of(bitsResult, promoted);
        }

        private static object IntBits(BinaryOperator op, int l, int r) =>
            op == BinaryOperator.BitwiseAnd ? l & r : op == BinaryOperator.BitwiseOr ? l | r : l ^ r;
        private static object UIntBits(BinaryOperator op, uint l, uint r) =>
            op == BinaryOperator.BitwiseAnd ? l & r : op == BinaryOperator.BitwiseOr ? l | r : l ^ r;
        private static object LongBits(BinaryOperator op, long l, long r) =>
            op == BinaryOperator.BitwiseAnd ? l & r : op == BinaryOperator.BitwiseOr ? l | r : l ^ r;
        private static ulong ULongBits(BinaryOperator op, ulong l, ulong r) =>
            op == BinaryOperator.BitwiseAnd ? l & r : op == BinaryOperator.BitwiseOr ? l | r : l ^ r;

        private static EvalValue Shift(BinaryOperator op, EvalValue left, EvalValue right, TextSpan span)
        {
            if (left.IsNull || right.IsNull ||
                !IsNumericLike(left.EffectiveType) || !IsNumericLike(right.EffectiveType))
                throw OperandsError(op, left, right, span);

            var count = (int)NumericConversions.ChangeType(right.Value, typeof(int));
            var leftType = PromoteUnary(left.EffectiveType);
            var value = NumericConversions.ChangeType(left.Value, leftType);

            object result;
            if (leftType == typeof(int)) result = op == BinaryOperator.LeftShift ? (int)value << count : (int)value >> count;
            else if (leftType == typeof(uint)) result = op == BinaryOperator.LeftShift ? (uint)value << count : (uint)value >> count;
            else if (leftType == typeof(long)) result = op == BinaryOperator.LeftShift ? (long)value << count : (long)value >> count;
            else if (leftType == typeof(ulong)) result = op == BinaryOperator.LeftShift ? (ulong)value << count : (ulong)value >> count;
            else throw OperandsError(op, left, right, span);

            return EvalValue.Of(result, result.GetType());
        }

        private static string ToConcatString(EvalValue value) =>
            value.IsNull ? string.Empty : value.Value.ToString();

        private static EvalValue Arithmetic(BinaryOperator op, EvalValue left, EvalValue right, TextSpan span)
        {
            if (TryUserBinary(op, left, right, out var user))
                return user;

            if (left.IsNull || right.IsNull)
                throw new PraxisRuntimeException(ErrorCodes.NullReference,
                    $"operator '{Symbol(op)}' cannot be applied to null", span);

            var promoted = NumericConversions.Promote(left.EffectiveType, right.EffectiveType);
            if (promoted == null)
                throw OperandsError(op, left, right, span);

            var l = NumericConversions.ChangeType(left.Value, promoted);
            var r = NumericConversions.ChangeType(right.Value, promoted);

            try
            {
                object result;
                if (promoted == typeof(int)) result = IntOp(op, (int)l, (int)r);
                else if (promoted == typeof(uint)) result = UIntOp(op, (uint)l, (uint)r);
                else if (promoted == typeof(long)) result = LongOp(op, (long)l, (long)r);
                else if (promoted == typeof(ulong)) result = ULongOp(op, (ulong)l, (ulong)r);
                else if (promoted == typeof(float)) result = FloatOp(op, (float)l, (float)r);
                else if (promoted == typeof(double)) result = DoubleOp(op, (double)l, (double)r);
                else if (promoted == typeof(decimal)) result = DecimalOp(op, (decimal)l, (decimal)r);
                else throw OperandsError(op, left, right, span);
                return EvalValue.Of(result, promoted);
            }
            catch (DivideByZeroException ex)
            {
                throw new PraxisRuntimeException(ErrorCodes.EvaluationFailed, ex.Message, span, ex);
            }
        }

        private static object IntOp(BinaryOperator op, int l, int r) => op switch
        {
            BinaryOperator.Add => l + r,
            BinaryOperator.Subtract => l - r,
            BinaryOperator.Multiply => l * r,
            BinaryOperator.Divide => l / r,
            _ => l % r,
        };

        private static object UIntOp(BinaryOperator op, uint l, uint r) => op switch
        {
            BinaryOperator.Add => l + r,
            BinaryOperator.Subtract => l - r,
            BinaryOperator.Multiply => l * r,
            BinaryOperator.Divide => l / r,
            _ => l % r,
        };

        private static object LongOp(BinaryOperator op, long l, long r) => op switch
        {
            BinaryOperator.Add => l + r,
            BinaryOperator.Subtract => l - r,
            BinaryOperator.Multiply => l * r,
            BinaryOperator.Divide => l / r,
            _ => l % r,
        };

        private static object ULongOp(BinaryOperator op, ulong l, ulong r) => op switch
        {
            BinaryOperator.Add => l + r,
            BinaryOperator.Subtract => l - r,
            BinaryOperator.Multiply => l * r,
            BinaryOperator.Divide => l / r,
            _ => l % r,
        };

        private static object FloatOp(BinaryOperator op, float l, float r) => op switch
        {
            BinaryOperator.Add => l + r,
            BinaryOperator.Subtract => l - r,
            BinaryOperator.Multiply => l * r,
            BinaryOperator.Divide => l / r,
            _ => l % r,
        };

        private static object DoubleOp(BinaryOperator op, double l, double r) => op switch
        {
            BinaryOperator.Add => l + r,
            BinaryOperator.Subtract => l - r,
            BinaryOperator.Multiply => l * r,
            BinaryOperator.Divide => l / r,
            _ => l % r,
        };

        private static object DecimalOp(BinaryOperator op, decimal l, decimal r) => op switch
        {
            BinaryOperator.Add => l + r,
            BinaryOperator.Subtract => l - r,
            BinaryOperator.Multiply => l * r,
            BinaryOperator.Divide => l / r,
            _ => l % r,
        };

        // ---------------------------------------------------------------- user-defined operators

        private static readonly Dictionary<BinaryOperator, string> s_userBinaryNames =
            new Dictionary<BinaryOperator, string>
            {
                [BinaryOperator.Add] = "op_Addition",
                [BinaryOperator.Subtract] = "op_Subtraction",
                [BinaryOperator.Multiply] = "op_Multiply",
                [BinaryOperator.Divide] = "op_Division",
                [BinaryOperator.Modulo] = "op_Modulus",
            };

        private static bool TryUserBinary(BinaryOperator op, EvalValue left, EvalValue right, out EvalValue result)
        {
            result = default;
            if (!s_userBinaryNames.TryGetValue(op, out var methodName))
                return false;

            foreach (var owner in OperatorOwners(left, right))
            {
                var candidates = owner
                    .GetMethods(BindingFlags.Public | BindingFlags.Static)
                    .Where(m => m.Name == methodName && m.GetParameters().Length == 2)
                    .ToList();
                foreach (var method in candidates)
                {
                    var parameters = method.GetParameters();
                    if (Accepts(parameters[0].ParameterType, left) && Accepts(parameters[1].ParameterType, right))
                    {
                        var value = method.Invoke(null, new[]
                        {
                            CoerceOperand(left, parameters[0].ParameterType),
                            CoerceOperand(right, parameters[1].ParameterType),
                        });
                        result = EvalValue.Of(value, method.ReturnType);
                        return true;
                    }
                }
            }
            return false;
        }

        private static bool TryUserUnary(EvalValue operand, string methodName, out EvalValue result)
        {
            result = default;
            if (operand.IsNull) return false;
            var type = operand.EffectiveType;
            if (type.IsPrimitive || type == typeof(decimal) || type == typeof(string)) return false;

            var method = type.GetMethods(BindingFlags.Public | BindingFlags.Static)
                .FirstOrDefault(m => m.Name == methodName && m.GetParameters().Length == 1 &&
                                     m.GetParameters()[0].ParameterType.IsAssignableFrom(type));
            if (method == null) return false;
            result = EvalValue.Of(method.Invoke(null, new[] { operand.Value }), method.ReturnType);
            return true;
        }

        private static IEnumerable<Type> OperatorOwners(EvalValue left, EvalValue right)
        {
            var leftType = left.IsNull ? null : left.EffectiveType;
            var rightType = right.IsNull ? null : right.EffectiveType;
            if (leftType != null && !leftType.IsPrimitive && leftType != typeof(string) && leftType != typeof(decimal))
                yield return leftType;
            if (rightType != null && rightType != leftType &&
                !rightType.IsPrimitive && rightType != typeof(string) && rightType != typeof(decimal))
                yield return rightType;
        }

        private static bool Accepts(Type parameterType, EvalValue value)
        {
            if (value.IsNull) return !parameterType.IsValueType;
            var type = value.EffectiveType;
            return parameterType.IsAssignableFrom(type) || NumericConversions.HasImplicit(type, parameterType);
        }

        private static object CoerceOperand(EvalValue value, Type parameterType)
        {
            if (value.IsNull) return null;
            var type = value.EffectiveType;
            if (type != parameterType && NumericConversions.IsNumeric(type) && NumericConversions.IsNumeric(parameterType))
                return NumericConversions.ChangeType(value.Value, parameterType);
            return value.Value;
        }

        // ---------------------------------------------------------------- errors

        internal static string Symbol(BinaryOperator op) => op switch
        {
            BinaryOperator.Add => "+",
            BinaryOperator.Subtract => "-",
            BinaryOperator.Multiply => "*",
            BinaryOperator.Divide => "/",
            BinaryOperator.Modulo => "%",
            BinaryOperator.Equal => "==",
            BinaryOperator.NotEqual => "!=",
            BinaryOperator.LessThan => "<",
            BinaryOperator.GreaterThan => ">",
            BinaryOperator.LessThanOrEqual => "<=",
            BinaryOperator.GreaterThanOrEqual => ">=",
            BinaryOperator.LogicalAnd => "&&",
            BinaryOperator.LogicalOr => "||",
            BinaryOperator.BitwiseAnd => "&",
            BinaryOperator.BitwiseOr => "|",
            BinaryOperator.BitwiseXor => "^",
            BinaryOperator.LeftShift => "<<",
            BinaryOperator.RightShift => ">>",
            BinaryOperator.Coalesce => "??",
            _ => op.ToString(),
        };

        private static void RequireNumeric(EvalValue operand, string op, TextSpan span)
        {
            if (operand.IsNull || (!NumericConversions.IsNumeric(operand.EffectiveType) && operand.EffectiveType != typeof(char)))
                throw OperandError(op, operand, span);
        }

        private static PraxisBindException OperandError(string op, EvalValue operand, TextSpan span) =>
            new PraxisBindException(ErrorCodes.OperatorNotDefined,
                $"operator '{op}' cannot be applied to operand of type {(operand.IsNull ? "null" : operand.EffectiveType.Name)}",
                span);

        private static PraxisBindException OperandsError(BinaryOperator op, EvalValue left, EvalValue right, TextSpan span) =>
            new PraxisBindException(ErrorCodes.OperatorNotDefined,
                $"operator '{Symbol(op)}' cannot be applied to operands of type {left.EffectiveType.Name} and {right.EffectiveType.Name}",
                span);
    }
}
