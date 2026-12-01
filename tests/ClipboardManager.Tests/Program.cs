using ClipboardManager.Core;

var failures = new List<string>();
void Check(bool condition, string name)
{
    if (!condition) failures.Add(name); else Console.WriteLine($"PASS {name}");
}

var history = new ClipboardHistory();
history.Add(ClipboardEntry.FromText("alpha"));
history.Add(ClipboardEntry.FromText("beta"));
history.Add(ClipboardEntry.FromText("alpha"));
Check(history.TextEntries.Count() == 2, "duplicate text is not added");
Check(history.TextEntries.First().Text == "alpha", "duplicate moves to top");
for (var index = 0; index < 25; index++) history.Add(ClipboardEntry.FromText($"text-{index}"));
Check(history.TextEntries.Count() == 20, "default limit is 20");
for (var index = 0; index < 25; index++) history.Add(ClipboardEntry.FromImage([(byte)index]));
Check(history.MediaEntries.Count() == 20 && !history.TextEntries.Any(), "one limit spans both tabs");
var missing = ClipboardEntry.FromFiles([Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".missing")]);
Check(missing.IsMissing, "missing path");
history.Add(missing); history.Remove(missing.Id);
Check(!history.Entries.Any(x => x.Id == missing.Id), "delete");
var longPreview = ClipboardEntry.FromText("**Chunk 9 완료**\n\n1. **What changed**\n- detail");
Check(longPreview.PreviewText == "**Chunk 9 완료**" + Environment.NewLine + "1. **What changed**  ...", "long preview ellipsis");
var longLine = ClipboardEntry.FromText("\r\n " + new string('o', 1_000_000) + "\r\n   \r\n두 번째 줄");
Check(longLine.PreviewText == " " + new string('o', 116) + Environment.NewLine + "두 번째 줄  ...",
    "large text is previewed with the same wrapping and cutoff");

var pins = new ClipboardHistory();
pins.TrySetLimit(30);
var pinEntries = Enumerable.Range(0, 25).Select(index => ClipboardEntry.FromText($"pin-{index}")).ToList();
foreach (var entry in pinEntries) pins.Add(entry);
Check(pinEntries.All(entry => pins.TryTogglePin(entry.Id, out var pinned) && pinned), "all 25 pins accepted");
Check(pins.PinnedCount == 25 && pins.Entries.First().Id == pinEntries[^1].Id, "latest pin is first");
Check(!pins.TrySetLimit(20) && pins.Limit == 30, "cannot lower limit below existing pin count");
for (var index = 0; index < 25; index++) pins.Add(ClipboardEntry.FromText($"overflow-{index}"));
Check(pins.Entries.Count == 30, "pins count toward total limit");
Check(pinEntries.All(entry => pins.Entries.Any(x => x.Id == entry.Id && x.IsPinned)), "pinned entries survive trimming");
pins.Add(ClipboardEntry.FromText("pin-0"));
Check(pins.Entries.First().Id == pinEntries[^1].Id && pins.Entries.Last(entry => entry.IsPinned).Id == pinEntries[0].Id,
    "duplicate copy preserves pin and manual order");
Check(pins.TryTogglePin(pins.Entries.First().Id, out var nowPinned) && !nowPinned, "pin toggles off");

var original = pins.Entries.ToArray();
var firstPin = original.First(entry => entry.IsPinned);
var lastPin = original.Last(entry => entry.IsPinned);
var firstRegular = original.First(entry => !entry.IsPinned);
Check(pins.Move(lastPin.Id, firstPin.Id, after: false) && pins.Entries[0].Id == lastPin.Id, "pins reorder by insertion");
Check(!pins.Move(lastPin.Id, firstRegular.Id, after: true), "move cannot cross the pin boundary");
var reloaded = new ClipboardHistory();
reloaded.Replace(pins.Entries, pins.Limit);
Check(reloaded.Entries.Select(entry => entry.Id).SequenceEqual(pins.Entries.Select(entry => entry.Id)), "manual order survives reload");

var legacy = new ClipboardHistory();
legacy.Replace(Enumerable.Range(0, 40).Select(i => ClipboardEntry.FromText($"legacy-{i}")));
Check(legacy.Limit == 50 && legacy.Entries.Count == 40, "legacy profile keeps its existing entries");
Check(legacy.TrySetLimit(100) && legacy.Limit == 100 &&
      legacy.TrySetLimit(30) && legacy.Entries.Count == 30 &&
      legacy.TrySetLimit(20) && legacy.Entries.Count == 20 &&
      !legacy.TrySetLimit(25), "supports exactly the offered limits");

var order = new ClipboardHistory();
var oldest = ClipboardEntry.FromText("oldest");
var newest = ClipboardEntry.FromText("newest");
var file = ClipboardEntry.FromFiles([Path.Combine(Path.GetTempPath(), "verification-file.txt")]);
order.Add(oldest);
order.Add(file);
order.Add(newest);
oldest.CreatedAt = DateTimeOffset.UnixEpoch;
Check(!order.Move(oldest.Id, file.Id, after: false), "cannot move an entry into the other tab");
Check(order.Move(oldest.Id, newest.Id, after: false) &&
      order.Entries.Select(entry => entry.Id).SequenceEqual(new[] { oldest.Id, file.Id, newest.Id }),
    "text reorder leaves the media slot in place");
for (var i = 0; i < 18; i++) order.Add(ClipboardEntry.FromText($"new-{i}"));
Check(order.Entries.Count == 20 && order.Entries.All(entry => entry.Id != oldest.Id),
    "moving an item does not change which entry is oldest");
foreach (var entry in order.Entries.ToArray()) order.TryTogglePin(entry.Id, out _);
Check(!order.Add(ClipboardEntry.FromText("no slots left")) && order.Entries.Count == 20 && order.PinnedCount == 20,
    "an entirely pinned history does not silently drop a pin");

var search = new ClipboardHistory();
var fullText = ClipboardEntry.FromText("미리보기 첫 줄\n두 번째 줄\nHidden Search Token");
var files = ClipboardEntry.FromFiles([Path.Combine(Path.GetTempPath(), "first.txt"), Path.Combine(Path.GetTempPath(), "Slides.PDF")]);
var img = ClipboardEntry.FromImage([1, 2, 3]);
search.Add(fullText);
search.Add(files);
search.Add(img);
Check(search.Search(true, "  hidden SEARCH token  ").Single() == fullText, "search checks full text case-insensitively");
Check(search.Search(false, "SLIDES.pdf").Single() == files, "search checks every path in a multi-file clip");
Check(!search.Search(true, "slides").Any() && search.Search(false, "  ").Count() == 2,
    "search respects active tab and blank query restores all");

if (failures.Count > 0)
{
    Console.Error.WriteLine(string.Join(Environment.NewLine, failures.Select(x => "FAIL " + x)));
    return 1;
}
Console.WriteLine("All core tests passed.");
return 0;
