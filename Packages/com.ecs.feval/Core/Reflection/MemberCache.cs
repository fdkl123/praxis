using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Ecs.Feval.Reflection
{
    /// <summary>
    /// Per-type member caches. Type.GetMethods() is expensive (notably in the Unity Editor
    /// with hundreds of loaded assemblies), so members are grouped by name once per type
    /// and served from dictionaries afterwards. Cleared when the type universe changes.
    /// </summary>
    public sealed class MemberCache
    {
        private sealed class TypeMembers
        {
            public Dictionary<string, FieldInfo> Fields;
            public Dictionary<string, PropertyInfo> Properties;
            public Dictionary<string, List<MethodInfo>> Methods;
            public List<ConstructorInfo> Constructors;
            public List<PropertyInfo> Indexers;
        }

        // Both public and non-public members are captured in one pass; the requested
        // BindingFlags filter is applied on the way out.
        private const BindingFlags CaptureFlags =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static |
            BindingFlags.FlattenHierarchy;

        private readonly ConcurrentDictionary<Type, TypeMembers> _cache =
            new ConcurrentDictionary<Type, TypeMembers>();

        public void Clear() => _cache.Clear();

        private TypeMembers GetMembers(Type type) => _cache.GetOrAdd(type, Build);

        private static TypeMembers Build(Type type)
        {
            var members = new TypeMembers
            {
                Fields = new Dictionary<string, FieldInfo>(StringComparer.Ordinal),
                Properties = new Dictionary<string, PropertyInfo>(StringComparer.Ordinal),
                Methods = new Dictionary<string, List<MethodInfo>>(StringComparer.Ordinal),
                Constructors = new List<ConstructorInfo>(),
                Indexers = new List<PropertyInfo>(),
            };

            // Walk the hierarchy explicitly: FlattenHierarchy skips private inherited members.
            for (var current = type; current != null; current = current.BaseType)
            {
                const BindingFlags declared = BindingFlags.Public | BindingFlags.NonPublic |
                                              BindingFlags.Instance | BindingFlags.Static |
                                              BindingFlags.DeclaredOnly;

                foreach (var field in current.GetFields(declared))
                    if (!members.Fields.ContainsKey(field.Name))
                        members.Fields[field.Name] = field;

                foreach (var property in current.GetProperties(declared))
                {
                    if (IsExplicitInterfaceImplementation(property.Name))
                        continue;
                    var indexParams = property.GetIndexParameters();
                    if (indexParams.Length > 0)
                    {
                        members.Indexers.Add(property);
                        continue;
                    }
                    if (!members.Properties.ContainsKey(property.Name))
                        members.Properties[property.Name] = property;
                }

                foreach (var method in current.GetMethods(declared))
                {
                    if (IsExplicitInterfaceImplementation(method.Name))
                        continue;
                    if (!members.Methods.TryGetValue(method.Name, out var list))
                        members.Methods[method.Name] = list = new List<MethodInfo>();
                    // skip overrides already captured from a more derived type
                    if (method.IsVirtual && list.Any(m => SameSignature(m, method)))
                        continue;
                    list.Add(method);
                }
            }

            members.Constructors.AddRange(
                type.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance));

            // Interface members are reachable through interface-typed receivers.
            if (type.IsInterface)
            {
                foreach (var iface in type.GetInterfaces())
                {
                    foreach (var property in iface.GetProperties())
                    {
                        if (property.GetIndexParameters().Length > 0) members.Indexers.Add(property);
                        else if (!members.Properties.ContainsKey(property.Name)) members.Properties[property.Name] = property;
                    }
                    foreach (var method in iface.GetMethods())
                    {
                        if (!members.Methods.TryGetValue(method.Name, out var list))
                            members.Methods[method.Name] = list = new List<MethodInfo>();
                        list.Add(method);
                    }
                }
            }

            return members;
        }

        /// <summary>"System.Collections.IList.get_Item" style names — reachable via the interface type instead.</summary>
        private static bool IsExplicitInterfaceImplementation(string name) => name.IndexOf('.') >= 0;

        private static bool SameSignature(MethodInfo a, MethodInfo b)
        {
            if (a.Name != b.Name) return false;
            var pa = a.GetParameters();
            var pb = b.GetParameters();
            if (pa.Length != pb.Length) return false;
            if (a.GetGenericArguments().Length != b.GetGenericArguments().Length) return false;
            for (var i = 0; i < pa.Length; i++)
                if (pa[i].ParameterType != pb[i].ParameterType)
                    return false;
            return true;
        }

        private static bool Passes(BindingFlags requested, bool isStatic, bool isPublic)
        {
            if (isStatic && (requested & BindingFlags.Static) == 0) return false;
            if (!isStatic && (requested & BindingFlags.Instance) == 0) return false;
            if (isPublic && (requested & BindingFlags.Public) == 0) return false;
            if (!isPublic && (requested & BindingFlags.NonPublic) == 0) return false;
            return true;
        }

        public FieldInfo GetField(Type type, string name, BindingFlags flags)
        {
            if (!GetMembers(type).Fields.TryGetValue(name, out var field)) return null;
            return Passes(flags, field.IsStatic, field.IsPublic) ? field : null;
        }

        public PropertyInfo GetProperty(Type type, string name, BindingFlags flags)
        {
            if (!GetMembers(type).Properties.TryGetValue(name, out var property)) return null;
            var accessor = property.GetMethod ?? property.SetMethod;
            if (accessor == null) return null;
            return Passes(flags, accessor.IsStatic, accessor.IsPublic) ? property : null;
        }

        public IEnumerable<MethodInfo> GetMethods(Type type, string name, BindingFlags flags)
        {
            if (!GetMembers(type).Methods.TryGetValue(name, out var methods))
                return Array.Empty<MethodInfo>();
            return methods.Where(m => Passes(flags, m.IsStatic, m.IsPublic));
        }

        public IEnumerable<ConstructorInfo> GetConstructors(Type type) => GetMembers(type).Constructors;

        public IEnumerable<PropertyInfo> GetIndexers(Type type) => GetMembers(type).Indexers;
    }
}
