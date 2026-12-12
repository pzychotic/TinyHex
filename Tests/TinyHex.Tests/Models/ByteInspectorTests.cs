using TinyHex.Models;

namespace TinyHex.Tests.Models;

[TestFixture]
public class ByteInspectorTests
{
    [Test]
    public void Inspect_PositiveValues_ShowOnlyTheUnsignedValue()
    {
        byte[] bytes = [0x48, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00];

        var result = ByteInspector.Inspect(bytes, 0x1A2B, bigEndian: false);

        Assert.That(result.Offset, Is.EqualTo("0x1A2B"));
        Assert.That(result.Binary, Is.EqualTo("0100 1000"));
        Assert.That(result.Int8, Is.EqualTo("72"));
        Assert.That(result.Int16, Is.EqualTo("328"));
        Assert.That(result.Int32, Is.EqualTo("328"));
        Assert.That(result.Int64, Is.EqualTo("328"));
    }

    [Test]
    public void Inspect_HighBitSet_AddsTheSignedValue()
    {
        byte[] bytes = [0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF];

        var result = ByteInspector.Inspect(bytes, 0, bigEndian: false);

        Assert.That(result.Binary, Is.EqualTo("1111 1111"));
        Assert.That(result.Int8, Is.EqualTo("255 (-1)"));
        Assert.That(result.Int16, Is.EqualTo("65535 (-1)"));
        Assert.That(result.Int32, Is.EqualTo("4294967295 (-1)"));
        Assert.That(result.Int64, Is.EqualTo("18446744073709551615 (-1)"));
    }

    [Test]
    public void Inspect_BigEndian_ReadsTheFirstByteAsMostSignificant()
    {
        byte[] bytes = [0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08];

        var little = ByteInspector.Inspect(bytes, 0, bigEndian: false);
        var big = ByteInspector.Inspect(bytes, 0, bigEndian: true);

        Assert.That(little.Int16, Is.EqualTo("513"));
        Assert.That(big.Int16, Is.EqualTo("258"));
        Assert.That(little.Int32, Is.EqualTo("67305985"));
        Assert.That(big.Int32, Is.EqualTo("16909060"));
        Assert.That(big.Int64, Is.EqualTo("72623859790382856"));
        Assert.That(big.Int8, Is.EqualTo(little.Int8));
    }

    [Test]
    public void Inspect_Floats_UseTheShortestRoundTripText()
    {
        var floatBytes = BitConverter.GetBytes(3.14f);
        var doubleBytes = BitConverter.GetBytes(0.1);

        Assert.That(ByteInspector.Inspect([.. floatBytes, 0, 0, 0, 0], 0, false).Float, Is.EqualTo("3.14"));
        Assert.That(ByteInspector.Inspect(doubleBytes, 0, false).Double, Is.EqualTo("0.1"));
    }

    [Test]
    public void Inspect_LargeAndSmallDoubles_UseENotation()
    {
        Assert.That(ByteInspector.Inspect(BitConverter.GetBytes(double.MaxValue), 0, false).Double,
            Is.EqualTo("1.7976931348623157E+308"));
        Assert.That(ByteInspector.Inspect(BitConverter.GetBytes(1e-7), 0, false).Double, Is.EqualTo("1E-07"));
    }

    [Test]
    public void Inspect_SpecialFloatValues_AreShownByName()
    {
        Assert.That(ByteInspector.Inspect(BitConverter.GetBytes(double.NaN), 0, false).Double, Is.EqualTo("NaN"));
        Assert.That(ByteInspector.Inspect(BitConverter.GetBytes(double.NegativeInfinity), 0, false).Double,
            Is.EqualTo("-Infinity"));
    }

    [Test]
    public void Inspect_NearTheEndOfTheFile_ShowsMissingForTypesThatDoNotFit()
    {
        var result = ByteInspector.Inspect([0x01, 0x02, 0x03], 0, bigEndian: false);

        Assert.That(result.Int8, Is.EqualTo("1"));
        Assert.That(result.Int16, Is.EqualTo("513"));
        Assert.That(result.Int32, Is.EqualTo(ByteInspector.Missing));
        Assert.That(result.Int64, Is.EqualTo(ByteInspector.Missing));
        Assert.That(result.Float, Is.EqualTo(ByteInspector.Missing));
        Assert.That(result.Double, Is.EqualTo(ByteInspector.Missing));
    }
}
