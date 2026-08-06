using System.Security.Cryptography;
using System.Text;

namespace ClipboardManager.Core;

public enum ClipboardEntryKind { Text, Image, FileList }

public sealed class ClipboardEntry
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public ClipboardEntryKind Kind { get; init; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.Now;
    public string Fingerprint { get; init; } = "";
    public string? Text { get; init; }
    public byte[]? ImageBytes { get; init; }
    public List<string>? Paths { get; init; }
    public bool IsPinned { get; set; }
    public DateTimeOffset? PinnedAt { get; set; }

    public string DisplayText => Kind switch
    {
        ClipboardEntryKind.Text => Text ?? "",
        ClipboardEntryKind.FileList => Paths is { Count: > 0 } ? Path.GetFileName(Paths[0]) + (Paths.Count > 1 ? $" +{Paths.Count - 1}" : "") : "파일",
        _ => "이미지"
    };

    public string PreviewText
    {
        get
        {
            if (Kind != ClipboardEntryKind.Text) return DisplayText;
            var lines = (Text ?? string.Empty).Replace("\r\n", "\n").Split('\n')
                .Where(line => !string.IsNullOrWhiteSpace(line)).Select(line => line.TrimEnd()).ToList();
            if (lines.Count == 0) return string.Empty;
            var visible = lines.Take(2).ToList();
            var truncated = lines.Count > 2;
            for (var index = 0; index < visible.Count; index++)
            {
                if (visible[index].Length <= 120) continue;
                visible[index] = visible[index][..117];
                truncated = true;
            }
            var preview = string.Join(Environment.NewLine, visible);
            return truncated ? preview + "  ..." : preview;
        }
    }

    public bool IsMissing => Kind == ClipboardEntryKind.FileList && (Paths?.Any(path => !File.Exists(path) && !Directory.Exists(path)) ?? true);

    public static ClipboardEntry FromText(string text) => new() { Kind = ClipboardEntryKind.Text, Text = text, Fingerprint = Hash("text\0" + text) };
    public static ClipboardEntry FromImage(byte[] bytes) => new() { Kind = ClipboardEntryKind.Image, ImageBytes = bytes, Fingerprint = Hash(bytes, "image\0") };
    public static ClipboardEntry FromFiles(IEnumerable<string> paths)
    {
        var normalized = paths.Select(Path.GetFullPath).ToList();
        return new ClipboardEntry { Kind = ClipboardEntryKind.FileList, Paths = normalized, Fingerprint = Hash("files\0" + string.Join('\0', normalized.Select(p => p.ToUpperInvariant()))) };
    }

    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private static string Hash(byte[] value, string prefix)
    {
        var prefixBytes = Encoding.UTF8.GetBytes(prefix);
        var combined = new byte[prefixBytes.Length + value.Length];
        Buffer.BlockCopy(prefixBytes, 0, combined, 0, prefixBytes.Length);
        Buffer.BlockCopy(value, 0, combined, prefixBytes.Length, value.Length);
        return Convert.ToHexString(SHA256.HashData(combined));
    }
}