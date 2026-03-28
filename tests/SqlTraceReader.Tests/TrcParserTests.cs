using SqlTraceReader;

namespace SqlTraceReader.Tests;

public class TrcParserTests
{
    private static string SmallFilePath =>
        Path.Combine(AppContext.BaseDirectory, "testdata", "test_trace.trc");

    private static string LargeFilePath =>
        Path.Combine(AppContext.BaseDirectory, "testdata", "full_trace_35mb.trc");

    [Fact]
    public void ReadEvents_SmallFile_CorrectEventCount()
    {
        var parser = new TrcParser(SmallFilePath);
        var events = parser.ReadEvents().ToList();

        Assert.Equal(14, events.Count);
    }

    [Fact]
    public void ReadEvents_FirstEventIsSynthesizedTraceStart()
    {
        var parser = new TrcParser(SmallFilePath);
        var first = parser.ReadEvents().First();

        Assert.Equal(65528, first.EventClass);
        Assert.NotNull(first.StartTime);
    }

    [Fact]
    public void ReadEvents_SecondEventIsTraceHeader()
    {
        var parser = new TrcParser(SmallFilePath);
        var events = parser.ReadEvents().Take(2).ToList();

        Assert.Equal(65534, events[1].EventClass);
    }

    [Fact]
    public void ReadEvents_ThirdEventIsBatchCompleted()
    {
        var parser = new TrcParser(SmallFilePath);
        var events = parser.ReadEvents().Take(3).ToList();

        Assert.Equal(12, events[2].EventClass);
        Assert.NotNull(events[2].TextData);
        Assert.Contains("sp_trace_create", events[2].TextData!);
        Assert.Equal(51, events[2].SPID);
        Assert.Equal("sa", events[2].LoginName);
        Assert.NotNull(events[2].Duration);
    }

    [Fact]
    public void ReadEvents_LastEventIsTraceStop()
    {
        var parser = new TrcParser(SmallFilePath);
        var last = parser.ReadEvents().Last();

        Assert.Equal(65533, last.EventClass);
    }

    [Fact]
    public void ReadEvents_ResolvesColumnReferences()
    {
        var parser = new TrcParser(SmallFilePath);
        var batchCompleted = parser.ReadEvents()
            .Where(e => e.EventClass == 12)
            .ToList();

        Assert.True(batchCompleted.Count > 1, "Expected multiple SQL:BatchCompleted events");
        foreach (var evt in batchCompleted)
        {
            Assert.Equal("sa", evt.LoginName);
        }
    }

    [Fact]
    public void ReadEvents_LargeFile_HandlesAllEventTypes()
    {
        if (!File.Exists(LargeFilePath))
        {
            // Skip if large file not available
            return;
        }

        var parser = new TrcParser(LargeFilePath);
        var events = parser.ReadEvents().ToList();
        var distinctClasses = events.Select(e => e.EventClass).Distinct().Count();

        Assert.True(distinctClasses >= 50, $"Expected 50+ event classes, got {distinctClasses}");
        Assert.True(events.Count >= 100_000, $"Expected 100K+ events, got {events.Count}");
    }

    [Fact]
    public void Header_PopulatedAfterFirstEvent()
    {
        var parser = new TrcParser(SmallFilePath);

        // Consume at least the first event to trigger header population
        var first = parser.ReadEvents().First();

        Assert.NotNull(parser.Header.StartTime);
        Assert.True(parser.Header.ColumnIds.Count > 0, "ColumnIds should be populated");
    }
}
