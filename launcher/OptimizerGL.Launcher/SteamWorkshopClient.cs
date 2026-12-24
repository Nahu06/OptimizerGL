using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace OptimizerGL.Launcher;

public sealed class WorkshopItem
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public long FileSize { get; set; }
    public string PreviewUrl { get; set; } = "";
    public long TimeUpdated { get; set; }
    public bool Banned { get; set; }

    public string SizeText
    {
        get
        {
            if (FileSize <= 0)
            {
                return "tamaño desconocido";
            }
            if (FileSize >= 1024L * 1024L * 1024L)
            {
                return $"{FileSize / (1024.0 * 1024.0 * 1024.0):F2} GB";
            }
            if (FileSize >= 1024L * 1024L)
            {
                return $"{FileSize / (1024.0 * 1024.0):F1} MB";
            }
            if (FileSize >= 1024L)
            {
                return $"{FileSize / 1024.0:F0} KB";
            }
            return $"{FileSize} B";
        }
    }
}

public static class SteamWorkshopClient
{
    private const string SteamAppId = "294100";
    private static readonly HttpClient Client = CreateClient();
    private static readonly Regex IdPattern = new(@"(?:[?&]id=)(\d+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex PlainIdPattern = new(@"^\s*(\d+)\s*$", RegexOptions.Compiled);

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(35) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("OptimizerGL-Launcher/0.1");
        return client;
    }

    public static string ExtractWorkshopId(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return null;
        }
        Match urlMatch = IdPattern.Match(input);
        if (urlMatch.Success)
        {
            return urlMatch.Groups[1].Value;
        }
        Match plain = PlainIdPattern.Match(input);
        if (plain.Success)
        {
            return plain.Groups[1].Value;
        }
        string[] parts = input.Split(new[] { ' ', ',', ';', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        foreach (string part in parts)
        {
            Match match = IdPattern.Match(part);
            if (match.Success)
            {
                return match.Groups[1].Value;
            }
            Match plainPart = PlainIdPattern.Match(part);
            if (plainPart.Success)
            {
                return plainPart.Groups[1].Value;
            }
        }
        return null;
    }

    public static async Task<List<WorkshopItem>> GetDetailsAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default)
    {
        var result = new List<WorkshopItem>();
        var unique = ids.Where(id => !string.IsNullOrWhiteSpace(id) && id.All(char.IsDigit)).Distinct().Take(200).ToList();
        for (int offset = 0; offset < unique.Count; offset += 100)
        {
            List<string> chunk = unique.Skip(offset).Take(100).ToList();
            var form = new List<KeyValuePair<string, string>>
            {
                new("itemcount", chunk.Count.ToString(CultureInfo.InvariantCulture))
            };
            for (int i = 0; i < chunk.Count; i++)
            {
                form.Add(new KeyValuePair<string, string>($"publishedfileids[{i}]", chunk[i]));
            }
            using var content = new FormUrlEncodedContent(form);
            using HttpResponseMessage response = await Client.PostAsync("https://api.steampowered.com/ISteamRemoteStorage/GetPublishedFileDetails/v1/", content, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw new InvalidOperationException($"Steam Workshop respondió {(int)response.StatusCode} al consultar detalles.");
            }
            string json = await response.Content.ReadAsStringAsync(cancellationToken);
            result.AddRange(ParseItems(json));
        }
        return result;
    }

