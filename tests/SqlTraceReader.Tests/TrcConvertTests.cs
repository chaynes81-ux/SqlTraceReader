using System.Text;
using System.Text.Json;
using SqlTraceReader;

namespace SqlTraceReader.Tests;

/// <summary>
/// Tests for TrcConvert output formatting logic.
/// Tests construct a TrcParser directly rather than invoking the CLI process.
/// </summary>
public class TrcConvertTests
{
    private static string SmallFilePath =>
        Path.Combine(AppContext.BaseDirectory, "testdata", "test_trace.trc");

    private const string DateTimeFormat = "yyyy-MM-dd HH:mm:ss.fff";

    // ── CSV helpers ───────────────────────────────────────────────────────────

    private static string FormatCsvValue(object? value)
    {
        if (value == null) return "";
        return value switch
        {
            DateTime dt => CsvQuote(dt.ToString(DateTimeFormat)),
            byte[] bytes => CsvQuote(Convert.ToBase64String(bytes)),
            string s => CsvQuote(s),
            Guid g => CsvQuote(g.ToString()),
            _ => value.ToString() ?? ""
        };
    }

    private static string CsvQuote(string value) =>
        "\"" + value.Replace("\"", "\"\"") + "\"";

    private static string BuildCsv(IReadOnlyList<TrcEvent> events, IReadOnlyList<int> columnIds)
    {
        var sb = new StringBuilder();

        // Header
        var headers = new List<string> { "EventClass" };
        foreach (var id in columnIds)
        {
            try { headers.Add(TrcColumnInfo.GetName(id)); }
            catch { headers.Add($"Col{id}"); }
        }
        sb.AppendLine(string.Join(",", headers.Select(CsvQuote)));

        // Rows
        foreach (var evt in events)
        {
            var row = new List<string> { evt.EventClass.ToString() };
            foreach (var id in columnIds)
                row.Add(FormatCsvValue(evt.GetValue(id)));
            sb.AppendLine(string.Join(",", row));
        }

        return sb.ToString();
    }

    private static string BuildJsonLines(IReadOnlyList<TrcEvent> events, IReadOnlyList<int> columnIds)
    {
        var sb = new StringBuilder();
        foreach (var evt in events)
        {
            using var ms = new MemoryStream();
            using (var jw = new Utf8JsonWriter(ms))
            {
                jw.WriteStartObject();
                jw.WriteNumber("EventClass", evt.EventClass);
                foreach (var id in columnIds)
                {
                    var value = evt.GetValue(id);
                    if (value == null) continue;
                    string name;
                    try { name = TrcColumnInfo.GetName(id); }
                    catch { name = $"Col{id}"; }

                    switch (value)
                    {
                        case string s:    jw.WriteString(name, s); break;
                        case int i:       jw.WriteNumber(name, i); break;
                        case long l:      jw.WriteNumber(name, l); break;
                        case double d:    jw.WriteNumber(name, d); break;
                        case float f:     jw.WriteNumber(name, f); break;
                        case DateTime dt: jw.WriteString(name, dt.ToString(DateTimeFormat)); break;
                        case byte[] b:    jw.WriteString(name, Convert.ToBase64String(b)); break;
                        case Guid g:      jw.WriteString(name, g.ToString()); break;
                        default:          jw.WriteString(name, value.ToString() ?? ""); break;
                    }
                }
                jw.WriteEndObject();
            }
            sb.AppendLine(Encoding.UTF8.GetString(ms.ToArray()));
        }
        return sb.ToString();
    }

    // ── Tests ─────────────────────────────────────────────────────────────────

