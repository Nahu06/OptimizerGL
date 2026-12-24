using Mono.Cecil;

namespace MetadataDump;

public static class Program
{
    public static int Main(string[] args)
    {
        if (args.Length < 2)
        {
            Console.Error.WriteLine("uso: MetadataDump <gameDir> <outDir>");
            return 2;
        }

        string gameDir = Path.GetFullPath(args[0]);
        string outDir = Path.GetFullPath(args[1]);
        string managed = File.Exists(Path.Combine(gameDir, "Assembly-CSharp.dll"))
            ? gameDir
            : Path.Combine(gameDir, "RimWorldLinux_Data", "Managed");
        string target = Path.Combine(managed, "Assembly-CSharp.dll");

        if (!File.Exists(target))
        {
            Console.Error.WriteLine($"no existe {target}");
            return 2;
        }

        Directory.CreateDirectory(outDir);

        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(managed);

        using var assembly = AssemblyDefinition.ReadAssembly(target, new ReaderParameters
        {
            AssemblyResolver = resolver,
            InMemory = true,
            ReadSymbols = false
        });

        if (args.Length > 2 && args[2] == "--debug")
        {
            int shown = 0;
            foreach (var typeRef in assembly.MainModule.GetTypeReferences())
            {
                string resolved = "?";
                try
                {
                    resolved = typeRef.Resolve()?.Module.Assembly.Name.Name ?? "null";
                }
                catch
                {
                }

                Console.WriteLine($"{typeRef.FullName} | scope={typeRef.Scope?.GetType().Name}:{typeRef.Scope} | decl={typeRef.DeclaringType?.FullName} | res={resolved}");
                shown++;
                if (shown >= 100000)
                {
                    break;
                }
            }

            return 0;
        }

        var model = Analyzer.Analyze(assembly);
        Report.WriteJson(model, Path.Combine(outDir, "superficie-api.json"));
        Report.WriteMarkdown(model, Path.Combine(outDir, "superficie-api.md"));

        Console.WriteLine($"ensamblados: {model.Assemblies.Count}");
        Console.WriteLine($"tipos: {model.TypeCount}");
        Console.WriteLine($"miembros: {model.MemberCount}");
        return 0;
    }
}
