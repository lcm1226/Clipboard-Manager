using System.Runtime.CompilerServices;

namespace ClipboardManager;

internal static class SingleInstanceGuard
{
    private static Mutex? mutex;

    [ModuleInitializer]
    internal static void Initialize()
    {
        mutex = new Mutex(true, @"Local\ClipboardManager.SingleInstance", out var isFirstInstance);
        if (!isFirstInstance)
        {
            mutex.Dispose();
            Environment.Exit(0);
        }
    }
}