    [Fact]
    public void CsvOutput_ProducesValidCsv_ConsistentColumnCount()
    {
        var parser = new TrcParser(SmallFilePath);
        var events = parser.ReadEvents().ToList();

        // Use header column IDs
        var columnIds = parser.Header.ColumnIds.OrderBy(id => id).ToList();
        Assert.True(columnIds.Count > 0, "Expected at least one column in header");

        var csv = BuildCsv(events, columnIds);

        // Parse all CSV records (handles multi-line quoted fields)
        var records = ParseCsvRecords(csv);

        // Must have a header row + one row per event
        Assert.Equal(events.Count + 1, records.Count);

        // Count columns in header row
        int headerColumnCount = records[0].Count;
        Assert.True(headerColumnCount > 1, "Header should have EventClass + trace columns");

        // Every data row must have the same column count
        for (int i = 1; i < records.Count; i++)
        {
            Assert.Equal(headerColumnCount, records[i].Count);
        }
    }

    [Fact]
    public void CsvOutput_HeaderContainsEventClassAndTraceColumns()
    {
        var parser = new TrcParser(SmallFilePath);
        var events = parser.ReadEvents().ToList();
        var columnIds = parser.Header.ColumnIds.OrderBy(id => id).ToList();

        var csv = BuildCsv(events, columnIds);
        var records = ParseCsvRecords(csv);
        Assert.True(records.Count > 0);

        var headerFields = records[0];
        Assert.Contains("EventClass", headerFields);
        // The trace should have some known columns
        Assert.Contains("StartTime", headerFields);
    }

    [Fact]
    public void CsvOutput_DateTimeFormattedCorrectly()
    {
        var parser = new TrcParser(SmallFilePath);
        var events = parser.ReadEvents().ToList();
        var columnIds = new[] { (int)TraceColumn.StartTime };

        var csv = BuildCsv(events, columnIds);
        var records = ParseCsvRecords(csv);

        // Find a data row that has a StartTime value (non-empty field at index 1)
        bool foundDate = false;
        for (int i = 1; i < records.Count; i++)
        {
            var row = records[i];
            if (row.Count >= 2 && row[1].Length > 0)
            {
                Assert.True(
                    DateTime.TryParseExact(row[1], DateTimeFormat,
                        System.Globalization.CultureInfo.InvariantCulture,
                        System.Globalization.DateTimeStyles.None, out _),
                    $"DateTime value '{row[1]}' did not match format '{DateTimeFormat}'");
                foundDate = true;
                break;
            }
        }
        Assert.True(foundDate, "Expected at least one event with a StartTime value");
    }

    [Fact]
    public void JsonOutput_EachLineIsValidJson()
    {
        var parser = new TrcParser(SmallFilePath);
        var events = parser.ReadEvents().ToList();
        var columnIds = parser.Header.ColumnIds.OrderBy(id => id).ToList();

        var jsonLines = BuildJsonLines(events, columnIds);
        var lines = jsonLines.Split('\n', StringSplitOptions.RemoveEmptyEntries);

        Assert.True(lines.Length > 0, "Expected at least one JSON line");
        Assert.Equal(events.Count, lines.Length);

        foreach (var line in lines)
        {
            // Must parse without exception
            using var doc = JsonDocument.Parse(line);
            Assert.Equal(JsonValueKind.Object, doc.RootElement.ValueKind);
            // Must contain EventClass
            Assert.True(doc.RootElement.TryGetProperty("EventClass", out _),
                $"JSON line missing EventClass: {line}");
        }
    }

