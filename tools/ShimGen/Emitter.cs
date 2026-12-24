using System.Globalization;
using System.Text;
using Mono.Cecil;

namespace ShimGen;

public sealed class Emitter
{
    private readonly string outDir;
    private readonly Collector collector;
    private readonly Dictionary<string, HashSet<string>> dependencies = new(StringComparer.Ordinal);
    private readonly HashSet<string> manualTypes = new(StringComparer.Ordinal);

    public Emitter(string outDir, Collector collector)
    {
        this.outDir = outDir;
        this.collector = collector;
    }

    public void EmitAll()
    {
        LoadManualTypes();
        Directory.CreateDirectory(outDir);

        var projects = new List<string>();
        foreach (var assembly in collector.Assemblies.Values.OrderBy(a => a.Name, StringComparer.Ordinal))
        {
            string project = EmitAssembly(assembly);
            projects.Add(project);
        }

        WriteSolution(projects);
    }

    private void LoadManualTypes()
    {
        string path = Path.Combine(outDir, "manual-types.txt");
        if (!File.Exists(path))
        {
            return;
        }

        foreach (string line in File.ReadAllLines(path))
        {
            string trimmed = line.Trim();
            if (trimmed.Length > 0)
            {
                manualTypes.Add(trimmed);
            }
        }
    }

    private string EmitAssembly(ShimAssembly assembly)
    {
        string directory = Path.Combine(outDir, assembly.Name);
        string generated = Path.Combine(directory, "Generated");
        if (Directory.Exists(generated))
        {
            Directory.Delete(generated, true);
        }

        Directory.CreateDirectory(generated);

        dependencies[assembly.Name] = new HashSet<string>(StringComparer.Ordinal);
        var sources = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var type in assembly.Types.Values.OrderBy(t => t.FullName, StringComparer.Ordinal))
        {
            if (type.Definition?.DeclaringType is not null)
            {
                continue;
            }

            if (IsManual(assembly.Name, type.FullName))
            {
                continue;
            }

            var builder = new StringBuilder();
            string namespaceName = type.Definition?.Namespace ?? NamespaceFrom(type.FullName);
            bool hasNamespace = !string.IsNullOrEmpty(namespaceName);

            if (hasNamespace)
            {
                builder.AppendLine($"namespace {namespaceName}");
                builder.AppendLine("{");
            }

            EmitType(builder, assembly, type, 1);
            builder.AppendLine("}");

            string fileName = SafeFileName(type.FullName) + ".g.cs";
            sources[fileName] = builder.ToString();
        }

        foreach (var pair in sources)
        {
            File.WriteAllText(Path.Combine(generated, pair.Key), pair.Value, new UTF8Encoding(false));
        }

