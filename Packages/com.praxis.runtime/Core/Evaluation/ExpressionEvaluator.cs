using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using Praxis.Binding;
using Praxis.Contexts;
using Praxis.Errors;
using Praxis.Invocation;
using Praxis.Syntax;
using Praxis.Text;

namespace Praxis.Evaluation
{
    /// <summary>
    /// Tree-walking expression evaluator. Talks to the CLR exclusively through the binder
    /// layer (MemberBinder/OverloadResolver → IReflectionProvider); no direct reflection.
    /// Operator coverage beyond arithmetic, lvalues beyond variables, control flow, generics,
    /// and lambdas land in Core-B/C/D/E respectively — each currently raises a targeted error.
    /// </summary>
    public sealed partial class ExpressionEvaluator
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

        private bool _hasValue;
        private EvalValue _lastValue;

        /// <summary>Runs a submission against the given scope; result = last value-producing statement.</summary>
        public EvaluationResult Run(SubmissionSyntax submission, VariableScope scope)
        {
            _hasValue = false;
            _lastValue = default;

            foreach (var statement in submission.Statements)
            {
                var signal = ExecuteStatement(statement, scope);
                if (signal != ControlSignal.Normal)
                    throw new PraxisRuntimeException(ErrorCodes.UnsupportedConstruct,
                        $"'{(signal == ControlSignal.Break ? "break" : "continue")}' used outside a loop",
                        statement.Span);
            }

            if (!_hasValue)
                return EvaluationResult.Void();

            scope.Declare(VariableScope.AnswerVariable, _lastValue.Value, _lastValue.EffectiveType);
            var formatted = _context.Session.Runtime.Formatters.Format(_lastValue.Value);
            return EvaluationResult.WithValue(_lastValue.Value, _lastValue.EffectiveType, formatted);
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
            if (declaredType == null)
                return (value.Value, value.EffectiveType);

            // assignment conversion to the declared type (binds lambdas to delegate types,
            // widens numerics: long x = 5 stores a long)
            if (!ConversionEngine.TryImplicit(value, declaredType, out var converted))
                throw new PraxisBindException(ErrorCodes.NoConversion,
                    $"cannot implicitly convert {(value.IsNull ? "null" : OverloadResolver.FriendlyName(value.EffectiveType))} to {OverloadResolver.FriendlyName(declaredType)}",
                    declaration.Span);
            return (converted, declaredType);
        }

        // ---------------------------------------------------------------- expressions

        /// <summary>Evaluates and requires a value (meta symbols rejected).</summary>
        private EvalValue EvaluateValue(ExpressionSyntax expression, VariableScope scope)
        {
            var value = Evaluate(expression, scope);
            if (value.IsMeta)
                throw new PraxisBindException(ErrorCodes.UnknownIdentifier,
                    $"{value.Meta} cannot be used as a value here", expression.Span);
            return value;
        }

