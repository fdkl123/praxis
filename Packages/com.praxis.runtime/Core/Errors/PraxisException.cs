using System;
using System.Collections.Generic;
using Praxis.Text;

namespace Praxis.Errors
{
    /// <summary>Base class for all Praxis2 errors. Always carries a positioned diagnostic.</summary>
    public abstract class PraxisException : Exception
    {
        public Diagnostic Diagnostic { get; }
        public string Code => Diagnostic.Code;
        public TextSpan Span => Diagnostic.Span;

        protected PraxisException(Diagnostic diagnostic, Exception innerException = null)
            : base(diagnostic.Message, innerException)
        {
            Diagnostic = diagnostic;
        }

        public string Render(SourceText source) => Diagnostic.Render(source);
    }

    /// <summary>Lexical or syntactic error.</summary>
    public sealed class PraxisParseException : PraxisException
    {
        public PraxisParseException(string code, string message, TextSpan span)
            : base(new Diagnostic(code, message, span))
        {
        }
    }

    /// <summary>Name/member/overload resolution error, optionally listing candidates.</summary>
    public sealed class PraxisBindException : PraxisException
    {
        /// <summary>Candidate signatures for overload/member errors; may be empty.</summary>
        public IReadOnlyList<string> Candidates { get; }

        public PraxisBindException(string code, string message, TextSpan span,
            IReadOnlyList<string> candidates = null)
            : base(new Diagnostic(code, message, span))
        {
            Candidates = candidates ?? Array.Empty<string>();
        }
    }

    /// <summary>Error thrown while executing bound code (wraps target invocation errors).</summary>
    public sealed class PraxisRuntimeException : PraxisException
    {
        public PraxisRuntimeException(string code, string message, TextSpan span,
            Exception innerException = null)
            : base(new Diagnostic(code, message, span), innerException)
        {
        }
    }
}
