using System;
using System.Collections.Generic;
using Ecs.Feval.Text;

namespace Ecs.Feval.Errors
{
    /// <summary>Base class for all Feval2 errors. Always carries a positioned diagnostic.</summary>
    public abstract class FevalException : Exception
    {
        public Diagnostic Diagnostic { get; }
        public string Code => Diagnostic.Code;
        public TextSpan Span => Diagnostic.Span;

        protected FevalException(Diagnostic diagnostic, Exception innerException = null)
            : base(diagnostic.Message, innerException)
        {
            Diagnostic = diagnostic;
        }

        public string Render(SourceText source) => Diagnostic.Render(source);
    }

    /// <summary>Lexical or syntactic error.</summary>
    public sealed class FevalParseException : FevalException
    {
        public FevalParseException(string code, string message, TextSpan span)
            : base(new Diagnostic(code, message, span))
        {
        }
    }

    /// <summary>Name/member/overload resolution error, optionally listing candidates.</summary>
    public sealed class FevalBindException : FevalException
    {
        /// <summary>Candidate signatures for overload/member errors; may be empty.</summary>
        public IReadOnlyList<string> Candidates { get; }

        public FevalBindException(string code, string message, TextSpan span,
            IReadOnlyList<string> candidates = null)
            : base(new Diagnostic(code, message, span))
        {
            Candidates = candidates ?? Array.Empty<string>();
        }
    }

    /// <summary>Error thrown while executing bound code (wraps target invocation errors).</summary>
    public sealed class FevalRuntimeException : FevalException
    {
        public FevalRuntimeException(string code, string message, TextSpan span,
            Exception innerException = null)
            : base(new Diagnostic(code, message, span), innerException)
        {
        }
    }
}
