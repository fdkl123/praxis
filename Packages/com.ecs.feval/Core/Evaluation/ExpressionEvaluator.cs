using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using Ecs.Feval.Binding;
using Ecs.Feval.Contexts;
using Ecs.Feval.Errors;
using Ecs.Feval.Syntax;
using Ecs.Feval.Text;

namespace Ecs.Feval.Evaluation
{
    /// <summary>
    /// Tree-walking expression evaluator. Talks to the CLR exclusively through the binder
    /// layer (MemberBinder/OverloadResolver → IReflectionProvider); no direct reflection.
    /// Operator coverage beyond arithmetic, lvalues beyond variables, control flow, generics,
    /// and lambdas land in Core-B/C/D/E respectively — each currently raises a targeted error.
    /// </summary>
    public sealed class ExpressionEvaluator
    {
        private readonly EvaluationContext _context;
        private readonly TypeResolver _typeResolver;
        private readonly MemberBinder _binder;
        private readonly OverloadResolver _overloads;

        public ExpressionEvaluator(EvaluationContext context)
        {
            _context = context;
            _typeResolver = new TypeResolver(context.Session.Types, context.Session.Imports);
            _binder = new MemberBinder(context.Session.Runtime.ReflectionProvider);
            _overloads = new OverloadResolver();
        }

        // ---------------------------------------------------------------- submission

        /// <summary>Runs a submission against the given scope; result = last value-producing statement.</summary>
        public EvaluationResult Run(SubmissionSyntax submission, VariableScope scope)
        {
            var hasValue = false;
            EvalValue last = default;

            foreach (var statement in submission.Statements)
            {
                switch (statement)
                {
                    case UsingDirectiveSyntax usingDirective:
                        _context.Session.Imports.Add(usingDirective.Namespace);
                        break;

                    case VariableDeclarationSyntax declaration:
                    {
                        var (value, type) = EvaluateDeclaration(declaration, scope);
                        scope.Declare(declaration.Name, value, type);
                        break;
                    }

                    case ExpressionStatementSyntax expressionStatement:
                    {
                        var value = Evaluate(expressionStatement.Expression, scope);
                        if (value.IsMeta)
                            throw new FevalBindException(ErrorCodes.UnknownIdentifier,
                                $"'{value.Meta}' is not a value", expressionStatement.Span);
                        last = value;
                        hasValue = !(value.Value == null && value.StaticType == typeof(void));
                        break;
                    }

                    default:
                        throw new FevalRuntimeException(ErrorCodes.UnsupportedConstruct,
                            "control-flow statements arrive with milestone Core-C", statement.Span);
                }
            }

            if (!hasValue)
                return EvaluationResult.Void();

            scope.Declare(VariableScope.AnswerVariable, last.Value, last.EffectiveType);
            var formatted = _context.Session.Runtime.Formatters.Format(last.Value);
            return EvaluationResult.WithValue(last.Value, last.EffectiveType, formatted);
        }

        private (object Value, Type Type) EvaluateDeclaration(VariableDeclarationSyntax declaration, VariableScope scope)
        {
            Type declaredType = null;
            if (declaration.Type != null)
                declaredType = _typeResolver.Resolve(declaration.Type);

            if (declaration.Initializer == null)
                return (declaredType != null && declaredType.IsValueType
                    ? Activator.CreateInstance(declaredType)
                    : null, declaredType ?? typeof(object));

            var value = EvaluateValue(declaration.Initializer, scope);
            var type = declaredType ?? value.EffectiveType;
            return (value.Value, type);
        }

        // ---------------------------------------------------------------- expressions

        /// <summary>Evaluates and requires a value (meta symbols rejected).</summary>
        private EvalValue EvaluateValue(ExpressionSyntax expression, VariableScope scope)
        {
            var value = Evaluate(expression, scope);
            if (value.IsMeta)
                throw new FevalBindException(ErrorCodes.UnknownIdentifier,
                    $"{value.Meta} cannot be used as a value here", expression.Span);
            return value;
        }