        public EvalValue Evaluate(ExpressionSyntax expression, VariableScope scope)
        {
            _context.Cancellation.ThrowIfCancellationRequested();

            switch (expression)
            {
                case LiteralSyntax literal:
                    if (literal.Value == null) return EvalValue.Null();
                    // intern string literals so identical literals share one reference, matching
                    // C# (ReferenceEquals("a", "a") is true — the compiler interns literals).
                    return EvalValue.Of(literal.Value is string s ? string.Intern(s) : literal.Value);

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
                {
                    // short-circuit operators: the right side must stay unevaluated
                    switch (binary.Operator)
                    {
                        case BinaryOperator.LogicalAnd:
                        {
                            var left = EvaluateValue(binary.Left, scope);
                            if (!(left.Value is bool leftBool))
                                throw new PraxisBindException(ErrorCodes.OperatorNotDefined,
                                    $"operator '&&' requires bool operands, got {left.EffectiveType.Name}", binary.OperatorSpan);
                            if (!leftBool) return EvalValue.Of(false);
                            var right = EvaluateValue(binary.Right, scope);
                            if (!(right.Value is bool rightBool))
                                throw new PraxisBindException(ErrorCodes.OperatorNotDefined,
                                    $"operator '&&' requires bool operands, got {right.EffectiveType.Name}", binary.OperatorSpan);
                            return EvalValue.Of(rightBool);
                        }
                        case BinaryOperator.LogicalOr:
                        {
                            var left = EvaluateValue(binary.Left, scope);
                            if (!(left.Value is bool leftBool))
                                throw new PraxisBindException(ErrorCodes.OperatorNotDefined,
                                    $"operator '||' requires bool operands, got {left.EffectiveType.Name}", binary.OperatorSpan);
                            if (leftBool) return EvalValue.Of(true);
                            var right = EvaluateValue(binary.Right, scope);
                            if (!(right.Value is bool rightBool))
                                throw new PraxisBindException(ErrorCodes.OperatorNotDefined,
                                    $"operator '||' requires bool operands, got {right.EffectiveType.Name}", binary.OperatorSpan);
                            return EvalValue.Of(rightBool);
                        }
                        case BinaryOperator.Coalesce:
                        {
                            var left = EvaluateValue(binary.Left, scope);
                            return left.IsNull ? EvaluateValue(binary.Right, scope) : left;
                        }
                        default:
                            return Operators.Binary(binary.Operator,
                                EvaluateValue(binary.Left, scope),
                                EvaluateValue(binary.Right, scope),
                                binary.OperatorSpan);
                    }
                }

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

                case ConditionalSyntax conditional:
                {
                    var condition = EvaluateValue(conditional.Condition, scope);
                    if (!(condition.Value is bool conditionBool))
                        throw new PraxisBindException(ErrorCodes.NoConversion,
                            $"ternary condition must be bool, got {(condition.IsNull ? "null" : condition.EffectiveType.Name)}",
                            conditional.Condition.Span);
                    return conditionBool
                        ? EvaluateValue(conditional.WhenTrue, scope)
                        : EvaluateValue(conditional.WhenFalse, scope);
                }

                case CastSyntax cast:
                    return ConversionEngine.Cast(EvaluateValue(cast.Expression, scope),
                        _typeResolver.Resolve(cast.Type), cast.Span);

                case IsSyntax isExpression:
                {
                    var value = EvaluateValue(isExpression.Expression, scope);
                    var type = _typeResolver.Resolve(isExpression.Type);
                    var matches = ConversionEngine.IsInstance(value, type);
                    if (matches && isExpression.DeclaredName != null)
                        scope.Declare(isExpression.DeclaredName, value.Value, type);
                    return EvalValue.Of(matches);
                }

                case AsSyntax asExpression:
                    return ConversionEngine.As(EvaluateValue(asExpression.Expression, scope),
                        _typeResolver.Resolve(asExpression.Type), asExpression.Span);

                case DefaultSyntax defaultExpression:
                {
                    var type = _typeResolver.Resolve(defaultExpression.Type);
                    var value = ConversionEngine.DefaultOf(type);
                    return value == null ? EvalValue.Null(type) : EvalValue.Of(value, type);
                }

                case NameOfSyntax nameOf:
                    return EvalValue.Of(NameOfText(nameOf.Expression, nameOf.Span));

                case ArrayCreationSyntax arrayCreation:
                    return EvaluateArrayCreation(arrayCreation, scope);

                case TupleSyntax tuple:
                {
                    if (tuple.Elements.Count > 8)
                        throw new PraxisRuntimeException(ErrorCodes.UnsupportedConstruct,
                            "tuples with more than 8 elements are not supported", tuple.Span);
                    var values = new object[tuple.Elements.Count];
                    var types = new Type[tuple.Elements.Count];
                    for (var i = 0; i < tuple.Elements.Count; i++)
                    {
                        var element = EvaluateValue(tuple.Elements[i], scope);
                        values[i] = element.Value;
                        types[i] = element.EffectiveType;
                    }
                    var create = typeof(ValueTuple).GetMethods(BindingFlags.Public | BindingFlags.Static)
                        .First(m => m.Name == "Create" && m.GetGenericArguments().Length == types.Length);
                    var closed = create.MakeGenericMethod(types);
                    var result = closed.Invoke(null, values);
                    return EvalValue.Of(result, result.GetType());
                }

                case LambdaSyntax lambda:
                {
                    // capture the scope; the body runs interpreted per delegate invocation
                    var captured = scope;
                    object BodyRunner(object[] args)
                    {
                        var lambdaScope = new VariableScope(captured);
                        for (var i = 0; i < lambda.Parameters.Count; i++)
                            lambdaScope.Declare(lambda.Parameters[i],
                                i < args.Length ? args[i] : null,
                                i < args.Length ? args[i]?.GetType() : null);
                        return EvaluateValue(lambda.Body, lambdaScope).Value;
                    }
                    var lambdaValue = new LambdaValue(lambda, captured, BodyRunner);
                    return EvalValue.Of(lambdaValue, typeof(LambdaValue));
                }

                default:
                    throw new PraxisRuntimeException(ErrorCodes.InternalError,
                        $"no evaluator for node '{expression.GetType().Name}'", expression.Span);
            }
        }

