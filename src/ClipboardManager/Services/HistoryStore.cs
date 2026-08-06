using System.Text.Json;
using ClipboardManager.Core;

namespace ClipboardManager.Services;

public sealed class HistoryStore
{
    private readonly string _path = Path.Combine(SettingsService.DataDirectory, "history.dat");

    public List<ClipboardEntry> Load()
    {
        try
        {
            if (!File.Exists(_path)) return [];
            var json = Dpapi.Unprotect(File.ReadAllBytes(_path));
            return JsonSerializer.Deserialize<List<ClipboardEntry>>(json) ?? [];
        }
        catch { return []; }
    }

    public void Save(IEnumerable<ClipboardEntry> entries)
    {
        Directory.CreateDirectory(SettingsService.DataDirectory);
        var encrypted = Dpapi.Protect(JsonSerializer.SerializeToUtf8Bytes(entries));
        var temp = _path + ".tmp";
        File.WriteAllBytes(temp, encrypted);
        File.Move(temp, _path, true);
    }

    public void Delete()
    {
        if (File.Exists(_path)) File.Delete(_path);
    }
}
