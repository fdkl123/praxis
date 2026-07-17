using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Ecs.Feval.Errors;
using Ecs.Feval.Text;

namespace Ecs.Feval.Syntax
{
    /// <summary>
    /// Hand-written single-pass scanner. Produces the complete token stream up front.
    /// '>>' and '>>=' are NOT produced here; the parser merges adjacent '>' tokens so
    /// nested generic type arguments (List&lt;List&lt;int&gt;&gt;) lex cleanly.
    /// </summary>
    public sealed class Lexer
    {
        private static readonly Dictionary<string, TokenKind> s_keywords = new Dictionary<string, TokenKind>
        {
            ["true"] = TokenKind.TrueKeyword,
            ["false"] = TokenKind.FalseKeyword,
            ["null"] = TokenKind.NullKeyword,
            ["var"] = TokenKind.VarKeyword,
            ["using"] = TokenKind.UsingKeyword,
            ["new"] = TokenKind.NewKeyword,
            ["typeof"] = TokenKind.TypeOfKeyword,
            ["nameof"] = TokenKind.NameOfKeyword,
            ["default"] = TokenKind.DefaultKeyword,
            ["is"] = TokenKind.IsKeyword,
            ["as"] = TokenKind.AsKeyword,
            ["in"] = TokenKind.InKeyword,
            ["out"] = TokenKind.OutKeyword,
            ["if"] = TokenKind.IfKeyword,
            ["else"] = TokenKind.ElseKeyword,
            ["for"] = TokenKind.ForKeyword,
            ["foreach"] = TokenKind.ForEachKeyword,
            ["while"] = TokenKind.WhileKeyword,
            ["break"] = TokenKind.BreakKeyword,
            ["continue"] = TokenKind.ContinueKeyword,
        };

        private static readonly Dictionary<string, Type> s_predefinedTypes = new Dictionary<string, Type>
        {
            ["bool"] = typeof(bool),
            ["byte"] = typeof(byte),
            ["sbyte"] = typeof(sbyte),
            ["char"] = typeof(char),
            ["short"] = typeof(short),
            ["ushort"] = typeof(ushort),
            ["int"] = typeof(int),
            ["uint"] = typeof(uint),
            ["long"] = typeof(long),
            ["ulong"] = typeof(ulong),
            ["float"] = typeof(float),
            ["double"] = typeof(double),
            ["decimal"] = typeof(decimal),
            ["string"] = typeof(string),
            ["object"] = typeof(object),
            ["void"] = typeof(void),
        };

        /// <summary>Constructs we deliberately don't support get targeted error messages at parse time.</summary>
        private static readonly HashSet<string> s_reserved = new HashSet<string>
        {
            "abstract", "async", "await", "base", "case", "catch", "checked", "class", "const",
            "delegate", "do", "enum", "event", "explicit", "extern", "finally", "fixed", "goto",
            "implicit", "interface", "internal", "lock", "namespace", "operator", "override",
            "params", "private", "protected", "public", "readonly", "ref", "return", "sealed",
            "sizeof", "stackalloc", "static", "struct", "switch", "this", "throw", "try",
            "unchecked", "unsafe", "virtual", "volatile", "yield",
        };

        private readonly SourceText _source;
        private readonly string _text;
        private int _position;

        public Lexer(SourceText source)
        {
            _source = source;
            _text = source.Text;
        }

        public static List<Token> Tokenize(SourceText source)
        {
            var lexer = new Lexer(source);
            var tokens = new List<Token>();
            Token token;
            do
            {
                token = lexer.Next();
                tokens.Add(token);
            } while (token.Kind != TokenKind.EndOfFile);
            return tokens;
        }

        private char Current => _position < _text.Length ? _text[_position] : '\0';
        private char Peek(int offset = 1) => _position + offset < _text.Length ? _text[_position + offset] : '\0';