        // ---------------------------------------------------------------- identifiers & members

        private EvalValue ResolveIdentifier(IdentifierNameSyntax identifier, VariableScope scope)
        {
            var name = identifier.Name;

            if (scope.TryGet(name, out var value, out var staticType))
                return value == null ? EvalValue.Null(staticType) : EvalValue.Of(value, staticType);

            // zero-arg builtins auto-invoke on bare reference (old-praxis papercut fixed)
            var builtin = EvaluateBuiltin(name, scope);
            if (builtin != null)
                return builtin.Value;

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
                throw new PraxisBindException(ErrorCodes.AmbiguousType,
                    $"'{name}' is ambiguous between: {string.Join(", ", candidates.ConvertAll(c => c.FullName))}",
                    identifier.Span, candidates.ConvertAll(c => c.FullName));

            var global = session.Types.LookupFullName(name);
            if (global != null && !global.IsGenericTypeDefinition)
                return EvalValue.OfType(global);

            if (session.Types.IsNamespace(name))
                return EvalValue.OfNamespace(name);

            throw new PraxisBindException(ErrorCodes.UnknownIdentifier,
                $"'{name}' is not a variable, type, or namespace — check spelling and usings (current: {string.Join(", ", session.Imports.Usings)})",
                identifier.Span);
        }

        /// <summary>Session-introspection builtins: vars / usings / help.</summary>
        private EvalValue? EvaluateBuiltin(string name, VariableScope scope)
        {
            switch (name)
            {
                case "vars":
                {
                    var sb = new StringBuilder();
                    foreach (var varName in scope.AllNames())
                    {
                        scope.TryGet(varName, out var v, out var t);
                        sb.Append(varName).Append(" : ")
                          .Append(Binding.OverloadResolver.FriendlyName(v?.GetType() ?? t))
                          .Append(" = ").Append(v ?? "null").Append('\n');
                    }
                    return EvalValue.Of(sb.Length > 0 ? sb.ToString().TrimEnd('\n') : "(no variables)");
                }
                case "usings":
                    return EvalValue.Of(string.Join("\n", _context.Session.Imports.Usings));
                case "help":
                    return EvalValue.Of(
                        "Praxis " + PraxisRuntimeInfo.Version + " — C# expressions & statements against live state\n" +
                        "  var x = …; x.Member; obj.Method(…); if/for/foreach/while; LINQ with lambdas\n" +
                        "  vars / usings   session introspection      ans   last result\n" +
                        "  `expr           verbose dump               using Some.Namespace");
                default:
                    return null;
            }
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
                throw new PraxisBindException(ErrorCodes.UnknownType,
                    $"'{candidatePath}' is not a known type or namespace", member.Span);
            }

            // Nullable<T> members: a boxed nullable erases to its underlying type at runtime,
            // so Value/HasValue/GetValueOrDefault must be served from the static type.
            if (!target.IsMeta && Nullable.GetUnderlyingType(target.StaticType) is Type underlying)
            {
                switch (member.Name)
                {
                    case "HasValue": return EvalValue.Of(!target.IsNull);
                    case "Value":
                        if (target.IsNull)
                            throw new PraxisRuntimeException(ErrorCodes.NullReference,
                                "Nullable object must have a value", member.Span);
                        return EvalValue.Of(target.Value, underlying);
                    case "GetValueOrDefault":
                        break; // method form handled by invocation; property-style not valid
                }
            }

            var (declaringType, instance) = TargetOf(target, member);

            if (member.IsNullConditional && !target.IsMeta && target.IsNull)
                return EvalValue.Null();

            if (target.IsNull && !target.IsMeta)
                throw new PraxisRuntimeException(ErrorCodes.NullReference,
                    $"cannot access '.{member.Name}' on a null value (static type {target.StaticType?.Name ?? "unknown"}); use '?.' to propagate null",
                    member.Span);

