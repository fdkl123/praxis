using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Ecs.Feval.Contexts;

namespace Ecs.Feval.Binding
{
    /// <summary>
    /// Name-indexed extension method lookup (the LINQ enabler). Built lazily on first use
    /// from all static classes with [Extension] methods, rebuilt when TypeContext.Version
    /// changes (assembly load / HybridCLR hot update). Only namespaces visible via the
    /// session usings participate, matching C# lookup rules.
    /// </summary>
    public sealed class ExtensionMethodCache
    {
        private readonly TypeContext _types;
        private readonly object _gate = new object();
        private Dictionary<string, List<MethodInfo>> _byName;
        private int _builtVersion = -1;

        public ExtensionMethodCache(TypeContext types)
        {
            _types = types;
        }

        /// <summary>
        /// Candidates named <paramref name="name"/> whose declaring namespace is imported
        /// and whose `this` parameter can plausibly accept the receiver type.
        /// </summary>
        public List<MethodInfo> Lookup(string name, Type receiverType, ImportScope imports)
        {
            EnsureBuilt();

            List<MethodInfo> candidates;
            lock (_gate)
            {
                if (!_byName.TryGetValue(name, out candidates))
                    return new List<MethodInfo>();
            }

            var result = new List<MethodInfo>();
            foreach (var method in candidates)
            {
                var ns = method.DeclaringType?.Namespace;
                if (ns != null && !imports.Usings.Contains(ns))
                    continue;
                if (ReceiverMayMatch(method.GetParameters()[0].ParameterType, receiverType))
                    result.Add(method);
            }
            return result;
        }

        private static bool ReceiverMayMatch(Type thisParameter, Type receiver)
        {
            if (thisParameter.IsAssignableFrom(receiver))
                return true;
            if (thisParameter.ContainsGenericParameters)
                return true; // let generic inference decide
            return false;
        }

        private void EnsureBuilt()
        {
            lock (_gate)
            {
                if (_byName != null && _builtVersion == _types.Version)
                    return;

                var index = new Dictionary<string, List<MethodInfo>>(StringComparer.Ordinal);
                foreach (var assembly in _types.Assemblies)
                {
                    // cheap pre-filter: assemblies without ExtensionAttribute usage have no extensions
                    if (!HasExtensions(assembly))
                        continue;

                    foreach (var type in _types.Provider.GetTypes(assembly))
                    {
                        if (!type.IsSealed || !type.IsAbstract || type.IsNested) // static class = sealed+abstract
                            continue;
                        if (!type.IsDefined(typeof(ExtensionAttribute), false))
                            continue;

                        foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Static))
                        {
                            if (!method.IsDefined(typeof(ExtensionAttribute), false))
                                continue;
                            if (method.GetParameters().Length == 0)
                                continue;
                            if (!index.TryGetValue(method.Name, out var list))
                                index[method.Name] = list = new List<MethodInfo>();
                            list.Add(method);
                        }
                    }
                }

                _byName = index;
                _builtVersion = _types.Version;
            }
        }

        private static bool HasExtensions(Assembly assembly)
        {
            try
            {
                return assembly.IsDefined(typeof(ExtensionAttribute), false);
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
