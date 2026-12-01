using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;

namespace ClipboardManager.Core;

public enum ClipboardEntryKind { Text, Image, FileList }

public sealed class ClipboardEntry
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public ClipboardEntryKind Kind { get; init; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.Now;
    public string Fingerprint { get; init; } = "";
    public string? Text { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public byte[]? ImageBytes { get; set; }
    public List<string>? Paths { get; init; }
    public bool IsPinned { get; set; }
    public DateTimeOffset? PinnedAt { get; set; }

    [JsonIgnore]
    public string DisplayText => Kind switch
    {
        ClipboardEntryKind.Text => Text ?? "",
        ClipboardEntryKind.FileList => Paths is { Count: > 0 } ? Path.GetFileName(Paths[0]) + (Paths.Count > 1 ? $" +{Paths.Count - 1}" : "") : "파일",
        _ => "이미지"
    };

    [JsonIgnore]
    public string PreviewText
    {
        get
        {
            if (Kind != ClipboardEntryKind.Text) return DisplayText;
            var remaining = Text.AsSpan();
            var first = ReadOnlySpan<char>.Empty;
            var second = ReadOnlySpan<char>.Empty;
            var truncated = false;
            while (!remaining.IsEmpty)
            {
                var end = remaining.IndexOf('\n');
                var line = (end < 0 ? remaining : remaining[..end]).TrimEnd();
                remaining = end < 0 ? [] : remaining[(end + 1)..];
                if (line.IsEmpty) continue;
                if (!second.IsEmpty)
                {
                    truncated = true;
                    break;
                }
                if (line.Length > 120)
                {
                    line = line[..117];
                    truncated = true;
                }
                if (first.IsEmpty) first = line;
                else second = line;
            }
            var preview = second.IsEmpty ? first.ToString() : string.Concat(first, Environment.NewLine, second);
            return truncated ? preview + "  ..." : preview;
        }
    }

    [JsonIgnore]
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
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(prefixBytes);
        hash.AppendData(value);
        return Convert.ToHexString(hash.GetHashAndReset());
    }
}
