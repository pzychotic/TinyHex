using System.Buffers.Binary;

namespace TinyHex.Models;

/// <summary>
/// The bytes at the cursor read as numbers, formatted for the value strip. Each value is <see cref="ByteInspector.Missing"/>
/// when the file ends before the bytes it needs.
/// </summary>
public sealed record ByteInspection(
    string Offset, string Binary, string Int8, string Int16, string Int32, string Int64, string Float, string Double);

/// <summary>
/// Reads the bytes at a file offset as the integer and floating point types, see <see cref="Inspect"/>.
/// </summary>
public static class ByteInspector
{
    /// <summary>Shown for a type that needs more bytes than are left in the file.</summary>
    public const string Missing = "—";

    /// <summary>The most bytes any type reads.</summary>
    public const int MaxLength = 8;

    /// <summary>
    /// Reads <paramref name="bytes"/>, the bytes from <paramref name="offset"/> on (as many as the file has, up to
    /// <see cref="MaxLength"/>), in the given byte order. An integer shows its unsigned value, followed by the signed
    /// one in brackets when that is negative, e.g. <c>255 (-1)</c>.
    /// </summary>
    public static ByteInspection Inspect(ReadOnlySpan<byte> bytes, long offset, bool bigEndian) => new(
        $"0x{offset:X}",
        bytes.Length >= 1 ? Binary(bytes[0]) : Missing,
        bytes.Length >= 1 ? Integer(bytes[0], (sbyte)bytes[0]) : Missing,
        bytes.Length >= 2 ? Int16(bytes, bigEndian) : Missing,
        bytes.Length >= 4 ? Int32(bytes, bigEndian) : Missing,
        bytes.Length >= 8 ? Int64(bytes, bigEndian) : Missing,
        bytes.Length >= 4 ? Float(bytes, bigEndian) : Missing,
        bytes.Length >= 8 ? Double(bytes, bigEndian) : Missing);

    /// <summary>The bits, most significant first, with a space between the two nibbles: <c>0100 1000</c>.</summary>
    private static string Binary(byte value)
    {
        var bits = Convert.ToString(value, 2).PadLeft(8, '0');
        return $"{bits[..4]} {bits[4..]}";
    }

    private static string Integer(ulong unsigned, long signed) => signed < 0 ? $"{unsigned} ({signed})" : $"{unsigned}";

    private static string Int16(ReadOnlySpan<byte> bytes, bool bigEndian)
    {
        ushort value = bigEndian ? BinaryPrimitives.ReadUInt16BigEndian(bytes) : BinaryPrimitives.ReadUInt16LittleEndian(bytes);
        return Integer(value, (short)value);
    }

    private static string Int32(ReadOnlySpan<byte> bytes, bool bigEndian)
    {
        uint value = bigEndian ? BinaryPrimitives.ReadUInt32BigEndian(bytes) : BinaryPrimitives.ReadUInt32LittleEndian(bytes);
        return Integer(value, (int)value);
    }

    private static string Int64(ReadOnlySpan<byte> bytes, bool bigEndian)
    {
        ulong value = bigEndian ? BinaryPrimitives.ReadUInt64BigEndian(bytes) : BinaryPrimitives.ReadUInt64LittleEndian(bytes);
        return Integer(value, (long)value);
    }

    // the shortest text that reads back as the same value; very large and small values in E notation
    private static string Float(ReadOnlySpan<byte> bytes, bool bigEndian) =>
        (bigEndian ? BinaryPrimitives.ReadSingleBigEndian(bytes) : BinaryPrimitives.ReadSingleLittleEndian(bytes))
        .ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static string Double(ReadOnlySpan<byte> bytes, bool bigEndian) =>
        (bigEndian ? BinaryPrimitives.ReadDoubleBigEndian(bytes) : BinaryPrimitives.ReadDoubleLittleEndian(bytes))
        .ToString(System.Globalization.CultureInfo.InvariantCulture);
}
