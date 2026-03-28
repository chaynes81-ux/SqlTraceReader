using System.Text;
using System.Text.Json;
using SqlTraceReader;

namespace TrcConvert;

internal static class Program
{
    private const string DateTimeFormat = "yyyy-MM-dd HH:mm:ss.fff";

    internal static int Main(string[] args)
    {
        // Parse arguments
        if (args.Length == 0 || args[0] == "--help" || args[0] == "-h")
        {
            Console.Error.WriteLine("Usage: trc-convert <file.trc> [--format csv|json] [--output file] [--columns col1,col2,...] [--count]");
            return 1;
        }

        string filePath = args[0];
        string format = "csv";
        string? outputFile = null;
        string[]? columnFilter = null;
        bool countMode = false;

        for (int i = 1; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--format":
                    if (i + 1 >= args.Length) { Console.Error.WriteLine("--format requires a value"); return 1; }
                    format = args[++i].ToLowerInvariant();
                    if (format != "csv" && format != "json") { Console.Error.WriteLine("--format must be csv or json"); return 1; }
                    break;
                case "--output":
                    if (i + 1 >= args.Length) { Console.Error.WriteLine("--output requires a value"); return 1; }
                    outputFile = args[++i];
                    break;
                case "--columns":
                    if (i + 1 >= args.Length) { Console.Error.WriteLine("--columns requires a value"); return 1; }
                    columnFilter = args[++i].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                    break;
                case "--count":
                    countMode = true;
                    break;
                default:
                    Console.Error.WriteLine($"Unknown argument: {args[i]}");
                    return 1;
            }
        }

        if (!File.Exists(filePath))
        {
            Console.Error.WriteLine($"File not found: {filePath}");
            return 1;
        }

