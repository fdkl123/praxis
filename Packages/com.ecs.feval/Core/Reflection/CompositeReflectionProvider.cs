using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Ecs.Feval.Reflection
{
    /// <summary>
    /// First-non-null chain of providers. Lets a host layer e.g.
    /// [HybridCLR interpreter assemblies] → [deobfuscation mapper] → [default CLR].
    /// </summary>
    public sealed class CompositeReflectionProvider : IReflectionProvider
    {
        private readonly IReflectionProvider[] _providers;

        public CompositeReflectionProvider(params IReflectionProvider[] providers)
        {
            if (providers == null || providers.Length == 0)
                throw new ArgumentException("at least one provider is required", nameof(providers));
            _providers = providers;
        }

        public IEnumerable<Assembly> GetAssemblies() =>
            _providers.SelectMany(p => p.GetAssemblies()).Distinct();

        public IEnumerable<Type> GetTypes(Assembly assembly) =>
            _providers.SelectMany(p => p.GetTypes(assembly)).Distinct();

        public Type GetType(Assembly assembly, string fullName)
        {
            foreach (var provider in _providers)
            {
                var type = provider.GetType(assembly, fullName);
                if (type != null) return type;
            }
            return null;
        }

        public FieldInfo GetField(Type type, string name, BindingFlags flags)
        {
            foreach (var provider in _providers)
            {
                var field = provider.GetField(type, name, flags);
                if (field != null) return field;
            }
            return null;
        }

        public PropertyInfo GetProperty(Type type, string name, BindingFlags flags)
        {
            foreach (var provider in _providers)
            {
                var property = provider.GetProperty(type, name, flags);
                if (property != null) return property;
            }
            return null;
        }

        public IEnumerable<MethodInfo> GetMethods(Type type, string name, BindingFlags flags)
        {
            foreach (var provider in _providers)
            {
                var methods = provider.GetMethods(type, name, flags);
                var any = false;
                foreach (var method in methods)
                {
                    any = true;
                    yield return method;
                }
                if (any) yield break;
            }
        }

        public IEnumerable<ConstructorInfo> GetConstructors(Type type)
        {
            foreach (var provider in _providers)
            {
                var ctors = provider.GetConstructors(type).ToList();
                if (ctors.Count > 0) return ctors;
            }
            return Array.Empty<ConstructorInfo>();
        }

        public IEnumerable<PropertyInfo> GetIndexers(Type type)
        {
            foreach (var provider in _providers)
            {
                var indexers = provider.GetIndexers(type).ToList();
                if (indexers.Count > 0) return indexers;
            }
            return Array.Empty<PropertyInfo>();
        }
    }
}
