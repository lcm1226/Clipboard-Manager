using System.Windows;
using ClipboardManager.Services;

namespace ClipboardManager;

public partial class App : Application
{
    private readonly bool startLiveSession;
    private TrayService? _tray;

    public App() : this(startLiveSession: true) { }

    internal App(bool startLiveSession) => this.startLiveSession = startLiveSession;

    protected override void OnStartup(StartupEventArgs e)
    {
        if (!startLiveSession) return;
        SingleInstanceGuard.Initialize();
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
