namespace ClipboardManager.Services;

public enum DockMode { Free, Left, Right }
public enum WindowLevel { Top, Normal, Bottom }

public sealed class AppSettings
{
    public double Width { get; set; } = 240;
    public double Height { get; set; } = 322;
    public double? Left { get; set; }
    public double? Top { get; set; }
    public int? HistoryLimit { get; set; }
    public int TextColumns { get; set; } = 1;
    public int MediaColumns { get; set; } = 2;
    public DockMode Dock { get; set; } = DockMode.Right;
    public string? MonitorDevice { get; set; }
    public bool Topmost { get; set; } = true;
    public WindowLevel? WindowLevel { get; set; }
    public bool StartWithWindows { get; set; }
    public bool CapturePaused { get; set; }
}