        public Token Next()
        {
            SkipTrivia();

            var start = _position;
            if (_position >= _text.Length)
                return MakeToken(TokenKind.EndOfFile, start);

            var c = Current;

            if (char.IsDigit(c) || (c == '.' && char.IsDigit(Peek())))
                return LexNumber();

            if (c == '"')
                return LexString(start, verbatim: false, interpolated: false);
            if (c == '\'')
                return LexChar();
            if (c == '@' && Peek() == '"')
            {
                _position++;
                return LexString(start, verbatim: true, interpolated: false);
            }
            if (c == '$' && Peek() == '"')
            {
                _position++;
                return LexString(start, verbatim: false, interpolated: true);
            }
            if ((c == '$' && Peek() == '@' && Peek(2) == '"') || (c == '@' && Peek() == '$' && Peek(2) == '"'))
            {
                _position += 2;
                return LexString(start, verbatim: true, interpolated: true);
            }
            if (c == '@' && IsIdentifierStart(Peek()))
            {
                _position++;
                return LexIdentifier(start, verbatimIdentifier: true);
            }

            if (IsIdentifierStart(c))
                return LexIdentifier(start, verbatimIdentifier: false);

            return LexOperator();
        }

        private static bool IsIdentifierStart(char c) => char.IsLetter(c) || c == '_';
        private static bool IsIdentifierPart(char c) => char.IsLetterOrDigit(c) || c == '_';

        private void SkipTrivia()
        {
            while (_position < _text.Length)
            {
                var c = Current;
                if (char.IsWhiteSpace(c))
                {
                    _position++;
                }
                else if (c == '#' || (c == '/' && Peek() == '/'))
                {
                    while (_position < _text.Length && Current != '\n')
                        _position++;
                }
                else if (c == '/' && Peek() == '*')
                {
                    var commentStart = _position;
                    _position += 2;
                    while (_position < _text.Length && !(Current == '*' && Peek() == '/'))
                        _position++;
                    if (_position >= _text.Length)
                        throw Error(ErrorCodes.UnexpectedEndOfInput, "unterminated block comment",
                            TextSpan.FromBounds(commentStart, _text.Length));
                    _position += 2;
                }
                else
                {
                    break;
                }
            }
        }

        private Token MakeToken(TokenKind kind, int start, object value = null)
        {
            var span = TextSpan.FromBounds(start, _position);
            return new Token(kind, span, _source.Substring(span), value);
        }

        private FevalParseException Error(string code, string message, TextSpan span) =>
            new FevalParseException(code, message, span);

        // ---------------------------------------------------------------- identifiers

        private Token LexIdentifier(int start, bool verbatimIdentifier)
        {
            var nameStart = _position;
            while (IsIdentifierPart(Current))
                _position++;
            var name = _text.Substring(nameStart, _position - nameStart);

            if (!verbatimIdentifier)
            {
                if (s_keywords.TryGetValue(name, out var kind))
                    return MakeToken(kind, start);
                if (s_predefinedTypes.TryGetValue(name, out var type))
                    return MakeToken(TokenKind.PredefinedType, start, type);
                if (s_reserved.Contains(name))
                    return MakeToken(TokenKind.ReservedKeyword, start, name);
            }
            return MakeToken(TokenKind.Identifier, start, name);
        }

        // ---------------------------------------------------------------- numbers

