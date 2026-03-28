using System.Data;
using SqlTraceReader.Compat;

namespace SqlTraceReader.Tests;

public class CompatTraceFileTests
{
    private static string TracePath =>
        Path.Combine(AppContext.BaseDirectory, "testdata", "test_trace.trc");

    // ── Test 1: Implements IDataReader ───────────────────────────────────────

    [Fact]
    public void TraceFile_ImplementsIDataReader()
    {
        var tf = new TraceFile();
        Assert.IsAssignableFrom<IDataReader>(tf);
        tf.Dispose();
    }

    // ── Test 2: Read loop matches original pattern ────────────────────────────

    [Fact]
    public void ReadLoop_MatchesOriginalPattern_ReturnsEventsWithEventClass()
    {
        var tf = new TraceFile();
        tf.InitializeAsReader(TracePath);

        int count = 0;
        while (tf.Read())
        {
            int eventClass = tf.GetInt32(tf.GetOrdinal("EventClass"));
            Assert.True(eventClass > 0, "EventClass should be positive");
            count++;
        }

        tf.Close();

        Assert.True(count > 0, "Should have read at least one event");
    }

    // ── Test 3: GetValue by name indexer works ────────────────────────────────

    [Fact]
    public void Indexer_ByName_ReturnsEventClassValue()
    {
        var tf = new TraceFile();
        tf.InitializeAsReader(TracePath);

        Assert.True(tf.Read(), "Should have at least one event");
        object val = tf["EventClass"];
        Assert.NotEqual(DBNull.Value, val);
        Assert.IsType<int>(val);

        tf.Close();
    }

    // ── Test 4: GetSchemaTable returns column metadata ────────────────────────

    [Fact]
    public void GetSchemaTable_ReturnsDataTable_WithColumnName()
    {
        var tf = new TraceFile();
        tf.InitializeAsReader(TracePath);
        tf.Read(); // advance to first row so header is populated

        var schema = tf.GetSchemaTable();

        Assert.NotNull(schema);
        Assert.True(schema!.Columns.Contains("ColumnName"), "Schema should have ColumnName column");
        Assert.True(schema.Columns.Contains("ColumnOrdinal"), "Schema should have ColumnOrdinal column");
        Assert.True(schema.Columns.Contains("DataType"), "Schema should have DataType column");
        Assert.True(schema.Rows.Count > 0, "Schema should have at least one row");

        // EventClass must be present
        var names = schema.Rows.Cast<DataRow>().Select(r => r["ColumnName"].ToString()).ToList();
        Assert.Contains("EventClass", names);

        tf.Close();
    }

    // ── Test 5: Typed accessors work on SQL:BatchCompleted events ─────────────

    [Fact]
    public void TypedAccessors_WorkOnBatchCompletedEvents()
    {
        var tf = new TraceFile();
        tf.InitializeAsReader(TracePath);

        bool foundBatchCompleted = false;
        while (tf.Read())
        {
            int eventClass = tf.GetInt32(tf.GetOrdinal("EventClass"));
            if (eventClass == 12) // SQL:BatchCompleted
            {
                foundBatchCompleted = true;

                // GetInt32
                int spid = tf.GetInt32(tf.GetOrdinal("SPID"));
                Assert.True(spid > 0);

                // GetString
                string loginName = tf.GetString(tf.GetOrdinal("LoginName"));
                Assert.False(string.IsNullOrEmpty(loginName));

                // GetDateTime
                DateTime startTime = tf.GetDateTime(tf.GetOrdinal("StartTime"));
                Assert.True(startTime > DateTime.MinValue);

                break;
            }
        }

        tf.Close();
        Assert.True(foundBatchCompleted, "Should have found a SQL:BatchCompleted event (EventClass=12)");
    }

    // ── Test 6: IsDBNull returns true for missing columns ─────────────────────

    [Fact]
    public void IsDBNull_ReturnsTrue_ForMissingColumns()
    {
        var tf = new TraceFile();
        tf.InitializeAsReader(TracePath);

        // First event is TraceStart (EC 65528) — it doesn't have SPID
        Assert.True(tf.Read());
        int eventClass = tf.GetInt32(tf.GetOrdinal("EventClass"));
        Assert.Equal(65528, eventClass);

        int spidOrdinal = tf.GetOrdinal("SPID");
        Assert.True(tf.IsDBNull(spidOrdinal), "TraceStart event should have null SPID");

        // Also verify GetValue returns DBNull.Value (not null)
        object spidVal = tf.GetValue(spidOrdinal);
        Assert.Equal(DBNull.Value, spidVal);

        tf.Close();
    }

