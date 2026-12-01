namespace ClipboardManager.Core;

public sealed class ClipboardHistory
{
    public const int DefaultLimit = 20;
    public static IReadOnlyList<int> SupportedLimits { get; } = Array.AsReadOnly(new[] { 20, 30, 50, 100 });

    private readonly List<ClipboardEntry> entries = [];
    public IReadOnlyList<ClipboardEntry> Entries => entries;
    public IEnumerable<ClipboardEntry> TextEntries => entries.Where(IsText);
    public IEnumerable<ClipboardEntry> MediaEntries => entries.Where(entry => !IsText(entry));
    public int PinnedCount => entries.Count(entry => entry.IsPinned);
    public int Limit { get; private set; } = DefaultLimit;

    public IEnumerable<ClipboardEntry> Search(bool textTab, string? query)
    {
        var category = textTab ? TextEntries : MediaEntries;
        if (string.IsNullOrWhiteSpace(query)) return category;
        var term = query.Trim();
        return category.Where(entry => entry.Kind switch
        {
            ClipboardEntryKind.Text => Contains(entry.Text, term),
            ClipboardEntryKind.FileList => entry.Paths?.Any(path => Contains(path, term)) == true,
            _ => Contains(entry.DisplayText, term)
        });
    }

    private static bool Contains(string? value, string term) =>
        value?.Contains(term, StringComparison.OrdinalIgnoreCase) == true;

    public void Replace(IEnumerable<ClipboardEntry> savedEntries, int? savedLimit = null)
    {
        var ordered = savedEntries.OrderByDescending(entry => entry.IsPinned).ToList();
        entries.Clear();
        entries.AddRange(ordered);
        // Older profiles had two separate limits. Fit their existing history on first load.
        Limit = savedLimit is int limit && SupportedLimits.Contains(limit) && limit >= PinnedCount
            ? limit
            : SupportedLimits.FirstOrDefault(option => option >= entries.Count, SupportedLimits[^1]);
        Trim();
    }

    public bool TrySetLimit(int limit)
    {
        if (!SupportedLimits.Contains(limit) || PinnedCount > limit) return false;
        Limit = limit;
        Trim();
        return true;
    }

    public bool Add(ClipboardEntry entry)
    {
        var existing = entries.Find(item => item.Fingerprint == entry.Fingerprint);
        if (existing is { IsPinned: true })
        {
            existing.CreatedAt = DateTimeOffset.UtcNow;
            return true;
        }
        if (existing is null && PinnedCount >= Limit) return false;

        if (existing is not null) entries.Remove(existing);
        entry.CreatedAt = DateTimeOffset.UtcNow;
        entries.Insert(PinnedCount, entry);
        Trim();
        return true;
    }

    public bool TryTogglePin(Guid id, out bool isPinned)
    {
        var entry = entries.Find(item => item.Id == id);
        if (entry is null)
        {
            isPinned = false;
            return false;
        }
        entries.Remove(entry);
        entry.IsPinned = isPinned = !entry.IsPinned;
        entry.PinnedAt = isPinned ? DateTimeOffset.UtcNow : null;
        entries.Insert(isPinned ? 0 : PinnedCount, entry);
        return true;
    }

    public bool CanReorder(Guid sourceId, Guid targetId)
    {
        if (sourceId == targetId) return false;
        var source = entries.Find(entry => entry.Id == sourceId);
        var target = entries.Find(entry => entry.Id == targetId);
        return source is not null && target is not null && InSameSection(source, target);
    }

    public bool Move(Guid sourceId, Guid targetId, bool after)
    {
        if (!CanReorder(sourceId, targetId)) return false;
        var target = entries.First(entry => entry.Id == targetId);
        var slots = Enumerable.Range(0, entries.Count)
            .Where(index => InSameSection(entries[index], target)).ToArray();
        var section = slots.Select(index => entries[index]).ToList();
        var oldIndex = section.FindIndex(entry => entry.Id == sourceId);
        var source = section[oldIndex];
        section.RemoveAt(oldIndex);
        var newIndex = section.IndexOf(target) + (after ? 1 : 0);
        if (oldIndex == newIndex) return false;

        section.Insert(newIndex, source);
        for (var index = 0; index < slots.Length; index++) entries[slots[index]] = section[index];
        return true;
    }

    public bool Remove(Guid id) => entries.RemoveAll(entry => entry.Id == id) > 0;
    public void Clear() => entries.Clear();
    public void ClearCategory(bool text) => entries.RemoveAll(entry => IsText(entry) == text);

    private static bool IsText(ClipboardEntry entry) => entry.Kind == ClipboardEntryKind.Text;
    private static bool InSameSection(ClipboardEntry left, ClipboardEntry right) =>
        left.IsPinned == right.IsPinned && IsText(left) == IsText(right);

    private void Trim()
    {
        while (entries.Count > Limit)
        {
            // Moving a card only changes its display order, not its retention priority.
            var oldest = entries.Where(entry => !entry.IsPinned).MinBy(entry => entry.CreatedAt);
            if (oldest is null) break;
            entries.Remove(oldest);
        }
    }
}
