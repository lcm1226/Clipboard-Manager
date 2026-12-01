using System.ComponentModel;
using System.Text.Json;
using ClipboardManager.Core;

namespace ClipboardManager.Services;

public sealed class HistoryStore
{
    private readonly string path;
    private readonly string images;
    public bool ReadFailed { get; private set; }

    public HistoryStore() : this(SettingsService.DefaultDirectory) { }

    internal HistoryStore(string directory)
    {
        path = Path.Combine(directory, "history.dat");
        images = Path.Combine(directory, "images");
    }

    public List<ClipboardEntry> Load()
    {
        List<ClipboardEntry> entries;
        try
        {
            if (!File.Exists(path)) return [];
            entries = JsonSerializer.Deserialize<List<ClipboardEntry>>(Dpapi.Unprotect(File.ReadAllBytes(path)))
                ?? throw new JsonException("History has no entries array.");
        }
        catch (Exception ex) when (IsStorageFailure(ex))
        {
            ReadFailed = true;
            return [];
        }

        try
        {
            if (entries.Any(entry => entry.ImageBytes is not null)) Save(entries);
            else PruneImages(entries);
        }
        catch (Exception ex) when (IsStorageFailure(ex))
        {
            // Keep the old index readable if migration could not finish.
        }
        return entries;
    }

    public void PrepareImage(ClipboardEntry entry)
    {
        if (entry.ImageBytes is not { Length: > 0 } bytes) return;
        var destination = ImagePath(entry);
        if (!File.Exists(destination)) WriteEncrypted(destination, bytes);
        var thumbnail = ImagePath(entry, thumbnail: true);
        if (!File.Exists(thumbnail)) WriteEncrypted(thumbnail, ImageThumbnail.Create(bytes));
        entry.ImageBytes = null;
    }

    public byte[] ReadImage(ClipboardEntry entry) =>
        entry.ImageBytes ?? Dpapi.Unprotect(File.ReadAllBytes(ImagePath(entry)));

    public byte[] ReadThumbnail(ClipboardEntry entry)
    {
        var thumbnail = ImagePath(entry, thumbnail: true);
        return File.Exists(thumbnail)
            ? Dpapi.Unprotect(File.ReadAllBytes(thumbnail))
            : ImageThumbnail.Create(ReadImage(entry));
    }

    public void Save(IEnumerable<ClipboardEntry> entries)
    {
        if (ReadFailed) throw new IOException("The existing clipboard history could not be opened.");
        var snapshot = entries.ToList();
        foreach (var entry in snapshot) PrepareImage(entry);
        WriteEncrypted(path, JsonSerializer.SerializeToUtf8Bytes(snapshot));
        PruneImages(snapshot);
    }

    public void Delete()
    {
        File.Delete(path);
        ReadFailed = false;
        PruneImages([]);
    }

    private string ImagePath(ClipboardEntry entry, bool thumbnail = false)
    {
        if (entry.Fingerprint.Length != 64 || !entry.Fingerprint.All(Uri.IsHexDigit))
            throw new IOException("Invalid clipboard image fingerprint.");
        return Path.Combine(images, entry.Fingerprint + (thumbnail ? ".thumb.dat" : ".dat"));
    }

    private void PruneImages(IEnumerable<ClipboardEntry> entries)
    {
        var retained = entries.Where(entry => entry.Kind == ClipboardEntryKind.Image)
            .Select(entry => entry.Fingerprint).ToHashSet(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (!Directory.Exists(images)) return;
            foreach (var image in Directory.EnumerateFiles(images, "*.dat"))
            {
                var name = Path.GetFileName(image);
                if (name.Length < 68 || !name.AsSpan(0, 64).ToString().All(Uri.IsHexDigit)) continue;
                var suffix = name[64..];
                if ((suffix is ".dat" or ".thumb.dat") && !retained.Contains(name[..64])) File.Delete(image);
            }
        }
        catch (Exception ex) when (IsStorageFailure(ex))
        {
            // A failed cleanup can be retried after the next successful read or save.
        }
    }

    private static void WriteEncrypted(string destination, byte[] data)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        var temporary = destination + ".tmp";
        try
        {
            File.WriteAllBytes(temporary, Dpapi.Protect(data));
            File.Move(temporary, destination, overwrite: true);
        }
        finally
        {
            try { File.Delete(temporary); }
            catch (Exception ex) when (IsStorageFailure(ex)) { }
        }
    }

    internal static bool IsStorageFailure(Exception error) =>
        error is IOException or UnauthorizedAccessException or Win32Exception or JsonException
            or FormatException or NotSupportedException;
}
