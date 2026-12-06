using System;
using System.Globalization;
using System.Text.Json;
using Microsoft.Win32;

namespace SplureOSForge.Core;

public static class RegistryHelper
{
    private static (RegistryKey Root, string Sub) Split(string path)
    {
        var i = path.IndexOf('\\');
        var hive = (i < 0 ? path : path[..i]).ToUpperInvariant();
        var sub = i < 0 ? "" : path[(i + 1)..];

        var root = hive switch
        {
            "HKLM" or "HKEY_LOCAL_MACHINE" => RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64),
            "HKCU" or "HKEY_CURRENT_USER" => RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64),
            "HKCR" or "HKEY_CLASSES_ROOT" => RegistryKey.OpenBaseKey(RegistryHive.ClassesRoot, RegistryView.Registry64),
            "HKU" or "HKEY_USERS" => RegistryKey.OpenBaseKey(RegistryHive.Users, RegistryView.Registry64),
            _ => throw new ArgumentException($"Unknown registry hive in '{path}'"),
        };
        return (root, sub);
    }

    public static void SetValue(string path, string? name, string? kind, JsonElement? value)
    {
        if (value is null) throw new ArgumentException($"Registry value missing for {path}\\{name}");
        var (root, sub) = Split(path);
        using (root)
        using (var key = root.CreateSubKey(sub, true))
        {
            var v = value.Value;
            switch ((kind ?? "DWord").ToLowerInvariant())
            {
                case "dword":
                    key.SetValue(name ?? "", unchecked((int)ToUInt32(v)), RegistryValueKind.DWord);
                    break;
                case "qword":
                    key.SetValue(name ?? "", unchecked((long)ToUInt64(v)), RegistryValueKind.QWord);
                    break;
                case "expandstring":
                    key.SetValue(name ?? "", AsString(v), RegistryValueKind.ExpandString);
                    break;
                case "string":
                    key.SetValue(name ?? "", AsString(v), RegistryValueKind.String);
                    break;
                default:
                    throw new ArgumentException($"Unsupported registry kind '{kind}'");
            }
        }
    }

    public static void DeleteValue(string path, string? name)
    {
        var (root, sub) = Split(path);
        using (root)
        using (var key = root.OpenSubKey(sub, true))
            key?.DeleteValue(name ?? "", false);
    }

    public static void DeleteKey(string path)
    {
        var (root, sub) = Split(path);
        using (root)
            root.DeleteSubKeyTree(sub, false);
    }

    public static bool KeyExists(string path)
    {
        var (root, sub) = Split(path);
        using (root)
        using (var key = root.OpenSubKey(sub, false))
            return key is not null;
    }

    public static object? GetValue(string path, string? name)
    {
        var (root, sub) = Split(path);
        using (root)
        using (var key = root.OpenSubKey(sub, false))
            return key?.GetValue(name ?? "", null, RegistryValueOptions.DoNotExpandEnvironmentNames);
    }

    public static bool Matches(string path, string? name, JsonElement? expected)
    {
        var actual = GetValue(path, name);
        if (actual is null || expected is null) return false;
        var e = expected.Value;

        try
        {
            return actual switch
            {
                int i => unchecked((uint)i) == ToUInt32(e),
                long l => unchecked((ulong)l) == ToUInt64(e),
                string s => string.Equals(s, AsString(e), StringComparison.OrdinalIgnoreCase),
                _ => false,
            };
        }
        catch (FormatException) { return false; }
        catch (OverflowException) { return false; }
    }

    private static string AsString(JsonElement e) =>
        e.ValueKind == JsonValueKind.String ? e.GetString() ?? "" : e.GetRawText();

    private static uint ToUInt32(JsonElement e)
    {
        if (e.ValueKind == JsonValueKind.Number)
        {
            if (e.TryGetUInt32(out var u)) return u;
            if (e.TryGetInt64(out var l)) return unchecked((uint)l);
        }
        return unchecked((uint)ParseHexOrDec(AsString(e)));
    }

    private static ulong ToUInt64(JsonElement e)
    {
        if (e.ValueKind == JsonValueKind.Number)
        {
            if (e.TryGetUInt64(out var u)) return u;
            if (e.TryGetInt64(out var l)) return unchecked((ulong)l);
        }
        return ParseHexOrDec(AsString(e));
    }

    private static ulong ParseHexOrDec(string s)
    {
        s = s.Trim();
        if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            return ulong.Parse(s[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        if (s.StartsWith('-'))
            return unchecked((ulong)long.Parse(s, CultureInfo.InvariantCulture));
        return ulong.Parse(s, CultureInfo.InvariantCulture);
    }
}
