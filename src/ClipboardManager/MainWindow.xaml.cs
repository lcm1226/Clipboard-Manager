using System.Collections.ObjectModel;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using ClipboardManager.Core;
using ClipboardManager.Services;
using Microsoft.Win32;
using Forms = System.Windows.Forms;
using ContextMenu = System.Windows.Controls.ContextMenu;
using MenuItem = System.Windows.Controls.MenuItem;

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
    private readonly HistoryStore store;
    private readonly SettingsService settingsStore;
    private readonly AppSettings settings;
    private readonly ClipboardWatcher watcher;
    private readonly ObservableCollection<ClipRow> rows = [];
    private bool allowClose;

    public MainWindow() : this(new SettingsService(SettingsService.DefaultDirectory), monitorClipboard: true) { }

    internal MainWindow(SettingsService settingsStore, bool monitorClipboard)
    {
        InitializeComponent();
        this.settingsStore = settingsStore;
        store = new HistoryStore(settingsStore.DataDirectory);
        settings = settingsStore.Load();
        settings.WindowLevel ??= settings.Topmost ? Services.WindowLevel.Top : Services.WindowLevel.Normal;
        Width = Math.Max(MinWidth, settings.Width);
        Height = Math.Max(MinHeight, settings.Height);
        history.Replace(store.Load(), settings.HistoryLimit);
        settings.HistoryLimit = history.Limit;
        ((ByteImageConverter)Resources["ByteImageConverter"]).Store = store;
        ClipList.ItemsSource = rows;
        watcher = new ClipboardWatcher(this, monitorClipboard) { IsPaused = settings.CapturePaused };
        watcher.Captured += Capture;
        Loaded += (_, _) => { ApplySavedPosition(); Refresh(); UpdatePause(); ApplyWindowLevel(); };
        IsVisibleChanged += (_, _) =>
        {
            if (!IsLoaded) return;
            if (!IsVisible) CloseSearch(restoreFocus: false);
            Refresh();
        };
        Activated += (_, _) => { if (settings.WindowLevel == Services.WindowLevel.Bottom) Dispatcher.BeginInvoke(ApplyWindowLevel); };
        SizeChanged += (_, _) => { if (IsLoaded) { if (settings.Dock != DockMode.Free) ApplyDock(); SaveState(); } };
        Closing += (_, e) => { if (!allowClose) { e.Cancel = true; Hide(); } else SaveState(); };
        AddHandler(Mouse.PreviewMouseDownEvent, new MouseButtonEventHandler(Window_PreviewMouseDown), true);
    }

    private void Refresh()
    {
        if (!IsVisible)
        {
            rows.Clear();
            return;
        }
        var text = TextTab.IsChecked == true;
        var query = SearchBar.Visibility == Visibility.Visible ? SearchInput.Text : null;
        var entries = history.Search(text, query).ToList();
        var next = new List<ClipRow>();
        AppendRows(next, entries.Where(entry => entry.IsPinned), text);
        if (next.Count != 0 && entries.Any(entry => !entry.IsPinned)) next.Add(new PinDividerRow());
        AppendRows(next, entries.Where(entry => !entry.IsPinned), text);

        for (var index = 0; index < next.Count; index++)
        {
            if (index == rows.Count) rows.Add(next[index]);
            else if (rows[index].GetType() != next[index].GetType() ||
                     !EntriesInRow(rows[index]).SequenceEqual(EntriesInRow(next[index]))) rows[index] = next[index];
        }
        while (rows.Count > next.Count) rows.RemoveAt(rows.Count - 1);
        var emptyMessage = string.IsNullOrWhiteSpace(query) ? "복사한 항목이 여기에 표시됩니다" : "이 탭에 검색 결과가 없습니다";
        var announce = next.Count == 0 && (EmptyText.Visibility != Visibility.Visible || EmptyText.Text != emptyMessage);
        EmptyText.Text = emptyMessage;
        EmptyText.Visibility = next.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (announce && AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged))
            UIElementAutomationPeer.CreatePeerForElement(EmptyText)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    private int ColumnsFor(bool text) => Math.Clamp(text ? settings.TextColumns : settings.MediaColumns, 1, 4);

    private void AppendRows(List<ClipRow> target, IEnumerable<ClipboardEntry> entries, bool text)
    {
        var columns = ColumnsFor(text);
        foreach (var group in entries.Chunk(columns))
            target.Add(text ? new TextClipRow(group, columns) : new MediaClipRow(group, columns));
    }

    private void Capture(ClipboardEntry entry)
    {
        if (store.ReadFailed) return;
        if (history.PinnedCount >= history.Limit && !history.Entries.Any(item => item.Fingerprint == entry.Fingerprint))
            return;
        try
        {
            store.PrepareImage(entry);
            if (history.Add(entry)) Persist();
        }
        catch (Exception ex) when (HistoryStore.IsStorageFailure(ex))
        {
            ShowStorageWarning();
        }
    }

    private void Persist()
    {
        try { store.Save(history.Entries); }
        catch (Exception ex) when (HistoryStore.IsStorageFailure(ex)) { ShowStorageWarning(); }
        Refresh();
    }

    private void ShowStorageWarning()
    {
        StatusText.Text = "기록 저장 오류";
        StatusText.ToolTip = "로컬 기록을 읽거나 저장하지 못했습니다.";
    }

    private void Entry_Click(object sender, MouseButtonEventArgs e)
    {
        var pressed = pendingDragId;
        pendingDragId = null;
        if (e.OriginalSource is DependencyObject source && FindVisualParent<Button>(source) is not null) return;
        if ((sender as FrameworkElement)?.DataContext is not ClipboardEntry entry || entry.Id != pressed) return;
        CopyEntry(entry);
    }

    private void CopyEntry(ClipboardEntry entry)
    {
        if (entry.IsMissing) return;
        try
        {
            if (!watcher.Copy(entry, entry.Kind == ClipboardEntryKind.Image ? store.ReadImage(entry) : null))
            {
                StatusText.Text = "복사 실패";
                StatusText.ToolTip = "클립보드를 사용 중일 수 있습니다. 항목을 다시 선택하세요.";
            }
            else if (StatusText.Text == "복사 실패")
            {
                StatusText.ClearValue(ToolTipProperty);
                UpdatePause();
            }
        }
        catch (Exception ex) when (HistoryStore.IsStorageFailure(ex))
        {
            ShowStorageWarning();
        }
    }

    private void Pin_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if ((sender as Button)?.Tag is not ClipboardEntry entry) return;
        if (!history.TryTogglePin(entry.Id, out _)) return;
        // Row equality is based on entries, so invalidate the card for the changed pin state.
        rows.Clear();
        Persist();
    }

    private static T? FindVisualParent<T>(DependencyObject child) where T : DependencyObject
    {
        DependencyObject? parent = child;
        while (parent is not null)
        {
            if (parent is T match) return match;
            parent = parent is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(parent) : LogicalTreeHelper.GetParent(parent);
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
        if (ClipList is null || EmptyText is null || TextTab is null || SearchBar is null || SearchInput is null) return;
        rows.Clear();
        Refresh();
        FindVisualChild<ScrollViewer>(ClipList)?.ScrollToHome();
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
        SaveSettings();
    }

    private void UpdatePause()
    {
        StatusText.Text = watcher.IsPaused ? "감시 일시정지" : "클립보드 감시 중";
        StatusDot.Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString(watcher.IsPaused ? "#E4B363" : "#8ED081"));
        PauseGlyph.Data = Geometry.Parse(watcher.IsPaused ? "M3,2 L15,9 L3,16 Z" : "M3,2 H7 V16 H3 Z M11,2 H15 V16 H11 Z");
        PauseButton.ToolTip = watcher.IsPaused ? "클립보드 감시 재개" : "클립보드 감시 일시정지";
        if (store.ReadFailed) ShowStorageWarning();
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
        var limits = new MenuItem { Header = $"전체 기록 한도 ({history.Limit}개)" };
        foreach (var limit in ClipboardHistory.SupportedLimits)
        {
            var option = new MenuItem { Header = $"{limit}개", IsCheckable = true, IsChecked = limit == history.Limit };
            option.Click += (_, _) => ChangeHistoryLimit(limit);
            limits.Items.Add(option);
        }
        menu.Items.Add(limits);
        menu.Items.Add(ColumnOptions("텍스트 열 수", text: true));
        menu.Items.Add(ColumnOptions("이미지·파일 열 수", text: false));
        Add(menu, "현재 탭 기록 삭제", () => { history.ClearCategory(TextTab.IsChecked == true); Persist(); });
        Add(menu, "전체 기록 삭제", ClearAll);
        menu.PlacementTarget = sender as Button;
        menu.IsOpen = true;
    }

    private MenuItem ColumnOptions(string label, bool text)
    {
        var menu = new MenuItem { Header = $"{label} ({ColumnsFor(text)}열)" };
        for (var columns = 1; columns <= 4; columns++)
        {
            var selected = columns;
            Add(menu, $"{selected}열", () => SetColumns(text, selected), selected == ColumnsFor(text));
        }
        return menu;
    }

    internal void SetColumns(bool text, int columns)
    {
        if (text) settings.TextColumns = columns;
        else settings.MediaColumns = columns;
        SaveSettings();
        rows.Clear();
        Refresh();
    }

    private static void Add(ItemsControl menu, string text, Action action, bool check = false)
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
        SaveSettings();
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

    private void ChangeHistoryLimit(int limit)
    {
        if (history.Limit == limit) return;
        if (history.PinnedCount > limit)
        {
            System.Windows.MessageBox.Show(this, $"고정된 항목이 {history.PinnedCount}개입니다. 일부 고정을 해제한 후 한도를 변경하세요.",
                Title, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (history.Entries.Count > limit && System.Windows.MessageBox.Show(this,
            $"고정되지 않은 오래된 항목 {history.Entries.Count - limit}개를 삭제하고 한도를 변경할까요?",
            Title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
            return;

        if (!history.TrySetLimit(limit)) return;
        settings.HistoryLimit = history.Limit;
        SaveSettings();
        Persist();
    }

    public void ClearAll()
    {
        try
        {
            store.Delete();
            history.Clear();
            StatusText.ClearValue(ToolTipProperty);
            UpdatePause();
            Refresh();
        }
        catch (Exception ex) when (HistoryStore.IsStorageFailure(ex)) { ShowStorageWarning(); }
    }

    private void ToggleStartup()
    {
        settings.StartWithWindows = !settings.StartWithWindows;
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true);
        if (settings.StartWithWindows) key?.SetValue("ClipboardManager", $"\"{Environment.ProcessPath}\"");
        else key?.DeleteValue("ClipboardManager", false);
        SaveSettings();
    }

    private Forms.Screen Selected() => Forms.Screen.AllScreens.FirstOrDefault(x => x.DeviceName == settings.MonitorDevice) ?? Forms.Screen.PrimaryScreen ?? Forms.Screen.AllScreens[0];

    private void ApplySavedPosition()
    {
        if (settings.Dock != DockMode.Free) { ApplyDock(); return; }
        if (settings.Left is double left && settings.Top is double top) { Left = left; Top = top; }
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
        SaveSettings();
    }

    private void SaveSettings()
    {
        try { settingsStore.Save(settings); }
        catch (Exception ex) when (HistoryStore.IsStorageFailure(ex)) { ShowStorageWarning(); }
    }

    public void RestoreFromTray() { Show(); WindowState = WindowState.Normal; Activate(); ApplyWindowLevel(); }
    public void ExitApplication() { allowClose = true; watcher.Dispose(); Close(); Application.Current.Shutdown(); }
}