    public static async Task<List<WorkshopItem>> SearchAsync(string apiKey, string query, int page, int pageSize = 20, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException("Falta la Steam Web API key. Configurala en Ajustes o agregá mods por ID/URL.");
        }
        var url = new StringBuilder("https://api.steampowered.com/IPublishedFileService/QueryFiles/v1/");
        url.Append("?key=").Append(Uri.EscapeDataString(apiKey.Trim()));
        url.Append("&query_type=1");
        url.Append("&page=").Append(Math.Max(1, page).ToString(CultureInfo.InvariantCulture));
        url.Append("&numperpage=").Append(Math.Clamp(pageSize, 1, 50).ToString(CultureInfo.InvariantCulture));
        url.Append("&appid=").Append(SteamAppId);
        url.Append("&search_text=").Append(Uri.EscapeDataString(query ?? ""));
        url.Append("&return_previews=true&return_tags=true&return_short_description=true&strip_description_bbcode=true");
        using HttpResponseMessage response = await Client.GetAsync(url.ToString(), cancellationToken);
        if (response.StatusCode == HttpStatusCode.Forbidden || response.StatusCode == HttpStatusCode.Unauthorized)
        {
            throw new InvalidOperationException("Steam rechazó la búsqueda (API key inválida o sin permisos). Verificá la Steam Web API key en Ajustes.");
        }
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Steam Workshop respondió {(int)response.StatusCode} al buscar.");
        }
        string json = await response.Content.ReadAsStringAsync(cancellationToken);
        return ParseItems(json);
    }

    public static string WorkshopPageUrl(string id)
    {
        return $"https://steamcommunity.com/sharedfiles/filedetails/?id={Uri.EscapeDataString(id)}";
    }

    public static string WorkshopBrowseUrl(string query)
    {
        string baseUrl = "https://steamcommunity.com/workshop/browse/?appid=" + SteamAppId + "&browsesort=trend&section=readytouseitems";
        if (!string.IsNullOrWhiteSpace(query))
        {
            baseUrl += "&searchtext=" + Uri.EscapeDataString(query);
        }
        return baseUrl;
    }

    private static List<WorkshopItem> ParseItems(string json)
    {
        var items = new List<WorkshopItem>();
        using JsonDocument document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("response", out JsonElement response) || response.ValueKind != JsonValueKind.Object)
        {
            return items;
        }
        if (!TryGetArray(response, out JsonElement array, "publishedfiledetails", "details"))
        {
            return items;
        }
        foreach (JsonElement element in array.EnumerateArray())
        {
            var item = new WorkshopItem
            {
                Id = GetString(element, "publishedfileid", "id"),
                Title = WebUtility.HtmlDecode(GetString(element, "title")),
                Description = WebUtility.HtmlDecode(GetString(element, "short_description", "description")),
                PreviewUrl = GetString(element, "preview_url"),
                FileSize = GetLong(element, "file_size", "size"),
                TimeUpdated = GetLong(element, "time_updated"),
                Banned = GetBool(element, "banned")
            };
            if (string.IsNullOrWhiteSpace(item.Title))
            {
                item.Title = string.IsNullOrWhiteSpace(item.Id) ? "(sin título)" : $"Mod {item.Id}";
            }
            if (!string.IsNullOrWhiteSpace(item.Id))
            {
                items.Add(item);
            }
        }
        return items;
    }

    private static bool TryGetArray(JsonElement parent, out JsonElement array, params string[] names)
    {
        foreach (string name in names)
        {
            if (parent.TryGetProperty(name, out JsonElement candidate) && candidate.ValueKind == JsonValueKind.Array)
            {
                array = candidate;
                return true;
            }
        }
        array = default;
        return false;
    }

    private static string GetString(JsonElement element, params string[] names)
    {
        foreach (string name in names)
        {
            if (!element.TryGetProperty(name, out JsonElement value))
            {
                continue;
            }
            if (value.ValueKind == JsonValueKind.String)
            {
                return value.GetString() ?? "";
            }
            if (value.ValueKind == JsonValueKind.Number)
            {
                return value.GetRawText();
            }
        }
        return "";
    }

    private static long GetLong(JsonElement element, params string[] names)
    {
        string text = GetString(element, names);
        return long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out long value) ? value : 0;
    }

    private static bool GetBool(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out JsonElement value))
        {
            return false;
        }
        if (value.ValueKind == JsonValueKind.True)
        {
            return true;
        }
        if (value.ValueKind == JsonValueKind.String)
        {
            return string.Equals(value.GetString(), "true", StringComparison.OrdinalIgnoreCase) || value.GetString() == "1";
        }
        return value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int number) && number != 0;
    }
}