    // ── Test 7: FieldCount matches trace columns ──────────────────────────────

    [Fact]
    public void FieldCount_MatchesTraceColumns()
    {
        var tf = new TraceFile();
        tf.InitializeAsReader(TracePath);
        tf.Read(); // advance to populate columns

        int fieldCount = tf.FieldCount;
        Assert.True(fieldCount > 0, "FieldCount should be positive");

        // Verify it matches the schema table row count
        var schema = tf.GetSchemaTable();
        Assert.Equal(schema!.Rows.Count, fieldCount);

        tf.Close();
    }

    // ── Test 8: Close sets IsClosed to true ──────────────────────────────────

    [Fact]
    public void Close_SetsIsClosedToTrue()
    {
        var tf = new TraceFile();
        tf.InitializeAsReader(TracePath);

        Assert.False(tf.IsClosed, "Should not be closed before Close()");

        tf.Close();

        Assert.True(tf.IsClosed, "Should be closed after Close()");
    }

    // ── Additional: GetValues fills array ────────────────────────────────────

    [Fact]
    public void GetValues_FillsArrayWithCurrentRowValues()
    {
        var tf = new TraceFile();
        tf.InitializeAsReader(TracePath);
        tf.Read();

        var values = new object[tf.FieldCount];
        int count = tf.GetValues(values);

        Assert.Equal(tf.FieldCount, count);
        // All values should be either DBNull.Value or typed values (not null)
        foreach (var v in values)
        {
            Assert.NotNull(v);
        }

        tf.Close();
    }

    // ── Additional: GetName round-trips with GetOrdinal ───────────────────────

    [Fact]
    public void GetName_RoundTripsWith_GetOrdinal()
    {
        var tf = new TraceFile();
        tf.InitializeAsReader(TracePath);
        tf.Read();

        int ordinal = tf.GetOrdinal("EventClass");
        string name = tf.GetName(ordinal);

        Assert.Equal("EventClass", name);

        tf.Close();
    }

    // ── Additional: NextResult returns false ──────────────────────────────────

    [Fact]
    public void NextResult_ReturnsFalse()
    {
        var tf = new TraceFile();
        tf.InitializeAsReader(TracePath);

        Assert.False(tf.NextResult());

        tf.Close();
    }

    // ── Additional: Depth and RecordsAffected ────────────────────────────────

    [Fact]
    public void Depth_ReturnsZero_AndRecordsAffected_ReturnsZero()
    {
        var tf = new TraceFile();
        tf.InitializeAsReader(TracePath);

        Assert.Equal(0, tf.Depth);
        Assert.Equal(0, tf.RecordsAffected);

        tf.Close();
    }

    // ── Additional: NotSupportedException for unsupported typed accessors ─────

    [Fact]
    public void UnsupportedTypedAccessors_ThrowNotSupportedException()
    {
        var tf = new TraceFile();
        tf.InitializeAsReader(TracePath);
        tf.Read();

        Assert.Throws<NotSupportedException>(() => tf.GetBoolean(0));
        Assert.Throws<NotSupportedException>(() => tf.GetByte(0));
        Assert.Throws<NotSupportedException>(() => tf.GetChar(0));
        Assert.Throws<NotSupportedException>(() => tf.GetDecimal(0));
        Assert.Throws<NotSupportedException>(() => tf.GetDouble(0));
        Assert.Throws<NotSupportedException>(() => tf.GetFloat(0));
        Assert.Throws<NotSupportedException>(() => tf.GetInt16(0));

        tf.Close();
    }

    // ── Additional: Dispose closes the reader ────────────────────────────────

    [Fact]
    public void Dispose_ClosesReader()
    {
        var tf = new TraceFile();
        tf.InitializeAsReader(TracePath);

        tf.Dispose();

        Assert.True(tf.IsClosed);
    }

    // ── Additional: GetInt64 works for Duration ───────────────────────────────

    [Fact]
    public void GetInt64_WorksForDuration_OnBatchCompletedEvents()
    {
        var tf = new TraceFile();
        tf.InitializeAsReader(TracePath);

        while (tf.Read())
        {
            int eventClass = tf.GetInt32(tf.GetOrdinal("EventClass"));
            if (eventClass == 12) // SQL:BatchCompleted
            {
                int durationOrdinal = tf.GetOrdinal("Duration");
                if (!tf.IsDBNull(durationOrdinal))
                {
                    long duration = tf.GetInt64(durationOrdinal);
                    Assert.True(duration >= 0);
                }
                break;
            }
        }

        tf.Close();
    }
}