            return ReadMember(declaringType, instance, member.Name, member.NameSpan);
        }

        /// <summary>
        /// Handles the Nullable&lt;T&gt;-specific methods that the runtime can't dispatch by reflection
        /// (the receiver is either a boxed underlying value or absent). Currently GetValueOrDefault
        /// with its optional default argument; other members fall through to normal dispatch.
        /// </summary>
        private bool TryInvokeNullableMethod(EvalValue target, Type underlying, string name,
            InvocationSyntax invocation, VariableScope scope, out EvalValue result)
        {
            result = default;
            if (name != "GetValueOrDefault")
                return false;

            if (invocation.Arguments.Count == 0)
            {
                result = target.IsNull
                    ? EvalValue.Of(Activator.CreateInstance(underlying), underlying)
                    : EvalValue.Of(target.Value, underlying);
                return true;
            }

            if (invocation.Arguments.Count == 1)
            {
                if (!target.IsNull)
                {
                    result = EvalValue.Of(target.Value, underlying);
                    return true;
                }
                var fallback = EvaluateValue(invocation.Arguments[0].Expression, scope);
                if (!ConversionEngine.TryImplicit(fallback, underlying, out var converted))
                    throw new PraxisBindException(ErrorCodes.NoConversion,
                        $"cannot convert the GetValueOrDefault fallback to {OverloadResolver.FriendlyName(underlying)}",
                        invocation.Span);
                result = converted == null ? EvalValue.Null(underlying) : EvalValue.Of(converted, underlying);
                return true;
            }

            return false; // unexpected arity — let normal dispatch produce the error
        }

        private (Type DeclaringType, object Instance) TargetOf(EvalValue target, ExpressionSyntax at)
        {
            if (target.Meta is TypeSymbol typeSymbol)
                return (typeSymbol.Type, null);
            if (target.Meta is NamespaceSymbol)
                throw new PraxisBindException(ErrorCodes.UnknownIdentifier,
                    $"{target.Meta} cannot be used as a value", at.Span);
            return (target.EffectiveType, target.Value);
        }

        private EvalValue ReadMember(Type type, object instance, string name, TextSpan span)
        {
            var property = _binder.FindProperty(type, name);
            if (property != null)
            {
                if (property.GetMethod == null)
                    throw new PraxisBindException(ErrorCodes.ReadOnlyTarget,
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
                        throw new PraxisBindException(ErrorCodes.UnknownIdentifier,
                            $"{target.Meta} has no methods", member.Span);

                    // Nullable<T> methods: a boxed nullable erases to its underlying type at
                    // runtime (and a null one has no receiver at all), so GetValueOrDefault must
                    // be served from the static type — including on a null value, where it is legal.
                    if (!target.IsMeta && Nullable.GetUnderlyingType(target.StaticType) is Type nUnderlying
                        && TryInvokeNullableMethod(target, nUnderlying, member.Name, invocation, scope, out var nResult))
                        return nResult;

                    if (!target.IsMeta && target.IsNull)
                    {
                        if (member.IsNullConditional)
                            nullConditionalShortCircuit = true;
                        else
                            throw new PraxisRuntimeException(ErrorCodes.NullReference,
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
                {
                    // delegate-typed variable: dbl(3)
                    var value = ResolveIdentifier(identifier, scope);
                    if (!value.IsMeta && value.Value is Delegate del)
                        return InvokeDelegate(del, invocation, scope);
                    if (!value.IsMeta && value.Value is LambdaValue)
                        throw new PraxisBindException(ErrorCodes.UnknownIdentifier,
                            $"'{identifier.Name}' is an unbound lambda — give it a delegate type first: Func<…> {identifier.Name} = …",
                            identifier.Span);
                    throw new PraxisBindException(ErrorCodes.UnknownIdentifier,
                        $"'{identifier.Name}' is not callable here — free functions don't exist; call a method on a type or instance",
                        identifier.Span);
                }
                default:
                {
                    // any expression producing a delegate is invocable: f.callbacks[0](x)
                    var value = Evaluate(invocation.Target, scope);
                    if (!value.IsMeta && value.Value is Delegate del)
                        return InvokeDelegate(del, invocation, scope);
                    throw new PraxisBindException(ErrorCodes.UnknownIdentifier,
                        "this expression is not callable", invocation.Target.Span);
                }
            }

            if (nullConditionalShortCircuit)
                return EvalValue.Null();

            var arguments = EvaluateArguments(invocation.Arguments, scope, out var outArgs, out var argumentNames);

            var candidates = _binder.FindMethods(declaringType, methodName);

            // explicit type arguments: close matching generic definitions up front
            if (candidates.Count > 0 && invocation.TypeArguments.Count > 0)
                candidates = CloseGenericCandidates(candidates, invocation, methodName);

            OverloadResolver.Match<MethodInfo> match = null;
            PraxisBindException instanceBindError = null;
            if (candidates.Count > 0)
            {
                try
                {
                    match = _overloads.Resolve<MethodInfo>(candidates, arguments,
                        $"{declaringType.Name}.{methodName}", invocation.Span, argumentNames);
                }
                catch (PraxisBindException ex) when (ex.Code == ErrorCodes.NoOverloadMatches)
                {
                    instanceBindError = ex; // extensions may still apply (C# lookup order)
                }
            }

            object effectiveInstance = instance;
            if (match == null && instance != null)
            {
                // extension method fallback: receiver becomes argument 0
                var extensions = _context.Session.Types.Extensions
                    .Lookup(methodName, declaringType, _context.Session.Imports);
                if (extensions.Count > 0)
                {
                    var withReceiver = new List<EvalValue>(arguments.Count + 1)
                    {
                        EvalValue.Of(instance, declaringType),
                    };
                    withReceiver.AddRange(arguments);
                    List<string> namesWithReceiver = null;
                    if (argumentNames != null)
                    {
                        namesWithReceiver = new List<string>(argumentNames.Count + 1) { null };
                        namesWithReceiver.AddRange(argumentNames);
                    }
                    try
                    {
                        match = _overloads.Resolve<MethodInfo>(extensions, withReceiver,
                            methodName, invocation.Span, namesWithReceiver);
                        effectiveInstance = null; // extensions are static
                    }
                    catch (PraxisBindException)
                    {
                        // fall through to the original error below
                    }
                }
            }

            if (match == null)
            {
                if (instanceBindError != null)
                    throw instanceBindError;
                if (_binder.HasAnyMember(declaringType, methodName))
                    throw new PraxisBindException(ErrorCodes.MemberNotFound,
                        $"'{methodName}' on {declaringType.Name} is not a method", invocation.Span);
                throw _binder.MemberNotFound(declaringType, methodName, invocation.Span, IsIl2Cpp);
            }

            var result = InvokeChecked(match.Method,
                match.Method.IsStatic ? null : effectiveInstance, match.CoercedArguments, invocation.Span);
            WriteBackOutArgs(match.Method, match.CoercedArguments, outArgs, scope);

            if (match.Method.ReturnType == typeof(void))
                return EvalValue.Null(typeof(void));
            return result.IsNull
                ? EvalValue.Null(match.Method.ReturnType)
                : EvalValue.Of(result.Value, match.Method.ReturnType);
        }

        private EvalValue InvokeDelegate(Delegate del, InvocationSyntax invocation, VariableScope scope)
        {
            var arguments = EvaluateArguments(invocation.Arguments, scope, out _, out var names);
            var invokeMethod = del.GetType().GetMethod("Invoke");
            var match = _overloads.Resolve<MethodInfo>(new List<MethodInfo> { invokeMethod },
                arguments, del.GetType().Name, invocation.Span, names);
            var result = InvokeChecked(match.Method, del, match.CoercedArguments, invocation.Span);
            if (match.Method.ReturnType == typeof(void))
                return EvalValue.Null(typeof(void));
            return result.IsNull
                ? EvalValue.Null(match.Method.ReturnType)
                : EvalValue.Of(result.Value, match.Method.ReturnType);
        }

        private List<MethodInfo> CloseGenericCandidates(List<MethodInfo> candidates,
            InvocationSyntax invocation, string methodName)
        {
            var typeArgs = new Type[invocation.TypeArguments.Count];
            for (var i = 0; i < typeArgs.Length; i++)
                typeArgs[i] = _typeResolver.Resolve(invocation.TypeArguments[i]);

            var closed = new List<MethodInfo>();
            foreach (var candidate in candidates)
            {
                if (!candidate.IsGenericMethodDefinition ||
                    candidate.GetGenericArguments().Length != typeArgs.Length)
                    continue;
                try
                {
                    closed.Add(candidate.MakeGenericMethod(typeArgs));
                }
                catch (ArgumentException)
                {
                    // constraint violation — not a candidate
                }
                catch (NotSupportedException ex)
                {
                    throw new PraxisRuntimeException(ErrorCodes.AotInstantiationMissing,
                        $"generic instantiation of {methodName}<…> is missing on this AOT build — add it to AOTGenericReferences or use a HybridCLR interpreter assembly ({ex.Message})",
                        invocation.Span, ex);
                }
            }
            if (closed.Count == 0)
                throw new PraxisBindException(ErrorCodes.GenericInferenceFailed,
                    $"no generic overload of '{methodName}' takes {typeArgs.Length} type argument(s) with these constraints",
                    invocation.Span);
            return closed;
        }

        private List<EvalValue> EvaluateArguments(IReadOnlyList<ArgumentSyntax> argumentSyntaxes,
            VariableScope scope, out List<(int Index, string VarName)> outArgs)
        {
            return EvaluateArguments(argumentSyntaxes, scope, out outArgs, out _);
        }

        private List<EvalValue> EvaluateArguments(IReadOnlyList<ArgumentSyntax> argumentSyntaxes,
            VariableScope scope, out List<(int Index, string VarName)> outArgs, out List<string> names)
        {
            outArgs = null;
            names = null;
            var arguments = new List<EvalValue>(argumentSyntaxes.Count);
            for (var i = 0; i < argumentSyntaxes.Count; i++)
            {
                var argument = argumentSyntaxes[i];
                if (argument.Name != null)
                {
                    if (names == null)
                        names = new List<string>(new string[i]);
                    names.Add(argument.Name);
                }
                else
                {
                    names?.Add(null);
                }

                switch (argument.PassMode)
                {
                    case ArgumentPassMode.OutVar:
                        (outArgs ??= new List<(int, string)>()).Add((i, argument.OutVarName));
                        arguments.Add(EvalValue.Null());
                        break;
                    case ArgumentPassMode.Out:
                    {
                        if (!(argument.Expression is IdentifierNameSyntax outIdentifier))
                            throw new PraxisRuntimeException(ErrorCodes.UnsupportedConstruct,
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
                throw new PraxisRuntimeException(ErrorCodes.EvaluationFailed,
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
                throw new PraxisRuntimeException(ErrorCodes.NullReference,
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
                throw new PraxisBindException(ErrorCodes.MemberNotFound,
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
            var location = BuildLValue(unary.Operand, scope);
            var current = location.Get();

            var op = unary.Operator == UnaryOperator.PreIncrement || unary.Operator == UnaryOperator.PostIncrement
                ? BinaryOperator.Add
                : BinaryOperator.Subtract;
            var updated = Operators.Binary(op, current, EvalValue.Of(1), unary.Span);
            location.Set(updated, unary.Span);

            var isPre = unary.Operator == UnaryOperator.PreIncrement || unary.Operator == UnaryOperator.PreDecrement;
            return isPre ? updated : current;
        }

        private EvalValue EvaluateAssignment(AssignmentSyntax assignment, VariableScope scope)
        {
            var location = BuildLValue(assignment.Target, scope);

            EvalValue newValue;
            switch (assignment.Operator)
            {
                case AssignmentOperator.Assign:
                    newValue = EvaluateValue(assignment.Value, scope);
                    break;
                case AssignmentOperator.Coalesce:
                {
                    var current = location.Get();
                    if (!current.IsNull)
                        return current;
                    newValue = EvaluateValue(assignment.Value, scope);
                    break;
                }
                default:
                {
                    var current = location.Get();
                    var operand = EvaluateValue(assignment.Value, scope);
                    newValue = Operators.Binary(ToBinaryOperator(assignment.Operator, assignment.Span),
                        current, operand, assignment.Span);
                    break;
                }
            }

            location.Set(newValue, assignment.Span);
            return newValue;
        }

        /// <summary>
        /// Builds the assignable-location chain for an assignment target. Value-type owners
        /// get a write-back link so `transform.position.x = 5` reaches the real Transform.
        /// </summary>
        private LValue BuildLValue(ExpressionSyntax target, VariableScope scope)
        {
            switch (target)
            {
                case IdentifierNameSyntax identifier:
                {
                    scope.TryGet(identifier.Name, out _, out var staticType);
                    return new VariableLValue(scope, identifier.Name, staticType);
                }

                case ParenthesizedSyntax parenthesized:
                    return BuildLValue(parenthesized.Expression, scope);

                case MemberAccessSyntax member:
                {
                    // owner: lvalue chain when the owner is itself assignable AND a struct
                    // (write-back); plain evaluation otherwise
                    LValue ownerWriteBack = null;
                    object instance = null;
                    Type declaringType;

                    var ownerIsLValueShaped = member.Target is IdentifierNameSyntax ||
                                              member.Target is MemberAccessSyntax ||
                                              member.Target is ElementAccessSyntax ||
                                              member.Target is ParenthesizedSyntax;

                    var ownerValue = Evaluate(member.Target, scope);
                    if (ownerValue.Meta is TypeSymbol typeSymbol)
                    {
                        declaringType = typeSymbol.Type;
                    }
                    else if (ownerValue.Meta is NamespaceSymbol)
                    {
                        throw new PraxisBindException(ErrorCodes.InvalidAssignmentTarget,
                            "cannot assign into a namespace", member.Span);
                    }
                    else
                    {
                        if (ownerValue.IsNull)
                            throw new PraxisRuntimeException(ErrorCodes.NullReference,
                                $"cannot assign '.{member.Name}' on a null value", member.Span);
                        instance = ownerValue.Value;
                        declaringType = ownerValue.EffectiveType;
                        if (declaringType.IsValueType && ownerIsLValueShaped)
                            ownerWriteBack = BuildLValue(member.Target, scope);
                    }

                    var property = _binder.FindProperty(declaringType, member.Name);
                    if (property != null)
                        return new MemberLValue(property, instance, ownerWriteBack);
                    var field = _binder.FindField(declaringType, member.Name);
                    if (field != null)
                        return new MemberLValue(field, instance, ownerWriteBack);
                    if (_binder.FindMethods(declaringType, member.Name).Count > 0)
                        throw _binder.MethodUsedAsValue(declaringType, member.Name, member.NameSpan);
                    throw _binder.MemberNotFound(declaringType, member.Name, member.NameSpan, IsIl2Cpp);
                }

                case ElementAccessSyntax element:
                {
                    var owner = EvaluateValue(element.Target, scope);
                    if (owner.IsNull)
                        throw new PraxisRuntimeException(ErrorCodes.NullReference,
                            "cannot index-assign into a null value", element.Span);

                    var indices = EvaluateArguments(element.Arguments, scope, out _);

                    if (owner.Value is Array array)
                        return IndexerLValue.ForArray(array, indices);

                    var indexers = _binder.FindIndexers(owner.EffectiveType);
                    var accessors = new List<PropertyInfo>();
                    foreach (var indexer in indexers)
                        if (indexer.SetMethod != null || indexer.GetMethod != null)
                            accessors.Add(indexer);
                    if (accessors.Count == 0)
                        throw new PraxisBindException(ErrorCodes.MemberNotFound,
                            $"type {owner.EffectiveType.Name} has no indexer", element.Span);

                    // pick the indexer overload via its accessor parameters
                    var setters = new List<MethodInfo>();
                    foreach (var accessor in accessors)
                        if (accessor.SetMethod != null)
                            setters.Add(accessor.SetMethod);

                    if (setters.Count == 0)
                        throw new PraxisBindException(ErrorCodes.ReadOnlyTarget,
                            $"indexer on {owner.EffectiveType.Name} is read-only", element.Span);

                    // match on index parameters only (setter has a trailing value param)
                    PropertyInfo chosen = null;
                    object[] coerced = null;
                    foreach (var accessor in accessors)
                    {
                        if (accessor.SetMethod == null) continue;
                        var indexParams = accessor.GetIndexParameters();
                        if (indexParams.Length != indices.Count) continue;
                        var candidate = new object[indices.Count];
                        var ok = true;
                        for (var i = 0; i < indices.Count; i++)
                        {
                            if (!ConversionEngine.TryImplicit(indices[i], indexParams[i].ParameterType, out candidate[i]))
                            {
                                ok = false;
                                break;
                            }
                        }
                        if (ok)
                        {
                            chosen = accessor;
                            coerced = candidate;
                            break;
                        }
                    }
                    if (chosen == null)
                        throw new PraxisBindException(ErrorCodes.NoOverloadMatches,
                            $"no indexer on {owner.EffectiveType.Name} accepts these index arguments", element.Span);

                    return IndexerLValue.ForIndexer(owner.Value, chosen, coerced);
                }

                default:
                    throw new PraxisBindException(ErrorCodes.InvalidAssignmentTarget,
                        "the assignment target must be a variable, member, or indexer", target.Span);
            }
        }

        private string NameOfText(ExpressionSyntax expression, TextSpan span) => expression switch
        {
            IdentifierNameSyntax identifier => identifier.Name,
            MemberAccessSyntax member => member.Name,
            _ => throw new PraxisBindException(ErrorCodes.UnsupportedConstruct,
                "nameof requires an identifier or member access", span),
        };

        private EvalValue EvaluateArrayCreation(ArrayCreationSyntax creation, VariableScope scope)
        {
            Type elementType = null;
            if (creation.ElementType != null)
                elementType = _typeResolver.Resolve(creation.ElementType);

            if (creation.Length != null)
            {
                var length = (int)NumericConversions.ChangeType(
                    EvaluateValue(creation.Length, scope).Value, typeof(int));
                var array = Array.CreateInstance(elementType, length);
                if (creation.Initializer != null)
                    FillArray(array, elementType, creation.Initializer, scope, creation.Span);
                return EvalValue.Of(array, array.GetType());
            }

            // initializer-driven: new T[]{...} or new[]{...} (element type from the first element)
            var elements = creation.Initializer ?? Array.Empty<ExpressionSyntax>();
            var values = new List<EvalValue>(elements.Count);
            foreach (var element in elements)
                values.Add(EvaluateValue(element, scope));

            if (elementType == null)
            {
                if (values.Count == 0)
                    throw new PraxisBindException(ErrorCodes.UnknownType,
                        "cannot infer the element type of an empty 'new[] {}' — specify it: new T[0]", creation.Span);
                elementType = values[0].EffectiveType;
            }

            var result = Array.CreateInstance(elementType, values.Count);
            for (var i = 0; i < values.Count; i++)
            {
                if (!ConversionEngine.TryImplicit(values[i], elementType, out var converted))
                    throw new PraxisBindException(ErrorCodes.NoConversion,
                        $"array element {i} ({values[i].EffectiveType.Name}) does not convert to {OverloadResolver.FriendlyName(elementType)}",
                        creation.Span);
                result.SetValue(converted, i);
            }
            return EvalValue.Of(result, result.GetType());
        }

        private void FillArray(Array array, Type elementType, IReadOnlyList<ExpressionSyntax> elements,
            VariableScope scope, TextSpan span)
        {
            if (elements.Count != array.Length)
                throw new PraxisBindException(ErrorCodes.NoConversion,
                    $"initializer has {elements.Count} elements but the array length is {array.Length}", span);
            for (var i = 0; i < elements.Count; i++)
            {
                var value = EvaluateValue(elements[i], scope);
                if (!ConversionEngine.TryImplicit(value, elementType, out var converted))
                    throw new PraxisBindException(ErrorCodes.NoConversion,
                        $"array element {i} does not convert to {OverloadResolver.FriendlyName(elementType)}", span);
                array.SetValue(converted, i);
            }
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
            _ => throw new PraxisRuntimeException(ErrorCodes.InternalError, $"unexpected assignment operator {op}", span),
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
            var type = _typeResolver.Resolve(creation.Type);
            var arguments = EvaluateArguments(creation.Arguments, scope, out _, out var names);

            object instance;
            if (type.IsValueType && arguments.Count == 0)
            {
                instance = Activator.CreateInstance(type);
            }
            else
            {
                var constructors = _binder.FindConstructors(type);
                var match = _overloads.Resolve<ConstructorInfo>(constructors, arguments,
                    $"new {type.Name}", creation.Span, names);
                instance = InvokeChecked(match.Method, null, match.CoercedArguments, creation.Span).Value;
            }

            if (creation.Initializer != null)
                ApplyInitializer(instance, type, creation.Initializer, scope);

            return EvalValue.Of(instance, type);
        }

        private void ApplyInitializer(object instance, Type type, InitializerSyntax initializer, VariableScope scope)
        {
            if (initializer.Kind == InitializerSyntax.InitializerKind.Object)
            {
                foreach (var entry in initializer.Entries)
                {
                    var value = EvaluateValue(entry.Value, scope);
                    var property = _binder.FindProperty(type, entry.MemberName);
                    if (property != null)
                    {
                        var location = new MemberLValue(property, instance, null);
                        location.Set(value, entry.Value.Span);
                        continue;
                    }
                    var field = _binder.FindField(type, entry.MemberName);
                    if (field != null)
                    {
                        var location = new MemberLValue(field, instance, null);
                        location.Set(value, entry.Value.Span);
                        continue;
                    }
                    throw _binder.MemberNotFound(type, entry.MemberName, entry.Value.Span, IsIl2Cpp);
                }
                return;
            }

            // collection initializer: each element goes through Add(...)
            var addMethods = _binder.FindMethods(type, "Add");
            if (addMethods.Count == 0)
                throw new PraxisBindException(ErrorCodes.MemberNotFound,
                    $"{type.Name} has no Add method — collection initializer not applicable", initializer.Span);
            foreach (var entry in initializer.Entries)
            {
                // `{ k, v }` maps to Add(k, v) (dictionary / multi-arg Add); a plain element to Add(x)
                var argExprs = entry.Elements ?? new[] { entry.Value };
                var span = entry.Elements != null && entry.Elements.Count > 0
                    ? entry.Elements[0].Span : entry.Value.Span;
                var args = new List<EvalValue>(argExprs.Count);
                foreach (var argExpr in argExprs)
                    args.Add(EvaluateValue(argExpr, scope));
                var match = _overloads.Resolve<MethodInfo>(addMethods, args, $"{type.Name}.Add", span);
                InvokeChecked(match.Method, instance, match.CoercedArguments, span);
            }
        }
    }
}
