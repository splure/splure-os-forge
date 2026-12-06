using System;
using System.IO;
using System.Text.Json;
using System.Windows.Media;
using Microsoft.Win32;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace SplureOSForge.Core;

public static class ThemeManager
{
    private const string RegPath = @"Software\Splure\Toolkit";
    private const string RegOff = "ChristmasThemeOff";

    private static readonly Color SiteBlue = Color.FromRgb(0x5B, 0xA2, 0xD9);
    private static readonly Color XmasRed = Color.FromRgb(0xE5, 0x48, 0x4D);

    public static bool InSeason { get; private set; }
    public static bool ChristmasOn { get; private set; }
    public static event Action? Changed;

    public static void Init()
    {
        InSeason = ReadSeason();
        ChristmasOn = InSeason && !ReadOff();
        ApplicationThemeManager.Apply(ApplicationTheme.Dark, WindowBackdropType.Mica, updateAccent: false);
        ApplyAccent();
    }

    public static void SetChristmas(bool on)
    {
        if (!InSeason || on == ChristmasOn) return;
        ChristmasOn = on;
        WriteOff(!on);
        ApplyAccent();
        Changed?.Invoke();
    }

    private static void ApplyAccent()
    {
        var c = ChristmasOn ? XmasRed : SiteBlue;

        ApplicationAccentColorManager.Apply(c, c, Lighten(c, 0.12), Lighten(c, 0.24));
    }

    private static Color Lighten(Color c, double t) => Color.FromRgb(
        (byte)(c.R + (255 - c.R) * t), (byte)(c.G + (255 - c.G) * t), (byte)(c.B + (255 - c.B) * t));

    private static bool ReadSeason()
    {
        string start = "12-01", end = "12-31";
        var force = false;
        try
        {
            var path = Path.Combine(Catalog.DataDir, "config.json");
            if (File.Exists(path))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(path),
                    new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
                var root = doc.RootElement;
                if (root.TryGetProperty("christmasStart", out var s) && s.ValueKind == JsonValueKind.String) start = s.GetString()!;
                if (root.TryGetProperty("christmasEnd", out var e) && e.ValueKind == JsonValueKind.String) end = e.GetString()!;
                if (root.TryGetProperty("christmasForce", out var f) && f.ValueKind is JsonValueKind.True) force = true;
            }
        }
        catch { }

        if (force) return true;
        var today = DateTime.Now.Month * 100 + DateTime.Now.Day;
        int s0 = ParseMD(start, 1201), e0 = ParseMD(end, 1231);
        return s0 <= e0 ? today >= s0 && today <= e0 : today >= s0 || today <= e0;
    }

    private static int ParseMD(string v, int fallback)
    {
        var p = v.Split('-');
        return p.Length == 2 && int.TryParse(p[0], out var m) && int.TryParse(p[1], out var d) ? m * 100 + d : fallback;
    }

    private static bool ReadOff()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RegPath);
            return key?.GetValue(RegOff) is int v && v == 1;
        }
        catch { return false; }
    }

    private static void WriteOff(bool off)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RegPath);
            key.SetValue(RegOff, off ? 1 : 0, RegistryValueKind.DWord);
        }
        catch { }
    }
}
