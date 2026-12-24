using System.Reflection;
using System.Text;
using HarmonyLib;

namespace RimWorld.Host;

internal enum PatchRequirement
{
    Critical,
    Optional
}

internal sealed class PatchRecord
{
    public string Id { get; set; } = "";
    public string Target { get; set; } = "";
    public PatchRequirement Requirement { get; set; }
    public string Outcome { get; set; } = "";
    public string Message { get; set; } = "";
}

internal static class PatchAudit
{
    private static readonly List<PatchRecord> Records = new();

    public static bool HasCriticalFailure => Records.Any(record => record.Requirement == PatchRequirement.Critical && record.Outcome != "applied");

    public static int AppliedCount => Records.Count(record => record.Outcome == "applied");

    public static int MissingCount => Records.Count(record => record.Outcome == "missing");

    public static int FailedCount => Records.Count(record => record.Outcome == "failed");

    public static void Reset()
    {
        Records.Clear();
    }

    public static bool Patch(Harmony harmony, PatchRequirement requirement, string id, string target, Type type, MethodBase method, HarmonyMethod prefix = null, HarmonyMethod postfix = null)
    {
        if (type is null || method is null)
        {
            Missing(requirement, id, target, type is null ? "tipo no encontrado" : "miembro no encontrado");
            return false;
        }
        try
        {
            harmony.Patch(method, prefix: prefix, postfix: postfix);
            Records.Add(new PatchRecord { Id = id, Target = target, Requirement = requirement, Outcome = "applied" });
            Console.WriteLine($"[patch] {target} -> {id}");
            return true;
        }
        catch (Exception exception)
        {
            Failed(requirement, id, target, exception);
            return false;
        }
    }

    public static void Missing(PatchRequirement requirement, string id, string target, string message = null)
    {
        string detail = string.IsNullOrWhiteSpace(message) ? "objetivo no encontrado" : message;
        Records.Add(new PatchRecord { Id = id, Target = target, Requirement = requirement, Outcome = "missing", Message = detail });
        Console.WriteLine($"[compat][patch-missing] requirement={requirement} id={id} target={target} ({detail})");
    }

    public static void Failed(PatchRequirement requirement, string id, string target, Exception exception)
    {
        Records.Add(new PatchRecord { Id = id, Target = target, Requirement = requirement, Outcome = "failed", Message = exception.Message });
        Console.WriteLine($"[compat][patch-failed] requirement={requirement} id={id} target={target}: {exception.Message}");
    }

    public static string BuildReport()
    {
        var builder = new StringBuilder();
        int criticalFailures = Records.Count(record => record.Requirement == PatchRequirement.Critical && record.Outcome != "applied");
        builder.AppendLine($"patches applied={AppliedCount} missing={MissingCount} failed={FailedCount} critical_failures={criticalFailures}");
        foreach (PatchRecord record in Records)
        {
            builder.Append(record.Id).Append('|').Append(record.Requirement).Append('|').Append(record.Outcome).Append('|').Append(record.Target);
            if (!string.IsNullOrWhiteSpace(record.Message))
            {
                builder.Append('|').Append(record.Message.Replace('\n', ' ').Replace('\r', ' '));
            }
            builder.AppendLine();
        }
        return builder.ToString();
    }

    public static void WriteReport(string logDirectory)
    {
        if (string.IsNullOrWhiteSpace(logDirectory))
        {
            return;
        }
        try
        {
            Directory.CreateDirectory(logDirectory);
            File.WriteAllText(Path.Combine(logDirectory, "patches.log"), BuildReport());
        }
        catch
        {
        }
    }
}