        string projectPath = Path.Combine(directory, assembly.Name + ".csproj");
        File.WriteAllText(projectPath, ProjectText(assembly), new UTF8Encoding(false));
        return projectPath;
    }

    private string ProjectText(ShimAssembly assembly)
    {
        var builder = new StringBuilder();
        builder.AppendLine("<Project Sdk=\"Microsoft.NET.Sdk\">");
        builder.AppendLine("  <PropertyGroup>");
        builder.AppendLine($"    <AssemblyName>{assembly.Name}</AssemblyName>");
        builder.AppendLine("    <OutputType>Library</OutputType>");
        builder.AppendLine("    <NoWarn>CS0108;CS0114;CS0169;CS0649;CS1591;CS0162;CS0219;CS0414;CS8509</NoWarn>");
        builder.AppendLine("  </PropertyGroup>");

        var dependenciesForAssembly = dependencies.TryGetValue(assembly.Name, out var set)
            ? set.Where(d => d != assembly.Name).OrderBy(d => d, StringComparer.Ordinal).ToList()
            : new List<string>();

        if (assembly.Name == "UnityEngine.IMGUIModule" && !dependenciesForAssembly.Contains("UnityEngine.TextRenderingModule"))
        {
            dependenciesForAssembly.Add("UnityEngine.TextRenderingModule");
        }

        if (assembly.Name != "UnityEngine.CoreModule" && collector.Assemblies.ContainsKey("UnityEngine.CoreModule") && !dependenciesForAssembly.Contains("UnityEngine.CoreModule"))
        {
            dependenciesForAssembly.Add("UnityEngine.CoreModule");
        }

        if (assembly.Name == "Waylith" && collector.Assemblies.ContainsKey("Waylith.Windowing") && !dependenciesForAssembly.Contains("Waylith.Windowing"))
        {
            dependenciesForAssembly.Add("Waylith.Windowing");
        }

        if (dependenciesForAssembly.Count > 0)
        {
            builder.AppendLine("  <ItemGroup>");
            foreach (string dependency in dependenciesForAssembly)
            {
                builder.AppendLine($"    <ProjectReference Include=\"../{dependency}/{dependency}.csproj\" />");
            }

            builder.AppendLine("  </ItemGroup>");
        }

        builder.AppendLine("  <ItemGroup>");
        builder.AppendLine("    <ProjectReference Include=\"../../src/RimWorld.Engine/RimWorld.Engine.csproj\" />");
        builder.AppendLine("  </ItemGroup>");

        if (assembly.Name == "Waylith")
        {
            builder.AppendLine("  <ItemGroup>");
            builder.AppendLine("    <Reference Include=\"Brutal.Core.Logging\">");
            builder.AppendLine("      <HintPath>$(BrutalCoreLoggingDll)</HintPath>");
            builder.AppendLine("      <Private>false</Private>");
            builder.AppendLine("    </Reference>");
            builder.AppendLine("  </ItemGroup>");
        }

        builder.AppendLine("</Project>");
        return builder.ToString();
    }

    private void EmitType(StringBuilder builder, ShimAssembly assembly, ShimType type, int indent)
    {
        var definition = type.Definition;
        if (definition is null)
        {
            string name = type.FullName.Split('.').Last();
            builder.AppendLine($"{Pad(indent)}public unsafe class {name} {{ }}");
            return;
        }

        if (IsManual(assembly.Name, type.FullName))
        {
            return;
        }

        CollectDependencies(assembly.Name, definition);

        string simple = Names.SimpleName(definition);
        bool isInterface = definition.IsInterface;
        bool isEnum = definition.IsEnum;
        bool isDelegate = Collector.IsDelegate(definition);
        bool isStruct = definition.IsValueType && !isEnum && !isDelegate;
        bool isStatic = definition.IsAbstract && definition.IsSealed && !isInterface;

        string ownGenerics = OwnGenericList(definition);
        string interfaces = InterfaceList(definition, isInterface, isStatic, isDelegate, isEnum, isStruct);
        string baseType = BaseType(definition, isInterface, isEnum, isDelegate, isStruct, isStatic);

        string inheritance = baseType;
        if (interfaces.Length > 0)
        {
            inheritance += inheritance.Length > 0 ? ", " + interfaces : " : " + interfaces;
        }

        string kind;
        if (isInterface)
        {
            kind = $"public interface {simple}{ownGenerics}{inheritance}";
        }
        else if (isEnum)
        {
            kind = $"public enum {simple} : {EnumUnderlying(definition)}";
        }
        else if (isDelegate)
        {
            kind = DelegateDeclaration(definition, simple);
            builder.AppendLine(Pad(indent) + kind);
            return;
        }
        else if (isStruct)
        {
            kind = $"public unsafe struct {simple}{ownGenerics}{inheritance}";
        }
        else
        {
            string modifiers = isStatic ? "static" : definition.IsAbstract ? "abstract" : definition.IsSealed ? "sealed" : "";
            string space = modifiers.Length > 0 ? modifiers + " " : "";
            kind = $"public unsafe {space}class {simple}{ownGenerics}{inheritance}";
        }

        builder.AppendLine(Pad(indent) + kind);
        builder.AppendLine(Pad(indent) + "{");

        if (isEnum)
        {
            EmitEnumMembers(builder, definition, indent + 1);
        }
        else if (!isInterface)
        {
            EmitFields(builder, assembly.Name, definition, type, indent + 1);

            if (!isStatic && !isStruct)
            {
                EmitDefaultConstructor(builder, definition, indent + 1, type);
            }

            EmitMethods(builder, assembly.Name, definition, type, indent + 1);
        }

        foreach (var nested in definition.NestedTypes)
        {
            string key = assembly.Name + "|" + nested.FullName.Replace('/', '.');
            if (collector.Types.TryGetValue(key, out var nestedType))
            {
                EmitType(builder, assembly, nestedType, indent + 1);
            }
        }

        builder.AppendLine(Pad(indent) + "}");
    }

    private void EmitEnumMembers(StringBuilder builder, TypeDefinition definition, int indent)
    {
        var members = definition.Fields.Where(f => f.IsStatic && f.IsLiteral).ToList();
        for (int i = 0; i < members.Count; i++)
        {
            var field = members[i];
            string name = Names.Identifier(field.Name);
            string value = FormatConstant(field, i);
            string comma = i == members.Count - 1 ? "" : ",";
            builder.AppendLine($"{Pad(indent)}{name} = {value}{comma}");
        }
    }

    private string FormatConstant(FieldDefinition field, int index)
    {
        if (!field.HasConstant || field.Constant is null)
        {
            return index.ToString(CultureInfo.InvariantCulture);
        }

        object value = field.Constant;
        string underlying = EnumUnderlying(field.DeclaringType);
        return underlying switch
        {
            "byte" or "sbyte" or "short" or "ushort" or "int" => Convert.ToString(value, CultureInfo.InvariantCulture),
            "uint" => Convert.ToUInt32(value, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture) + "U",
            "long" => Convert.ToInt64(value, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture) + "L",
            "ulong" => Convert.ToUInt64(value, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture) + "UL",
            _ => Convert.ToString(value, CultureInfo.InvariantCulture)
        };
    }

    private static string EnumUnderlying(TypeDefinition definition)
    {
        var valueField = definition.Fields.FirstOrDefault(f => f.Name == "value__");
        if (valueField is null)
        {
            return "int";
        }

        return valueField.FieldType.MetadataType switch
        {
            MetadataType.SByte => "sbyte",
            MetadataType.Byte => "byte",
            MetadataType.Int16 => "short",
            MetadataType.UInt16 => "ushort",
            MetadataType.UInt32 => "uint",
            MetadataType.Int64 => "long",
            MetadataType.UInt64 => "ulong",
            _ => "int"
        };
    }

    private void EmitFields(StringBuilder builder, string assemblyName, TypeDefinition definition, ShimType type, int indent)
    {
        var emitted = new HashSet<string>(StringComparer.Ordinal);

        foreach (var field in definition.Fields)
        {
            if (field.IsLiteral || !field.IsPublic || field.Name == "value__")
            {
                continue;
            }

            if (!emitted.Add(field.Name))
            {
                continue;
            }

            string staticText = field.IsStatic ? "static " : "";
            builder.AppendLine($"{Pad(indent)}public {staticText}{Names.Cs(field.FieldType)} {Names.Identifier(field.Name)};");
        }

        foreach (var field in type.Fields.Values)
        {
            if (!emitted.Add(field.Name))
            {
                continue;
            }

            string staticText = field is FieldDefinition fieldDefinition && fieldDefinition.IsStatic ? "static " : "";
            builder.AppendLine($"{Pad(indent)}public {staticText}{Names.Cs(field.FieldType)} {Names.Identifier(field.Name)};");
        }
    }

    private void EmitDefaultConstructor(StringBuilder builder, TypeDefinition definition, int indent, ShimType type)
    {
        bool hasParameterless = type.Methods.Values.Any(m =>
            m.Name == ".ctor" && m.Parameters.Count == 0);

        if (hasParameterless)
        {
            return;
        }

        builder.AppendLine($"{Pad(indent)}public {Names.SimpleName(definition)}() {{ }}");
    }

    private void EmitMethods(StringBuilder builder, string assemblyName, TypeDefinition definition, ShimType type, int indent)
    {
        var emitted = new HashSet<string>(StringComparer.Ordinal);
        bool isStruct = definition.IsValueType && !definition.IsEnum;

        foreach (var method in type.Methods.Values)
        {
            if (method.Name is ".cctor" or "Finalize")
            {
                continue;
            }

            if (!IsEmittable(method))
            {
                continue;
            }

            string declaration = MethodDeclaration(method, definition, isStruct);
            if (!emitted.Add(declaration))
            {
                continue;
            }

            builder.AppendLine(Pad(indent) + declaration);
        }
    }

    private static bool IsEmittable(MethodReference method)
    {
        if (method.CallingConvention == MethodCallingConvention.VarArg)
        {
            return false;
        }

        if (!IsEmittableType(method.ReturnType))
        {
            return false;
        }

        foreach (var parameter in method.Parameters)
        {
            if (!IsEmittableType(parameter.ParameterType))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsEmittableType(TypeReference type)
    {
        while (type is TypeSpecification specification)
        {
            type = specification.ElementType;
        }

        return type.FullName is not ("System.TypedReference" or "System.ArgIterator" or "System.RuntimeArgumentHandle");
    }

    private string MethodDeclaration(MethodReference method, TypeDefinition definition, bool isStruct)
    {
        bool isConstructor = method.Name == ".ctor";
        string name = isConstructor ? Names.SimpleName(definition) : Names.Identifier(method.Name);
        string generics = method.HasGenericParameters
            ? "<" + string.Join(", ", method.GenericParameters.Select((_, index) => "M" + index)) + ">"
            : "";
        string staticText = method.HasThis ? "" : "static ";
        string returnType = method.ReturnType is ByReferenceType byReference
            ? "ref " + Names.Cs(byReference.ElementType)
            : Names.Cs(method.ReturnType);
        string parameters = string.Join(", ", method.Parameters.Select(ParameterDeclaration));

        if (isConstructor)
        {
            string constructorHeader = $"public {name}{generics}({parameters})";
            if (isStruct)
            {
                var assignments = method.Parameters
                    .Where(p => definition.Fields.Any(f => f.Name == p.Name))
                    .Select(p => $"this.{p.Name} = {p.Name};")
                    .ToList();
                return $"{constructorHeader} : this() {{ {string.Join(" ", assignments)} }}";
            }

            return $"{constructorHeader} {{ }}";
        }

        string identifier = (definition.FullName + "." + method.Name).Replace("\\", "\\\\").Replace("\"", "\\\"");
        var body = new StringBuilder();
        body.Append("{ global::RimWorld.Engine.Missing.Method(\"");
        body.Append(identifier);
        body.Append("\"); ");
        foreach (var parameter in method.Parameters)
        {
            if (parameter.IsOut && parameter.ParameterType is ByReferenceType)
            {
                body.Append(Names.Identifier(string.IsNullOrEmpty(parameter.Name) ? "arg" + parameter.Index : parameter.Name));
                body.Append(" = default; ");
            }
        }

        if (method.ReturnType is ByReferenceType)
        {
            body.Append("throw new global::System.NotImplementedException(); }");
        }
        else if (method.ReturnType.MetadataType == MetadataType.Void)
        {
            body.Append('}');
        }
        else
        {
            body.Append("return default; }");
        }

        return $"public {staticText}{returnType} {name}{generics}({parameters}) {body}";
    }

    private static string ParameterDeclaration(ParameterDefinition parameter)
    {
        string name = Names.Identifier(string.IsNullOrEmpty(parameter.Name) ? "arg" + parameter.Index : parameter.Name);
        if (parameter.ParameterType is ByReferenceType byReference)
        {
            string modifier = parameter.IsOut && !parameter.IsIn ? "out "
                : parameter.IsIn && !parameter.IsOut ? "in "
                : "ref ";
            return modifier + Names.Cs(byReference.ElementType) + " " + name;
        }

        return Names.Cs(parameter.ParameterType) + " " + name;
    }

    private string DelegateDeclaration(TypeDefinition definition, string simple)
    {
        string generics = OwnGenericList(definition);
        var invoke = definition.Methods.FirstOrDefault(m => m.Name == "Invoke");
        if (invoke is null)
        {
            return $"public unsafe delegate void {simple}{generics}();";
        }

        string returnType = Names.Cs(invoke.ReturnType);
        string parameters = string.Join(", ", invoke.Parameters.Select(ParameterDeclaration));
        return $"public unsafe delegate {returnType} {simple}{generics}({parameters});";
    }

    private string OwnGenericList(TypeDefinition definition)
    {
        int inherited = InheritedArity(definition);
        var own = definition.GenericParameters.Skip(inherited).ToList();
        if (own.Count == 0)
        {
            return "";
        }

        int depth = Names.Depth(definition);
        return "<" + string.Join(", ", own.Select((_, index) => $"T{depth}_{index}")) + ">";
    }

    private static int InheritedArity(TypeDefinition definition)
    {
        string name = definition.Name;
        int tick = name.IndexOf('`');
        int own = tick >= 0 && int.TryParse(name[(tick + 1)..], out int parsed) ? parsed : 0;
        return Math.Max(0, definition.GenericParameters.Count - own);
    }

    private string BaseType(TypeDefinition definition, bool isInterface, bool isEnum, bool isDelegate, bool isStruct, bool isStatic)
    {
        if (isInterface || isEnum || isDelegate || isStruct || isStatic)
        {
            return "";
        }

        var baseType = definition.BaseType;
        if (baseType is null || baseType.FullName == "System.Object")
        {
            return "";
        }

        return " : " + Names.Cs(baseType);
    }

    private string InterfaceList(TypeDefinition definition, bool isInterface, bool isStatic, bool isDelegate, bool isEnum, bool isStruct)
    {
        if (!isInterface || isStatic || isDelegate || isEnum)
        {
            return "";
        }

        var interfaces = definition.Interfaces.Select(i => Names.Cs(i.InterfaceType)).ToList();
        if (interfaces.Count == 0)
        {
            return "";
        }

        return string.Join(", ", interfaces);
    }

    private void CollectDependencies(string assemblyName, TypeDefinition definition)
    {
        if (!dependencies.TryGetValue(assemblyName, out var set))
        {
            set = new HashSet<string>(StringComparer.Ordinal);
            dependencies[assemblyName] = set;
        }

        AddDependency(set, assemblyName, definition.BaseType);
        foreach (var implementation in definition.Interfaces)
        {
            AddDependency(set, assemblyName, implementation.InterfaceType);
        }

        foreach (var field in definition.Fields)
        {
            AddDependency(set, assemblyName, field.FieldType);
        }

        foreach (var method in definition.Methods)
        {
            AddDependency(set, assemblyName, method.ReturnType);
            foreach (var parameter in method.Parameters)
            {
                AddDependency(set, assemblyName, parameter.ParameterType);
            }
        }
    }

    private void AddDependency(HashSet<string> set, string ownAssembly, TypeReference reference)
    {
        if (reference is null)
        {
            return;
        }

        if (reference is GenericParameter)
        {
            return;
        }

        if (reference is GenericInstanceType instance)
        {
            AddDependency(set, ownAssembly, instance.ElementType);
            foreach (var argument in instance.GenericArguments)
            {
                AddDependency(set, ownAssembly, argument);
            }

            return;
        }

        if (reference is TypeSpecification specification)
        {
            AddDependency(set, ownAssembly, specification.ElementType);
            return;
        }

        var definition = reference.Resolve();
        string assembly = definition?.Module?.Assembly?.Name.Name;
        if (assembly is null || assembly == ownAssembly || !collector.Assemblies.ContainsKey(assembly))
        {
            return;
        }

        set.Add(assembly);
    }

    private bool IsManual(string assemblyName, string fullName)
    {
        return manualTypes.Contains(assemblyName + "|" + fullName);
    }

    private static string Pad(int indent)
    {
        return new string(' ', indent * 4);
    }

    private static string NamespaceFrom(string fullName)
    {
        int index = fullName.LastIndexOf('.');
        return index < 0 ? "" : fullName[..index];
    }

    private static string SafeFileName(string fullName)
    {
        var builder = new StringBuilder(fullName.Length);
        foreach (char character in fullName)
        {
            builder.Append(char.IsLetterOrDigit(character) || character is '.' or '_' ? character : '_');
        }

        return builder.ToString();
    }

    private void WriteSolution(List<string> projects)
    {
        var builder = new StringBuilder();
        builder.AppendLine("<Solution>");
        foreach (string project in projects)
        {
            string relative = Path.GetRelativePath(outDir, project).Replace('\\', '/');
            builder.AppendLine($"  <Project Path=\"{relative}\" />");
        }

        builder.AppendLine("</Solution>");
        File.WriteAllText(Path.Combine(outDir, "Shims.slnx"), builder.ToString(), new UTF8Encoding(false));
    }
}