        public EvalValue Evaluate(ExpressionSyntax expression, VariableScope scope)
        {
            _context.Cancellation.ThrowIfCancellationRequested();

            switch (expression)
            {
                case LiteralSyntax literal:
                    return literal.Value == null ? EvalValue.Null() : EvalValue.Of(literal.Value);

                case IdentifierNameSyntax identifier:
                    return ResolveIdentifier(identifier, scope);

                case PredefinedTypeExpressionSyntax predefined:
                    return EvalValue.OfType(predefined.Type);

                case ParenthesizedSyntax parenthesized:
                    return Evaluate(parenthesized.Expression, scope);

                case MemberAccessSyntax member:
                    return EvaluateMemberAccess(member, scope);

                case InvocationSyntax invocation:
                    return EvaluateInvocation(invocation, scope);

                case ElementAccessSyntax element:
                    return EvaluateElementAccess(element, scope);

                case UnarySyntax unary:
                    return EvaluateUnary(unary, scope);

                case BinarySyntax binary:
                    return Operators.Binary(binary.Operator,
                        EvaluateValue(binary.Left, scope),
                        EvaluateValue(binary.Right, scope),
                        binary.OperatorSpan);

                case InterpolatedStringSyntax interpolated:
                    return EvaluateInterpolatedString(interpolated, scope);

                case TypeOfSyntax typeOf:
                    return EvalValue.Of(_typeResolver.Resolve(typeOf.Type), typeof(Type));

                case DumpSyntax dump:
                {
                    var value = EvaluateValue(dump.Expression, scope);
                    var text = _context.Session.Runtime.Formatters.Format(value.Value);
                    return EvalValue.Of(text);
                }

                case ObjectCreationSyntax creation:
                    return EvaluateObjectCreation(creation, scope);

                case AssignmentSyntax assignment:
                    return EvaluateAssignment(assignment, scope);

                case ConditionalSyntax _:
                case CastSyntax _:
                case IsSyntax _:
                case AsSyntax _:
                case DefaultSyntax _:
                case NameOfSyntax _:
                case ArrayCreationSyntax _:
                    throw new FevalRuntimeException(ErrorCodes.UnsupportedConstruct,
                        $"{expression.GetType().Name.Replace("Syntax", "")} evaluation arrives with milestone Core-B",
                        expression.Span);

                case LambdaSyntax _:
                    throw new FevalRuntimeException(ErrorCodes.UnsupportedConstruct,
                        "lambdas arrive with milestone Core-E (they parse today so call sites give good errors)",
                        expression.Span);

                default:
                    throw new FevalRuntimeException(ErrorCodes.InternalError,
                        $"no evaluator for node '{expression.GetType().Name}'", expression.Span);
            }
        }

        // ---------------------------------------------------------------- identifiers & members

        private EvalValue ResolveIdentifier(IdentifierNameSyntax identifier, VariableScope scope)
        {
            var name = identifier.Name;

            if (scope.TryGet(name, out var value, out var staticType))
                return value == null ? EvalValue.Null(staticType) : EvalValue.Of(value, staticType);

            // type via usings / global
            var session = _context.Session;
            var candidates = new List<Type>();
            foreach (var type in session.Types.LookupSimpleName(name))
            {
                if (type.IsGenericTypeDefinition) continue;
                if (type.Namespace == null || session.Imports.Usings.Contains(type.Namespace))
                    candidates.Add(type);
            }
            if (candidates.Count == 1)
                return EvalValue.OfType(candidates[0]);
            if (candidates.Count > 1)
                throw new FevalBindException(ErrorCodes.AmbiguousType,
                    $"'{name}' is ambiguous between: {string.Join(", ", candidates.ConvertAll(c => c.FullName))}",
                    identifier.Span, candidates.ConvertAll(c => c.FullName));

            var global = session.Types.LookupFullName(name);
            if (global != null && !global.IsGenericTypeDefinition)
                return EvalValue.OfType(global);

            if (session.Types.IsNamespace(name))
                return EvalValue.OfNamespace(name);

            throw new FevalBindException(ErrorCodes.UnknownIdentifier,
                $"'{name}' is not a variable, type, or namespace — check spelling and usings (current: {string.Join(", ", session.Imports.Usings)})",
                identifier.Span);
        }

