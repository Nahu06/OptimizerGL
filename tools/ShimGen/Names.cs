using Mono.Cecil;

namespace ShimGen;

public static class Names
{
    public static string ScopeName(TypeReference type)
    {
        TypeReference current = type;
        while (true)
        {
            if (current is TypeSpecification specification)
            {
                current = specification.ElementType;
                continue;
            }

            if (current.DeclaringType is not null)
            {
                current = current.DeclaringType;
                continue;
            }

            break;
        }

        return current.Scope switch
        {
            AssemblyNameReference reference => reference.Name,
            ModuleDefinition module => module.Assembly?.Name.Name,
            _ => null
        };
    }

    public static string Key(TypeReference type)
    {
        TypeReference current = type;
        while (current is TypeSpecification specification)
        {
            current = specification.ElementType;
        }

        return current.FullName.Replace('/', '.');
    }

    public static string SimpleName(TypeReference type)
    {
        string name = type.Name;
        int tick = name.IndexOf('`');
        return tick >= 0 ? name[..tick] : name;
    }

    public static string Identifier(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return "arg";
        }

        if (Keywords.Contains(name))
        {
            return "@" + name;
        }

        return name;
    }

    public static string Cs(TypeReference type)
    {
        switch (type)
        {
            case GenericParameter parameter:
                return Generic(parameter);
            case GenericInstanceType instance:
            {
                var element = instance.ElementType;
                if (element.DeclaringType is not null)
                {
                    int inherited = InheritedArity(element);
                    var arguments = instance.GenericArguments;
                    TypeReference parent = element.DeclaringType;
                    if (inherited > 0 && arguments.Count >= inherited)
                    {
                        parent = WithArguments(parent, arguments.Take(inherited));
                    }

                    string own = arguments.Count > inherited
                        ? "<" + string.Join(", ", arguments.Skip(inherited).Select(Cs)) + ">"
                        : "";
                    return Cs(parent) + "." + SimpleName(element) + own;
                }

                return Cs(element) + "<" + string.Join(", ", instance.GenericArguments.Select(Cs)) + ">";
            }
            case ArrayType array:
                return Cs(array.ElementType) + "[" + new string(',', Math.Max(0, array.Rank - 1)) + "]";
            case ByReferenceType byReference:
                return "ref " + Cs(byReference.ElementType);
            case PointerType pointer:
                return Cs(pointer.ElementType) + "*";
            case PinnedType pinned:
                return Cs(pinned.ElementType);
            case SentinelType sentinel:
                return Cs(sentinel.ElementType);
            case OptionalModifierType optional:
                return Cs(optional.ElementType);
            case RequiredModifierType required:
                return Cs(required.ElementType);
            case FunctionPointerType:
                return "global::System.IntPtr";
            case TypeSpecification specification:
                return Cs(specification.ElementType);
        }

        if (type.MetadataType == MetadataType.Void)
        {
            return "void";
        }

        return "global::" + Qualified(type);
    }

    public static TypeReference WithArguments(TypeReference element, IEnumerable<TypeReference> arguments)
    {
        var instance = new GenericInstanceType(element);
        foreach (var argument in arguments)
        {
            instance.GenericArguments.Add(argument);
        }

        return instance;
    }

    public static int OwnArity(TypeDefinition definition)
    {
        string name = definition.Name;
        int tick = name.IndexOf('`');
        return tick >= 0 && int.TryParse(name[(tick + 1)..], out int parsed) ? parsed : 0;
    }

    public static int InheritedArity(TypeDefinition definition)
    {
        return Math.Max(0, definition.GenericParameters.Count - OwnArity(definition));
    }

    public static int InheritedArity(TypeReference reference)
    {
        TypeDefinition definition = null;
        try
        {
            definition = reference.Resolve();
        }
        catch
        {
        }

        if (definition is not null)
        {
            return InheritedArity(definition);
        }

        return 0;
    }


    public static string Qualified(TypeReference type)
    {
        if (type.DeclaringType is not null)
        {
            return Qualified(type.DeclaringType) + "." + SimpleName(type);
        }

        string name = SimpleName(type);
        return string.IsNullOrEmpty(type.Namespace) ? name : type.Namespace + "." + name;
    }

    public static string Generic(GenericParameter parameter)
    {
        if (parameter.Owner is MethodDefinition)
        {
            return "M" + parameter.Position;
        }

        if (parameter.Owner is not TypeDefinition owner)
        {
            return "T0_" + parameter.Position;
        }

        int inherited = InheritedArity(owner);
        if (parameter.Position >= inherited)
        {
            return "T" + Depth(owner) + "_" + (parameter.Position - inherited);
        }

        int position = parameter.Position;
        var chain = new List<TypeDefinition>();
        TypeDefinition current = owner;
        while (current is not null)
        {
            chain.Insert(0, current);
            current = current.DeclaringType;
        }

        foreach (var ancestor in chain)
        {
            int own = OwnArity(ancestor);
            if (position < own)
            {
                return "T" + Depth(ancestor) + "_" + position;
            }

            position -= own;
        }

        return "T0_" + parameter.Position;
    }

    public static int Depth(TypeDefinition type)
    {
        int depth = 0;
        TypeDefinition current = type.DeclaringType;
        while (current is not null)
        {
            depth++;
            current = current.DeclaringType;
        }

        return depth;
    }

    public static bool IsUnityAssembly(string name)
    {
        return name is not null &&
               (name.StartsWith("UnityEngine", StringComparison.Ordinal) ||
                name.StartsWith("Unity.", StringComparison.Ordinal) ||
                name.StartsWith("TMPro", StringComparison.Ordinal) ||
                name.StartsWith("UnityStubs", StringComparison.Ordinal) ||
                name.StartsWith("Waylith", StringComparison.Ordinal) ||
                name == "Brutal.Vulkan");
    }

    public static bool IsGameAssembly(string name)
    {
        return name is "Assembly-CSharp" or "Assembly-CSharp-firstpass";
    }

    private static readonly HashSet<string> Keywords = new(StringComparer.Ordinal)
    {
        "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked",
        "class", "const", "continue", "decimal", "default", "delegate", "do", "double", "else",
        "enum", "event", "explicit", "extern", "false", "finally", "fixed", "float", "for",
        "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock",
        "long", "namespace", "new", "null", "object", "operator", "out", "override", "params",
        "private", "protected", "public", "readonly", "ref", "return", "sbyte", "sealed", "short",
        "sizeof", "stackalloc", "static", "string", "struct", "switch", "this", "throw", "true",
        "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort", "using", "virtual",
        "void", "volatile", "while"
    };
}
