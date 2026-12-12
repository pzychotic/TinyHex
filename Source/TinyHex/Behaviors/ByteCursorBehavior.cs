using Microsoft.Xaml.Behaviors;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TinyHex.Models;

namespace TinyHex.Behaviors;

/// <summary>
/// Drives the byte cursor of the associated hex view list: a click on a byte executes <see cref="SetCommand"/> with its
/// file offset, and the cursor keys execute <see cref="MoveCommand"/> with a <see cref="CursorMoveRequest"/>. The rows
/// must be shown in <see cref="TextBlock"/>s with a <see cref="SearchHighlight"/> row in a monospaced font.
/// </summary>
public sealed class ByteCursorBehavior : Behavior<ListBox>
{
    public static readonly DependencyProperty SetCommandProperty =
        DependencyProperty.Register(nameof(SetCommand), typeof(ICommand), typeof(ByteCursorBehavior));

    public static readonly DependencyProperty MoveCommandProperty =
        DependencyProperty.Register(nameof(MoveCommand), typeof(ICommand), typeof(ByteCursorBehavior));

    /// <summary>Puts the cursor on the file offset given as a <see cref="long"/>.</summary>
    public ICommand? SetCommand
    {
        get => (ICommand?)GetValue(SetCommandProperty);
        set => SetValue(SetCommandProperty, value);
    }

    /// <summary>Moves the cursor as the <see cref="CursorMoveRequest"/> given says.</summary>
    public ICommand? MoveCommand
    {
        get => (ICommand?)GetValue(MoveCommandProperty);
        set => SetValue(MoveCommandProperty, value);
    }

    protected override void OnAttached()
    {
        base.OnAttached();
        AssociatedObject.PreviewMouseLeftButtonDown += OnPreviewMouseLeftButtonDown;
        AssociatedObject.PreviewKeyDown += OnPreviewKeyDown;
    }

    protected override void OnDetaching()
    {
        AssociatedObject.PreviewMouseLeftButtonDown -= OnPreviewMouseLeftButtonDown;
        AssociatedObject.PreviewKeyDown -= OnPreviewKeyDown;
        base.OnDetaching();
    }

    private void OnPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (FindRowText(e.OriginalSource as DependencyObject) is not { } textBlock ||
            SearchHighlight.GetRow(textBlock) is not { } row)
            return;

        // a click on the offset column only selects the row, which the list does by itself
        int column = (int)(e.GetPosition(textBlock).X / CharacterWidth(textBlock));
        if (HexRowFormatter.ByteAt(row, column) is not int index)
            return;

        Execute(SetCommand, row.Offset + index);
        // Moving the cursor redraws the rows, which removes the Run that was clicked from the row's text. The
        // MouseLeftButtonDown that follows starts from that detached Run, so it never reaches the item, which would
        // otherwise take the keyboard focus (e.g. from the Go to box) itself.
        if (ItemsControl.ContainerFromElement(AssociatedObject, textBlock) is ListBoxItem item)
            item.Focus();
        else
            AssociatedObject.Focus();
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        bool control = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
        CursorMove? move = e.Key switch
        {
            Key.Left => CursorMove.Left,
            Key.Right => CursorMove.Right,
            Key.Up => CursorMove.Up,
            Key.Down => CursorMove.Down,
            Key.PageUp => CursorMove.PageUp,
            Key.PageDown => CursorMove.PageDown,
            Key.Home => control ? CursorMove.FileStart : CursorMove.RowStart,
            Key.End => control ? CursorMove.FileEnd : CursorMove.RowEnd,
            _ => null,
        };
        if (move is not CursorMove cursorMove)
            return;

        Execute(MoveCommand, new CursorMoveRequest(cursorMove, PageRows()));
        e.Handled = true;
    }

    private static void Execute(ICommand? command, object parameter)
    {
        if (command?.CanExecute(parameter) == true)
            command.Execute(parameter);
    }

    /// <summary>The rows a page moves: one less than the list shows, so one row stays in view.</summary>
    private int PageRows()
    {
        // with content scrolling, the viewport is measured in items
        var scrollViewer = FindVisualChild<ScrollViewer>(AssociatedObject);
        return scrollViewer is null ? 1 : Math.Max(1, (int)scrollViewer.ViewportHeight - 1);
    }

    private static TextBlock? FindRowText(DependencyObject? element)
    {
        for (; element is not null and not ListBoxItem; element = Parent(element))
        {
            if (element is TextBlock textBlock && SearchHighlight.GetRow(textBlock) is not null)
                return textBlock;
        }
        return null;

        // a click on a highlighted part of a row comes from its Run, which is not part of the visual tree
        static DependencyObject? Parent(DependencyObject element) =>
            element is Visual ? VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element);
    }

    private static double CharacterWidth(TextBlock textBlock)
    {
        var text = new FormattedText("0", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(textBlock.FontFamily, textBlock.FontStyle, textBlock.FontWeight, textBlock.FontStretch),
            textBlock.FontSize, Brushes.Black, VisualTreeHelper.GetDpi(textBlock).PixelsPerDip);
        return text.WidthIncludingTrailingWhitespace;
    }

    private static T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
    {
        if (parent is T found)
            return found;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            if (FindVisualChild<T>(VisualTreeHelper.GetChild(parent, i)) is { } result)
                return result;
        }
        return null;
    }
}
