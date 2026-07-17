namespace Ecs.Feval.Errors
{
    /// <summary>
    /// Stable diagnostic codes. FE01xx = lexical, FE02xx = syntactic,
    /// FE03xx = binding, FE04xx = runtime, FE05xx = pipeline/host.
    /// </summary>
    public static class ErrorCodes
    {
        // Lexical
        public const string IllegalCharacter = "FE0101";
        public const string UnterminatedString = "FE0102";
        public const string UnterminatedChar = "FE0103";
        public const string InvalidNumericLiteral = "FE0104";
        public const string UnterminatedInterpolation = "FE0105";
        public const string InvalidEscapeSequence = "FE0106";

        // Syntactic
        public const string UnexpectedToken = "FE0201";
        public const string UnexpectedEndOfInput = "FE0202";
        public const string UnsupportedConstruct = "FE0203";
        public const string InvalidAssignmentTarget = "FE0204";
        public const string ExpectedTypeName = "FE0205";
        public const string TrailingTokens = "FE0206";

        // Binding
        public const string UnknownIdentifier = "FE0301";
        public const string UnknownType = "FE0302";
        public const string AmbiguousType = "FE0303";
        public const string MemberNotFound = "FE0304";
        public const string NoOverloadMatches = "FE0305";
        public const string AmbiguousOverload = "FE0306";
        public const string MethodUsedAsValue = "FE0307";
        public const string OperatorNotDefined = "FE0308";
        public const string NoConversion = "FE0309";
        public const string ReadOnlyTarget = "FE0310";
        public const string GenericInferenceFailed = "FE0311";

        // Runtime
        public const string EvaluationFailed = "FE0401";
        public const string NullReference = "FE0402";
        public const string InvalidCast = "FE0403";
        public const string IterationLimitExceeded = "FE0404";
        public const string EvaluationTimeout = "FE0405";
        public const string AotInstantiationMissing = "FE0406";
        public const string MemberPossiblyStripped = "FE0407";

        // Pipeline / host
        public const string InternalError = "FE0501";
    }
}
