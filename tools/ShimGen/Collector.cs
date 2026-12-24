using Mono.Cecil;

namespace ShimGen;

public sealed class Collector
{
    private readonly string managed;
    private readonly Dictionary<string, TypeDefinition> definitionCache = new(StringComparer.Ordinal);

    public Dictionary<string, ShimAssembly> Assemblies { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, ShimType> Types { get; } = new(StringComparer.Ordinal);
    public int MethodCount => Types.Values.Sum(t => t.Methods.Count);
    public int FieldCount => Types.Values.Sum(t => t.Fields.Count);

    public Collector(string managed)
    {
        this.managed = managed;
    }

    public void Add(AssemblyDefinition assembly)
    {
        foreach (var typeReference in assembly.MainModule.GetTypeReferences())
        {
            AddTypeReference(typeReference);
        }

        foreach (var memberReference in assembly.MainModule.GetMemberReferences())
        {
            AddMember(memberReference);
        }
    }

    public ShimType AddTypeReference(TypeReference reference)
    {
        string assembly = Names.ScopeName(reference);
        if (!Names.IsUnityAssembly(assembly))
        {
            return null;
        }

        string key = assembly + "|" + Names.Key(reference);
        if (Types.TryGetValue(key, out var existing))
        {
            return existing;
        }

        TypeDefinition definition = Resolve(reference);
        var type = new ShimType
        {
            AssemblyName = assembly,
            FullName = Names.Key(reference),
            Definition = definition,
            Direct = true
        };

        Types[key] = type;
        GetAssembly(assembly).Types[type.FullName] = type;

        if (reference.DeclaringType is not null)
        {
            AddTypeReference(reference.DeclaringType);
        }
        else if (definition?.DeclaringType is not null)
        {
            AddDefinition(definition.DeclaringType, assembly);
        }

        return type;
    }

    public ShimType AddDefinition(TypeDefinition definition, string assembly)
    {
        if (definition is null || !Names.IsUnityAssembly(assembly))
        {
            return null;
        }

        string key = assembly + "|" + definition.FullName.Replace('/', '.');
        if (Types.TryGetValue(key, out var existing))
        {
            return existing;
        }

        var type = new ShimType
        {
            AssemblyName = assembly,
            FullName = definition.FullName.Replace('/', '.'),
            Definition = definition,
            Direct = false
        };

        Types[key] = type;
        GetAssembly(assembly).Types[type.FullName] = type;

        if (definition.DeclaringType is not null)
        {
            AddDefinition(definition.DeclaringType, assembly);
        }

        return type;
    }

    public void AddMember(MemberReference member)
    {
        var declaring = member.DeclaringType;
        if (declaring is null)
        {
            return;
        }

        var type = AddTypeReference(declaring);
        if (type is null)
        {
            return;
        }

        switch (member)
        {
            case MethodReference method:
            {
                var resolved = Resolve(method);
                string key = (resolved?.FullName ?? method.FullName);
                if (!type.Methods.ContainsKey(key))
                {
                    type.Methods[key] = resolved ?? method;
                }

                break;
            }
            case FieldReference field:
            {
                var resolved = Resolve(field);
                string key = (resolved?.FullName ?? field.FullName);
                if (!type.Fields.ContainsKey(key))
                {
                    type.Fields[key] = resolved ?? field;
                }

                break;
            }
        }
    }

    public void Complete()
    {
        bool changed = true;
        int guard = 0;
        while (changed && guard++ < 100)
        {
            changed = false;
            foreach (var type in Types.Values.ToList())
            {
                if (Process(type))
                {
                    changed = true;
                }
            }
        }
    }

    private bool Process(ShimType type)
    {
        var definition = type.Definition;
        if (definition is null)
        {
            return false;
        }

        bool changed = false;
        string ownAssembly = type.AssemblyName;

        if (definition.BaseType is not null && AddSignature(definition.BaseType, ownAssembly))
        {
            changed = true;
        }

        foreach (var implementation in definition.Interfaces)
        {
            if (AddSignature(implementation.InterfaceType, ownAssembly))
            {
                changed = true;
            }
        }

        foreach (var field in definition.Fields)
        {
            if (field.IsLiteral)
            {
                continue;
            }

            if (field.IsPublic && AddSignature(field.FieldType, ownAssembly))
            {
                changed = true;
            }
        }

        if (IsDelegate(definition))
        {
            var invoke = definition.Methods.FirstOrDefault(m => m.Name == "Invoke");
            if (invoke is not null)
            {
                if (AddSignature(invoke.ReturnType, ownAssembly))
                {
                    changed = true;
                }

                foreach (var parameter in invoke.Parameters)
                {
                    if (AddSignature(parameter.ParameterType, ownAssembly))
                    {
                        changed = true;
                    }
                }
            }
        }

        foreach (var method in type.Methods.Values)
        {
            if (AddSignature(method.ReturnType, ownAssembly))
            {
                changed = true;
            }

            foreach (var parameter in method.Parameters)
            {
                if (AddSignature(parameter.ParameterType, ownAssembly))
                {
                    changed = true;
                }
            }

            foreach (var generic in method.GenericParameters)
            {
                foreach (var constraint in generic.Constraints)
                {
                    if (AddSignature(constraint.ConstraintType, ownAssembly))
                    {
                        changed = true;
                    }
                }
            }
        }

        foreach (var field in type.Fields.Values)
        {
            if (AddSignature(field.FieldType, ownAssembly))
            {
                changed = true;
            }
        }

        return changed;
    }

    private bool AddSignature(TypeReference reference, string ownAssembly)
    {
        if (reference is null)
        {
            return false;
        }

        if (reference is GenericParameter)
        {
            return false;
        }

        if (reference is GenericInstanceType instance)
        {
            bool changed = AddSignature(instance.ElementType, ownAssembly);
            foreach (var argument in instance.GenericArguments)
            {
                changed |= AddSignature(argument, ownAssembly);
            }

            return changed;
        }

        if (reference is TypeSpecification specification)
        {
            return AddSignature(specification.ElementType, ownAssembly);
        }

        var definition = Resolve(reference);
        if (definition is null)
        {
            return false;
        }

        string assembly = definition.Module?.Assembly?.Name.Name;
        if (!Names.IsUnityAssembly(assembly) || Names.IsGameAssembly(assembly))
        {
            return false;
        }

        bool added = false;
        if (!Types.ContainsKey(assembly + "|" + definition.FullName.Replace('/', '.')))
        {
            AddDefinition(definition, assembly);
            added = true;
        }

        foreach (var generic in definition.GenericParameters)
        {
            foreach (var constraint in generic.Constraints)
            {
                added |= AddSignature(constraint.ConstraintType, ownAssembly);
            }
        }

        return added;
    }

    private ShimAssembly GetAssembly(string name)
    {
        if (!Assemblies.TryGetValue(name, out var assembly))
        {
            assembly = new ShimAssembly(name);
            Assemblies[name] = assembly;
        }

        return assembly;
    }

    private TypeDefinition Resolve(TypeReference reference)
    {
        string key = reference.FullName;
        if (definitionCache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        TypeDefinition definition = null;
        try
        {
            definition = reference.Resolve();
        }
        catch
        {
        }

        definitionCache[key] = definition;
        return definition;
    }

    private MethodDefinition Resolve(MethodReference reference)
    {
        try
        {
            return reference.Resolve();
        }
        catch
        {
            return null;
        }
    }

    private FieldDefinition Resolve(FieldReference reference)
    {
        try
        {
            return reference.Resolve();
        }
        catch
        {
            return null;
        }
    }

    public static bool IsDelegate(TypeDefinition definition)
    {
        return definition.BaseType?.FullName == "System.MulticastDelegate";
    }
}
