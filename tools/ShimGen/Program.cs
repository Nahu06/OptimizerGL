using Mono.Cecil;

namespace ShimGen;

public static class Program
{
    public static int Main(string[] args)
    {
        if (args.Length < 2)
        {
            Console.Error.WriteLine("uso: ShimGen <managedDir> <outDir>");
            return 2;
        }

        string managed = Path.GetFullPath(args[0]);
        string outDir = Path.GetFullPath(args[1]);

        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(managed);

        var collector = new Collector(managed);

        foreach (string name in new[] { "Assembly-CSharp.dll", "Assembly-CSharp-firstpass.dll" })
        {
            string path = Path.Combine(managed, name);
            if (!File.Exists(path))
            {
                continue;
            }

            using var assembly = AssemblyDefinition.ReadAssembly(path, new ReaderParameters
            {
                AssemblyResolver = resolver,
                InMemory = true,
                ReadSymbols = false
            });

            collector.Add(assembly);
        }

        collector.Complete();

        var emitter = new Emitter(outDir, collector);
        emitter.EmitAll();

        Console.WriteLine($"ensamblados: {collector.Assemblies.Count}");
        Console.WriteLine($"tipos: {collector.Types.Count}");
        Console.WriteLine($"metodos: {collector.MethodCount}");
        Console.WriteLine($"campos: {collector.FieldCount}");
        return 0;
    }
}