        private Token LexNumber()
        {
            var start = _position;

            if (Current == '0' && (Peek() == 'x' || Peek() == 'X'))
                return LexIntegerWithRadix(start, 16);
            if (Current == '0' && (Peek() == 'b' || Peek() == 'B'))
                return LexIntegerWithRadix(start, 2);

            var sb = new StringBuilder();
            var isReal = false;

            void ConsumeDigits()
            {
                while (char.IsDigit(Current) || Current == '_')
                {
                    if (Current != '_') sb.Append(Current);
                    _position++;
                }
            }

            ConsumeDigits();

            if (Current == '.' && char.IsDigit(Peek()))
            {
                isReal = true;
                sb.Append('.');
                _position++;
                ConsumeDigits();
            }

            if (Current == 'e' || Current == 'E')
            {
                var next = Peek();
                var afterSign = (next == '+' || next == '-') ? Peek(2) : next;
                if (char.IsDigit(afterSign))
                {
                    isReal = true;
                    sb.Append(Current);
                    _position++;
                    if (Current == '+' || Current == '-')
                    {
                        sb.Append(Current);
                        _position++;
                    }
                    ConsumeDigits();
                }
            }

            var digits = sb.ToString();

            // Real suffixes
            if (Current == 'f' || Current == 'F')
            {
                _position++;
                if (!float.TryParse(digits, NumberStyles.Float, CultureInfo.InvariantCulture, out var f))
                    throw InvalidNumber(start);
                return MakeToken(TokenKind.NumberLiteral, start, f);
            }
            if (Current == 'd' || Current == 'D')
            {
                _position++;
                if (!double.TryParse(digits, NumberStyles.Float, CultureInfo.InvariantCulture, out var d))
                    throw InvalidNumber(start);
                return MakeToken(TokenKind.NumberLiteral, start, d);
            }
            if (Current == 'm' || Current == 'M')
            {
                _position++;
                if (!decimal.TryParse(digits, NumberStyles.Float, CultureInfo.InvariantCulture, out var m))
                    throw InvalidNumber(start);
                return MakeToken(TokenKind.NumberLiteral, start, m);
            }

            if (isReal)
            {
                if (!double.TryParse(digits, NumberStyles.Float, CultureInfo.InvariantCulture, out var d))
                    throw InvalidNumber(start);
                return MakeToken(TokenKind.NumberLiteral, start, d);
            }

            return MakeToken(TokenKind.NumberLiteral, start, FinishInteger(start, digits, 10));
        }

        private Token LexIntegerWithRadix(int start, int radix)
        {
            _position += 2; // 0x / 0b
            var sb = new StringBuilder();
            bool IsRadixDigit(char c) => radix == 16 ? Uri.IsHexDigit(c) : c == '0' || c == '1';
            while (IsRadixDigit(Current) || Current == '_')
            {
                if (Current != '_') sb.Append(Current);
                _position++;
            }
            if (sb.Length == 0)
                throw InvalidNumber(start);
            return MakeToken(TokenKind.NumberLiteral, start, FinishInteger(start, sb.ToString(), radix));
        }

        /// <summary>Applies U/L suffixes and C# unsuffixed-literal typing rules.</summary>
        private object FinishInteger(int start, string digits, int radix)
        {
            var unsigned = false;
            var wide = false;
            for (var i = 0; i < 2; i++)
            {
                if (Current == 'u' || Current == 'U') { unsigned = true; _position++; }
                else if (Current == 'l' || Current == 'L') { wide = true; _position++; }
            }

            ulong raw;
            try
            {
                raw = radix == 10 ? ulong.Parse(digits, CultureInfo.InvariantCulture) : Convert.ToUInt64(digits, radix);
            }
            catch (Exception)
            {
                throw InvalidNumber(start);
            }

            if (unsigned && wide) return raw;
            if (unsigned) return raw <= uint.MaxValue ? (object)(uint)raw : raw;
            if (wide)
            {
                if (raw <= long.MaxValue) return (long)raw;
                return raw; // 0xFFFFFFFFFFFFFFFFL etc.
            }
            if (raw <= int.MaxValue) return (int)raw;
            if (raw <= uint.MaxValue) return (uint)raw;
            if (raw <= long.MaxValue) return (long)raw;
            return raw;
        }

        private FevalParseException InvalidNumber(int start) =>
            Error(ErrorCodes.InvalidNumericLiteral, "invalid numeric literal", TextSpan.FromBounds(start, _position));

        // ---------------------------------------------------------------- char

