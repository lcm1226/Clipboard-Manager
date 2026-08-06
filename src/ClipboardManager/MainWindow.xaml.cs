using System.Collections.ObjectModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using ClipboardManager.Core;
using ClipboardManager.Services;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace ClipboardManager;

public partial class MainWindow : Window
{
    private static readonly IntPtr HwndTop = IntPtr.Zero;
    private static readonly IntPtr HwndBottom = new(1);
    private static readonly IntPtr HwndTopMost = new(-1);
    private static readonly IntPtr HwndNoTopMost = new(-2);
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoActivate = 0x0010;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hwnd);

    private readonly ClipboardHistory history = new();
    private readonly HistoryStore store = new();
    private readonly AppSettings settings;
    private readonly ClipboardWatcher watcher;
    private readonly ObservableCollection<ClipboardEntry> texts = [];
    private readonly ObservableCollection<ClipboardEntry> media = [];
    private bool allowClose;

    public MainWindow()
    {
        InitializeComponent();
        settings = SettingsService.Load();
        settings.WindowLevel ??= settings.Topmost ? Services.WindowLevel.Top : Services.WindowLevel.Normal;
        Width = Math.Max(MinWidth, settings.Width);
        Height = Math.Max(MinHeight, settings.Height);
        history.Replace(store.Load());
        TextList.ItemsSource = texts;
        MediaList.ItemsSource = media;
        watcher = new ClipboardWatcher(this) { IsPaused = settings.CapturePaused };
        watcher.Captured += entry => { history.Add(entry); Persist(); };
        Loaded += (_, _) => { ApplySavedPosition(); Refresh(); UpdatePause(); ApplyWindowLevel(); };
        Activated += (_, _) => { if (settings.WindowLevel == Services.WindowLevel.Bottom) Dispatcher.BeginInvoke(ApplyWindowLevel); };
        SizeChanged += (_, _) => { if (IsLoaded) { if (settings.Dock != DockMode.Free) ApplyDock(); SaveState(); } };
        Closing += (_, e) => { if (!allowClose) { e.Cancel = true; Hide(); } else SaveState(); };
        AddHandler(Mouse.PreviewMouseDownEvent, new MouseButtonEventHandler(Window_PreviewMouseDown), true);
    }

    private void Refresh()
    {
        texts.Clear(); foreach (var entry in history.TextEntries) texts.Add(entry);
        media.Clear(); foreach (var entry in history.MediaEntries) media.Add(entry);
        EmptyText.Visibility = ((TextTab.IsChecked == true ? texts.Count : media.Count) == 0) ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Persist() { store.Save(history.Entries); Refresh(); }

    private void Entry_Click(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source && FindVisualParent<Button>(source) is not null) return;
        if ((sender as FrameworkElement)?.DataContext is ClipboardEntry entry && !entry.IsMissing) watcher.Copy(entry);
    }

    private void Pin_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if ((sender as Button)?.Tag is not ClipboardEntry entry) return;
        if (!history.TryTogglePin(entry.Id, out _))
        {
            System.Windows.MessageBox.Show(this, "고정 항목은 최대 8개까지 사용할 수 있습니다.", "Clipboard Manager", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        Persist();
    }

    private static T? FindVisualParent<T>(DependencyObject child) where T : DependencyObject
    {
        var parent = VisualTreeHelper.GetParent(child);
        while (parent is not null)
        {
            if (parent is T match) return match;
            parent = VisualTreeHelper.GetParent(parent);
        }
        return null;
    }
    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if ((sender as Button)?.Tag is ClipboardEntry entry && history.Remove(entry.Id)) Persist();
    }

    private void Tab_Checked(object sender, RoutedEventArgs e)
    {
        if (TextList is null || MediaList is null || EmptyText is null || TextTab is null || MediaTab is null) return;
        TextList.Visibility = TextTab.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        MediaList.Visibility = MediaTab.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        Refresh();
    }

    private void LongTextToolTip_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (sender is not System.Windows.Controls.ToolTip toolTip) return;
        var scrollViewer = FindVisualChild<ScrollViewer>(toolTip);
        if (scrollViewer is null) return;
        scrollViewer.ScrollToVerticalOffset(scrollViewer.VerticalOffset - e.Delta / 3.0);
        e.Handled = true;
    }

    private static T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is T match) return match;
            var nested = FindVisualChild<T>(child);
            if (nested is not null) return nested;
        }
        return null;
    }
    private void Pause_Click(object sender, RoutedEventArgs e) => TogglePause();

    public void TogglePause()
    {
        watcher.IsPaused = !watcher.IsPaused;
        settings.CapturePaused = watcher.IsPaused;
        UpdatePause();
        SettingsService.Save(settings);
    }

    private void UpdatePause()
    {
        StatusText.Text = watcher.IsPaused ? "클립보드 감시 일시정지" : "클립보드 감시 중";
        StatusDot.Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString(watcher.IsPaused ? "#E4B363" : "#8ED081"));
        PauseGlyph.Data = Geometry.Parse(watcher.IsPaused ? "M3,2 L15,9 L3,16 Z" : "M3,2 H7 V16 H3 Z M11,2 H15 V16 H11 Z");
        PauseButton.ToolTip = watcher.IsPaused ? "클립보드 감시 재개" : "클립보드 감시 일시정지";
    }

    private void Window_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (settings.WindowLevel != Services.WindowLevel.Normal) return;
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero) return;
        SetWindowPos(handle, HwndTop, 0, 0, 0, 0, SwpNoMove | SwpNoSize);
        SetForegroundWindow(handle);
        Activate();
        Focus();
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2) return;
        settings.Dock = DockMode.Free;
        DragMove();
        SaveState();
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => Hide();
    private void Close_Click(object sender, RoutedEventArgs e) => Hide();

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu();
        Add(menu, "왼쪽에 고정", () => { settings.Dock = DockMode.Left; ApplyDock(); SaveState(); });
        Add(menu, "오른쪽에 고정", () => { settings.Dock = DockMode.Right; ApplyDock(); SaveState(); });
        Add(menu, "고정 해제", () => { settings.Dock = DockMode.Free; SaveState(); });
        menu.Items.Add(new Separator());
        foreach (var screen in Forms.Screen.AllScreens)
        {
            var captured = screen;
            Add(menu, $"모니터: {screen.DeviceName}{(screen.Primary ? " (주)" : "")}", () => { settings.MonitorDevice = captured.DeviceName; ApplyDock(); SaveState(); }, settings.MonitorDevice == screen.DeviceName);
        }
        menu.Items.Add(new Separator());
        Add(menu, "항상 위", () => SetWindowLevel(Services.WindowLevel.Top), settings.WindowLevel == Services.WindowLevel.Top);
        Add(menu, "일반", () => SetWindowLevel(Services.WindowLevel.Normal), settings.WindowLevel == Services.WindowLevel.Normal);
        Add(menu, "항상 아래", () => SetWindowLevel(Services.WindowLevel.Bottom), settings.WindowLevel == Services.WindowLevel.Bottom);
        Add(menu, "Windows 시작 시 실행", ToggleStartup, settings.StartWithWindows);
        Add(menu, "현재 탭 기록 삭제", () => { history.ClearCategory(TextTab.IsChecked == true); Persist(); });
        Add(menu, "전체 기록 삭제", ClearAll);
        menu.PlacementTarget = sender as Button;
        menu.IsOpen = true;
    }

    private static void Add(ContextMenu menu, string text, Action action, bool check = false)
    {
        var item = new MenuItem { Header = text, IsCheckable = check, IsChecked = check };
        item.Click += (_, _) => action();
        menu.Items.Add(item);
    }

    private void SetWindowLevel(Services.WindowLevel level)
    {
        settings.WindowLevel = level;
        settings.Topmost = level == Services.WindowLevel.Top;
        ApplyWindowLevel();
        SettingsService.Save(settings);
    }

    private void ApplyWindowLevel()
    {
        var level = settings.WindowLevel ?? Services.WindowLevel.Top;
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero) return;
        switch (level)
        {
            case Services.WindowLevel.Top:
                Topmost = true;
                SetWindowPos(handle, HwndTopMost, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoActivate);
                break;
            case Services.WindowLevel.Normal:
                Topmost = false;
                SetWindowPos(handle, HwndNoTopMost, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoActivate);
                SetWindowPos(handle, HwndTop, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoActivate);
                break;
            case Services.WindowLevel.Bottom:
                Topmost = false;
                SetWindowPos(handle, HwndNoTopMost, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoActivate);
                SetWindowPos(handle, HwndBottom, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoActivate);
                break;
        }
    }

    public void ClearAll() { history.Clear(); store.Delete(); Refresh(); }

    private void ToggleStartup()
    {
        settings.StartWithWindows = !settings.StartWithWindows;
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true);
        if (settings.StartWithWindows) key?.SetValue("ClipboardManager", $"\"{Environment.ProcessPath}\"");
        else key?.DeleteValue("ClipboardManager", false);
        SettingsService.Save(settings);
    }

    private Forms.Screen Selected() => Forms.Screen.AllScreens.FirstOrDefault(x => x.DeviceName == settings.MonitorDevice) ?? Forms.Screen.PrimaryScreen ?? Forms.Screen.AllScreens[0];

    private void ApplySavedPosition()
    {
        if (settings.Dock != DockMode.Free) { ApplyDock(); return; }
        if (!double.IsNaN(settings.Left) && !double.IsNaN(settings.Top)) { Left = settings.Left; Top = settings.Top; }
        EnsureVisible();
    }

    private void ApplyDock()
    {
        var area = Selected().WorkingArea;
        var dpi = VisualTreeHelper.GetDpi(this);
        Top = area.Top / dpi.DpiScaleY;
        Left = (settings.Dock == DockMode.Left ? area.Left : area.Right - Width * dpi.DpiScaleX) / dpi.DpiScaleX;
    }

    private void EnsureVisible()
    {
        var dpi = VisualTreeHelper.GetDpi(this);
        var rect = new System.Drawing.Rectangle((int)(Left * dpi.DpiScaleX), (int)(Top * dpi.DpiScaleY), 50, 50);
        if (!Forms.Screen.AllScreens.Any(x => x.WorkingArea.IntersectsWith(rect)))
        {
            var area = Forms.Screen.PrimaryScreen!.WorkingArea;
            Left = area.Left / dpi.DpiScaleX;
            Top = area.Top / dpi.DpiScaleY;
        }
    }

    private void SaveState()
    {
        settings.Width = Width; settings.Height = Height; settings.Left = Left; settings.Top = Top;
        SettingsService.Save(settings);
    }

    public void RestoreFromTray() { Show(); WindowState = WindowState.Normal; Activate(); ApplyWindowLevel(); }
    public void ExitApplication() { allowClose = true; watcher.Dispose(); Close(); Application.Current.Shutdown(); }
}