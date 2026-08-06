using System.Windows;
using ClipboardManager.Services;

namespace ClipboardManager;

public partial class App : Application
{
    private TrayService? _tray;
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var window = new MainWindow();
        MainWindow = window;
        _tray = new TrayService(window);
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        base.OnExit(e);
    }
}
