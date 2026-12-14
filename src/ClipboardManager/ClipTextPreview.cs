using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Size = System.Windows.Size;

namespace ClipboardManager;

public sealed class ClipTextPreview : Decorator
{
    private const string Suffix = " ...";

    public static readonly DependencyProperty PreviewProperty = DependencyProperty.Register(
        nameof(Preview), typeof(string), typeof(ClipTextPreview),
        new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public string Preview
    {
        get => (string)GetValue(PreviewProperty);
        set => SetValue(PreviewProperty, value);
    }

    public int MaxLines { get; set; } = 2;
    public double FirstLineInset { get; set; }
    public double NarrowCardTopInset { get; set; }
    private double topInset;

    protected override Size MeasureOverride(Size constraint)
    {
        topInset = 0;
        if (Child is not TextBlock text) return base.MeasureOverride(constraint);

        var value = Preview ?? string.Empty;
        var width = constraint.Width;
        string display;
        if (FirstLineInset > 0 && double.IsFinite(width) && value.Length > 0)
        {
            display = FitAroundControls(text, value, width, width - FirstLineInset) ?? Fit(text, value, width, MaxLines);
        }
        else display = Fit(text, value, width, MaxLines);

        if (text.Text != display) text.Text = display;
        text.Measure(new Size(width, Math.Max(0, constraint.Height - topInset)));
        return new Size(text.DesiredSize.Width, text.DesiredSize.Height + topInset);
    }

    protected override Size ArrangeOverride(Size arrangeSize)
    {
        Child?.Arrange(new Rect(0, topInset, arrangeSize.Width, Math.Max(0, arrangeSize.Height - topInset)));
        return arrangeSize;
    }

    private string? FitAroundControls(TextBlock text, string value, double width, double firstWidth)
    {
        if (firstWidth > 0 && !value.Contains('\n') && Format(text, value).WidthIncludingTrailingWhitespace <= firstWidth)
            return value;

        var hasSuffix = value.EndsWith(Suffix, StringComparison.Ordinal);
        var source = hasSuffix ? value[..^Suffix.Length] : value;
        var lineEnd = source.IndexOf('\n');
        if (lineEnd < 0) lineEnd = source.Length;
        var leadingLine = source[..lineEnd].TrimEnd();
        var starts = StringInfo.ParseCombiningCharacters(leadingLine);
        var low = 0;
        var high = starts.Length;
        while (low < high)
        {
            var count = (low + high + 1) / 2;
            var end = count == starts.Length ? leadingLine.Length : starts[count];
            if (firstWidth > 0 && Format(text, leadingLine[..end]).WidthIncludingTrailingWhitespace <= firstWidth)
                low = count;
            else
                high = count - 1;
        }
        if (low == 0)
        {
            topInset = NarrowCardTopInset;
            return null;
        }

        var length = low == starts.Length ? leadingLine.Length : starts[low];
        var first = leadingLine[..length].TrimEnd();
        var restAt = low == starts.Length ? lineEnd : length;
        var rest = source[restAt..].TrimStart();
        if (rest.Length == 0) return hasSuffix ? Fit(text, value, firstWidth, 1) : first;
        if (hasSuffix) rest += Suffix;
        return first + Environment.NewLine + Fit(text, rest, width, 1);
    }

    private static FormattedText Format(TextBlock text, string value)
    {
        var typeface = new Typeface(text.FontFamily, text.FontStyle, text.FontWeight, text.FontStretch);
        return new FormattedText(value, CultureInfo.CurrentCulture, text.FlowDirection,
            typeface, text.FontSize, text.Foreground, VisualTreeHelper.GetDpi(text).PixelsPerDip);
    }

    private static string Fit(TextBlock text, string value, double width, int maxLines)
    {
        if (value.Length == 0 || width <= 0 || double.IsPositiveInfinity(width)) return value;
        var budget = text.FontFamily.LineSpacing * text.FontSize * maxLines + 0.5;

        bool Fits(string candidate)
        {
            var formatted = Format(text, candidate);
            formatted.MaxTextWidth = width;
            return formatted.Height <= budget && formatted.Width <= width + 0.5;
        }

        if (Fits(value)) return value;
        var source = value.EndsWith(Suffix, StringComparison.Ordinal) ? value[..^Suffix.Length] : value;
        var boundaries = StringInfo.ParseCombiningCharacters(source);
        var best = "...";
        var low = 1;
        var high = boundaries.Length;
        while (low <= high)
        {
            var count = (low + high) / 2;
            var end = count == boundaries.Length ? source.Length : boundaries[count];
            var prefix = source[..end].TrimEnd();
            var candidate = prefix.Length == 0 ? "..." : prefix + Suffix;
            if (Fits(candidate))
            {
                best = candidate;
                low = count + 1;
            }
            else high = count - 1;
        }
        return best;
    }
}