        private EvalValue EvaluateMemberAccess(MemberAccessSyntax member, VariableScope scope)
        {
            var target = Evaluate(member.Target, scope);

            // namespace segment: extend the path or resolve a type
            if (target.Meta is NamespaceSymbol ns)
            {
                var candidatePath = ns.Path + "." + member.Name;
                var type = _context.Session.Types.LookupFullName(candidatePath);
                if (type != null && !type.IsGenericTypeDefinition)
                    return EvalValue.OfType(type);
                if (_context.Session.Types.IsNamespace(candidatePath))
                    return EvalValue.OfNamespace(candidatePath);
                throw new FevalBindException(ErrorCodes.UnknownType,
                    $"'{candidatePath}' is not a known type or namespace", member.Span);
            }

            var (declaringType, instance) = TargetOf(target, member);

            if (member.IsNullConditional && !target.IsMeta && target.IsNull)
                return EvalValue.Null();

            if (target.IsNull && !target.IsMeta)
                throw new FevalRuntimeException(ErrorCodes.NullReference,
                    $"cannot access '.{member.Name}' on a null value (static type {target.StaticType?.Name ?? "unknown"}); use '?.' to propagate null",
                    member.Span);

            return ReadMember(declaringType, instance, member.Name, member.NameSpan);
        }

        private (Type DeclaringType, object Instance) TargetOf(EvalValue target, ExpressionSyntax at)
        {
            if (target.Meta is TypeSymbol typeSymbol)
                return (typeSymbol.Type, null);
            if (target.Meta is NamespaceSymbol)
                throw new FevalBindException(ErrorCodes.UnknownIdentifier,
                    $"{target.Meta} cannot be used as a value", at.Span);
            return (target.EffectiveType, target.Value);
        }

        private EvalValue ReadMember(Type type, object instance, string name, TextSpan span)
        {
            var property = _binder.FindProperty(type, name);
            if (property != null)
            {
                if (property.GetMethod == null)
                    throw new FevalBindException(ErrorCodes.ReadOnlyTarget,
                        $"property '{name}' has no getter", span);
                var isStatic = property.GetMethod.IsStatic;
                var value = property.GetValue(isStatic ? null : instance);
                return value == null ? EvalValue.Null(property.PropertyType) : EvalValue.Of(value, property.PropertyType);
            }

            var field = _binder.FindField(type, name);
            if (field != null)
            {
                var value = field.GetValue(field.IsStatic ? null : instance);
                return value == null ? EvalValue.Null(field.FieldType) : EvalValue.Of(value, field.FieldType);
            }

            // nested type through the declaring type: Outer.Inner
            if (instance == null)
            {
                var nested = type.GetNestedType(name,
                    BindingFlags.Public | BindingFlags.NonPublic);
                if (nested != null)
                    return EvalValue.OfType(nested);
            }

            if (_binder.FindMethods(type, name).Count > 0)
                throw _binder.MethodUsedAsValue(type, name, span);

            throw _binder.MemberNotFound(type, name, span, IsIl2Cpp);
        }

        private static bool IsIl2Cpp =>
#if ENABLE_IL2CPP
            true;
#else
            false;
#endif

        // ---------------------------------------------------------------- invocation

