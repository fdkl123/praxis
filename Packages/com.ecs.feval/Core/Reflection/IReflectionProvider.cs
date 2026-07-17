using System;
using System.Collections.Generic;
using System.Reflection;

namespace Ecs.Feval.Reflection
{
    /// <summary>
    /// The seam between the evaluator and the CLR. All member/type discovery in the binder
    /// goes through this interface — never through direct System.Type calls — so hosts can
    /// layer in HybridCLR interpreter assemblies, name deobfuscation, or remote metadata.
    /// </summary>
    public interface IReflectionProvider
    {
        IEnumerable<Assembly> GetAssemblies();
        IEnumerable<Type> GetTypes(Assembly assembly);
        Type GetType(Assembly assembly, string fullName);
        FieldInfo GetField(Type type, string name, BindingFlags flags);
        PropertyInfo GetProperty(Type type, string name, BindingFlags flags);
        IEnumerable<MethodInfo> GetMethods(Type type, string name, BindingFlags flags);
        IEnumerable<ConstructorInfo> GetConstructors(Type type);
        IEnumerable<PropertyInfo> GetIndexers(Type type);
    }
}
