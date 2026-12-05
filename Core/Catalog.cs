using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace SplureToolkit.Core;

public static class Catalog
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static string DataDir => Path.Combine(AppContext.BaseDirectory, "Data");

    public static List<TweakDefinition> Tweaks { get; private set; } = new();
    public static List<AppEntry> Apps { get; private set; } = new();
    public static ToolkitConfig Config { get; private set; } = new();

    public static void Load()
    {
        Tweaks = Read<List<TweakDefinition>>("tweaks.json") ?? new();
        Apps = Read<List<AppEntry>>("apps.json") ?? new();
        Config = Read<ToolkitConfig>("config.json") ?? new();

        var dupes = Tweaks.GroupBy(t => t.Id, StringComparer.OrdinalIgnoreCase)
                          .Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        if (dupes.Count > 0)
            throw new InvalidDataException("Duplicate tweak ids: " + string.Join(", ", dupes));
    }

    private static T? Read<T>(string file)
    {
        var path = Path.Combine(DataDir, file);
        if (!File.Exists(path)) throw new FileNotFoundException($"Missing {file}", path);
        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"{file}: {ex.Message}", ex);
        }
    }
}