        try
        {
            var parser = new TrcParser(filePath);

            if (countMode)
            {
                // Count mode: stream events, accumulate only counts
                int total = 0;
                var byClass = new Dictionary<int, int>();
                foreach (var evt in parser.ReadEvents())
                {
                    total++;
                    byClass.TryGetValue(evt.EventClass, out int existing);
                    byClass[evt.EventClass] = existing + 1;
                }

                // Write header info to stderr after streaming
                Console.Error.WriteLine($"Server: {parser.Header.ServerName}");
                Console.Error.WriteLine($"Hostname: {parser.Header.Hostname}");
                Console.Error.WriteLine($"SQL Version: {parser.Header.SqlVersion}");

                Console.WriteLine($"Total events: {total}");
                foreach (var kv in byClass.OrderByDescending(kv => kv.Value))
                {
                    Console.WriteLine($"  EventClass {kv.Key}: {kv.Value}");
                }
                return 0;
            }

            // Resolve column IDs to use.
            // For --columns: resolve names to IDs immediately (no file read needed).
            // Otherwise: read the first event to trigger header population, then use
            // parser.Header.ColumnIds. If still empty, fall back to a first-pass scan.
            List<int> columnIds;
            if (columnFilter != null && columnFilter.Length > 0)
            {
                columnIds = new List<int>();
                foreach (var name in columnFilter)
                {
                    if (TrcColumnInfo.TryGetColumnId(name, out int colId))
                        columnIds.Add(colId);
                    else
                    {
                        Console.Error.WriteLine($"Unknown column name: {name}");
                        return 1;
                    }
                }

                // Write header info to stderr (header parsed at construction time)
                Console.Error.WriteLine($"Server: {parser.Header.ServerName}");
                Console.Error.WriteLine($"Hostname: {parser.Header.Hostname}");
                Console.Error.WriteLine($"SQL Version: {parser.Header.SqlVersion}");
            }
            else
            {
                // Read the first event to ensure the file header is fully parsed
                var firstEvent = parser.ReadEvents().FirstOrDefault();

                // Write header info to stderr
                Console.Error.WriteLine($"Server: {parser.Header.ServerName}");
                Console.Error.WriteLine($"Hostname: {parser.Header.Hostname}");
                Console.Error.WriteLine($"SQL Version: {parser.Header.SqlVersion}");

                // Use columns from the trace header
                columnIds = parser.Header.ColumnIds.OrderBy(id => id).ToList();

                if (columnIds.Count == 0 && firstEvent != null)
                {
                    // Fallback: scan the first event to detect present columns
                    var knownIds = new int[]
                    {
                        1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,
                        21,22,23,24,25,26,27,28,29,30,31,32,33,34,35,36,37,38,39,40,
                        41,42,43,44,45,46,47,48,49,50,51,52,53,54,55,56,57,58,59,60,
                        61,62,64
                    };
                    var presentIds = new HashSet<int>();
                    foreach (var id in knownIds)
                        if (firstEvent.HasColumn(id))
                            presentIds.Add(id);
                    columnIds = presentIds.OrderBy(id => id).ToList();
                }
            }

            TextWriter output;
            bool ownsOutput = false;
            if (outputFile != null)
            {
                output = new StreamWriter(outputFile, false, Encoding.UTF8);
                ownsOutput = true;
            }
            else
            {
                output = Console.Out;
            }

            try
            {
                if (format == "csv")
                    WriteCsv(output, parser.ReadEvents(), columnIds);
                else
                    WriteJson(output, parser.ReadEvents(), columnIds);
            }
            finally
            {
                if (ownsOutput)
                    output.Dispose();
            }

            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Error: {ex.Message}");
            return 1;
        }
    }

    private static void WriteCsv(TextWriter writer, IEnumerable<TrcEvent> events, IReadOnlyList<int> columnIds)
    {
        // Header row: EventClass + column names
        var headers = new List<string> { "EventClass" };
        foreach (var id in columnIds)
        {
            try { headers.Add(TrcColumnInfo.GetName(id)); }
            catch { headers.Add($"Col{id}"); }
        }
        writer.WriteLine(string.Join(",", headers.Select(CsvQuote)));

        // Data rows
        foreach (var evt in events)
        {
            var row = new List<string> { evt.EventClass.ToString() };
            foreach (var id in columnIds)
            {
                var value = evt.GetValue(id);
                row.Add(FormatCsvValue(value));
            }
            writer.WriteLine(string.Join(",", row));
        }
    }

    private static void WriteJson(TextWriter writer, IEnumerable<TrcEvent> events, IReadOnlyList<int> columnIds)
    {
        foreach (var evt in events)
        {
            using var ms = new MemoryStream();
            using (var jsonWriter = new Utf8JsonWriter(ms))
            {
                jsonWriter.WriteStartObject();
                jsonWriter.WriteNumber("EventClass", evt.EventClass);

                foreach (var id in columnIds)
                {
                    var value = evt.GetValue(id);
                    if (value == null) continue;

                    string colName;
                    try { colName = TrcColumnInfo.GetName(id); }
                    catch { colName = $"Col{id}"; }

                    WriteJsonValue(jsonWriter, colName, value);
                }

                jsonWriter.WriteEndObject();
            }
            writer.WriteLine(Encoding.UTF8.GetString(ms.ToArray()));
        }
    }

    private static void WriteJsonValue(Utf8JsonWriter writer, string name, object value)
    {
        switch (value)
        {
            case string s:
                writer.WriteString(name, s);
                break;
            case int i:
                writer.WriteNumber(name, i);
                break;
            case long l:
                writer.WriteNumber(name, l);
                break;
            case double d:
                writer.WriteNumber(name, d);
                break;
            case float f:
                writer.WriteNumber(name, f);
                break;
            case DateTime dt:
                writer.WriteString(name, dt.ToString(DateTimeFormat));
                break;
            case byte[] bytes:
                writer.WriteString(name, Convert.ToBase64String(bytes));
                break;
            case Guid g:
                writer.WriteString(name, g.ToString());
                break;
            default:
                writer.WriteString(name, value.ToString() ?? "");
                break;
        }
    }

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

    private static string CsvQuote(string value)
    {
        // Always quote strings; escape internal quotes as ""
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
