using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using SplureOSForge.Core;

namespace SplureOSForge.Pages;

public partial class TweakPage : UserControl
{
    private readonly ObservableCollection<TweakItem> _items = new();
    private bool _loaded;

    public TweakPage(string category, string title, string subtitle)
    {
        InitializeComponent();
        TitleText.Text = title;
        SubtitleText.Text = subtitle;

        foreach (var t in Catalog.Tweaks.Where(t => t.Category.Equals(category, StringComparison.OrdinalIgnoreCase)))
            _items.Add(new TweakItem(t));

        var view = new CollectionViewSource { Source = _items };
        view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(TweakItem.Group)));
        TweakList.ItemsSource = view.View;

        Loaded += async (_, _) =>
        {
            if (_loaded) return;
            _loaded = true;
            await RefreshAsync();
        };
    }

    private async Task RefreshAsync()
    {
        StatusText.Text = "Checking what's applied...";
        foreach (var i in _items) i.IsBusy = true;

        await Task.WhenAll(_items.Select(async item =>
        {
            item.IsOn = await Task.Run(() => TweakEngine.DetectAsync(item.Def));
            item.IsBusy = false;
        }));

        var on = _items.Count(i => i.IsOn);
        StatusText.Text = $"{on} of {_items.Count} applied.";
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await RefreshAsync();

    private async void Toggle_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: TweakItem item }) return;
        var want = item.IsOn;

        if (want && item.HasWarning)
        {
            var ok = MessageBox.Show(Window.GetWindow(this)!, $"{item.Warning}\n\nApply \"{item.Name}\"?",
                "Splure OS Forge", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (ok != MessageBoxResult.Yes) { item.IsOn = !want; return; }
        }
        if (want && item.OneWay)
        {
            var ok = MessageBox.Show(Window.GetWindow(this)!, $"\"{item.Name}\" can't be switched back off from the toolkit. Continue?",
                "Splure OS Forge", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (ok != MessageBoxResult.Yes) { item.IsOn = !want; return; }
        }

        item.IsBusy = true;
        StatusText.Text = $"{(want ? "Applying" : "Reverting")} {item.Name}...";
        try
        {
            await Task.Run(() => TweakEngine.SetAsync(item.Def, want));

            if (item.Def.Detect.Count > 0)
                item.IsOn = await Task.Run(() => TweakEngine.DetectAsync(item.Def));

            StatusText.Text = item.IsOn == want
                ? $"{(want ? "Applied" : "Reverted")}: {item.Name}"
                : $"{item.Name} ran, but the change didn't stick. Windows may be blocking it on this build.";

            if (item.Def.RequiresRestart) RestartBanner.Visibility = Visibility.Visible;
        }
        catch (Exception ex)
        {
            item.IsOn = await Task.Run(() => TweakEngine.DetectAsync(item.Def));
            StatusText.Text = $"Failed: {item.Name}: {ex.Message}";
        }
        finally
        {
            item.IsBusy = false;
        }
    }
}
