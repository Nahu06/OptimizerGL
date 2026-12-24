using System.Text;
using System.Text.Json;

namespace MetadataDump;

public static class Report
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public static void WriteJson(SurfaceModel model, string path)
    {
        File.WriteAllText(path, JsonSerializer.Serialize(model, JsonOptions), new UTF8Encoding(false));
    }

    public static void WriteMarkdown(SurfaceModel model, string path)
    {
        var builder = new StringBuilder();
        builder.AppendLine("# Superficie de API (generado)");
        builder.AppendLine();
        builder.AppendLine($"Fuente: `{model.Source}`");
        builder.AppendLine();
        builder.AppendLine($"- Ensamblados de Unity referenciados: **{model.Assemblies.Count}**");
        builder.AppendLine($"- Tipos: **{model.TypeCount}**");
        builder.AppendLine($"- Miembros: **{model.MemberCount}**");
        builder.AppendLine();
        builder.AppendLine("| Ensamblado | Tipos | Miembros |");
        builder.AppendLine("|---|---:|---:|");
        foreach (var assembly in model.Assemblies)
        {
            int members = assembly.Types.Sum(t => t.Members.Count);
            builder.AppendLine($"| {assembly.Name} | {assembly.Types.Count} | {members} |");
        }

        foreach (var assembly in model.Assemblies)
        {
            builder.AppendLine();
            builder.AppendLine($"## {assembly.Name}");
            foreach (var type in assembly.Types.OrderBy(t => t.FullName, StringComparer.Ordinal))
            {
                string baseType = string.IsNullOrEmpty(type.BaseType) ? "" : $" : {type.BaseType}";
                builder.AppendLine();
                builder.AppendLine($"### {type.Kind} {type.FullName}{baseType}");
                if (type.Members.Count == 0)
                {
                    continue;
                }

                foreach (var member in type.Members)
                {
                    builder.AppendLine($"- `{member.Signature}`");
                }
            }
        }

        File.WriteAllText(path, builder.ToString(), new UTF8Encoding(false));
    }
}
