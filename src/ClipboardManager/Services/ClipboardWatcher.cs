using System.Collections.Specialized;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ClipboardManager.Core;
using DataFormats = System.Windows.DataFormats;
using DataObject = System.Windows.DataObject;
using IDataObject = System.Windows.IDataObject;

namespace ClipboardManager.Services;

public sealed class ClipboardWatcher : IDisposable
{
    private const int WmClipboardUpdate = 0x031D;
    private const int ReadAttempts = 4;
    private const string OwnClipboardFormat = "ClipboardManager.InternalCopy";
    private readonly Window window;
    private HwndSource? source;
    private bool isPaused;
    private long revision;
    private uint? lastCapturedSequence;

    public bool IsPaused
    {
        get => isPaused;
        set
        {
            if (isPaused == value) return;
            isPaused = value;
            revision++;
        }
    }

    public event Action<ClipboardEntry>? Captured;

    [DllImport("user32.dll", SetLastError = true)] private static extern bool AddClipboardFormatListener(IntPtr hwnd);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool RemoveClipboardFormatListener(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern uint GetClipboardSequenceNumber();

    public ClipboardWatcher(Window window, bool monitor = true)
    {
        this.window = window;
        if (monitor) window.SourceInitialized += Attach;
    }

    private void Attach(object? sender, EventArgs e)
    {
        source = HwndSource.FromHwnd(new WindowInteropHelper(window).Handle);
        source.AddHook(WndProc);
        AddClipboardFormatListener(source.Handle);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg != WmClipboardUpdate) return IntPtr.Zero;
        var request = ++revision;
        if (!isPaused)
            window.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => _ = CaptureCurrentAsync(request)));
        return IntPtr.Zero;
    }

    private async Task CaptureCurrentAsync(long request)
    {
        bool IsCurrent() => !isPaused && request == revision;
        var capture = await ReadLatestAsync(IsCurrent, GetClipboardSequenceNumber, Clipboard.GetDataObject,
            () => Task.Delay(30), lastCapturedSequence);
        if (capture is not { } result || !IsCurrent()) return;
        lastCapturedSequence = result.Sequence == 0 ? null : result.Sequence;
        Captured?.Invoke(result.Entry);
    }

    internal static async Task<(uint Sequence, ClipboardEntry Entry)?> ReadLatestAsync(
        Func<bool> isCurrent, Func<uint> sequence, Func<IDataObject?> read, Func<Task> delay, uint? capturedSequence = null)
    {
        for (var attempt = 0; attempt < ReadAttempts && isCurrent(); attempt++)
        {
            var before = sequence();
            try
            {
                var data = read();
                if (data?.GetDataPresent(OwnClipboardFormat, autoConvert: false) == true) return null;
                var entry = data is null ? null : ReadEntry(data);
                var after = sequence();
                if (before == after)
                    return entry is not null && isCurrent() && (after == 0 || after != capturedSequence)
                        ? (after, entry) : null;
                // A delayed render or another copy changed the clipboard during this read.
            }
            catch (ExternalException)
            {
                // Another app may briefly hold the clipboard open.
            }
            catch (Exception error) when (error is FormatException or ArgumentException or NotSupportedException or IOException)
            {
                return null;
            }

            if (attempt + 1 < ReadAttempts && isCurrent()) await delay();
        }
        return null;
    }

    private static ClipboardEntry? ReadEntry(IDataObject data)
    {
        if (data.GetData(DataFormats.FileDrop, autoConvert: false) is string[] { Length: > 0 } paths)
            return ClipboardEntry.FromFiles(paths);
        if (data.GetData(DataFormats.Bitmap) is BitmapSource image)
        {
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            using var stream = new MemoryStream();
            encoder.Save(stream);
            return ClipboardEntry.FromImage(stream.ToArray());
        }
        return data.GetData(DataFormats.UnicodeText) is string { Length: > 0 } text
            ? ClipboardEntry.FromText(text) : null;
    }

    internal static DataObject? CreateCopyData(ClipboardEntry entry, byte[]? imageBytes = null)
    {
        var data = new DataObject();
        switch (entry.Kind)
        {
            case ClipboardEntryKind.Text when !string.IsNullOrEmpty(entry.Text):
                data.SetText(entry.Text);
                break;
            case ClipboardEntryKind.Image when (imageBytes ?? entry.ImageBytes) is { Length: > 0 } bytes:
                using (var stream = new MemoryStream(bytes, writable: false))
                {
                    var image = new BitmapImage();
                    image.BeginInit();
                    image.CacheOption = BitmapCacheOption.OnLoad;
                    image.StreamSource = stream;
                    image.EndInit();
                    image.Freeze();
                    data.SetImage(image);
                }
                break;
            case ClipboardEntryKind.FileList:
                var paths = new StringCollection();
                paths.AddRange((entry.Paths ?? []).Where(path => File.Exists(path) || Directory.Exists(path)).ToArray());
                if (paths.Count == 0) return null;
                data.SetFileDropList(paths);
                break;
            default:
                return null;
        }

        data.SetData(OwnClipboardFormat, new MemoryStream([1], writable: false), autoConvert: false);
        return data;
    }

    public bool Copy(ClipboardEntry entry, byte[]? imageBytes = null)
    {
        var data = CreateCopyData(entry, imageBytes);
        if (data is null) return false;
        try
        {
            Clipboard.SetDataObject(data, copy: true);
            return true;
        }
        catch (ExternalException)
        {
            return false;
        }
    }

    public void Dispose()
    {
        revision++;
        window.SourceInitialized -= Attach;
        if (source is null) return;
        RemoveClipboardFormatListener(source.Handle);
        source.RemoveHook(WndProc);
        source = null;
    }
}
