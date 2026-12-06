using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SplureOSForge.Core;
using SplureOSForge.Pages;
using Ui = Wpf.Ui.Controls;

namespace SplureOSForge;

public partial class MainWindow : Ui.FluentWindow
{
    private static readonly ImageSource LogoNormal = Img("splure.png");
    private static readonly ImageSource LogoXmas = Img("xmas-icon.png");

    private static readonly ImageSource IconXmas =
        BitmapFrame.Create(new Uri("pack://application:,,,/Assets/xmas-icon.ico", UriKind.Absolute));
    private readonly ImageSource? _normalIcon;

    public MainWindow()
    {
        InitializeComponent();
        VersionText.Text = $"v{UpdateService.CurrentVersion.ToString(3)}";
        _normalIcon = Icon;

        StateChanged += (_, _) => UpdateSnow();
        ThemeManager.Changed += ApplyTheme;
        Closed += (_, _) => { ThemeManager.Changed -= ApplyTheme; Snow.Running = false; };
        Loaded += (_, _) => RootNavigation.Navigate(typeof(HomePage));
        RootNavigation.Navigated += (_, args) => DiscordRpc.SetPage(PresenceFor(args.Page));

        ApplyTheme();
    }

    public void NavigateTo(Type page) => RootNavigation.Navigate(page);

    private void XmasSwitch_Click(object sender, RoutedEventArgs e) =>
        ThemeManager.SetChristmas(XmasSwitch.IsChecked == true);

    private void ApplyTheme()
    {
        var on = ThemeManager.ChristmasOn;
        XmasRow.Visibility = ThemeManager.InSeason ? Visibility.Visible : Visibility.Collapsed;
        XmasSwitch.IsChecked = on;
        AppTitleBar.Icon = new Ui.ImageIcon { Source = on ? LogoXmas : LogoNormal };
        Icon = on ? IconXmas : _normalIcon;
        BrandLogo.Source = on ? LogoXmas : LogoNormal;
        BrandCc.Foreground = new SolidColorBrush(on ? Color.FromRgb(0x4F, 0xAE, 0x7C) : Color.FromRgb(0x5B, 0xA2, 0xD9));
        BgPhoto.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        UpdateSnow();
    }

    private void UpdateSnow() =>
        Snow.Running = ThemeManager.ChristmasOn && WindowState != WindowState.Minimized;

    private static string PresenceFor(object? page) => page switch
    {
        HomePage => "On the home screen",
        TweaksPage => "Applying performance tweaks",
        DebloatPage => "Debloating Windows",
        CustomizePage => "Customizing Windows",
        AppsPage => "Installing apps",
        MaintenancePage => "Running maintenance",
        _ => "Optimizing Windows",
    };

    private static ImageSource Img(string file)
    {
        var bmp = new BitmapImage();
        bmp.BeginInit();
        bmp.UriSource = new Uri($"pack://application:,,,/Assets/{file}", UriKind.Absolute);
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.EndInit();
        bmp.Freeze();
        return bmp;
    }
}
