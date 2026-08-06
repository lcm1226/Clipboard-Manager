using Forms = System.Windows.Forms;

namespace ClipboardManager.Services;

public sealed class TrayService : IDisposable
{
    private readonly System.Drawing.Icon trayIcon;
    private readonly Forms.NotifyIcon icon;

    public TrayService(MainWindow window)
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("열기", null, (_, _) => window.Dispatcher.Invoke(window.RestoreFromTray));
        menu.Items.Add("기록 일시정지/재개", null, (_, _) => window.Dispatcher.Invoke(window.TogglePause));
        menu.Items.Add("전체 기록 삭제", null, (_, _) => window.Dispatcher.Invoke(window.ClearAll));
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("종료", null, (_, _) => window.Dispatcher.Invoke(window.ExitApplication));

        trayIcon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath ?? string.Empty)
            ?? (System.Drawing.Icon)System.Drawing.SystemIcons.Application.Clone();
        icon = new Forms.NotifyIcon
        {
            Text = "Clipboard Manager",
            Icon = trayIcon,
            Visible = true,
            ContextMenuStrip = menu
        };
        icon.DoubleClick += (_, _) => window.Dispatcher.Invoke(window.RestoreFromTray);
    }

    public void Dispose()
    {
        icon.Visible = false;
        icon.Dispose();
        trayIcon.Dispose();
    }
}