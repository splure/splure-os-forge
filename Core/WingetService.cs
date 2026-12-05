using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;

namespace SplureToolkit.Core;

public static class WingetService
{

    private static readonly HashSet<int> OkCodes = new()
    {
        0,
        unchecked((int)0x8A15002B),
        unchecked((int)0x8A150061),
    };

    public static async Task<bool> IsAvailableAsync()
    {
        try
        {
            var r = await ProcessRunner.RunAsync("winget", "--version");
            return r.ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }

    public static async Task<HashSet<string>> GetInstalledIdsAsync()
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var tmp = Path.Combine(Path.GetTempPath(), $"splure-winget-{Guid.NewGuid():N}.json");
        try
        {
            await ProcessRunner.RunAsync("winget",
                $"export -o \"{tmp}\" --accept-source-agreements --disable-interactivity");
            if (!File.Exists(tmp)) return ids;

            using var doc = JsonDocument.Parse(await File.ReadAllTextAsync(tmp));
            if (!doc.RootElement.TryGetProperty("Sources", out var sources)) return ids;

            foreach (var src in sources.EnumerateArray())
            {
                if (!src.TryGetProperty("Packages", out var pkgs)) continue;
                foreach (var pkg in pkgs.EnumerateArray())
                    if (pkg.TryGetProperty("PackageIdentifier", out var id) && id.GetString() is { } s)
                        ids.Add(s);
            }
        }
        finally
        {
            try { File.Delete(tmp); } catch { }
        }
        return ids;
    }

    public static async Task<RunResult> InstallAsync(string id)
    {
        var r = await ProcessRunner.RunAsync("winget",
            $"install --id {id} -e --silent --accept-package-agreements --accept-source-agreements --disable-interactivity");
        return r with { ExitCode = OkCodes.Contains(r.ExitCode) ? 0 : r.ExitCode };
    }

    public static async Task<RunResult> UninstallAsync(string id)
    {
        var r = await ProcessRunner.RunAsync("winget",
            $"uninstall --id {id} -e --silent --accept-source-agreements --disable-interactivity");
        return r with { ExitCode = OkCodes.Contains(r.ExitCode) ? 0 : r.ExitCode };
    }
}
