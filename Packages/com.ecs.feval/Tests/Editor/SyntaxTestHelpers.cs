using System.Linq;
using System.Text;
using Ecs.Feval.Syntax;
using Ecs.Feval.Text;

namespace Ecs.Feval.Tests
{
    /// <summary>Renders AST as S-expressions for compact structural assertions.</summary>
    public static class SyntaxTestHelpers
    {
        public static string ParseToSExpr(string text)
        {
            var expr = Parser.ParseExpressionText(new SourceText(text));
            return Print(expr);
        }

        public static string ParseSubmissionToSExpr(string text)
        {
            var submission = Parser.Parse(new SourceText(text));
            return string.Join("; ", submission.Statements.Select(Print));
        }

        public static string Print(SyntaxNode node)
        {
            switch (node)
            {
                case LiteralSyntax literal:
                    return literal.Value switch
                    {
                        null => "null",
                        bool b => b ? "true" : "false",
                        string s => $"\"{s}\"",
                        char c => $"'{c}'",
                        _ => literal.Value.ToString(),
                    };
                case IdentifierNameSyntax id:
                    return id.Name;
                case PredefinedTypeExpressionSyntax predefined:
                    return predefined.Type.Name;
                case MemberAccessSyntax member:
                    return $"({(member.IsNullConditional ? "?." : ".")} {Print(member.Target)} {member.Name})";
                case InvocationSyntax invocation:
                {
                    var typeArgs = invocation.TypeArguments.Count > 0
                        ? "<" + string.Join(",", invocation.TypeArguments.Select(Print)) + ">"
                        : "";
                    var args = string.Join(" ", invocation.Arguments.Select(Print));
                    return $"(call{typeArgs} {Print(invocation.Target)}{(args.Length > 0 ? " " + args : "")})";
                }
                case ElementAccessSyntax element:
                {
                    var args = string.Join(" ", element.Arguments.Select(Print));
                    return $"({(element.IsNullConditional ? "?index" : "index")} {Print(element.Target)} {args})";
                }
                case ArgumentSyntax argument:
                    return argument.PassMode switch
                    {
                        ArgumentPassMode.Out => $"(out {Print(argument.Expression)})",
                        ArgumentPassMode.OutVar => $"(outvar {argument.OutVarName})",
                        _ => argument.Name != null
                            ? $"({argument.Name}: {Print(argument.Expression)})"
                            : Print(argument.Expression),
                    };
                case UnarySyntax unary:
                    return $"({UnaryOpText(unary.Operator)} {Print(unary.Operand)})";
                case BinarySyntax binary:
                    return $"({BinaryOpText(binary.Operator)} {Print(binary.Left)} {Print(binary.Right)})";
                case ConditionalSyntax conditional:
                    return $"(?: {Print(conditional.Condition)} {Print(conditional.WhenTrue)} {Print(conditional.WhenFalse)})";
                case AssignmentSyntax assignment:
                    return $"({AssignOpText(assignment.Operator)} {Print(assignment.Target)} {Print(assignment.Value)})";
                case CastSyntax cast:
                    return $"(cast {Print(cast.Type)} {Print(cast.Expression)})";
                case TypeOfSyntax typeOf:
                    return $"(typeof {Print(typeOf.Type)})";
                case NameOfSyntax nameOf:
                    return $"(nameof {Print(nameOf.Expression)})";
                case DefaultSyntax def:
                    return $"(default {Print(def.Type)})";
                case IsSyntax isExpr:
                    return isExpr.DeclaredName != null
                        ? $"(is {Print(isExpr.Expression)} {Print(isExpr.Type)} {isExpr.DeclaredName})"
                        : $"(is {Print(isExpr.Expression)} {Print(isExpr.Type)})";
                case AsSyntax asExpr:
                    return $"(as {Print(asExpr.Expression)} {Print(asExpr.Type)})";
                case ParenthesizedSyntax paren:
                    return Print(paren.Expression);
                case DumpSyntax dump:
                    return $"(dump {Print(dump.Expression)})";
                case LambdaSyntax lambda:
                    return $"(lambda ({string.Join(" ", lambda.Parameters)}) {Print(lambda.Body)})";
                case InterpolatedStringSyntax interp:
                {
                    var sb = new StringBuilder("(interp");
                    foreach (var part in interp.Parts)
                    {
                        if (part.Text != null) sb.Append($" \"{part.Text}\"");
                        else
                        {
                            sb.Append($" {{{Print(part.Expression)}");
                            if (part.Alignment != null) sb.Append($",{Print(part.Alignment)}");
                            if (part.Format != null) sb.Append($":{part.Format}");
                            sb.Append('}');
                        }
                    }
                    return sb.Append(')').ToString();
                }
                case ObjectCreationSyntax creation:
                {
                    var args = string.Join(" ", creation.Arguments.Select(Print));
                    var init = creation.Initializer != null ? " " + Print(creation.Initializer) : "";
                    return $"(new {Print(creation.Type)}{(args.Length > 0 ? " " + args : "")}{init})";
                }
                case ArrayCreationSyntax array:
                {
                    var elem = array.ElementType != null ? Print(array.ElementType) : "var";
                    var length = array.Length != null ? $"[{Print(array.Length)}]" : "[]";
                    var init = array.Initializer != null
                        ? " {" + string.Join(" ", array.Initializer.Select(Print)) + "}"
                        : "";
                    return $"(newarr {elem}{length}{init})";
                }
                case InitializerSyntax initializer:
                {
                    var entries = string.Join(" ", initializer.Entries.Select(e =>
                        e.MemberName != null ? $"({e.MemberName} = {Print(e.Value)})" : Print(e.Value)));
                    return $"({(initializer.Kind == InitializerSyntax.InitializerKind.Object ? "objinit" : "colinit")} {entries})";
                }

                // statements
                case UsingDirectiveSyntax usingDirective:
                    return $"(using {usingDirective.Namespace})";
                case VariableDeclarationSyntax declaration:
                {
                    var type = declaration.Type != null ? Print(declaration.Type) : "var";
                    return declaration.Initializer != null
                        ? $"(decl {type} {declaration.Name} {Print(declaration.Initializer)})"
                        : $"(decl {type} {declaration.Name})";
                }
                case ExpressionStatementSyntax statement:
                    return Print(statement.Expression);
                case BlockSyntax block:
                    return $"(block {string.Join(" ", block.Statements.Select(Print))})";
                case IfSyntax ifSyntax:
                    return ifSyntax.Else != null
                        ? $"(if {Print(ifSyntax.Condition)} {Print(ifSyntax.Then)} {Print(ifSyntax.Else)})"
                        : $"(if {Print(ifSyntax.Condition)} {Print(ifSyntax.Then)})";
                case WhileSyntax whileSyntax:
                    return $"(while {Print(whileSyntax.Condition)} {Print(whileSyntax.Body)})";
                case ForSyntax forSyntax:
                {
                    var init = forSyntax.Initializer != null ? Print(forSyntax.Initializer) : "()";
                    var cond = forSyntax.Condition != null ? Print(forSyntax.Condition) : "()";
                    var incr = string.Join(" ", forSyntax.Incrementors.Select(Print));
                    return $"(for {init} {cond} ({incr}) {Print(forSyntax.Body)})";
                }
                case ForEachSyntax forEach:
                    return $"(foreach {forEach.VariableName} {Print(forEach.Collection)} {Print(forEach.Body)})";
                case BreakSyntax _: return "(break)";
                case ContinueSyntax _: return "(continue)";

                // types
                case PredefinedTypeSyntax predefinedType:
                    return predefinedType.Type.Name;
                case NameTypeSyntax nameType:
                {
                    var name = nameType.DottedName;
                    return nameType.TypeArguments.Count > 0
                        ? $"{name}<{string.Join(",", nameType.TypeArguments.Select(Print))}>"
                        : name;
                }
                case ArrayTypeSyntax arrayType:
                    return $"{Print(arrayType.ElementType)}[{new string(',', arrayType.Rank - 1)}]";
                case NullableTypeSyntax nullableType:
                    return $"{Print(nullableType.ElementType)}?";

                default:
                    return $"<{node.GetType().Name}>";
            }
        }

