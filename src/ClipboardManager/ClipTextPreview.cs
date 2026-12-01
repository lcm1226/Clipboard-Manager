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

    protected override Size MeasureOverride(Size constraint)
    {
        if (Child is TextBlock text)
        {
            var display = Fit(text, Preview ?? string.Empty, constraint.Width, MaxLines);
            if (text.Text != display) text.Text = display;
        }
        return base.MeasureOverride(constraint);
    }

    private static string Fit(TextBlock text, string value, double width, int maxLines)
    {
        if (value.Length == 0 || width <= 0 || double.IsPositiveInfinity(width)) return value;
        var typeface = new Typeface(text.FontFamily, text.FontStyle, text.FontWeight, text.FontStretch);
        var dpi = VisualTreeHelper.GetDpi(text).PixelsPerDip;
        var budget = text.FontFamily.LineSpacing * text.FontSize * maxLines + 0.5;

        bool Fits(string candidate)
        {
            var formatted = new FormattedText(candidate, CultureInfo.CurrentCulture, text.FlowDirection,
                typeface, text.FontSize, text.Foreground, dpi) { MaxTextWidth = width };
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
