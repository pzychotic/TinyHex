using TinyHex.Models;

namespace TinyHex.Tests.Models;

[TestFixture]
public class HexRowFormatterTests
{
    // "00000020: 41 42 00 7F | AB.."
    [TestCase(0, null)]   // offset column
    [TestCase(8, null)]   // colon
    [TestCase(9, 0)]      // space before the first byte
    [TestCase(10, 0)]
    [TestCase(11, 0)]
    [TestCase(12, 0)]     // space after a byte
    [TestCase(13, 1)]
    [TestCase(20, 3)]
    [TestCase(22, 3)]     // the separator
    [TestCase(23, 0)]     // space before the ASCII column
    [TestCase(24, 0)]
    [TestCase(26, 2)]
    [TestCase(40, 3)]     // past the end of the line
    public void ByteAt_FindsTheByteUnderAColumn(int column, int? expected)
    {
        var row = new HexRow(0x20, [0x41, 0x42, 0x00, 0x7F], 4);

        Assert.That(HexRowFormatter.ByteAt(row, column), Is.EqualTo(expected));
    }

    [TestCase(17, 1)]     // the padding after the last byte
    [TestCase(26, 1)]
    public void ByteAt_ShortLastRow_GivesTheLastByte(int column, int expected)
    {
        var row = new HexRow(4, [0x45, 0x46], 4); // "00000004: 45 46       | EF"

        Assert.That(HexRowFormatter.ByteAt(row, column), Is.EqualTo(expected));
    }

    [Test]
    public void Columns_PointAtEachByte()
    {
        var row = new HexRow(0x20, [0x41, 0x42, 0x00, 0x7F], 4);
        var text = row.ToString();

        Assert.That(text, Is.EqualTo("00000020: 41 42 00 7F | AB.."));
        for (int i = 0; i < 4; i++)
        {
            Assert.That(text.Substring(HexRowFormatter.HexColumn(row, i), 2), Is.EqualTo(row.Bytes[i].ToString("X2")));
            char expected = row.Bytes[i] is >= 32 and <= 126 ? (char)row.Bytes[i] : '.';
            Assert.That(text[HexRowFormatter.AsciiColumn(row, i)], Is.EqualTo(expected));
        }
    }

    [Test]
    public void Columns_ShortLastRow_StayAligned()
    {
        var row = new HexRow(4, [0x45, 0x46], 4);
        var text = row.ToString();

        Assert.That(text, Is.EqualTo("00000004: 45 46       | EF"));
        Assert.That(text[HexRowFormatter.AsciiColumn(row, 1)], Is.EqualTo('F'));
    }

    [Test]
    public void Columns_OffsetBeyond4GB_ShiftWithLongerOffset()
    {
        var row = new HexRow(0x1_0000_0000, [0xAB], 1);
        var text = row.ToString();

        Assert.That(text, Is.EqualTo("100000000: AB | ."));
        Assert.That(text.Substring(HexRowFormatter.HexColumn(row, 0), 2), Is.EqualTo("AB"));
        Assert.That(text[HexRowFormatter.AsciiColumn(row, 0)], Is.EqualTo('.'));
    }
}
