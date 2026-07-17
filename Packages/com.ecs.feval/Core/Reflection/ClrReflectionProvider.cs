using System;
using System.Collections.Generic;
using System.Reflection;

namespace Ecs.Feval.Reflection
{
    /// <summary>Default provider: plain CLR reflection with per-type member caches.</summary>
    public sealed class ClrReflectionProvider : IReflectionProvider
    {
        private readonly MemberCache _cache = new MemberCache();

        public IEnumerable<Assembly> GetAssemblies() => AppDomain.CurrentDomain.GetAssemblies();

        public IEnumerable<Type> GetTypes(Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                // partially loadable assemblies still contribute what they can
                var types = new List<Type>();
                foreach (var type in ex.Types)
                    if (type != null)
                        types.Add(type);
                return types;
            }
        }

        public Type GetType(Assembly assembly, string fullName) => assembly.GetType(fullName);

        public FieldInfo GetField(Type type, string name, BindingFlags flags) =>
            _cache.GetField(type, name, flags);

        public PropertyInfo GetProperty(Type type, string name, BindingFlags flags) =>
            _cache.GetProperty(type, name, flags);

        public IEnumerable<MethodInfo> GetMethods(Type type, string name, BindingFlags flags) =>
            _cache.GetMethods(type, name, flags);

        public IEnumerable<ConstructorInfo> GetConstructors(Type type) =>
            _cache.GetConstructors(type);

        public IEnumerable<PropertyInfo> GetIndexers(Type type) =>
            _cache.GetIndexers(type);

        /// <summary>Drops all member caches (called on assembly load / domain changes).</summary>
        public void InvalidateCaches() => _cache.Clear();
    }
}