        private Token LexChar()
        {
            var start = _position;
            _position++; // opening quote
            if (Current == '\0' || Current == '\n')
                throw Error(ErrorCodes.UnterminatedChar, "unterminated character literal", TextSpan.FromBounds(start, _position));

            char value;
            if (Current == '\\')
                value = LexEscapeSequence();
            else if (Current == '\'')
                throw Error(ErrorCodes.UnterminatedChar, "empty character literal", TextSpan.FromBounds(start, _position + 1));
            else
            {
                value = Current;
                _position++;
            }

            if (Current != '\'')
                throw Error(ErrorCodes.UnterminatedChar, "unterminated character literal", TextSpan.FromBounds(start, _position));
            _position++;
            return MakeToken(TokenKind.CharLiteral, start, value);
        }

        private char LexEscapeSequence()
        {
            var escapeStart = _position;
            _position++; // backslash
            var c = Current;
            _position++;
            switch (c)
            {
                case '\'': return '\'';
                case '"': return '"';
                case '\\': return '\\';
                case '0': return '\0';
                case 'a': return '\a';
                case 'b': return '\b';
                case 'f': return '\f';
                case 'n': return '\n';
                case 'r': return '\r';
                case 't': return '\t';
                case 'v': return '\v';
                case 'u': return LexUnicodeEscape(escapeStart, 4, exact: true);
                case 'U':
                {
                    var value = LexUnicodeEscape(escapeStart, 8, exact: true);
                    return value;
                }
                case 'x': return LexUnicodeEscape(escapeStart, 4, exact: false);
                default:
                    throw Error(ErrorCodes.InvalidEscapeSequence, $"invalid escape sequence '\\{c}'",
                        TextSpan.FromBounds(escapeStart, _position));
            }
        }

        private char LexUnicodeEscape(int escapeStart, int maxDigits, bool exact)
        {
            var value = 0;
            var count = 0;
            while (count < maxDigits && Uri.IsHexDigit(Current))
            {
                value = value * 16 + Convert.ToInt32(Current.ToString(), 16);
                _position++;
                count++;
            }
            if (count == 0 || (exact && count != maxDigits))
                throw Error(ErrorCodes.InvalidEscapeSequence, "invalid unicode escape sequence",
                    TextSpan.FromBounds(escapeStart, _position));
            if (value > char.MaxValue)
                throw Error(ErrorCodes.InvalidEscapeSequence, "unicode escape out of range for char",
                    TextSpan.FromBounds(escapeStart, _position));
            return (char)value;
        }

        // ---------------------------------------------------------------- strings

        private Token LexString(int start, bool verbatim, bool interpolated)
        {
            _position++; // opening quote

            if (!interpolated)
            {
                var value = LexStringBody(start, verbatim, stopAtInterpolation: false, out _);
                return MakeToken(TokenKind.StringLiteral, start, value);
            }

            var data = new InterpolatedStringData();
            while (true)
            {
                var textPart = LexStringBody(start, verbatim, stopAtInterpolation: true, out var hitInterpolation);
                if (textPart.Length > 0)
                    data.Parts.Add(new InterpolatedStringData.Part { Text = textPart });
                if (!hitInterpolation)
                    break;
                data.Parts.Add(LexInterpolation(start, verbatim));
            }
            return MakeToken(TokenKind.InterpolatedString, start, data);
        }

        /// <summary>
        /// Consumes string content until the closing quote (consumed) or, when
        /// <paramref name="stopAtInterpolation"/>, a '{' that opens an interpolation (consumed).
        /// </summary>
        private string LexStringBody(int start, bool verbatim, bool stopAtInterpolation, out bool hitInterpolation)
        {
            var sb = new StringBuilder();
            hitInterpolation = false;
            while (true)
            {
                var c = Current;
                if (c == '\0' || (!verbatim && (c == '\n' || c == '\r')))
                    throw Error(ErrorCodes.UnterminatedString, "unterminated string literal",
                        TextSpan.FromBounds(start, _position));

                if (c == '"')
                {
                    if (verbatim && Peek() == '"')
                    {
                        sb.Append('"');
                        _position += 2;
                        continue;
                    }
                    _position++;
                    return sb.ToString();
                }

                if (!verbatim && c == '\\')
                {
                    sb.Append(LexEscapeSequence());
                    continue;
                }

                if (stopAtInterpolation && c == '{')
                {
                    if (Peek() == '{')
                    {
                        sb.Append('{');
                        _position += 2;
                        continue;
                    }
                    _position++;
                    hitInterpolation = true;
                    return sb.ToString();
                }

                if (stopAtInterpolation && c == '}')
                {
                    if (Peek() == '}')
                    {
                        sb.Append('}');
                        _position += 2;
                        continue;
                    }
                    throw Error(ErrorCodes.UnterminatedInterpolation, "unexpected '}' in interpolated string (use '}}' for a literal brace)",
                        TextSpan.FromBounds(_position, _position + 1));
                }

                sb.Append(c);
                _position++;
            }
        }

