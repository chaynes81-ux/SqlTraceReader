using SqlTraceReader;

namespace SqlTraceReader.Tests;

public class TrcBinaryReaderTests
{
    private static string TestFilePath =>
        Path.Combine(AppContext.BaseDirectory, "testdata", "test_trace.trc");

    [Fact]
    public void ReadHeader_ParsesCorrectly()
    {
        using var reader = new TrcBinaryReader(TestFilePath);
        var header = reader.Header;

        Assert.Equal(0xFEFF, header.Magic);
        Assert.Contains("Microsoft SQL Server", header.ServerName);
        Assert.True(header.SqlVersion > 0);
        Assert.False(string.IsNullOrEmpty(header.Hostname));
    }

    [Fact]
    public void ReadRawEvents_ReturnsEvents()
    {
        using var reader = new TrcBinaryReader(TestFilePath);
        var events = reader.ReadRawEvents().ToList();

        Assert.True(events.Count >= 10, $"Expected at least 10 events, got {events.Count}");
    }

    [Fact]
    public void ReadRawEvents_FirstEventIsTraceHeader()
    {
        using var reader = new TrcBinaryReader(TestFilePath);
        var first = reader.ReadRawEvents().First();

        Assert.Equal(65534, first.EventClass);
    }

    [Fact]
    public void ReadRawEvents_LastEventIsTraceStop()
    {
        using var reader = new TrcBinaryReader(TestFilePath);
        var last = reader.ReadRawEvents().Last();

        Assert.Equal(65533, last.EventClass);
    }
}