        private static string UnaryOpText(UnaryOperator op) => op switch
        {
            UnaryOperator.Plus => "u+",
            UnaryOperator.Minus => "u-",
            UnaryOperator.LogicalNot => "!",
            UnaryOperator.BitwiseNot => "~",
            UnaryOperator.PreIncrement => "pre++",
            UnaryOperator.PreDecrement => "pre--",
            UnaryOperator.PostIncrement => "post++",
            UnaryOperator.PostDecrement => "post--",
            _ => op.ToString(),
        };

        private static string BinaryOpText(BinaryOperator op) => op switch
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

        private static string AssignOpText(AssignmentOperator op) => op switch
        {
            AssignmentOperator.Assign => "=",
            AssignmentOperator.Add => "+=",
            AssignmentOperator.Subtract => "-=",
            AssignmentOperator.Multiply => "*=",
            AssignmentOperator.Divide => "/=",
            AssignmentOperator.Modulo => "%=",
            AssignmentOperator.BitwiseAnd => "&=",
            AssignmentOperator.BitwiseOr => "|=",
            AssignmentOperator.BitwiseXor => "^=",
            AssignmentOperator.LeftShift => "<<=",
            AssignmentOperator.RightShift => ">>=",
            AssignmentOperator.Coalesce => "??=",
            _ => op.ToString(),
        };
    }
}
