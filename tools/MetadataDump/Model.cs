namespace MetadataDump;

public sealed class SurfaceModel
{
    public string Source { get; set; } = "";
    public List<AssemblyModel> Assemblies { get; set; } = new();
    public int TypeCount { get; set; }
    public int MemberCount { get; set; }
}

public sealed class AssemblyModel
{
    public string Name { get; set; } = "";
    public List<TypeModel> Types { get; set; } = new();
}

public sealed class TypeModel
{
    public string FullName { get; set; } = "";
    public string Namespace { get; set; } = "";
    public string Name { get; set; } = "";
    public string Kind { get; set; } = "";
    public string BaseType { get; set; } = "";
    public List<string> Interfaces { get; set; } = new();
    public bool IsAbstract { get; set; }
    public bool IsSealed { get; set; }
    public List<MemberModel> Members { get; set; } = new();
}

public sealed class MemberModel
{
    public string Kind { get; set; } = "";
    public string Name { get; set; } = "";
    public string Signature { get; set; } = "";
    public bool IsStatic { get; set; }
    public bool IsPublic { get; set; }
    public string ReturnType { get; set; } = "";
    public List<string> Parameters { get; set; } = new();
}
