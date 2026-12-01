using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;

internal static class MemoryProbe
{
    public static void Run(Window window, string label, Action<bool> verifyItems)
    {
        window.Show();
        WaitForRender();
        if (GetForegroundWindow() == new WindowInteropHelper(window).Handle)
            throw new InvalidOperationException("The measurement window acquired foreground focus.");
        verifyItems(true);
        Sample(label + " / text");
        ((RadioButton)window.FindName("MediaTab")).IsChecked = true;
        WaitForRender();
        verifyItems(false);
        Sample(label + " / media");
        window.Hide();
        WaitForRender();
        Sample(label + " / hidden");
    }

    public static void WaitForRender()
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }

    public static void Sample(string label)
    {
        using var process = Process.GetCurrentProcess();
        const double mib = 1024 * 1024;
        var size = (uint)Marshal.SizeOf<ProcessMemoryCounters>();
        for (var sample = 1; sample <= 3; sample++)
        {
            process.Refresh();
            var counters = new ProcessMemoryCounters { Size = size };
            var privateWorkingSet = K32GetProcessMemoryInfo(process.Handle, ref counters, size)
                ? $"{counters.PrivateWorkingSet / mib:F1} MiB" : "unavailable";
            Console.WriteLine($"{label}, sample {sample}: total WS {process.WorkingSet64 / mib:F1} MiB, " +
                              $"private WS {privateWorkingSet}, private commit {process.PrivateMemorySize64 / mib:F1} MiB");
            if (sample < 3) WaitForRender();
        }
    }

    [DllImport("user32.dll")]
    internal static extern IntPtr GetForegroundWindow();

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool K32GetProcessMemoryInfo(IntPtr process, ref ProcessMemoryCounters counters, uint size);

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessMemoryCounters
    {
        public uint Size, PageFaultCount;
        public nuint PeakWorkingSet, WorkingSet, PeakPagedPool, PagedPool, PeakNonpagedPool, NonpagedPool;
        public nuint Commit, PeakCommit, PrivateCommit, PrivateWorkingSet;
        public ulong SharedCommit;
    }
}
