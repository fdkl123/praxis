using System;
using Ecs.Feval.Formatting;
using Ecs.Feval.Reflection;

namespace Ecs.Feval.Contexts
{
    /// <summary>
    /// Host-level services: the reflection provider chain, the formatter chain, and
    /// (later) the command registry. One per host; shared by all sessions.
    /// </summary>
    public sealed class RuntimeContext
    {
        public IReflectionProvider ReflectionProvider { get; private set; }
        public FormatterChain Formatters { get; } = new FormatterChain();

        public RuntimeContext(IReflectionProvider reflectionProvider = null)
        {
            ReflectionProvider = reflectionProvider ?? new ClrReflectionProvider();
        }

        /// <summary>Prepends a provider (e.g. a HybridCLR resolver) ahead of the current chain.</summary>
        public void PushReflectionProvider(IReflectionProvider provider)
        {
            if (provider == null) throw new ArgumentNullException(nameof(provider));
            ReflectionProvider = new CompositeReflectionProvider(provider, ReflectionProvider);
        }

        /// <summary>Compatibility shim for the old RegisterDumper API.</summary>
        public void RegisterDumper(Func<object, string> dumper) =>
            Formatters.Register(new DelegateFormatter(dumper));
    }
}
