namespace TinyHex.Models;

/// <summary>A move of the byte cursor, e.g. by a key.</summary>
public enum CursorMove
{
    Left,
    Right,
    Up,
    Down,
    PageUp,
    PageDown,
    RowStart,
    RowEnd,
    FileStart,
    FileEnd,
}

/// <summary>A cursor move; <paramref name="PageRows"/> is how many rows a page up or down moves.</summary>
public readonly record struct CursorMoveRequest(CursorMove Move, int PageRows = 1);
