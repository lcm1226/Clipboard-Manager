using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ClipboardManager.Core;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using ContextMenu = System.Windows.Controls.ContextMenu;
using MenuItem = System.Windows.Controls.MenuItem;

namespace ClipboardManager;

public partial class MainWindow
{
    private void SearchButton_Click(object sender, RoutedEventArgs e)
    {
        if (SearchBar.IsVisible) CloseSearch(restoreFocus: true);
        else OpenSearch();
    }

    private void OpenSearch()
    {
        SearchBar.Visibility = Visibility.Visible;
        if (IsActive) SearchInput.Focus();
        SearchInput.SelectAll();
    }

    private void CloseSearch_Click(object sender, RoutedEventArgs e) => CloseSearch(restoreFocus: true);

    private void CloseSearch(bool restoreFocus)
    {
        if (SearchBar.Visibility != Visibility.Visible) return;
        SearchBar.Visibility = Visibility.Collapsed;
        if (SearchInput.Text.Length != 0) SearchInput.Clear();
        if (restoreFocus && IsActive) SearchButton.Focus();
    }

    private void SearchInput_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!IsLoaded) return;
        Refresh();
        FindVisualChild<ScrollViewer>(ClipList)?.ScrollToHome();
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
        {
            OpenSearch();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && SearchBar.IsVisible)
        {
            CloseSearch(restoreFocus: true);
            e.Handled = true;
        }
        else if (SearchInput.IsKeyboardFocusWithin && Keyboard.Modifiers == ModifierKeys.None &&
                 e.Key is Key.Down or Key.Enter)
        {
            var first = VisibleCards().FirstOrDefault();
            if (first is null) return;
            if (e.Key == Key.Down) FocusCard(first);
            else CopyEntry(first);
            e.Handled = true;
        }
    }

    private void Card_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: ClipboardEntry entry, IsKeyboardFocused: true } card) return;
        var modifiers = Keyboard.Modifiers;
        if (modifiers == ModifierKeys.None && e.Key == Key.Enter)
        {
            CopyEntry(entry);
            e.Handled = true;
        }
        else if (modifiers == ModifierKeys.None && e.Key is Key.Up or Key.Down or Key.Left or Key.Right)
        {
            if (e.Key is Key.Left or Key.Right)
            {
                if (ColumnsFor(entry.Kind == ClipboardEntryKind.Text) == 1) return;
                var cards = VisibleCards().ToList();
                var index = cards.IndexOf(entry) + (e.Key == Key.Left ? -1 : 1);
                if (cards.ElementAtOrDefault(index) is { } neighbor) FocusCard(neighbor);
            }
            else
            {
                var cardRows = rows.Where(row => !row.IsDivider).ToList();
                var rowIndex = cardRows.FindIndex(row => EntriesInRow(row).Contains(entry));
                var column = rowIndex < 0 ? 0 : EntriesInRow(cardRows[rowIndex]).ToList().IndexOf(entry);
                var nextIndex = rowIndex + (e.Key == Key.Up ? -1 : 1);
                if (cardRows.ElementAtOrDefault(nextIndex) is { } next)
                {
                    var nextCards = EntriesInRow(next);
                    if ((nextCards.ElementAtOrDefault(column) ?? nextCards.FirstOrDefault()) is { } neighbor)
                        FocusCard(neighbor);
                }
                else if (nextIndex < 0 && SearchBar.IsVisible) SearchInput.Focus();
            }
            e.Handled = true;
        }
        else if (modifiers == ModifierKeys.Control && e.Key is Key.Up or Key.Down)
        {
            var target = ReorderNeighbor(entry, e.Key == Key.Down);
            if (target is not null) MoveCard(entry, target, after: e.Key == Key.Down);
            e.Handled = true;
        }
        else if (e.Key == Key.Apps || (e.Key == Key.F10 && modifiers == ModifierKeys.Shift))
        {
            OpenEntryMenu(card, entry);
            e.Handled = true;
        }
    }

    private void Entry_Menu(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: ClipboardEntry entry } card) return;
        OpenEntryMenu(card, entry);
        e.Handled = true;
    }

    private void OpenEntryMenu(FrameworkElement card, ClipboardEntry entry)
    {
        var menu = new ContextMenu { PlacementTarget = card };
        Add(menu, "다시 복사", () => CopyEntry(entry));
        foreach (var down in new[] { false, true })
        {
            var target = ReorderNeighbor(entry, down);
            var option = new MenuItem
            {
                Header = down ? "다음 위치로 이동" : "이전 위치로 이동",
                IsEnabled = target is not null,
                InputGestureText = down ? "Ctrl+↓" : "Ctrl+↑"
            };
            option.Click += (_, _) => { if (target is not null) MoveCard(entry, target, down); };
            menu.Items.Add(option);
        }
        menu.IsOpen = true;
    }

    private ClipboardEntry? ReorderNeighbor(ClipboardEntry entry, bool down)
    {
        var section = VisibleCards().Where(item => item.IsPinned == entry.IsPinned).ToList();
        var index = section.IndexOf(entry);
        return index < 0 ? null : section.ElementAtOrDefault(down ? index + 1 : index - 1);
    }

    private void MoveCard(ClipboardEntry entry, ClipboardEntry target, bool after)
    {
        if (!history.Move(entry.Id, target.Id, after)) return;
        Persist();
        if (IsActive) FocusCard(entry);
    }

    private IEnumerable<ClipboardEntry> VisibleCards() => rows.SelectMany(EntriesInRow);

    private static IEnumerable<ClipboardEntry> EntriesInRow(ClipRow row) => row switch
    {
        TextClipRow text => text.Entries,
        MediaClipRow media => media.Entries,
        _ => []
    };

    private void FocusCard(ClipboardEntry entry)
    {
        var row = rows.FirstOrDefault(row => EntriesInRow(row).Contains(entry));
        if (row is null) return;
        ClipList.ScrollIntoView(row);
        ClipList.UpdateLayout();
        if (ClipList.ItemContainerGenerator.ContainerFromItem(row) is DependencyObject container)
            FindCard(container, entry)?.Focus();
    }

    private static Border? FindCard(DependencyObject element, ClipboardEntry entry)
    {
        if (element is Border { Focusable: true, DataContext: ClipboardEntry item } card && item == entry) return card;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++)
        {
            var match = FindCard(VisualTreeHelper.GetChild(element, i), entry);
            if (match is not null) return match;
        }
        return null;
    }
}
