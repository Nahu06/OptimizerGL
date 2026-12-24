using Mono.Cecil;

namespace MetadataDump;

public static class Analyzer
{
    public static SurfaceModel Analyze(AssemblyDefinition assembly)
    {
        var unityAssemblies = new HashSet<string>(StringComparer.Ordinal);
        foreach (var reference in assembly.MainModule.AssemblyReferences)
        {
            if (reference.Name.StartsWith("UnityEngine", StringComparison.Ordinal) ||
                reference.Name.StartsWith("Unity.", StringComparison.Ordinal) ||
                reference.Name.StartsWith("UnityStubs", StringComparison.Ordinal) ||
                reference.Name.StartsWith("Waylith", StringComparison.Ordinal) ||
                reference.Name.StartsWith("Brutal.", StringComparison.Ordinal))
            {
                unityAssemblies.Add(reference.Name);
            }
        }

        var byAssembly = new Dictionary<string, AssemblyModel>(StringComparer.Ordinal);
        var seenTypes = new HashSet<string>(StringComparer.Ordinal);

        foreach (var typeRef in assembly.MainModule.GetTypeReferences())
        {
            string scope = ScopeName(typeRef);
            if (scope is null || !unityAssemblies.Contains(scope))
            {
                continue;
            }

            string fullName = TypeName(typeRef);
            if (!seenTypes.Add(scope + "|" + fullName))
            {
                continue;
            }

            if (!byAssembly.TryGetValue(scope, out var assemblyModel))
            {
                assemblyModel = new AssemblyModel { Name = scope };
                byAssembly[scope] = assemblyModel;
            }

            assemblyModel.Types.Add(BuildType(typeRef, fullName, scope));
        }

        foreach (var memberRef in assembly.MainModule.GetMemberReferences())
        {
            var declaring = memberRef.DeclaringType;
            if (declaring is null)
            {
                continue;
            }

            string scope = ScopeName(declaring);
            if (scope is null || !byAssembly.TryGetValue(scope, out var assemblyModel))
            {
                continue;
            }

            string fullName = TypeKey(declaring);
            var typeModel = assemblyModel.Types.FirstOrDefault(t => t.FullName == fullName);
            if (typeModel is null)
            {
                continue;
            }

            typeModel.Members.Add(BuildMember(memberRef));
        }

        var model = new SurfaceModel
        {
            Source = assembly.MainModule.FileName,
            Assemblies = byAssembly.Values.OrderBy(a => a.Name, StringComparer.Ordinal).ToList()
        };

        foreach (var type in model.Assemblies.SelectMany(a => a.Types))
        {
            type.Members = type.Members
                .GroupBy(m => m.Signature, StringComparer.Ordinal)
                .Select(g => g.First())
                .OrderBy(m => m.Name, StringComparer.Ordinal)
                .ThenBy(m => m.Signature, StringComparer.Ordinal)
                .ToList();
        }

        model.TypeCount = model.Assemblies.Sum(a => a.Types.Count);
        model.MemberCount = model.Assemblies.Sum(a => a.Types.Sum(t => t.Members.Count));
        return model;
    }

    private static string ScopeName(TypeReference type)
    {
        while (true)
        {
            if (type is TypeSpecification specification)
            {
                type = specification.ElementType;
                continue;
            }

            if (type.DeclaringType is not null)
            {
                type = type.DeclaringType;
                continue;
            }

            break;
        }

        return type.Scope switch
        {
            AssemblyNameReference reference => reference.Name,
            ModuleDefinition module => module.Assembly.Name.Name,
            _ => null
        };
    }

    private static string TypeKey(TypeReference type)
    {
        while (type is TypeSpecification specification)
        {
            type = specification.ElementType;
        }

        return type.FullName.Replace('/', '.');
    }

    public static string TypeName(TypeReference type)
    {
        if (type is GenericInstanceType generic)
        {
            var arguments = string.Join(",", generic.GenericArguments.Select(TypeName));
            return TypeName(generic.ElementType) + "<" + arguments + ">";
        }

        if (type is ArrayType array)
        {
            return TypeName(array.ElementType) + "[" + new string(',', Math.Max(0, array.Rank - 1)) + "]";
        }

        if (type is ByReferenceType byRef)
        {
            return TypeName(byRef.ElementType) + "&";
        }

        if (type is PointerType pointer)
        {
            return TypeName(pointer.ElementType) + "*";
        }

        string full = type.FullName;
        return full.Replace('/', '.');
    }

    private static TypeModel BuildType(TypeReference typeRef, string fullName, string scope)
    {
        var model = new TypeModel
        {
            FullName = fullName,
            Namespace = typeRef.Namespace ?? "",
            Name = typeRef.Name,
            Kind = "ref"
        };

        try
        {
            var definition = typeRef.Resolve();
            if (definition is not null)
            {
                model.Kind = definition.IsInterface ? "interface"
                    : definition.IsEnum ? "enum"
                    : definition.IsValueType ? "struct"
                    : "class";
                model.BaseType = definition.BaseType is null ? "" : TypeName(definition.BaseType);
                model.Interfaces = definition.Interfaces
                    .Select(i => TypeName(i.InterfaceType))
                    .OrderBy(n => n, StringComparer.Ordinal)
                    .ToList();
                model.IsAbstract = definition.IsAbstract;
                model.IsSealed = definition.IsSealed;
            }
        }
        catch
        {
        }

        return model;
    }

    private static MemberModel BuildMember(MemberReference member)
    {
        var model = new MemberModel { Name = member.Name, Kind = "member" };

        switch (member)
        {
            case MethodReference method:
            {
                model.Kind = method.HasThis ? "method" : "static-method";
                model.IsStatic = !method.HasThis;
                try
                {
                    model.IsPublic = method.Resolve()?.IsPublic ?? false;
                }
                catch
                {
                    model.IsPublic = false;
                }
                model.ReturnType = TypeName(method.ReturnType);
                model.Parameters = method.Parameters
                    .Select(p => TypeName(p.ParameterType) + " " + p.Name)
                    .ToList();
                string parameters = string.Join(", ", model.Parameters);
                model.Signature = model.ReturnType + " " + method.Name + "(" + parameters + ")";
                break;
            }
            case FieldReference field:
            {
                model.Kind = "field";
                model.ReturnType = TypeName(field.FieldType);
                model.Signature = model.ReturnType + " " + field.Name;
                break;
            }
            case PropertyReference property:
            {
                model.Kind = "property";
                model.ReturnType = TypeName(property.PropertyType);
                model.Signature = model.ReturnType + " " + property.Name;
                break;
            }
            default:
            {
                model.Signature = member.FullName;
                break;
            }
        }

        return model;
    }
}
