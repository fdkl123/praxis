using System;
using System.Collections.Generic;
using System.Reflection;
using Ecs.Feval.Reflection;

namespace Ecs.Feval.Contexts
{
    /// <summary>
    /// Process-level type universe: referenced assemblies plus a lazily built registry of
    /// simple-name → types and the namespace set. Carries a <see cref="Version"/> that is
    /// bumped whenever the universe changes (assembly load, HybridCLR hot-update, domain
    /// events) so downstream caches (bind cache, extension methods) can invalidate
    /// incrementally.
    /// </summary>
    public sealed class TypeContext
    {
        private readonly object _gate = new object();
        private readonly List<Assembly> _assemblies = new List<Assembly>();
        private readonly HashSet<Assembly> _assemblySet = new HashSet<Assembly>();
        private readonly HashSet<Assembly> _indexed = new HashSet<Assembly>();
        private readonly Dictionary<string, List<Type>> _typesBySimpleName =
            new Dictionary<string, List<Type>>(StringComparer.Ordinal);
        private readonly Dictionary<string, Type> _typesByFullName =
            new Dictionary<string, Type>(StringComparer.Ordinal);
        private readonly HashSet<string> _namespaces = new HashSet<string>(StringComparer.Ordinal);
        private bool _registryBuilt;

        public IReflectionProvider Provider { get; }

        /// <summary>Bumped on every universe change; cache keys must include it.</summary>
        public int Version { get; private set; } = 1;

        private Binding.ExtensionMethodCache _extensions;
        /// <summary>Shared extension-method index (self-invalidates on Version changes).</summary>
        public Binding.ExtensionMethodCache Extensions =>
            _extensions ?? (_extensions = new Binding.ExtensionMethodCache(this));

        public TypeContext(IReflectionProvider provider, IEnumerable<Assembly> assemblies = null)
        {
            Provider = provider ?? new ClrReflectionProvider();
            foreach (var assembly in assemblies ?? Provider.GetAssemblies())
                AddAssemblyCore(assembly);
        }

        public IReadOnlyList<Assembly> Assemblies
        {
            get { lock (_gate) return _assemblies.ToArray(); }
        }

        /// <summary>Registers a newly loaded assembly (AppDomain.AssemblyLoad / HybridCLR).</summary>
        public void AddAssembly(Assembly assembly)
        {
            lock (_gate)
            {
                if (!AddAssemblyCore(assembly))
                    return;
                Version++;
                // incremental: index just the new assembly if the registry already exists
                if (_registryBuilt)
                    IndexAssembly(assembly);
                (Provider as ClrReflectionProvider)?.InvalidateCaches();
            }
        }

        private bool AddAssemblyCore(Assembly assembly)
        {
            if (assembly == null || _assemblySet.Contains(assembly))
                return false;
            _assemblySet.Add(assembly);
            _assemblies.Add(assembly);
            return true;
        }

        private void EnsureRegistry()
        {
            lock (_gate)
            {
                if (_registryBuilt) return;
                // index-based: GetTypes() can trigger AssemblyLoad → reentrant AddAssembly
                // (Monitor is reentrant), which appends to _assemblies mid-iteration
                for (var i = 0; i < _assemblies.Count; i++)
                    IndexAssembly(_assemblies[i]);
                _registryBuilt = true;
            }
        }

        private void IndexAssembly(Assembly assembly)
        {
            if (!_indexed.Add(assembly))
                return;
            foreach (var type in Provider.GetTypes(assembly))
            {
                if (type.IsNested || !type.IsVisibleToScripts())
                    continue;

                var simpleName = StripArity(type.Name);
                if (!_typesBySimpleName.TryGetValue(simpleName, out var list))
                    _typesBySimpleName[simpleName] = list = new List<Type>(1);
                list.Add(type);

                if (type.FullName != null)
                    _typesByFullName[StripArity(type.FullName)] = type;

                var ns = type.Namespace;
                while (!string.IsNullOrEmpty(ns) && _namespaces.Add(ns))
                {
                    var lastDot = ns.LastIndexOf('.');
                    if (lastDot < 0) break;
                    ns = ns.Substring(0, lastDot);
                }
            }
        }

        private static string StripArity(string name)
        {
            var tick = name.IndexOf('`');
            return tick < 0 ? name : name.Substring(0, tick);
        }

        /// <summary>All visible types with the given simple (arity-stripped) name.</summary>
        public IReadOnlyList<Type> LookupSimpleName(string name)
        {
            EnsureRegistry();
            lock (_gate)
            {
                return _typesBySimpleName.TryGetValue(name, out var list)
                    ? list.ToArray()
                    : (IReadOnlyList<Type>)Array.Empty<Type>();
            }
        }

        /// <summary>Type by arity-stripped full name (namespace-qualified), or null.</summary>
        public Type LookupFullName(string fullName)
        {
            EnsureRegistry();
            lock (_gate)
            {
                return _typesByFullName.TryGetValue(fullName, out var type) ? type : null;
            }
        }

        /// <summary>
        /// Generic type by full name and arity, e.g. ("System.Collections.Generic.List", 1).
        /// </summary>
        public Type LookupGeneric(string fullName, int arity)
        {
            EnsureRegistry();
            lock (_gate)
            {
                // exact CLR name with backtick first
                foreach (var assembly in _assemblies)
                {
                    var type = Provider.GetType(assembly, $"{fullName}`{arity}");
                    if (type != null) return type;
                }
                return null;
            }
        }

        public bool IsNamespace(string name)
        {
            EnsureRegistry();
            lock (_gate) return _namespaces.Contains(name);
        }
    }

    internal static class TypeContextExtensions
    {
        /// <summary>Public types plus non-public ones are all reachable — a debug tool wants everything.</summary>
        public static bool IsVisibleToScripts(this Type type) => !type.IsSpecialName;
    }
}
