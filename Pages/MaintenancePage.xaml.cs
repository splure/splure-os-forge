using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using SplureOSForge.Core;

namespace SplureOSForge.Pages;

public partial class MaintenancePage : UserControl
{
    private string? _downloadUrl;

    public MaintenancePage()
    {
        InitializeComponent();
        VersionText.Text = $"{Catalog.Config.BrandName} OS Forge v{UpdateService.CurrentVersion.ToString(3)}";
        if (string.IsNullOrWhiteSpace(Catalog.Config.UpdateRepo))
        {
            UpdateText.Text = "Update checks are off (no \"updateRepo\" set in Data\\config.json).";
            CheckButton.IsEnabled = false;
        }
    }

    private void Log(string line)
    {
        Dispatcher.Invoke(() =>
        {
            LogBox.Visibility = Visibility.Visible;
            LogBox.AppendText($"[{DateTime.Now:HH:mm:ss}] {line}{Environment.NewLine}");
            LogBox.ScrollToEnd();
        });
    }

    private async void Check_Click(object sender, RoutedEventArgs e)
    {
        CheckButton.IsEnabled = false;
        UpdateText.Text = "Checking...";
        try
        {
            var latest = await UpdateService.GetLatestAsync();
            if (latest is null)
            {
                UpdateText.Text = "No update source configured.";
            }
            else if (UpdateService.IsNewer(latest.Version))
            {
                _downloadUrl = latest.Url;
                UpdateText.Text = $"{latest.Tag} is available.";
                DownloadButton.Visibility = Visibility.Visible;
            }
            else
            {
                UpdateText.Text = "You're on the latest version.";
            }
        }
        catch (Exception ex)
        {
            UpdateText.Text = "Couldn't check: " + ex.Message;
        }
        finally
        {
            CheckButton.IsEnabled = true;
        }
    }

    private void Download_Click(object sender, RoutedEventArgs e)
    {
        if (_downloadUrl is null) return;
        Process.Start(new ProcessStartInfo(_downloadUrl) { UseShellExecute = true });
    }

    private async void Reapply_Click(object sender, RoutedEventArgs e)
    {
        ReapplyButton.IsEnabled = false;
        try
        {
            var defaults = Catalog.Tweaks.Where(t => t.Default).ToList();
            Log($"Checking {defaults.Count} default tweaks...");

            var states = await Task.WhenAll(defaults.Select(t => Task.Run(() => TweakEngine.DetectAsync(t))));
            var missing = defaults.Where((t, i) => !states[i]).ToList();

            if (missing.Count == 0)
            {
                Log("Everything is already applied.");
                return;
            }

            int ok = 0;
            bool explorer = false, restart = false;
            foreach (var t in missing)
            {
                try
                {

                    var copy = t.RestartExplorer;
                    t.RestartExplorer = false;
                    try { await Task.Run(() => TweakEngine.SetAsync(t, true, Log)); }
                    finally { t.RestartExplorer = copy; }

                    explorer |= t.RestartExplorer;
                    restart |= t.RequiresRestart;
                    ok++;
                }
                catch (Exception ex)
                {
                    Log($"  failed: {t.Name}: {ex.Message}");
                }
            }

            if (explorer) { Log("Restarting Explorer..."); await TweakEngine.RestartExplorerAsync(); }
            Log($"Reapplied {ok} of {missing.Count}.{(restart ? " Restart your PC to finish." : "")}");
        }
        finally
        {
            ReapplyButton.IsEnabled = true;
        }
    }

    private async void Restore_Click(object sender, RoutedEventArgs e)
    {
        RestoreButton.IsEnabled = false;
        Log("Creating restore point...");
        try
        {

            const string script =
                "Set-ItemProperty -Path 'HKLM:\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\SystemRestore' -Name SystemRestorePointCreationFrequency -Value 0 -Type DWord; " +
                "Enable-ComputerRestore -Drive \"$env:SystemDrive\\\"; " +
                "Checkpoint-Computer -Description 'Splure OS Forge' -RestorePointType MODIFY_SETTINGS";
            var r = await Task.Run(() => ProcessRunner.PowerShellAsync(script));
            Log(r.ExitCode == 0 ? "Restore point created." : "Failed: " + r.Output);
        }
        catch (Exception ex)
        {
            Log("Failed: " + ex.Message);
        }
        finally
        {
            RestoreButton.IsEnabled = true;
        }
    }

    private async void Explorer_Click(object sender, RoutedEventArgs e)
    {
        ExplorerButton.IsEnabled = false;
        Log("Restarting Explorer...");
        await TweakEngine.RestartExplorerAsync();
        ExplorerButton.IsEnabled = true;
    }
}
