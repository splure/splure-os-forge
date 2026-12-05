using System;
using System.Windows;
using System.Windows.Threading;
using SplureToolkit.Core;

namespace SplureToolkit;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += OnUnhandled;

        try
        {
            Catalog.Load();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Couldn't load the toolkit catalog from:\n{Catalog.DataDir}\n\n{ex.Message}",
                "Splure Toolkit", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        ThemeManager.Init();
        DiscordRpc.Init();

        base.OnStartup(e);
        MainWindow = new MainWindow();
        MainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        DiscordRpc.Shutdown();
        base.OnExit(e);
    }

    private static void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show(e.Exception.Message, "Splure Toolkit: unexpected error",
            MessageBoxButton.OK, MessageBoxImage.Warning);
        e.Handled = true;
    }
}