        private EvalValue EvaluateInvocation(InvocationSyntax invocation, VariableScope scope)
        {
            if (invocation.TypeArguments.Count > 0)
                throw new FevalRuntimeException(ErrorCodes.UnsupportedConstruct,
                    "generic method invocation arrives with milestone Core-D", invocation.Span);

            string methodName;
            Type declaringType;
            object instance;
            var nullConditionalShortCircuit = false;

            switch (invocation.Target)
            {
                case MemberAccessSyntax member:
                {
                    var target = Evaluate(member.Target, scope);
                    if (target.Meta is NamespaceSymbol)
                        throw new FevalBindException(ErrorCodes.UnknownIdentifier,
                            $"{target.Meta} has no methods", member.Span);
                    if (!target.IsMeta && target.IsNull)
                    {
                        if (member.IsNullConditional)
                            nullConditionalShortCircuit = true;
                        else
                            throw new FevalRuntimeException(ErrorCodes.NullReference,
                                $"cannot call '.{member.Name}(...)' on a null value; use '?.' to propagate null",
                                member.Span);
                    }
                    (declaringType, instance) = target.IsMeta
                        ? (((TypeSymbol)target.Meta).Type, null)
                        : (target.EffectiveType, target.Value);
                    methodName = member.Name;
                    break;
                }
                case IdentifierNameSyntax identifier:
                    throw new FevalBindException(ErrorCodes.UnknownIdentifier,
                        $"'{identifier.Name}' is not callable here — free functions don't exist; call a method on a type or instance",
                        identifier.Span);
                default:
                    throw new FevalBindException(ErrorCodes.UnknownIdentifier,
                        "this expression is not callable", invocation.Target.Span);
            }

            if (nullConditionalShortCircuit)
                return EvalValue.Null();

            var arguments = EvaluateArguments(invocation.Arguments, scope, out var outArgs);

            var candidates = _binder.FindMethods(declaringType, methodName);
            if (candidates.Count == 0)
            {
                if (_binder.HasAnyMember(declaringType, methodName))
                    throw new FevalBindException(ErrorCodes.MemberNotFound,
                        $"'{methodName}' on {declaringType.Name} is not a method", invocation.Span);
                throw _binder.MemberNotFound(declaringType, methodName, invocation.Span, IsIl2Cpp);
            }

            var match = _overloads.Resolve<MethodInfo>(candidates, arguments, $"{declaringType.Name}.{methodName}", invocation.Span);
            var result = InvokeChecked(match.Method, match.Method.IsStatic ? null : instance, match.CoercedArguments, invocation.Span);
            WriteBackOutArgs(match.Method, match.CoercedArguments, outArgs, scope);

            if (match.Method.ReturnType == typeof(void))
                return EvalValue.Null(typeof(void));
            return result.IsNull
                ? EvalValue.Null(match.Method.ReturnType)
                : EvalValue.Of(result.Value, match.Method.ReturnType);
        }

        private List<EvalValue> EvaluateArguments(IReadOnlyList<ArgumentSyntax> argumentSyntaxes,
            VariableScope scope, out List<(int Index, string VarName)> outArgs)
        {
            outArgs = null;
            var arguments = new List<EvalValue>(argumentSyntaxes.Count);
            for (var i = 0; i < argumentSyntaxes.Count; i++)
            {
                var argument = argumentSyntaxes[i];
                if (argument.Name != null)
                    throw new FevalRuntimeException(ErrorCodes.UnsupportedConstruct,
                        "named arguments arrive with milestone Core-E", argument.Span);

                switch (argument.PassMode)
                {
                    case ArgumentPassMode.OutVar:
                        (outArgs ??= new List<(int, string)>()).Add((i, argument.OutVarName));
                        arguments.Add(EvalValue.Null());
                        break;
                    case ArgumentPassMode.Out:
                    {
                        if (!(argument.Expression is IdentifierNameSyntax outIdentifier))
                            throw new FevalRuntimeException(ErrorCodes.UnsupportedConstruct,
                                "out arguments currently support variables only", argument.Span);
                        (outArgs ??= new List<(int, string)>()).Add((i, outIdentifier.Name));
                        scope.TryGet(outIdentifier.Name, out var existing, out var existingType);
                        arguments.Add(existing == null ? EvalValue.Null(existingType) : EvalValue.Of(existing, existingType));
                        break;
                    }
                    default:
                        arguments.Add(EvaluateValue(argument.Expression, scope));
                        break;
                }
            }
            return arguments;
        }

        private static void WriteBackOutArgs(MethodBase method, object[] coercedArguments,
            List<(int Index, string VarName)> outArgs, VariableScope scope)
        {
            if (outArgs == null) return;
            var parameters = method.GetParameters();
            foreach (var (index, varName) in outArgs)
            {
                var value = coercedArguments[index];
                var type = parameters[index].ParameterType;
                if (type.IsByRef) type = type.GetElementType();
                if (!scope.TryAssign(varName, value))
                    scope.Declare(varName, value, type);
            }
        }

