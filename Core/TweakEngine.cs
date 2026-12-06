using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace SplureOSForge.Core;

public static class TweakEngine
{

    public static async Task<bool> DetectAsync(TweakDefinition t)
    {
        if (t.Detect.Count == 0) return false;
        foreach (var rule in t.Detect)
        {
            try
            {
                if (!await MatchAsync(rule)) return false;
            }
            catch
            {
                return false;
            }
        }
        return true;
    }

    public static async Task SetAsync(TweakDefinition t, bool on, Action<string>? log = null)
    {
        if (!on && !t.CanRevert) throw new InvalidOperationException($"'{t.Name}' can't be reverted from here.");

        var actions = on ? t.Apply : t.Revert;
        log?.Invoke($"{(on ? "Applying" : "Reverting")}: {t.Name}");
        await RunActionsAsync(actions, log);

        if (t.RestartExplorer) await RestartExplorerAsync();
    }

    public static async Task RunActionsAsync(IEnumerable<TweakAction> actions, Action<string>? log = null)
    {
        foreach (var a in actions)
        {
            switch (a.Type.ToLowerInvariant())
            {
                case "registry":
                    RegistryHelper.SetValue(Need(a.Path, "path"), a.Name, a.Kind, a.Value);
                    break;

                case "registrydelete":
                    RegistryHelper.DeleteValue(Need(a.Path, "path"), a.Name);
                    break;

                case "registrydeletekey":
                    RegistryHelper.DeleteKey(Need(a.Path, "path"));
                    break;

                case "service":
                    SetServiceStart(Need(a.Name, "name"), a.Start ?? throw new ArgumentException("service action needs 'start'"));
                    break;

                case "cmd":
                {
                    var r = await ProcessRunner.CmdAsync(Need(a.Command, "command"));
                    if (!string.IsNullOrWhiteSpace(r.Output)) log?.Invoke(r.Output);
                    break;
                }

                case "powershell":
                {
                    var r = await ProcessRunner.PowerShellAsync(Need(a.Command, "command"));
                    if (!string.IsNullOrWhiteSpace(r.Output)) log?.Invoke(r.Output);
                    if (r.ExitCode != 0) throw new Exception($"PowerShell failed ({r.ExitCode}): {Trim(r.Output)}");
                    break;
                }

                default:
                    throw new ArgumentException($"Unknown action type '{a.Type}'");
            }
        }
    }

    public static async Task RestartExplorerAsync()
    {
        foreach (var p in Process.GetProcessesByName("explorer"))
        {
            try { p.Kill(); } catch { }
            p.Dispose();
        }

        await Task.Delay(2500);
        if (Process.GetProcessesByName("explorer").Length == 0)
            Process.Start(new ProcessStartInfo("explorer.exe") { UseShellExecute = true });
    }

    private static async Task<bool> MatchAsync(DetectRule r)
    {
        switch (r.Type.ToLowerInvariant())
        {
            case "registry":
                return RegistryHelper.Matches(Need(r.Path, "path"), r.Name, r.Value);
            case "registrymissing":
                return RegistryHelper.GetValue(Need(r.Path, "path"), r.Name) is null;
            case "registrykeyexists":
                return RegistryHelper.KeyExists(Need(r.Path, "path"));
            case "registrykeymissing":
                return !RegistryHelper.KeyExists(Need(r.Path, "path"));
            case "service":
            {
                var path = $@"HKLM\SYSTEM\CurrentControlSet\Services\{Need(r.Name, "name")}";
                if (!RegistryHelper.KeyExists(path)) return true;
                return RegistryHelper.GetValue(path, "Start") is int start && start == r.Start;
            }
            case "fileexists":
                return PathExists(Need(r.Path, "path"));
            case "filemissing":
                return !PathExists(Need(r.Path, "path"));
            case "powershell":
            {
                var res = await ProcessRunner.PowerShellAsync(Need(r.Command, "command"));
                var last = res.Output.Split('\n').LastOrDefault()?.Trim() ?? "";
                return last.Equals("True", StringComparison.OrdinalIgnoreCase);
            }
            default:
                return false;
        }
    }

    private static void SetServiceStart(string service, int start)
    {
        var path = $@"HKLM\SYSTEM\CurrentControlSet\Services\{service}";
        if (!RegistryHelper.KeyExists(path)) return;
        using var doc = JsonDocument.Parse(start.ToString());
        RegistryHelper.SetValue(path, "Start", "DWord", doc.RootElement.Clone());
    }

    private static bool PathExists(string path)
    {
        var p = Environment.ExpandEnvironmentVariables(path);
        return File.Exists(p) || Directory.Exists(p);
    }

    private static string Need(string? value, string field) =>
        string.IsNullOrWhiteSpace(value) ? throw new ArgumentException($"Missing '{field}'") : value;

    private static string Trim(string s) => s.Length > 300 ? s[..300] + "..." : s;
}
