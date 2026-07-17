using System.Collections;
using Ecs.Feval.Contexts;
using Ecs.Feval.Errors;
using Ecs.Feval.Syntax;
using Ecs.Feval.Text;

namespace Ecs.Feval.Evaluation
{
    /// <summary>
    /// Statement/control-flow layer of the evaluator (Core-C): blocks with child scopes,
    /// if/while/for/foreach, break/continue as signal returns (not exceptions), and the
    /// per-evaluation iteration cap that keeps runaway loops from freezing the host.
    /// </summary>
    public sealed partial class ExpressionEvaluator
    {
        private enum ControlSignal
        {
            Normal,
            Break,
            Continue,
        }

        private ControlSignal ExecuteStatement(StatementSyntax statement, VariableScope scope)
        {
            _context.Cancellation.ThrowIfCancellationRequested();

            switch (statement)
            {
                case UsingDirectiveSyntax usingDirective:
                    _context.Session.Imports.Add(usingDirective.Namespace);
                    return ControlSignal.Normal;

                case VariableDeclarationSyntax declaration:
                {
                    var (value, type) = EvaluateDeclaration(declaration, scope);
                    scope.Declare(declaration.Name, value, type);
                    return ControlSignal.Normal;
                }

                case ExpressionStatementSyntax expressionStatement:
                {
                    var value = Evaluate(expressionStatement.Expression, scope);
                    if (value.IsMeta)
                        throw new FevalBindException(ErrorCodes.UnknownIdentifier,
                            $"'{value.Meta}' is not a value", expressionStatement.Span);
                    _lastValue = value;
                    _hasValue = !(value.Value == null && value.StaticType == typeof(void));
                    return ControlSignal.Normal;
                }

                case BlockSyntax block:
                {
                    var blockScope = new VariableScope(scope);
                    foreach (var inner in block.Statements)
                    {
                        var signal = ExecuteStatement(inner, blockScope);
                        if (signal != ControlSignal.Normal)
                            return signal;
                    }
                    return ControlSignal.Normal;
                }

                case IfSyntax ifSyntax:
                {
                    if (RequireBool(ifSyntax.Condition, scope))
                        return ExecuteStatement(ifSyntax.Then, new VariableScope(scope));
                    if (ifSyntax.Else != null)
                        return ExecuteStatement(ifSyntax.Else, new VariableScope(scope));
                    return ControlSignal.Normal;
                }

                case WhileSyntax whileSyntax:
                {
                    while (RequireBool(whileSyntax.Condition, scope))
                    {
                        _context.OnIteration(whileSyntax.Span);
                        var signal = ExecuteStatement(whileSyntax.Body, new VariableScope(scope));
                        if (signal == ControlSignal.Break) break;
                        // Continue and Normal both proceed to the next iteration
                    }
                    return ControlSignal.Normal;
                }

                case ForSyntax forSyntax:
                {
                    var forScope = new VariableScope(scope);
                    if (forSyntax.Initializer != null)
                        ExecuteStatement(forSyntax.Initializer, forScope);

                    while (forSyntax.Condition == null || RequireBool(forSyntax.Condition, forScope))
                    {
                        _context.OnIteration(forSyntax.Span);
                        var signal = ExecuteStatement(forSyntax.Body, new VariableScope(forScope));
                        if (signal == ControlSignal.Break) break;

                        foreach (var incrementor in forSyntax.Incrementors)
                            Evaluate(incrementor, forScope);
                    }
                    return ControlSignal.Normal;
                }

                case ForEachSyntax forEach:
                {
                    var collection = EvaluateValue(forEach.Collection, scope);
                    if (collection.IsNull)
                        throw new FevalRuntimeException(ErrorCodes.NullReference,
                            "cannot foreach over a null collection", forEach.Collection.Span);
                    if (!(collection.Value is IEnumerable enumerable))
                        throw new FevalBindException(ErrorCodes.NoConversion,
                            $"type {collection.EffectiveType.Name} is not enumerable", forEach.Collection.Span);

                    foreach (var item in enumerable)
                    {
                        _context.OnIteration(forEach.Span);
                        var iterationScope = new VariableScope(scope);
                        iterationScope.Declare(forEach.VariableName, item, item?.GetType());
                        var signal = ExecuteStatement(forEach.Body, iterationScope);
                        if (signal == ControlSignal.Break) break;
                    }
                    return ControlSignal.Normal;
                }

                case BreakSyntax _:
                    return ControlSignal.Break;
                case ContinueSyntax _:
                    return ControlSignal.Continue;

                default:
                    throw new FevalRuntimeException(ErrorCodes.InternalError,
                        $"no interpreter for statement '{statement.GetType().Name}'", statement.Span);
            }
        }

        private bool RequireBool(ExpressionSyntax condition, VariableScope scope)
        {
            var value = EvaluateValue(condition, scope);
            if (value.Value is bool b)
                return b;
            throw new FevalBindException(ErrorCodes.NoConversion,
                $"condition must be bool, got {(value.IsNull ? "null" : value.EffectiveType.Name)}",
                condition.Span);
        }
    }
}
