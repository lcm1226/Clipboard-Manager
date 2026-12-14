using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using ClipboardManager.Core;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;

namespace ClipboardManager;

public abstract record ClipRow
{
    public bool IsDivider => this is PinDividerRow;
}

public sealed record TextClipRow(ClipboardEntry[] Entries, int Columns) : ClipRow;
public sealed record MediaClipRow(ClipboardEntry[] Entries, int Columns) : ClipRow;
public sealed record PinDividerRow : ClipRow;

public partial class MainWindow
{
    private const string ReorderFormat = "ClipboardManager.InternalReorder";
    private Guid? pendingDragId;
    private Point dragOrigin;
    private Guid? activeDragId;
    private AdornerLayer? dropLayer;
    private DropIndicator? dropIndicator;
    private long nextScrollAt;

    private void Entry_DragStart(object sender, MouseButtonEventArgs e)
    {
        pendingDragId = null;
        if (sender is not FrameworkElement { DataContext: ClipboardEntry entry } card ||
            e.OriginalSource is DependencyObject source && FindVisualParent<Button>(source) is not null)
            return;

        if (IsActive) card.Focus();
        pendingDragId = entry.Id;
        dragOrigin = e.GetPosition(card);
    }

    private void Entry_DragMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed)
        {
            pendingDragId = null;
            return;
        }
        if (sender is not FrameworkElement { DataContext: ClipboardEntry entry } card ||
            pendingDragId != entry.Id) return;

        var delta = e.GetPosition(card) - dragOrigin;
        if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance) return;

        pendingDragId = null;
        activeDragId = entry.Id;
        var enabled = ToolTipService.GetIsEnabled(card);
        ToolTipService.SetIsEnabled(card, false);
        try
        {
            var data = new System.Windows.DataObject(ReorderFormat, entry.Id.ToString("D"));
            System.Windows.DragDrop.DoDragDrop(card, data, System.Windows.DragDropEffects.Move);
        }
        finally
        {
            activeDragId = null;
            RemoveDropIndicator();
            ToolTipService.SetIsEnabled(card, enabled);
        }
    }

    private void Entry_DragOver(object sender, System.Windows.DragEventArgs e)
    {
        e.Handled = true;
        e.Effects = System.Windows.DragDropEffects.None;
        if (sender is not FrameworkElement card || !TryGetDrop(card, e, out _, out var target, out var after))
        {
            RemoveDropIndicator();
            return;
        }

        e.Effects = System.Windows.DragDropEffects.Move;
        var horizontal = ColumnsFor(target.Kind == ClipboardEntryKind.Text) > 1;
        if (dropIndicator?.AdornedElement == card && dropIndicator.After == after) return;
        RemoveDropIndicator();
        dropLayer = AdornerLayer.GetAdornerLayer(card);
        if (dropLayer is null) return;
        dropIndicator = new DropIndicator(card, horizontal, after);
        dropLayer.Add(dropIndicator);
    }

    private void Entry_DragLeave(object sender, System.Windows.DragEventArgs e)
    {
        if (dropIndicator?.AdornedElement == sender) RemoveDropIndicator();
    }

    private void Entry_Drop(object sender, System.Windows.DragEventArgs e)
    {
        RemoveDropIndicator();
        e.Handled = true;
        e.Effects = System.Windows.DragDropEffects.None;
        if (sender is not FrameworkElement card || !TryGetDrop(card, e, out var source, out var target, out var after))
            return;
        if (!history.Move(source, target.Id, after)) return;
        e.Effects = System.Windows.DragDropEffects.Move;
        Persist();
    }

    private bool TryGetDrop(FrameworkElement card, System.Windows.DragEventArgs e, out Guid source,
        out ClipboardEntry target, out bool after)
    {
        source = activeDragId.GetValueOrDefault();
        target = (card.DataContext as ClipboardEntry)!;
        after = false;
        if (activeDragId is null || target is null ||
            !e.Data.GetDataPresent(ReorderFormat, autoConvert: false) ||
            e.Data.GetData(ReorderFormat, autoConvert: false) is not string payload ||
            !Guid.TryParse(payload, out var payloadId) || payloadId != source ||
            !history.CanReorder(source, target.Id)) return false;

        var position = e.GetPosition(card);
        after = ColumnsFor(target.Kind == ClipboardEntryKind.Text) == 1
            ? position.Y >= card.ActualHeight / 2
            : position.X >= card.ActualWidth / 2;
        return true;
    }

    private void List_PreviewDragOver(object sender, System.Windows.DragEventArgs e)
    {
        // A drop on the separator, list padding, or scrollbar has no effect.
        e.Effects = System.Windows.DragDropEffects.None;
        if (activeDragId is null || !e.Data.GetDataPresent(ReorderFormat, autoConvert: false) ||
            Environment.TickCount64 < nextScrollAt) return;
        var scroll = FindVisualChild<ScrollViewer>(ClipList);
        if (scroll is null) return;
        var y = e.GetPosition(scroll).Y;
        if (y < 16) scroll.LineUp();
        else if (y > scroll.ViewportHeight - 16) scroll.LineDown();
        else return;
        nextScrollAt = Environment.TickCount64 + 50;
    }

    private void RemoveDropIndicator()
    {
        if (dropIndicator is not null) dropLayer?.Remove(dropIndicator);
        dropIndicator = null;
        dropLayer = null;
    }

    private sealed class DropIndicator : Adorner
    {
        private static readonly Pen Line = CreatePen();
        private readonly bool horizontalList;
        public bool After { get; }

        public DropIndicator(UIElement card, bool horizontalList, bool after) : base(card)
        {
            this.horizontalList = horizontalList;
            After = after;
            IsHitTestVisible = false;
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            var size = AdornedElement.RenderSize;
            if (horizontalList)
            {
                var x = After ? size.Width : 0;
                drawingContext.DrawLine(Line, new Point(x, 0), new Point(x, size.Height));
            }
            else
            {
                var y = After ? size.Height : 0;
                drawingContext.DrawLine(Line, new Point(0, y), new Point(size.Width, y));
            }
        }

        private static Pen CreatePen()
        {
            var pen = new Pen(new SolidColorBrush(Color.FromRgb(97, 183, 232)), 2);
            pen.Freeze();
            return pen;
        }
    }
}