        /// <summary>
        /// Consumes an interpolation body after its opening '{': expression [, alignment] [:format] '}'.
        /// The ':' and ',' rules follow C#: only at top nesting level (outside (), [], {}, strings).
        /// </summary>
        private InterpolatedStringData.Part LexInterpolation(int start, bool verbatim)
        {
            var part = new InterpolatedStringData.Part();
            var exprStart = _position;
            var depth = 0;
            var exprEnd = -1;
            var alignmentStart = -1;
            var alignmentEnd = -1;

            while (true)
            {
                var c = Current;
                if (c == '\0')
                    throw Error(ErrorCodes.UnterminatedInterpolation, "unterminated interpolation",
                        TextSpan.FromBounds(start, _position));

                if (c == '"' || c == '\'')
                {
                    SkipNestedString(c);
                    continue;
                }
                if (c == '(' || c == '[' || c == '{') { depth++; _position++; continue; }
                if (c == ')' || c == ']') { depth--; _position++; continue; }
                if (c == '}')
                {
                    if (depth == 0)
                    {
                        CloseSegment();
                        _position++;
                        break;
                    }
                    depth--;
                    _position++;
                    continue;
                }
                if (depth == 0 && c == ',' && alignmentStart < 0 && exprEnd < 0)
                {
                    exprEnd = _position;
                    _position++;
                    alignmentStart = _position;
                    continue;
                }
                if (depth == 0 && c == ':')
                {
                    CloseSegment();
                    _position++;
                    var formatStart = _position;
                    while (Current != '}' && Current != '\0')
                        _position++;
                    if (Current == '\0')
                        throw Error(ErrorCodes.UnterminatedInterpolation, "unterminated interpolation format",
                            TextSpan.FromBounds(start, _position));
                    part.Format = _text.Substring(formatStart, _position - formatStart);
                    _position++; // '}'
                    break;
                }
                _position++;
            }

            part.ExpressionSpan = TextSpan.FromBounds(exprStart, exprEnd);
            if (alignmentStart >= 0)
            {
                part.HasAlignment = true;
                part.AlignmentSpan = TextSpan.FromBounds(alignmentStart, alignmentEnd);
            }
            return part;

            // Every loop exit path runs CloseSegment (or the ',' branch), so exprEnd
            // is always assigned before the spans are built.
            void CloseSegment()
            {
                if (alignmentStart >= 0)
                    alignmentEnd = _position;
                else if (exprEnd < 0)
                    exprEnd = _position;
            }
        }

        /// <summary>Skips a nested string/char literal while scanning interpolation content.</summary>
        private void SkipNestedString(char quote)
        {
            _position++;
            while (Current != '\0')
            {
                if (Current == '\\' && Peek() != '\0')
                {
                    _position += 2;
                    continue;
                }
                if (Current == quote)
                {
                    _position++;
                    return;
                }
                if (Current == '\n' && quote == '\'')
                    break;
                _position++;
            }
            throw Error(ErrorCodes.UnterminatedString, "unterminated nested literal in interpolation",
                TextSpan.FromBounds(_position, _position + 1));
        }

        // ---------------------------------------------------------------- operators