        private EvalValue InvokeChecked(MethodBase method, object instance, object[] arguments, TextSpan span)
        {
            try
            {
                var result = method is ConstructorInfo ctor
                    ? ctor.Invoke(arguments)
                    : method.Invoke(instance, arguments);
                return result == null ? EvalValue.Null() : EvalValue.Of(result);
            }
            catch (TargetInvocationException ex) when (ex.InnerException != null)
            {
                var inner = ex.InnerException;
                throw new FevalRuntimeException(ErrorCodes.EvaluationFailed,
                    $"{inner.GetType().Name}: {inner.Message}", span, inner);
            }
        }

        // ---------------------------------------------------------------- element access (get)

        private EvalValue EvaluateElementAccess(ElementAccessSyntax element, VariableScope scope)
        {
            var target = EvaluateValue(element.Target, scope);
            if (target.IsNull)
            {
                if (element.IsNullConditional)
                    return EvalValue.Null();
                throw new FevalRuntimeException(ErrorCodes.NullReference,
                    "cannot index a null value; use '?[' to propagate null", element.Span);
            }

            var arguments = EvaluateArguments(element.Arguments, scope, out _);

            if (target.Value is Array array)
            {
                var indices = new int[arguments.Count];
                for (var i = 0; i < arguments.Count; i++)
                    indices[i] = (int)NumericConversions.ChangeType(arguments[i].Value, typeof(int));
                var value = array.GetValue(indices);
                var elementType = array.GetType().GetElementType();
                return value == null ? EvalValue.Null(elementType) : EvalValue.Of(value, elementType);
            }

            var indexers = _binder.FindIndexers(target.EffectiveType);
            var getters = new List<MethodInfo>();
            foreach (var indexer in indexers)
                if (indexer.GetMethod != null)
                    getters.Add(indexer.GetMethod);
            if (getters.Count == 0)
                throw new FevalBindException(ErrorCodes.MemberNotFound,
                    $"type {target.EffectiveType.Name} has no indexer", element.Span);

            var match = _overloads.Resolve<MethodInfo>(getters, arguments, $"{target.EffectiveType.Name}[…]", element.Span);
            return InvokeChecked(match.Method, target.Value, match.CoercedArguments, element.Span);
        }

        // ---------------------------------------------------------------- unary / assignment / interpolation / new

        private EvalValue EvaluateUnary(UnarySyntax unary, VariableScope scope)
        {
            switch (unary.Operator)
            {
                case UnaryOperator.PreIncrement:
                case UnaryOperator.PreDecrement:
                case UnaryOperator.PostIncrement:
                case UnaryOperator.PostDecrement:
                    return EvaluateIncrement(unary, scope);
                default:
                    return Operators.Unary(unary.Operator, EvaluateValue(unary.Operand, scope), unary.Span);
            }
        }

        private EvalValue EvaluateIncrement(UnarySyntax unary, VariableScope scope)
        {
            if (!(unary.Operand is IdentifierNameSyntax identifier))
                throw new FevalRuntimeException(ErrorCodes.UnsupportedConstruct,
                    "++/-- currently supports variables only (member/indexer targets arrive with Core-B)", unary.Span);

            var current = ResolveIdentifier(identifier, scope);
            if (current.IsMeta)
                throw new FevalBindException(ErrorCodes.InvalidAssignmentTarget,
                    $"cannot increment {current.Meta}", unary.Span);

            var one = EvalValue.Of(1);
            var op = unary.Operator == UnaryOperator.PreIncrement || unary.Operator == UnaryOperator.PostIncrement
                ? BinaryOperator.Add
                : BinaryOperator.Subtract;
            var updated = Operators.Binary(op, current, one, unary.Span);
            scope.TryAssign(identifier.Name, updated.Value);

            var isPre = unary.Operator == UnaryOperator.PreIncrement || unary.Operator == UnaryOperator.PreDecrement;
            return isPre ? updated : current;
        }

