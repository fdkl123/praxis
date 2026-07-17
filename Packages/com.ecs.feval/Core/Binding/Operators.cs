using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Ecs.Feval.Errors;
using Ecs.Feval.Evaluation;
using Ecs.Feval.Syntax;
using Ecs.Feval.Text;

namespace Ecs.Feval.Binding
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
                    throw new FevalBindException(ErrorCodes.OperatorNotDefined,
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
            throw new FevalBindException(ErrorCodes.OperatorNotDefined,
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
            switch (op)
            {
                case BinaryOperator.Add:
                    // string concat treats null as empty (real C# semantics, old Feval threw)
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

                default:
                    throw new FevalBindException(ErrorCodes.OperatorNotDefined,
                        $"operator '{op}' is not implemented yet (arrives with Core-B)", span);
            }
        }

        private static string ToConcatString(EvalValue value) =>
            value.IsNull ? string.Empty : value.Value.ToString();

        private static EvalValue Arithmetic(BinaryOperator op, EvalValue left, EvalValue right, TextSpan span)
        {
            if (TryUserBinary(op, left, right, out var user))
                return user;

            if (left.IsNull || right.IsNull)
                throw new FevalRuntimeException(ErrorCodes.NullReference,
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
                throw new FevalRuntimeException(ErrorCodes.EvaluationFailed, ex.Message, span, ex);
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

        private static FevalBindException OperandError(string op, EvalValue operand, TextSpan span) =>
            new FevalBindException(ErrorCodes.OperatorNotDefined,
                $"operator '{op}' cannot be applied to operand of type {(operand.IsNull ? "null" : operand.EffectiveType.Name)}",
                span);

        private static FevalBindException OperandsError(BinaryOperator op, EvalValue left, EvalValue right, TextSpan span) =>
            new FevalBindException(ErrorCodes.OperatorNotDefined,
                $"operator '{Symbol(op)}' cannot be applied to operands of type {left.EffectiveType.Name} and {right.EffectiveType.Name}",
                span);
    }
}
