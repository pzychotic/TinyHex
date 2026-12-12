namespace TinyHex.Models;

/// <summary>
/// State remembered between application runs (window placement, bytes per line).
/// Null properties mean "never saved" and leave the built-in defaults in effect.
/// </summary>
public sealed class AppSettings
{
    public double? WindowLeft { get; set; }
    public double? WindowTop { get; set; }
    public double? WindowWidth { get; set; }
    public double? WindowHeight { get; set; }
    public bool WindowMaximized { get; set; }

    /// <summary>Number of bytes shown per line.</summary>
    public int? BytesPerLine { get; set; }

    /// <summary>The value strip reads multi-byte values big-endian rather than little-endian.</summary>
    public bool? BigEndian { get; set; }
}
