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
Check(history.TextEntries.Count() == 20, "text cap");
for (var index = 0; index < 25; index++) history.Add(ClipboardEntry.FromImage([(byte)index]));
Check(history.MediaEntries.Count() == 20, "media cap");
Check(history.Entries.Count == 40, "independent caps");
var missing = ClipboardEntry.FromFiles([Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".missing")]);
Check(missing.IsMissing, "missing path");
history.Add(missing); history.Remove(missing.Id);
Check(!history.Entries.Any(x => x.Id == missing.Id), "delete");
var longPreview = ClipboardEntry.FromText("**Chunk 9 완료**\n\n1. **What changed**\n- detail");
Check(longPreview.PreviewText == "**Chunk 9 완료**" + Environment.NewLine + "1. **What changed**  ...", "long preview ellipsis");

var pins = new ClipboardHistory();
var pinEntries = Enumerable.Range(0, 9).Select(index => ClipboardEntry.FromText($"pin-{index}")).ToList();
foreach (var entry in pinEntries) pins.Add(entry);
for (var index = 0; index < 8; index++)
{
    Check(pins.TryTogglePin(pinEntries[index].Id, out var pinned) && pinned, $"pin {index + 1} accepted");
    Thread.Sleep(2);
}
Check(!pins.TryTogglePin(pinEntries[8].Id, out _), "ninth pin rejected");
Check(pins.PinnedCount == 8, "pin maximum is eight");
Check(pins.Entries.First().Id == pinEntries[7].Id, "latest pin is first");
for (var index = 0; index < 25; index++) pins.Add(ClipboardEntry.FromText($"overflow-{index}"));
Check(pins.TextEntries.Count() == 20, "pin history still respects category cap");
Check(pinEntries.Take(8).All(entry => pins.Entries.Any(x => x.Fingerprint == entry.Fingerprint && x.IsPinned)), "pinned entries survive trimming");
pins.Add(ClipboardEntry.FromText("pin-7"));
Check(pins.Entries.First().Text == "pin-7" && pins.Entries.First().IsPinned, "duplicate copy preserves pin");
Check(pins.TryTogglePin(pins.Entries.First().Id, out var nowPinned) && !nowPinned, "pin toggles off");

if (failures.Count > 0)
{
    Console.Error.WriteLine(string.Join(Environment.NewLine, failures.Select(x => "FAIL " + x)));
    return 1;
}
Console.WriteLine("All core tests passed.");
return 0;