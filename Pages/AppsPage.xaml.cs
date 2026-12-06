using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using SplureOSForge.Core;

namespace SplureOSForge.Pages;

public partial class AppsPage : UserControl
{
    private readonly ObservableCollection<AppItem> _items = new();
    private bool _loaded;

    public AppsPage()
    {
        InitializeComponent();

        foreach (var a in Catalog.Apps) _items.Add(new AppItem(a));
        var view = new CollectionViewSource { Source = _items };
        view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(AppItem.Group)));
        AppList.ItemsSource = view.View;

        Loaded += async (_, _) =>
        {
            if (_loaded) return;
            _loaded = true;
            await RefreshAsync();
        };
    }

    private void SetBusy(bool busy)
    {
        RefreshButton.IsEnabled = InstallButton.IsEnabled = UninstallButton.IsEnabled = !busy;
        AppList.IsEnabled = !busy;
    }

    private void Log(string line)
    {
        LogBox.Visibility = Visibility.Visible;
        LogBox.AppendText(line + Environment.NewLine);
        LogBox.ScrollToEnd();
    }

    private async Task RefreshAsync()
    {
        SetBusy(true);
        StatusText.Text = "Checking winget...";
        try
        {
            if (!await WingetService.IsAvailableAsync())
            {
                StatusText.Text = "winget isn't available. Install \"App Installer\" from the Microsoft Store, then press Refresh.";
                InstallButton.IsEnabled = UninstallButton.IsEnabled = false;
                RefreshButton.IsEnabled = true;
                return;
            }

            StatusText.Text = "Reading installed apps...";
            var installed = await WingetService.GetInstalledIdsAsync();
            foreach (var i in _items) i.IsInstalled = installed.Contains(i.Entry.Id);
            StatusText.Text = $"{_items.Count(i => i.IsInstalled)} of {_items.Count} already installed.";
            SetBusy(false);
        }
        catch (Exception ex)
        {
            StatusText.Text = "Couldn't read installed apps: " + ex.Message;
            SetBusy(false);
        }
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await RefreshAsync();

    private async void Install_Click(object sender, RoutedEventArgs e) => await RunAsync(install: true);

    private async void Uninstall_Click(object sender, RoutedEventArgs e)
    {
        var picked = _items.Where(i => i.IsSelected && i.IsInstalled).ToList();
        if (picked.Count == 0) { StatusText.Text = "Select installed apps to uninstall."; return; }

        var ok = MessageBox.Show(Window.GetWindow(this)!,
            "Uninstall:\n\n" + string.Join("\n", picked.Select(p => "- " + p.Name)),
            "Splure OS Forge", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (ok == MessageBoxResult.Yes) await RunAsync(install: false);
    }

    private async Task RunAsync(bool install)
    {
        var picked = _items.Where(i => i.IsSelected && (install ? !i.IsInstalled : i.IsInstalled)).ToList();
        if (picked.Count == 0)
        {
            StatusText.Text = install ? "Nothing to install. Select apps that aren't installed yet." : "Nothing to uninstall.";
            return;
        }

        SetBusy(true);
        int done = 0, failed = 0;

        foreach (var app in picked)
        {
            StatusText.Text = $"{(install ? "Installing" : "Uninstalling")} {app.Name} ({done + failed + 1}/{picked.Count})...";
            app.Status = install ? "Installing..." : "Uninstalling...";
            Log($"> winget {(install ? "install" : "uninstall")} {app.Entry.Id}");

            try
            {
                var r = await Task.Run(() => install
                    ? WingetService.InstallAsync(app.Entry.Id)
                    : WingetService.UninstallAsync(app.Entry.Id));

                if (r.ExitCode == 0)
                {
                    done++;
                    app.IsInstalled = install;
                    app.IsSelected = false;
                    app.Status = install ? "Done" : "Removed";
                    Log("  ok");
                }
                else
                {
                    failed++;
                    app.Status = $"Failed (0x{r.ExitCode:X8})";
                    Log($"  failed 0x{r.ExitCode:X8}: {LastLine(r.Output)}");
                }
            }
            catch (Exception ex)
            {
                failed++;
                app.Status = "Failed";
                Log("  error: " + ex.Message);
            }
        }

        StatusText.Text = failed == 0 ? $"All {done} done." : $"{done} done, {failed} failed. See log.";
        SetBusy(false);
    }

    private static string LastLine(string s) =>
        s.Split('\n', StringSplitOptions.RemoveEmptyEntries).LastOrDefault()?.Trim() ?? "";
}
