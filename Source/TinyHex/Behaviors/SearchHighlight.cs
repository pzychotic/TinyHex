using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using TinyHex.Models;

namespace TinyHex.Behaviors;

/// <summary>
/// Shows a <see cref="HexRow"/> in a <see cref="TextBlock"/> with its search hits and the byte cursor highlighted in
/// both the hex and the ASCII column: set <c>Row</c> to the row, <c>Highlights</c> to the hits and <c>CursorOffset</c>
/// to the cursor's file offset. The hit colors are the resources <c>SearchMatchBrush</c>, <c>SearchCurrentBrush</c>
/// and <c>SearchCurrentTextBrush</c>; the cursor uses the system highlight colors, drawn over a hit.
/// </summary>
public static class SearchHighlight
{
    public static readonly DependencyProperty RowProperty =
        DependencyProperty.RegisterAttached("Row", typeof(HexRow), typeof(SearchHighlight),
            new PropertyMetadata(null, OnChanged));

    public static readonly DependencyProperty HighlightsProperty =
        DependencyProperty.RegisterAttached("Highlights", typeof(SearchHighlights), typeof(SearchHighlight),
            new PropertyMetadata(null, OnChanged));

    public static readonly DependencyProperty CursorOffsetProperty =
        DependencyProperty.RegisterAttached("CursorOffset", typeof(long), typeof(SearchHighlight),
            new PropertyMetadata(-1L, OnChanged));

    public static HexRow? GetRow(TextBlock element) => (HexRow?)element.GetValue(RowProperty);

    public static void SetRow(TextBlock element, HexRow? value) => element.SetValue(RowProperty, value);

    public static SearchHighlights? GetHighlights(TextBlock element) =>
        (SearchHighlights?)element.GetValue(HighlightsProperty);

    public static void SetHighlights(TextBlock element, SearchHighlights? value) =>
        element.SetValue(HighlightsProperty, value);

    public static long GetCursorOffset(TextBlock element) => (long)element.GetValue(CursorOffsetProperty);

    public static void SetCursorOffset(TextBlock element, long value) => element.SetValue(CursorOffsetProperty, value);

    private enum Style : byte { None, Match, Current, Cursor }

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBlock textBlock)
            return;

        var row = GetRow(textBlock);
        var text = row?.ToString() ?? "";
        var highlights = row is not null && GetHighlights(textBlock) is { } all
            ? all.For(row.Offset, row.Bytes.Length)
            : [];
        long cursor = row is not null ? GetCursorOffset(textBlock) - row.Offset : -1;
        bool hasCursor = row is not null && cursor >= 0 && cursor < row.Bytes.Length;
        if (highlights.Count == 0 && !hasCursor)
        {
            textBlock.Text = text;
            return;
        }

        // the style of each character: the hits' byte ranges in both columns, then the cursor on top
        var styles = new Style[text.Length];
        foreach (var h in highlights)
        {
            var style = h.IsCurrent ? Style.Current : Style.Match;
            Fill(styles, HexRowFormatter.HexColumn(row!, h.Start), HexRowFormatter.HexColumn(row!, h.Start + h.Length - 1) + 2,
                style);
            Fill(styles, HexRowFormatter.AsciiColumn(row!, h.Start), HexRowFormatter.AsciiColumn(row!, h.Start + h.Length),
                style);
        }
        if (hasCursor)
        {
            int index = (int)cursor;
            Fill(styles, HexRowFormatter.HexColumn(row!, index), HexRowFormatter.HexColumn(row!, index) + 2, Style.Cursor);
            Fill(styles, HexRowFormatter.AsciiColumn(row!, index), HexRowFormatter.AsciiColumn(row!, index) + 1,
                Style.Cursor);
        }

        // one run for each stretch of characters with the same style
        textBlock.Inlines.Clear();
        int start = 0;
        for (int i = 1; i <= text.Length; i++)
        {
            if (i < text.Length && styles[i] == styles[start])
                continue;
            textBlock.Inlines.Add(CreateRun(text[start..i], styles[start]));
            start = i;
        }
    }

    private static void Fill(Style[] styles, int start, int end, Style style) =>
        styles.AsSpan(start, end - start).Fill(style);

    private static Run CreateRun(string text, Style style)
    {
        var run = new Run(text);
        switch (style)
        {
            case Style.Match:
                run.SetResourceReference(TextElement.BackgroundProperty, "SearchMatchBrush");
                break;
            case Style.Current:
                run.SetResourceReference(TextElement.BackgroundProperty, "SearchCurrentBrush");
                run.SetResourceReference(TextElement.ForegroundProperty, "SearchCurrentTextBrush");
                break;
            case Style.Cursor:
                run.SetResourceReference(TextElement.BackgroundProperty, SystemColors.HighlightBrushKey);
                run.SetResourceReference(TextElement.ForegroundProperty, SystemColors.HighlightTextBrushKey);
                break;
        }
        return run;
    }
}
