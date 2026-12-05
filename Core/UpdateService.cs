using System;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;

namespace SplureToolkit.Core;

public sealed record ReleaseInfo(Version Version, string Tag, string Url);

public static class UpdateService
{
    public static Version CurrentVersion =>
        Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0, 0);

    public static async Task<ReleaseInfo?> GetLatestAsync()
    {
        var repo = Catalog.Config.UpdateRepo?.Trim();
        if (string.IsNullOrEmpty(repo)) return null;

        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("SplureToolkit/" + CurrentVersion.ToString(3));
        http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");

        var json = await http.GetStringAsync($"https://api.github.com/repos/{repo}/releases/latest");
        using var doc = JsonDocument.Parse(json);
        var tag = doc.RootElement.GetProperty("tag_name").GetString() ?? "";
        var url = doc.RootElement.GetProperty("html_url").GetString() ?? $"https://github.com/{repo}/releases";

        if (!Version.TryParse(tag.TrimStart('v', 'V'), out var v))
            throw new FormatException($"Release tag '{tag}' isn't a version like v1.2.0");

        return new ReleaseInfo(v, tag, url);
    }

    public static bool IsNewer(Version remote)
    {
        static Version Norm(Version x) => new(x.Major, x.Minor, Math.Max(x.Build, 0));
        return Norm(remote) > Norm(CurrentVersion);
    }
}
