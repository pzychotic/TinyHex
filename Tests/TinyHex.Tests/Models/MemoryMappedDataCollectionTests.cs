using System.Collections;
using System.IO.MemoryMappedFiles;
using TinyHex.Models;
using TinyHex.Tests.TestSupport;

namespace TinyHex.Tests.Models;

[TestFixture]
public class MemoryMappedDataCollectionTests
{
    private static MemoryMappedFile Map(TempFile file) =>
        MemoryMappedFile.CreateFromFile(file.Path, FileMode.Open);

    [Test]
    public void Count_IncludesPartialLastRecord()
    {
        using var file = TempFile.WithSequentialBytes(100);
        using var mmf = Map(file);
        using var records = new MemoryMappedDataCollection(mmf, 100, 16);

        Assert.That(records.Count, Is.EqualTo(7));
    }

    [Test]
    public void Indexer_FormatsOffsetHexAndAscii()
    {
        using var file = new TempFile([0x41, 0x42, 0x00, 0x7F, 0x20, 0x7E, 0x1F, 0xFF]);
        using var mmf = Map(file);
        using var records = new MemoryMappedDataCollection(mmf, 8, 4);

        Assert.That(records[0].ToString(), Is.EqualTo("00000000: 41 42 00 7F | AB.."));
        Assert.That(records[1].ToString(), Is.EqualTo("00000004: 20 7E 1F FF |  ~.."));
    }

    [Test]
    public void Indexer_PartialLastRecord_HasRemainingBytesAndAlignedColumns()
    {
        using var file = new TempFile([0x41, 0x42, 0x43, 0x44, 0x45, 0x46]);
        using var mmf = Map(file);
        using var records = new MemoryMappedDataCollection(mmf, 6, 4);

        var last = records[1];

        Assert.That(last.Offset, Is.EqualTo(4));
        Assert.That(last.Bytes, Is.EqualTo(new byte[] { 0x45, 0x46 }));
        Assert.That(last.ToString(), Is.EqualTo("00000004: 45 46       | EF"));
    }

    [Test]
    public void Indexer_AcrossChunkBoundaries_MatchesFileContent()
    {
        const int size = 1024;
        const int recordSize = 8;
        using var file = TempFile.WithSequentialBytes(size);
        using var mmf = Map(file);
        // tiny chunks force many chunk loads and evictions
        using var records = new MemoryMappedDataCollection(mmf, size, recordSize, chunkSize: 64, overlap: 8);

        // read backwards and forwards so that eviction of every slot is exercised
        var indices = Enumerable.Range(0, records.Count).Reverse().Concat(Enumerable.Range(0, records.Count));
        foreach (int i in indices)
        {
            long offset = (long)i * recordSize;
            var expectedHex = string.Join(" ", Enumerable.Range(0, recordSize).Select(b => ((byte)(offset + b)).ToString("X2")));
            Assert.That(records[i].ToString(), Does.StartWith($"{offset:X8}: {expectedHex} | "));
        }
    }

    [Test]
    public void ReadBytes_AtEveryOffset_ReadsAcrossChunkBoundaries()
    {
        const int size = 256;
        using var file = TempFile.WithSequentialBytes(size);
        using var mmf = Map(file);
        using var records = new MemoryMappedDataCollection(mmf, size, 8, chunkSize: 64, overlap: 8);

        for (int offset = 0; offset < size; offset++)
        {
            var expected = Enumerable.Range(offset, Math.Min(8, size - offset)).Select(b => (byte)b).ToArray();
            Assert.That(records.ReadBytes(offset, 8), Is.EqualTo(expected), $"offset {offset}");
        }
    }

    [TestCase(-1)]
    [TestCase(4)]
    public void Indexer_OutOfRange_Throws(int index)
    {
        using var file = TempFile.WithSequentialBytes(16);
        using var mmf = Map(file);
        using var records = new MemoryMappedDataCollection(mmf, 16, 4);

        Assert.Throws<ArgumentOutOfRangeException>(() => _ = records[index]);
    }

    [Test]
    public void Collection_IsReadOnly()
    {
        using var file = TempFile.WithSequentialBytes(16);
        using var mmf = Map(file);
        using var records = new MemoryMappedDataCollection(mmf, 16, 4);
        IList list = records;

        Assert.That(records.IsReadOnly, Is.True);
        Assert.That(list.IsFixedSize, Is.True);
        var row = records[0];
        Assert.Throws<NotSupportedException>(() => records.Add(row));
        Assert.Throws<NotSupportedException>(() => records.RemoveAt(0));
        Assert.Throws<NotSupportedException>(() => records[0] = row);
        Assert.Throws<NotSupportedException>(() => list.Clear());
    }
}
