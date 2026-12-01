using System.Text.Json;

namespace ClipboardManager.Services;

public sealed class SettingsService
{
    internal static readonly string DefaultDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClipboardManager");
    internal string DataDirectory { get; }
    private readonly string settingsPath;

    internal SettingsService(string directory)
    {
        DataDirectory = directory;
        settingsPath = Path.Combine(directory, "settings.json");
    }

    public AppSettings Load()
    {
        try { return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(settingsPath)) ?? new(); }
        catch { return new(); }
    }

    public void Save(AppSettings settings)
    {
        Directory.CreateDirectory(DataDirectory);
        var temp = settingsPath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temp, settingsPath, true);
    }
}