        private EvalValue EvaluateAssignment(AssignmentSyntax assignment, VariableScope scope)
        {
            if (!(assignment.Target is IdentifierNameSyntax identifier))
                throw new FevalRuntimeException(ErrorCodes.UnsupportedConstruct,
                    "member and indexer assignment arrive with milestone Core-B", assignment.Span);

            EvalValue newValue;
            if (assignment.Operator == AssignmentOperator.Assign)
            {
                newValue = EvaluateValue(assignment.Value, scope);
            }
            else
            {
                var current = ResolveIdentifier(identifier, scope);
                var operand = EvaluateValue(assignment.Value, scope);
                newValue = Operators.Binary(ToBinaryOperator(assignment.Operator, assignment.Span), current, operand, assignment.Span);
            }

            if (!scope.TryAssign(identifier.Name, newValue.Value))
                scope.Declare(identifier.Name, newValue.Value, newValue.EffectiveType); // REPL convenience: x = 1 declares
            return newValue;
        }

        private static BinaryOperator ToBinaryOperator(AssignmentOperator op, TextSpan span) => op switch
        {
            AssignmentOperator.Add => BinaryOperator.Add,
            AssignmentOperator.Subtract => BinaryOperator.Subtract,
            AssignmentOperator.Multiply => BinaryOperator.Multiply,
            AssignmentOperator.Divide => BinaryOperator.Divide,
            AssignmentOperator.Modulo => BinaryOperator.Modulo,
            AssignmentOperator.BitwiseAnd => BinaryOperator.BitwiseAnd,
            AssignmentOperator.BitwiseOr => BinaryOperator.BitwiseOr,
            AssignmentOperator.BitwiseXor => BinaryOperator.BitwiseXor,
            AssignmentOperator.LeftShift => BinaryOperator.LeftShift,
            AssignmentOperator.RightShift => BinaryOperator.RightShift,
            AssignmentOperator.Coalesce => BinaryOperator.Coalesce,
            _ => throw new FevalRuntimeException(ErrorCodes.InternalError, $"unexpected assignment operator {op}", span),
        };

        private EvalValue EvaluateInterpolatedString(InterpolatedStringSyntax interpolated, VariableScope scope)
        {
            var sb = new StringBuilder();
            foreach (var part in interpolated.Parts)
            {
                if (part.Text != null)
                {
                    sb.Append(part.Text);
                    continue;
                }

                var value = EvaluateValue(part.Expression, scope);
                var text = FormatInterpolationValue(value.Value, part.Format);

                if (part.Alignment != null)
                {
                    var alignment = (int)NumericConversions.ChangeType(
                        EvaluateValue(part.Alignment, scope).Value, typeof(int));
                    text = alignment >= 0 ? text.PadLeft(alignment) : text.PadRight(-alignment);
                }
                sb.Append(text);
            }
            return EvalValue.Of(sb.ToString());
        }

        private static string FormatInterpolationValue(object value, string format)
        {
            if (value == null) return string.Empty;
            if (format != null && value is IFormattable formattable)
                return formattable.ToString(format, System.Globalization.CultureInfo.InvariantCulture);
            return value.ToString();
        }

        private EvalValue EvaluateObjectCreation(ObjectCreationSyntax creation, VariableScope scope)
        {
            if (creation.Initializer != null)
                throw new FevalRuntimeException(ErrorCodes.UnsupportedConstruct,
                    "object/collection initializers arrive with milestone Core-E", creation.Initializer.Span);

            var type = _typeResolver.Resolve(creation.Type);
            var arguments = EvaluateArguments(creation.Arguments, scope, out _);

            if (type.IsValueType && arguments.Count == 0)
                return EvalValue.Of(Activator.CreateInstance(type), type);

            var constructors = _binder.FindConstructors(type);
            var match = _overloads.Resolve<ConstructorInfo>(constructors, arguments, $"new {type.Name}", creation.Span);
            var result = InvokeChecked(match.Method, null, match.CoercedArguments, creation.Span);
            return EvalValue.Of(result.Value, type);
        }
    }
}
