namespace OptimizerGL.Launcher;

public sealed class ModUpdateInfo
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public long RemoteTimeUpdated { get; set; }
    public long SeenTimeUpdated { get; set; }
    public WorkshopItem Item { get; set; }

    public string UpdatedLocalText
    {
        get
        {
            if (RemoteTimeUpdated <= 0)
            {
                return "fecha desconocida";
            }
            return DateTimeOffset.FromUnixTimeSeconds(RemoteTimeUpdated).ToLocalTime().ToString("yyyy-MM-dd HH:mm");
        }
    }
}

public sealed class ModUpdateAnalysis
{
    public List<ModUpdateInfo> Pending { get; } = new();
    public int IgnoredCount { get; set; }
    public int BaselineCount { get; set; }
    public bool ConfigChanged { get; set; }
}

public static class ModUpdateService
{
    public static bool IsWorkshopFolderName(string folderName)
    {
        return !string.IsNullOrWhiteSpace(folderName) && folderName.All(c => c >= '0' && c <= '9');
    }

    public static ModUpdateAnalysis Analyze(IEnumerable<string> installedIds, IEnumerable<WorkshopItem> details, LauncherConfig config)
    {
        config.ModUpdateSeen ??= new Dictionary<string, long>();
        config.ModUpdateIgnored ??= new Dictionary<string, long>();
        var analysis = new ModUpdateAnalysis();
        var byId = new Dictionary<string, WorkshopItem>();
        if (details is not null)
        {
            foreach (WorkshopItem item in details)
            {
                if (item is null || !IsWorkshopFolderName(item.Id))
                {
                    continue;
                }
                if (!byId.TryGetValue(item.Id, out WorkshopItem existing) || item.TimeUpdated > existing.TimeUpdated)
                {
                    byId[item.Id] = item;
                }
            }
        }
        IEnumerable<string> uniqueInstalled = (installedIds ?? Array.Empty<string>())
            .Where(IsWorkshopFolderName)
            .Distinct()
            .OrderBy(id => id, StringComparer.Ordinal);
        foreach (string id in uniqueInstalled)
        {
            if (!byId.TryGetValue(id, out WorkshopItem item) || item.Banned || item.TimeUpdated <= 0)
            {
                continue;
            }
            long remote = item.TimeUpdated;
            long seen = config.ModUpdateSeen.TryGetValue(id, out long seenValue) ? seenValue : 0;
            if (seen <= 0)
            {
                config.ModUpdateSeen[id] = remote;
                analysis.BaselineCount++;
                analysis.ConfigChanged = true;
                continue;
            }
            if (remote <= seen)
            {
                continue;
            }
            long ignored = config.ModUpdateIgnored.TryGetValue(id, out long ignoredValue) ? ignoredValue : 0;
            if (ignored >= remote)
            {
                analysis.IgnoredCount++;
                continue;
            }
            analysis.Pending.Add(new ModUpdateInfo
            {
                Id = id,
                Title = string.IsNullOrWhiteSpace(item.Title) ? $"Mod {id}" : item.Title,
                RemoteTimeUpdated = remote,
                SeenTimeUpdated = seen,
                Item = item
            });
        }
        analysis.Pending.Sort((a, b) => string.Compare(a.Title, b.Title, StringComparison.OrdinalIgnoreCase));
        return analysis;
    }

    public static void MarkUpdated(LauncherConfig config, string id, long remoteTimeUpdated)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return;
        }
        config.ModUpdateSeen ??= new Dictionary<string, long>();
        config.ModUpdateIgnored ??= new Dictionary<string, long>();
        if (remoteTimeUpdated > 0)
        {
            config.ModUpdateSeen[id] = remoteTimeUpdated;
        }
        else
        {
            config.ModUpdateSeen.Remove(id);
        }
        config.ModUpdateIgnored.Remove(id);
    }

    public static void MarkIgnored(LauncherConfig config, string id, long remoteTimeUpdated)
    {
        if (string.IsNullOrWhiteSpace(id) || remoteTimeUpdated <= 0)
        {
            return;
        }
        config.ModUpdateIgnored ??= new Dictionary<string, long>();
        config.ModUpdateIgnored[id] = remoteTimeUpdated;
    }

    public static void RemoveMod(LauncherConfig config, string folderName)
    {
        if (string.IsNullOrWhiteSpace(folderName))
        {
            return;
        }
        config.ModUpdateSeen?.Remove(folderName);
        config.ModUpdateIgnored?.Remove(folderName);
    }

    public static void ResetIgnored(LauncherConfig config)
    {
        config.ModUpdateIgnored ??= new Dictionary<string, long>();
        config.ModUpdateIgnored.Clear();
    }
}
