using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Windows.Automation.Peers;
using ClipboardManager;
using ClipboardManager.Core;
using ClipboardManager.Services;
using static MemoryProbe;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length != 2 || args[0] is not ("seed" or "probe" or "render" or "seed-parity" or "probe-parity"))
        {
            Console.Error.WriteLine("Usage: ClipboardManager.WindowsChecks seed|probe|render|seed-parity|probe-parity <artifact-directory>");
            return 2;
        }
        var root = Path.GetFullPath(args[1]);
        if (args[0] == "seed-parity")
        {
            SeedParity(root);
            return 0;
        }
        var marker = Path.Combine(root, "synthetic-profile.marker");
        if (args[0] == "seed")
        {
            if (Directory.Exists(root)) throw new IOException("Use a new directory for synthetic data.");
            Directory.CreateDirectory(root);
            File.WriteAllText(marker, "synthetic fixtures only");
            Seed(root);
            return 0;
        }
        if (!File.Exists(marker)) throw new IOException("The verification directory has no synthetic profile marker.");
        if (args[0] == "probe-parity") ProbeParity(root);
        else Probe(root, render: args[0] == "render");
        return 0;
    }

    private static void SeedParity(string root)
    {
        if (Directory.Exists(root)) throw new IOException("Use a new directory for synthetic data.");
        var entries = Enumerable.Range(1, 20).Select(i => ClipboardEntry.FromText($"합성 텍스트 {i}")).ToList();
        for (var i = 0; i < 10; i++) entries.Add(ClipboardEntry.FromImage(CreateImage(i, noise: true)));
        for (var i = 0; i < entries.Count; i++) entries[i].CreatedAt = DateTimeOffset.UnixEpoch.AddSeconds(i);
        entries.Reverse();
        Console.WriteLine($"Total original PNG bytes: {entries.Sum(entry => (long)(entry.ImageBytes?.Length ?? 0))}");
        var legacy = Dpapi.Protect(JsonSerializer.SerializeToUtf8Bytes(entries));
        foreach (var variant in new[] { "before", "after" })
        {
            var folder = Path.Combine(root, variant);
            var settings = new SettingsService(folder);
            settings.Save(new AppSettings
            {
                Width = 240, Height = 322, Left = 24, Top = 40, WindowLevel = WindowLevel.Normal,
                Topmost = false, CapturePaused = true, Dock = DockMode.Free, HistoryLimit = 30
            });
            File.WriteAllText(Path.Combine(folder, "synthetic-profile.marker"), "memory parity");
            File.WriteAllBytes(Path.Combine(folder, "history.dat"), legacy);
        }
        var store = new HistoryStore(Path.Combine(root, "after"));
        var converted = store.Load();
        Require(converted.Count == 30 && converted.All(entry => entry.ImageBytes is null), "same 30 entries kept after migration");
        Require(entries.Count(entry => entry.Kind == ClipboardEntryKind.Image) == 10 &&
                entries.Zip(converted).All(pair => pair.First.Id == pair.Second.Id &&
                    (pair.First.ImageBytes is null || pair.First.ImageBytes.AsSpan().SequenceEqual(store.ReadImage(pair.Second)))),
            "identical IDs, order and original PNG bytes");
    }

    private static void ProbeParity(string root)
    {
        var app = new App(startLiveSession: false);
        app.InitializeComponent();
        var window = new MainWindow(new SettingsService(root), monitorClipboard: false) { ShowActivated = false };
        MemoryProbe.Run(window, "after", text =>
        {
            var list = (ListBox)window.FindName("ClipList");
            Require(text ? list.Items.OfType<TextClipRow>().Count() == 20
                : list.Items.OfType<MediaClipRow>().Sum(row => row.Entries.Length) == 10,
                "expected item count");
        });
        window.ExitApplication();
    }

    private static void Seed(string root)
    {
        var settings = new SettingsService(root);
        settings.Save(new AppSettings
        {
            WindowLevel = WindowLevel.Normal,
            Topmost = false,
            CapturePaused = true,
            HistoryLimit = 100,
            Dock = DockMode.Free,
            Left = 24,
            Top = 40
        });
        var store = new HistoryStore(root);
        var legacyImage = ClipboardEntry.FromImage(CreateImage(41));
        var original = legacyImage.ImageBytes!;
        var portraits = ClipboardEntry.FromImage(CreateImage(42, portrait: true));
        File.WriteAllBytes(Path.Combine(root, "history.dat"), Dpapi.Protect(
            JsonSerializer.SerializeToUtf8Bytes(new[] { legacyImage, portraits })));
        var migrated = store.Load();
        Require(migrated.Count == 2 && migrated.All(entry => entry.ImageBytes is null), "legacy images migrated");
        Require(store.ReadImage(migrated[0]).AsSpan().SequenceEqual(original), "original bytes unchanged after migration");
        var preview = BitmapDecoder.Create(new MemoryStream(store.ReadThumbnail(migrated[1])),
            BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];
        Require(preview.PixelHeight == 160 && preview.PixelWidth < 160, "portrait thumbnail bounds");

        var history = new ClipboardHistory();
        history.Replace(migrated, 100);
        history.Remove(legacyImage.Id);
        store.Save(history.Entries);
        Require(Directory.GetFiles(Path.Combine(root, "images")).All(path => !path.Contains(legacyImage.Fingerprint)),
            "removed original and thumbnail pruned");

        for (var i = 0; i < 90; i++) history.Add(ClipboardEntry.FromText($"검증용 메모 {i + 1:D2}"));
        for (var i = 0; i < 9; i++)
        {
            var entry = ClipboardEntry.FromImage(CreateImage(i));
            store.PrepareImage(entry);
            history.Add(entry);
        }
        foreach (var entry in history.TextEntries.Take(2).Concat(history.MediaEntries.Take(3)).ToArray())
            history.TryTogglePin(entry.Id, out _);
        store.Save(history.Entries);
        var loaded = store.Load();
        Require(loaded.Count == 100 && loaded.All(entry => entry.ImageBytes is null), "100 clips with disk-backed images");
        var recoveredSettings = settings.Load();
        Require(recoveredSettings.HistoryLimit == 100, "configured limit survives settings round trip");
        CheckClipboardReads(root);
        Console.WriteLine($"Synthetic image files: {Directory.GetFiles(Path.Combine(root, "images")).Length}");

        var corruptProfile = Path.Combine(root, "corrupt-profile");
        Directory.CreateDirectory(corruptProfile);
        var corruptPath = Path.Combine(corruptProfile, "history.dat");
        byte[] invalidData = [1, 2, 3];
        File.WriteAllBytes(corruptPath, invalidData);
        var unreadableStore = new HistoryStore(corruptProfile);
        Require(unreadableStore.Load().Count == 0 && unreadableStore.ReadFailed, "unreadable index flagged");
        var refused = false;
        try { unreadableStore.Save([]); }
        catch (IOException) { refused = true; }
        Require(refused && File.ReadAllBytes(corruptPath).SequenceEqual(invalidData),
            "unreadable index preserved when saving");
    }

    private static void Probe(string root, bool render)
    {
        var app = new App(startLiveSession: false);
        app.InitializeComponent();
        var window = new MainWindow(new SettingsService(root), monitorClipboard: false) { ShowActivated = false };
        window.Show();
        WaitForRender();
        Require(GetForegroundWindow() != new WindowInteropHelper(window).Handle, "verification window does not take foreground");
        var list = (ListBox)window.FindName("ClipList");
        var textDividerCount = list.Items.OfType<PinDividerRow>().Count();
        var status = ((TextBlock)window.FindName("StatusText")).Text;
        Require(list.Items.Count == 91 && textDividerCount == 1,
            $"text partition and divider (rows: {list.Items.Count}, dividers: {textDividerCount}, status: {status})");
        var separator = (ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(2);
        Require(!separator.Focusable && !separator.IsHitTestVisible &&
                FindDividerBorder(separator) is { ActualHeight: 4 }, "4 DIPs and a non-interactive divider");
        Require(list.ItemContainerGenerator.ContainerFromIndex(list.Items.Count - 1) is null, "offscreen text rows virtualized");
        if (render) Capture(window, Path.Combine(root, "01-text.png"));
        else Sample("100 clips / text tab");

        if (render) CheckSearch(window, list, root);
        ((RadioButton)window.FindName("MediaTab")).IsChecked = true;
        WaitForRender();
        Require(list.Items.OfType<PinDividerRow>().Count() == 1 && list.Items.OfType<MediaClipRow>().Count() == 6,
            "4px boundary has its own full-width media row");
        if (render) Capture(window, Path.Combine(root, "02-media.png"));
        else Sample("100 clips / media tab");
        if (render) CheckColumns(window, list, root);

        window.Hide();
        WaitForRender();
        Require(list.Items.Count == 0, "hidden tray window releases card containers");
        if (!render) Sample("100 clips / hidden");
        window.ExitApplication();
    }

    private static void CheckSearch(MainWindow window, ListBox list, string root)
    {
        var button = (Button)window.FindName("SearchButton");
        var input = (TextBox)window.FindName("SearchInput");
        var emptyText = (TextBlock)window.FindName("EmptyText");
        var status = (TextBlock)window.FindName("StatusText");
        var bar = (FrameworkElement)window.FindName("SearchBar");
        var mediaTab = (RadioButton)window.FindName("MediaTab");
        var textTab = (RadioButton)window.FindName("TextTab");
        window.Width = window.MinWidth;
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        input.Text = "메모 89";
        WaitForRender();
        Require(bar.IsVisible && input.ActualWidth > 100 &&
            new TextBoxAutomationPeer(input).GetName() == "현재 탭 기록 검색", "search fits and has an accessible name at minimum width");
        Require(status.Text == "감시 일시정지" && status.ActualWidth > 65, "compact header keeps the pause state readable");
        Require(list.Items.OfType<TextClipRow>().Single().Entries.Single().Text == "검증용 메모 89", "live search filters the visible list");
        Capture(window, Path.Combine(root, "03-search.png"));
        mediaTab.IsChecked = true;
        Require(list.Items.Count == 0 && emptyText.IsVisible && emptyText.Text == "이 탭에 검색 결과가 없습니다", "search follows the active tab");
        input.Text = "이미지";
        Require(list.Items.OfType<MediaClipRow>().Sum(row => row.Entries.Length) == 10, "media search restores matching entries");
        textTab.IsChecked = true;
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Require(!bar.IsVisible && input.Text.Length == 0 && list.Items.OfType<TextClipRow>().Count() == 90, "closing search restores history");
        Require(GetForegroundWindow() != new WindowInteropHelper(window).Handle, "search verification preserves foreground");
        window.Width = 240;
    }

    private static void CheckColumns(MainWindow window, ListBox list, string root)
    {
        window.Width = window.MinWidth;
        for (var count = 1; count <= 4; count++)
        {
            window.SetColumns(text: false, count);
            window.UpdateLayout();
            Require(list.Items.OfType<MediaClipRow>().Any(row => row.Entries.Length == count && row.Columns == count)
                && list.Items.OfType<PinDividerRow>().Count() == 1, $"media {count} columns keep the pin divider");
            if (count > 1) CheckRowChrome(list, count, text: false);
        }
        Capture(window, Path.Combine(root, "04-media-columns.png"));
        ((RadioButton)window.FindName("TextTab")).IsChecked = true;
        window.SetColumns(text: true, 2);
        WaitForRender();
        Capture(window, Path.Combine(root, "06-text-first-line.png"));
        window.SetColumns(text: true, 4);
        WaitForRender();
        Require(list.Items.OfType<TextClipRow>().Any(row => row is { Columns: 4 } && row.Entries.Length == 4),
            "text supports four columns");
        CheckRowChrome(list, 4, text: true);
        Capture(window, Path.Combine(root, "05-text-columns.png"));
        var settings = new SettingsService(root).Load();
        Require(settings.TextColumns == 4 && settings.MediaColumns == 4, "both column counts persist");
        window.SetColumns(text: true, 1);
        window.SetColumns(text: false, 2);
        var preview = new ClipTextPreview
        {
            Preview = "한글과 emoji 😀가 들어가는 긴 클립보드 항목입니다. 화면 폭에 맞춰 잘라냅니다.",
            Child = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12 }
        };
        preview.Measure(new Size(80, double.PositiveInfinity));
        Require(((TextBlock)preview.Child).Text.EndsWith(" ...", StringComparison.Ordinal)
            && preview.DesiredSize.Height <= 32, "width-limited preview ends with one space and three dots");
        preview.Measure(new Size(500, double.PositiveInfinity));
        Require(((TextBlock)preview.Child).Text == preview.Preview, "wide preview restores the original text");

        var shared = new ClipTextPreview
        {
            Preview = "짧은 첫 줄\n둘째 줄은 더 넓게 ...",
            FirstLineInset = 31,
            NarrowCardTopInset = 18,
            Child = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12 }
        };
        shared.Measure(new Size(120, double.PositiveInfinity));
        shared.Arrange(new Rect(0, 0, 120, shared.DesiredSize.Height));
        Require(((TextBlock)shared.Child).Text == "짧은 첫 줄" + Environment.NewLine + "둘째 줄은 더 넓게 ..." &&
            VisualTreeHelper.GetOffset(shared.Child).Y == 0, "text shares the action row and keeps its second line");
        shared.Measure(new Size(34, double.PositiveInfinity));
        shared.Arrange(new Rect(0, 0, 34, shared.DesiredSize.Height));
        Require(VisualTreeHelper.GetOffset(shared.Child).Y == 18, "very narrow cards keep text below the controls");
    }

    private static void CheckRowChrome(ListBox list, int columns, bool text)
    {
        var item = list.Items.Cast<object>().First(row => text
            ? row is TextClipRow textRow && textRow.Entries.Length == columns
            : row is MediaClipRow mediaRow && mediaRow.Entries.Length == columns);
        list.ScrollIntoView(item);
        list.UpdateLayout();
        if (list.ItemContainerGenerator.ContainerFromItem(item) is not ListBoxItem row)
            throw new InvalidOperationException("Expected a realized multi-card row.");
        var before = Pixels();
        row.IsSelected = true;
        list.UpdateLayout();
        var after = Pixels();
        row.IsSelected = false;
        Require(!row.Focusable && before.SequenceEqual(after), $"{(text ? "text" : "media")} {columns} columns do not highlight the whole row");

        byte[] Pixels()
        {
            var width = (int)Math.Ceiling(row.ActualWidth);
            var height = (int)Math.Ceiling(row.ActualHeight);
            var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(row);
            var pixels = new byte[width * height * 4];
            bitmap.CopyPixels(pixels, width * 4, 0);
            return pixels;
        }
    }

    private static void CheckClipboardReads(string root)
    {
        var external = new DataObject();
        external.SetText("합성 Unicode", TextDataFormat.UnicodeText);
        var reads = 0;
        var waits = 0;
        var value = ClipboardWatcher.ReadLatestAsync(() => true, () => 42, () =>
        {
            if (++reads == 1) throw new ExternalException("Synthetic clipboard busy");
            return external;
        }, () => { waits++; return Task.CompletedTask; }).GetAwaiter().GetResult();
        Require(reads == 2 && waits == 1 && value?.Entry.Text == "합성 Unicode", "busy reads retry without discarding external Unicode");

        var ownData = ClipboardWatcher.CreateCopyData(ClipboardEntry.FromText("App-owned"));
        var own = ClipboardWatcher.ReadLatestAsync(() => true, () => 43, () => ownData, () => Task.CompletedTask).GetAwaiter().GetResult();
        Require(own is null && ownData?.GetText() == "App-owned", "re-copy marker excludes only the application's own clipboard data");

        var current = true;
        var superseded = ClipboardWatcher.ReadLatestAsync(() => current, () => 44, () =>
        {
            current = false;
            return external;
        }, () => Task.CompletedTask).GetAwaiter().GetResult();
        Require(superseded is null, "superseded reads are discarded");

        uint sequence = 45;
        var sequenceRetry = ClipboardWatcher.ReadLatestAsync(() => true, () => sequence, () =>
        {
            sequence = 46;
            return external;
        }, () => Task.CompletedTask).GetAwaiter().GetResult();
        Require(sequenceRetry?.Sequence == 46, "changed sequence is re-read before publishing");

        var files = new DataObject(DataFormats.FileDrop, new[] { Path.Combine(root, "existing.txt") });
        var fileValue = ClipboardWatcher.ReadLatestAsync(() => true, () => 47, () => files, () => Task.CompletedTask).GetAwaiter().GetResult();
        Require(fileValue?.Entry.Paths?.Count == 1, "file list survives clipboard payload parsing");

        var image = new DataObject();
        image.SetImage(BitmapSource.Create(2, 2, 96, 96, PixelFormats.Bgr24, null, new byte[12], 6));
        var imageValue = ClipboardWatcher.ReadLatestAsync(() => true, () => 48, () => image, () => Task.CompletedTask).GetAwaiter().GetResult();
        Require(imageValue?.Entry.ImageBytes?.Length > 0, "bitmap capture still produces a PNG");

        reads = 0;
        var unavailable = ClipboardWatcher.ReadLatestAsync(() => true, () => 49, () =>
        {
            reads++;
            throw new ExternalException("Synthetic persistent lock");
        }, () => Task.CompletedTask).GetAwaiter().GetResult();
        Require(unavailable is null && reads == 4, "busy clipboard retries are bounded");
    }

    private static byte[] CreateImage(int seed, bool portrait = false, bool noise = false)
    {
        var width = noise ? 1600 : portrait ? 500 : 3840;
        var height = noise ? 900 : portrait ? 1200 : 2160;
        var stride = width * 3;
        var pixels = new byte[stride * height];
        if (noise) new Random(seed).NextBytes(pixels);
        else
        {
            for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var offset = y * stride + x * 3;
                pixels[offset] = (byte)((x / 8 + seed * 17) % 256);
                pixels[offset + 1] = (byte)((y / 8 + seed * 31) % 256);
                pixels[offset + 2] = (byte)((x / 32 + y / 24 + seed * 19) % 256);
            }
        }
        var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr24, null, pixels, stride);
        return Encode(bitmap);
    }

    private static byte[] Encode(BitmapSource image)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    private static void Capture(Window window, string path)
    {
        var image = new RenderTargetBitmap((int)Math.Ceiling(window.ActualWidth), (int)Math.Ceiling(window.ActualHeight),
            96, 96, PixelFormats.Pbgra32);
        image.Render(window);
        File.WriteAllBytes(path, Encode(image));
    }

    private static Border? FindDividerBorder(DependencyObject root)
    {
        if (root is Border { Height: 4 } border) return border;
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            if (FindDividerBorder(VisualTreeHelper.GetChild(root, index)) is { } match) return match;
        }
        return null;
    }

    private static void Require(bool condition, string label)
    {
        if (!condition) throw new InvalidOperationException(label);
        Console.WriteLine($"PASS {label}");
    }

}
