namespace Ecs.Feval.Syntax
{
    public enum TokenKind
    {
        EndOfFile,
        Bad,

        // Literals
        NumberLiteral,      // value: int/uint/long/ulong/float/double/decimal
        StringLiteral,      // value: string
        CharLiteral,        // value: char
        InterpolatedString, // value: InterpolatedStringData
        TrueKeyword,
        FalseKeyword,
        NullKeyword,

        Identifier,

        // Declaration / statement keywords
        VarKeyword,
        UsingKeyword,
        NewKeyword,
        TypeOfKeyword,
        NameOfKeyword,
        DefaultKeyword,
        IsKeyword,
        AsKeyword,
        InKeyword,
        OutKeyword,
        IfKeyword,
        ElseKeyword,
        ForKeyword,
        ForEachKeyword,
        WhileKeyword,
        BreakKeyword,
        ContinueKeyword,

        // Predefined type keywords (value: the CLR type)
        PredefinedType,

        // Reserved-for-targeted-error keywords
        ReservedKeyword,    // value: keyword text (await, switch, class, ...)

        // Punctuation
        OpenParen,
        CloseParen,
        OpenBracket,
        CloseBracket,
        OpenBrace,
        CloseBrace,
        Comma,
        Dot,
        QuestionDot,        // ?.
        Semicolon,
        Colon,
        Question,
        QuestionQuestion,   // ??
        Backquote,          // ` (dump sugar)
        Arrow,              // =>

        // Operators
        Plus,
        Minus,
        Asterisk,
        Slash,
        Percent,
        PlusPlus,
        MinusMinus,
        Bang,
        Tilde,
        Ampersand,
        AmpersandAmpersand,
        Pipe,
        PipePipe,
        Caret,
        LessThan,
        LessThanEquals,
        LessThanLessThan,
        GreaterThan,        // '>>' is merged by the parser from adjacent '>' tokens
        GreaterThanEquals,
        EqualsEquals,
        BangEquals,

        // Assignment
        Equals,
        PlusEquals,
        MinusEquals,
        AsteriskEquals,
        SlashEquals,
        PercentEquals,
        AmpersandEquals,
        PipeEquals,
        CaretEquals,
        LessThanLessThanEquals,
        QuestionQuestionEquals,
        // '>>=' is merged by the parser
    }
}
