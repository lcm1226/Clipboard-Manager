using System.Collections.Specialized;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using ClipboardManager.Core;

namespace ClipboardManager.Services;

public sealed class ClipboardWatcher : IDisposable
{
    private const int WmClipboardUpdate = 0x031D;
    private readonly Window _window;
    private HwndSource? _source;
    private bool _ignoreNext;
    public bool IsPaused { get; set; }
    public event Action<ClipboardEntry>? Captured;

    [DllImport("user32.dll", SetLastError = true)] private static extern bool AddClipboardFormatListener(IntPtr hwnd);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool RemoveClipboardFormatListener(IntPtr hwnd);

    public ClipboardWatcher(Window window)
    {
        _window = window;
        window.SourceInitialized += (_, _) => Attach();
    }

    private void Attach()
    {
        _source = HwndSource.FromHwnd(new WindowInteropHelper(_window).Handle);
        _source.AddHook(WndProc);
        AddClipboardFormatListener(_source.Handle);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg != WmClipboardUpdate) return IntPtr.Zero;
        if (_ignoreNext) { _ignoreNext = false; return IntPtr.Zero; }
        if (!IsPaused) _window.Dispatcher.BeginInvoke(CaptureCurrent);
        return IntPtr.Zero;
    }

    private void CaptureCurrent()
    {
        try
        {
            if (Clipboard.ContainsFileDropList())
                Captured?.Invoke(ClipboardEntry.FromFiles(Clipboard.GetFileDropList().Cast<string>()));
            else if (Clipboard.ContainsImage())
            {
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(Clipboard.GetImage()));
                using var stream = new MemoryStream();
                encoder.Save(stream);
                Captured?.Invoke(ClipboardEntry.FromImage(stream.ToArray()));
            }
            else if (Clipboard.ContainsText())
            {
                var text = Clipboard.GetText(TextDataFormat.UnicodeText);
                if (!string.IsNullOrEmpty(text)) Captured?.Invoke(ClipboardEntry.FromText(text));
            }
        }
        catch (ExternalException) { }
    }

    public void Copy(ClipboardEntry entry)
    {
        _ignoreNext = true;
        try
        {
            switch (entry.Kind)
            {
                case ClipboardEntryKind.Text: Clipboard.SetText(entry.Text ?? ""); break;
                case ClipboardEntryKind.Image:
                    using (var stream = new MemoryStream(entry.ImageBytes ?? []))
                    {
                        var image = new BitmapImage();
                        image.BeginInit(); image.CacheOption = BitmapCacheOption.OnLoad; image.StreamSource = stream; image.EndInit(); image.Freeze();
                        Clipboard.SetImage(image);
                    }
                    break;
                case ClipboardEntryKind.FileList:
                    var list = new StringCollection();
                    list.AddRange((entry.Paths ?? []).Where(path => File.Exists(path) || Directory.Exists(path)).ToArray());
                    if (list.Count > 0) Clipboard.SetFileDropList(list);
                    else _ignoreNext = false;
                    break;
            }
        }
        catch (ExternalException) { _ignoreNext = false; }
    }

    public void Dispose()
    {
        if (_source is null) return;
        RemoveClipboardFormatListener(_source.Handle);
        _source.RemoveHook(WndProc);
    }
}