        private Token LexOperator()
        {
            var start = _position;
            var c = Current;
            var next = Peek();
            var third = Peek(2);

            TokenKind kind;
            var length = 1;

            switch (c)
            {
                case '(': kind = TokenKind.OpenParen; break;
                case ')': kind = TokenKind.CloseParen; break;
                case '[': kind = TokenKind.OpenBracket; break;
                case ']': kind = TokenKind.CloseBracket; break;
                case '{': kind = TokenKind.OpenBrace; break;
                case '}': kind = TokenKind.CloseBrace; break;
                case ',': kind = TokenKind.Comma; break;
                case ';': kind = TokenKind.Semicolon; break;
                case ':': kind = TokenKind.Colon; break;
                case '`': kind = TokenKind.Backquote; break;
                case '~': kind = TokenKind.Tilde; break;
                case '.':
                    kind = TokenKind.Dot;
                    break;
                case '?':
                    if (next == '?' && third == '=') { kind = TokenKind.QuestionQuestionEquals; length = 3; }
                    else if (next == '?') { kind = TokenKind.QuestionQuestion; length = 2; }
                    else if (next == '.') { kind = TokenKind.QuestionDot; length = 2; }
                    else kind = TokenKind.Question;
                    break;
                case '+':
                    if (next == '+') { kind = TokenKind.PlusPlus; length = 2; }
                    else if (next == '=') { kind = TokenKind.PlusEquals; length = 2; }
                    else kind = TokenKind.Plus;
                    break;
                case '-':
                    if (next == '-') { kind = TokenKind.MinusMinus; length = 2; }
                    else if (next == '=') { kind = TokenKind.MinusEquals; length = 2; }
                    else kind = TokenKind.Minus;
                    break;
                case '*':
                    if (next == '=') { kind = TokenKind.AsteriskEquals; length = 2; }
                    else kind = TokenKind.Asterisk;
                    break;
                case '/':
                    if (next == '=') { kind = TokenKind.SlashEquals; length = 2; }
                    else kind = TokenKind.Slash;
                    break;
                case '%':
                    if (next == '=') { kind = TokenKind.PercentEquals; length = 2; }
                    else kind = TokenKind.Percent;
                    break;
                case '!':
                    if (next == '=') { kind = TokenKind.BangEquals; length = 2; }
                    else kind = TokenKind.Bang;
                    break;
                case '=':
                    if (next == '=') { kind = TokenKind.EqualsEquals; length = 2; }
                    else if (next == '>') { kind = TokenKind.Arrow; length = 2; }
                    else kind = TokenKind.Equals;
                    break;
                case '&':
                    if (next == '&') { kind = TokenKind.AmpersandAmpersand; length = 2; }
                    else if (next == '=') { kind = TokenKind.AmpersandEquals; length = 2; }
                    else kind = TokenKind.Ampersand;
                    break;
                case '|':
                    if (next == '|') { kind = TokenKind.PipePipe; length = 2; }
                    else if (next == '=') { kind = TokenKind.PipeEquals; length = 2; }
                    else kind = TokenKind.Pipe;
                    break;
                case '^':
                    if (next == '=') { kind = TokenKind.CaretEquals; length = 2; }
                    else kind = TokenKind.Caret;
                    break;
                case '<':
                    if (next == '<' && third == '=') { kind = TokenKind.LessThanLessThanEquals; length = 3; }
                    else if (next == '<') { kind = TokenKind.LessThanLessThan; length = 2; }
                    else if (next == '=') { kind = TokenKind.LessThanEquals; length = 2; }
                    else kind = TokenKind.LessThan;
                    break;
                case '>':
                    // '>>' / '>>=' are merged by the parser; '>=' is safe to merge here.
                    if (next == '=') { kind = TokenKind.GreaterThanEquals; length = 2; }
                    else kind = TokenKind.GreaterThan;
                    break;
                default:
                    throw Error(ErrorCodes.IllegalCharacter, $"illegal character '{c}' (U+{(int)c:X4})",
                        new TextSpan(start, 1));
            }

            _position += length;
            return MakeToken(kind, start);
        }
    }
}
