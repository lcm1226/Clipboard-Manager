namespace ClipboardManager.Core;

public sealed class ClipboardHistory
{
    public const int CategoryLimit = 20;
    public const int PinLimit = 8;
    private readonly List<ClipboardEntry> _entries = [];
    public IReadOnlyList<ClipboardEntry> Entries => _entries;
    public IEnumerable<ClipboardEntry> TextEntries => _entries.Where(x => x.Kind == ClipboardEntryKind.Text);
    public IEnumerable<ClipboardEntry> MediaEntries => _entries.Where(x => x.Kind != ClipboardEntryKind.Text);
    public int PinnedCount => _entries.Count(x => x.IsPinned);

    public void Replace(IEnumerable<ClipboardEntry> entries)
    {
        _entries.Clear();
        _entries.AddRange(entries);
        SortEntries();
        TrimCategory(x => x.Kind == ClipboardEntryKind.Text);
        TrimCategory(x => x.Kind != ClipboardEntryKind.Text);
    }

    public void Add(ClipboardEntry entry)
    {
        var existing = _entries.FirstOrDefault(x => x.Fingerprint == entry.Fingerprint);
        if (existing is not null)
        {
            entry.IsPinned = existing.IsPinned;
            entry.PinnedAt = existing.PinnedAt;
            _entries.Remove(existing);
        }
        entry.CreatedAt = DateTimeOffset.Now;
        _entries.Add(entry);
        SortEntries();
        TrimCategory(x => x.Kind == ClipboardEntryKind.Text);
        TrimCategory(x => x.Kind != ClipboardEntryKind.Text);
    }

    public bool TryTogglePin(Guid id, out bool isPinned)
    {
        var entry = _entries.FirstOrDefault(x => x.Id == id);
        if (entry is null) { isPinned = false; return false; }
        if (entry.IsPinned)
        {
            entry.IsPinned = false;
            entry.PinnedAt = null;
            isPinned = false;
        }
        else
        {
            if (PinnedCount >= PinLimit) { isPinned = false; return false; }
            entry.IsPinned = true;
            entry.PinnedAt = DateTimeOffset.Now;
            isPinned = true;
        }
        SortEntries();
        return true;
    }

    public bool Remove(Guid id) => _entries.RemoveAll(x => x.Id == id) > 0;
    public void Clear() => _entries.Clear();
    public void ClearCategory(bool text) => _entries.RemoveAll(x => (x.Kind == ClipboardEntryKind.Text) == text);

    private void SortEntries() => _entries.Sort((left, right) =>
    {
        if (left.IsPinned != right.IsPinned) return left.IsPinned ? -1 : 1;
        return left.IsPinned
            ? Nullable.Compare(right.PinnedAt, left.PinnedAt)
            : right.CreatedAt.CompareTo(left.CreatedAt);
    });

    private void TrimCategory(Func<ClipboardEntry, bool> category)
    {
        while (_entries.Count(category) > CategoryLimit)
        {
            var candidate = _entries.LastOrDefault(x => category(x) && !x.IsPinned);
            if (candidate is null) break;
            _entries.Remove(candidate);
        }
    }
}