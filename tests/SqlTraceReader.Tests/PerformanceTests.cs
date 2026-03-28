using SqlTraceReader;

namespace SqlTraceReader.Tests;

public class PerformanceTests
{
    private static string TestFile(string name) =>
        Path.Combine(AppContext.BaseDirectory, "testdata", name);

    [Fact]
    public void LargeFile_StreamsWithoutExcessiveMemory()
    {
        if (!File.Exists(TestFile("full_trace_35mb.trc")))
            return; // skip when test data file is not present

        // Warm up: run through the file once, let memory settle
        _ = StreamEvents(new TrcParser(TestFile("full_trace_35mb.trc")));

        // Force aggressive GC to get a clean baseline
        for (int i = 0; i < 3; i++)
        {
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
            GC.WaitForPendingFinalizers();
        }

        long memBefore = GC.GetTotalMemory(true);

        int count = StreamEvents(new TrcParser(TestFile("full_trace_35mb.trc")));

        // Force GC after loop: parser and all event data should be collectible
        for (int i = 0; i < 3; i++)
        {
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
            GC.WaitForPendingFinalizers();
        }

        long memAfter = GC.GetTotalMemory(true);
        long memUsed = memAfter - memBefore;
        Assert.True(count > 100000);
        // Memory should be well under file size — streaming means low memory
        Assert.True(memUsed < 50_000_000,
            $"Memory used: {memUsed / 1_000_000}MB — should be under 50MB for streaming");
    }

    /// <summary>
    /// Streams all events in a separate method so local variables are out of scope
    /// before the memory measurement, allowing the GC to collect them.
    /// </summary>
    private static int StreamEvents(TrcParser parser)
    {
        int count = 0;
        foreach (var evt in parser.ReadEvents())
        {
            count++;
            _ = evt.EventClass;
        }
        return count;
    }

    [Fact]
    public void CompatApi_WorksOnLargeFile()
    {
        if (!File.Exists(TestFile("full_trace_35mb.trc")))
            return; // skip when test data file is not present

        using var tf = new SqlTraceReader.Compat.TraceFile();
        tf.InitializeAsReader(TestFile("full_trace_35mb.trc"));
        int count = 0;
        while (tf.Read())
        {
            count++;
            int ec = tf.GetInt32(tf.GetOrdinal("EventClass"));
            Assert.True(ec > 0);
        }
        Assert.True(count > 100000);
    }
}
