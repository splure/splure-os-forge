using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using SplureOSForge.Core;

namespace SplureOSForge.Pages;

public partial class HomePage : UserControl
{
    public HomePage() => InitializeComponent();

    private void Explore_Click(object sender, RoutedEventArgs e) =>
        (Window.GetWindow(this) as MainWindow)?.NavigateTo(typeof(TweaksPage));

    private void Website_Click(object sender, RoutedEventArgs e) => Open("website");
    private void GitHub_Click(object sender, RoutedEventArgs e) => Open("github");
    private void Donate_Click(object sender, RoutedEventArgs e) => Open("donate");
    private void Discord_Click(object sender, RoutedEventArgs e) => Open("discord");

    private static void Open(string key)
    {
        var url = Read(key);
        if (string.IsNullOrWhiteSpace(url)) url = Read("website");
        if (string.IsNullOrWhiteSpace(url)) url = "https://splure.cc";
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
    }

    private static string? Read(string key)
    {
        try
        {
            var path = Path.Combine(Catalog.DataDir, "config.json");
            if (!File.Exists(path)) return null;
            using var doc = JsonDocument.Parse(File.ReadAllText(path),
                new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            return doc.RootElement.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        }
        catch { return null; }
    }
}
