using Mono.Cecil;

namespace ShimGen;

public sealed class ShimAssembly
{
    public string Name { get; }
    public Dictionary<string, ShimType> Types { get; } = new(StringComparer.Ordinal);
    public HashSet<string> Dependencies { get; } = new(StringComparer.Ordinal);

    public ShimAssembly(string name)
    {
        Name = name;
    }
}

public sealed class ShimType
{
    public string AssemblyName { get; set; } = "";
    public string FullName { get; set; } = "";
    public TypeDefinition Definition { get; set; }
    public bool Direct { get; set; }
    public Dictionary<string, MethodReference> Methods { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, FieldReference> Fields { get; } = new(StringComparer.Ordinal);
}