    [Fact]
    public void JsonOutput_NullValuesOmitted()
    {
        var parser = new TrcParser(SmallFilePath);
        var events = parser.ReadEvents().ToList();
        var columnIds = parser.Header.ColumnIds.OrderBy(id => id).ToList();

        var jsonLines = BuildJsonLines(events, columnIds);
        var lines = jsonLines.Split('\n', StringSplitOptions.RemoveEmptyEntries);

        // No JSON line should contain a null value (nulls are omitted in JSON Lines format)
        foreach (var line in lines)
        {
            using var doc = JsonDocument.Parse(line);
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                Assert.NotEqual(JsonValueKind.Null, prop.Value.ValueKind);
            }
        }
    }

    [Fact]
    public void JsonOutput_DateTimeFormattedAsString()
    {
        var parser = new TrcParser(SmallFilePath);
        var events = parser.ReadEvents().ToList();
        var columnIds = new[] { (int)TraceColumn.StartTime };

        var jsonLines = BuildJsonLines(events, columnIds);
        var lines = jsonLines.Split('\n', StringSplitOptions.RemoveEmptyEntries);

        bool foundDate = false;
        foreach (var line in lines)
        {
            using var doc = JsonDocument.Parse(line);
            if (doc.RootElement.TryGetProperty("StartTime", out var dt))
            {
                Assert.Equal(JsonValueKind.String, dt.ValueKind);
                Assert.True(
                    DateTime.TryParseExact(dt.GetString()!, DateTimeFormat,
                        System.Globalization.CultureInfo.InvariantCulture,
                        System.Globalization.DateTimeStyles.None, out _),
                    $"DateTime value '{dt.GetString()}' did not match format '{DateTimeFormat}'");
                foundDate = true;
                break;
            }
        }
        Assert.True(foundDate, "Expected at least one event with StartTime in JSON output");
    }

    // ── CSV parsing helpers ───────────────────────────────────────────────────

    /// <summary>
    /// Parse a full CSV string into records, correctly handling quoted fields
    /// that may contain embedded newlines. Normalizes \r\n to \n first.
    /// </summary>
    private static List<List<string>> ParseCsvRecords(string csv)
    {
        // Normalize line endings so the parser only needs to handle \n
        csv = csv.Replace("\r\n", "\n").Replace('\r', '\n');

        var records = new List<List<string>>();
        var currentRecord = new List<string>();
        var fieldBuf = new StringBuilder();
        int i = 0;

        while (i < csv.Length)
        {
            char c = csv[i];

            if (c == '"')
            {
                // Quoted field — read until closing unescaped quote
                i++; // skip opening quote
                while (i < csv.Length)
                {
                    if (csv[i] == '"')
                    {
                        if (i + 1 < csv.Length && csv[i + 1] == '"')
                        {
                            fieldBuf.Append('"');
                            i += 2;
                        }
                        else
                        {
                            i++; // skip closing quote
                            break;
                        }
                    }
                    else
                    {
                        fieldBuf.Append(csv[i++]);
                    }
                }
                currentRecord.Add(fieldBuf.ToString());
                fieldBuf.Clear();

                // After closing quote: expect comma or newline
                if (i < csv.Length)
                {
                    if (csv[i] == ',')
                    {
                        i++; // skip comma, next field follows
                    }
                    else if (csv[i] == '\r' && i + 1 < csv.Length && csv[i + 1] == '\n')
                    {
                        records.Add(currentRecord);
                        currentRecord = new List<string>();
                        i += 2;
                    }
                    else if (csv[i] == '\n')
                    {
                        records.Add(currentRecord);
                        currentRecord = new List<string>();
                        i++;
                    }
                }
            }
            else if (c == '\r' && i + 1 < csv.Length && csv[i + 1] == '\n')
            {
                // End of unquoted field and record
                currentRecord.Add(fieldBuf.ToString());
                fieldBuf.Clear();
                records.Add(currentRecord);
                currentRecord = new List<string>();
                i += 2;
            }
            else if (c == '\n')
            {
                currentRecord.Add(fieldBuf.ToString());
                fieldBuf.Clear();
                records.Add(currentRecord);
                currentRecord = new List<string>();
                i++;
            }
            else if (c == ',')
            {
                currentRecord.Add(fieldBuf.ToString());
                fieldBuf.Clear();
                i++;
            }
            else
            {
                fieldBuf.Append(c);
                i++;
            }
        }

        // Handle trailing content without newline
        if (fieldBuf.Length > 0 || currentRecord.Count > 0)
        {
            currentRecord.Add(fieldBuf.ToString());
            records.Add(currentRecord);
        }

        return records;
    }
}
