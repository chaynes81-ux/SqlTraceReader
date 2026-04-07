using System.Buffers.Binary;

namespace SqlTraceReader;

/// <summary>
/// High-level parser for SQL Server .trc trace files.
/// Wraps <see cref="TrcBinaryReader"/> and adds column entry parsing,
/// delta compression resolution, and column definition extraction.
/// </summary>
public sealed class TrcParser
{
    // System marker IDs (column ID byte when sep == 0xFF)
    private const byte MarkerColumnDefs = 0xFC;
    private const byte MarkerMetadata = 0xFD;
    private const byte MarkerColRef = 0xF3;
    private const byte MarkerTerminator = 0xF9;

    // Well-known EventClass values
    private const int EcTraceStart = 65528;
    private const int EcTraceHeader = 65534;

    // StartTime column ID
    private const int ColStartTime = 14;

    private readonly string _filePath;

    // Fast lookup for dynamic column discovery — avoids O(n) Contains on the list
    private readonly HashSet<int> _knownColumnIds = new();

    public TrcHeader Header { get; }

    public TrcParser(string filePath)
    {
        _filePath = filePath ?? throw new ArgumentNullException(nameof(filePath));

        // Parse the binary header only (no events yet)
        using var reader = new TrcBinaryReader(filePath);
        Header = reader.Header;
    }

    /// <summary>
    /// Streams parsed events from the trace file with delta compression resolved.
    /// Synthesizes a TraceStart event (EC 65528) before the TraceHeader event.
    /// </summary>
    public IEnumerable<TrcEvent> ReadEvents()
    {
        using var reader = new TrcBinaryReader(_filePath);

        // Reset dynamic column tracking for this enumeration pass
        _knownColumnIds.Clear();

        // Global previous column values for delta compression.
        // Delta-referenced columns inherit from the most recent event that had
        // that column, regardless of EventClass.
        var prevValues = new Dictionary<int, byte[]>();
        bool firstEvent = true;

        foreach (var (eventClass, recordData) in reader.ReadRawEvents())
        {
            var (columns, refCols, colDefs, _) = ParseColumnEntries(recordData);

            // Handle the header event: extract column defs & start time, synthesize TraceStart
            if (firstEvent && eventClass == EcTraceHeader)
            {
                if (colDefs.Count > 0)
                {
                    Header.ColumnIds = colDefs;
                    foreach (var id in colDefs)
                        _knownColumnIds.Add(id);
                }

                if (columns.TryGetValue(ColStartTime, out var startTimeBytes))
                    Header.StartTime = (DateTime?)TrcValueDecoder.Decode(startTimeBytes, TrcColumnInfo.GetTypeCode(ColStartTime));

                // Synthesize TraceStart event
                var synth = new TrcEvent { EventClass = EcTraceStart };
                if (columns.ContainsKey(ColStartTime))
                    synth.RawColumns[ColStartTime] = columns[ColStartTime];
                yield return synth;

                firstEvent = false;
            }

            // Build the event object
            var evt = new TrcEvent
            {
                EventClass = eventClass,
                RawColumns = new Dictionary<int, byte[]>(columns),
                RefColumns = refCols,
            };

            // Resolve delta compression: copy inherited column values from the
            // most recent event that had that column (global, not per-EventClass)
            if (refCols.Count > 0)
            {
                foreach (var colId in refCols)
                {
                    if (prevValues.TryGetValue(colId, out var prevData) && !evt.RawColumns.ContainsKey(colId))
                    {
                        evt.RawColumns[colId] = prevData;
                    }
                }
            }

            // Dynamic column discovery: append any column IDs not in the header's list
            foreach (var colId in evt.RawColumns.Keys)
            {
                if (_knownColumnIds.Add(colId))
                    Header.ColumnIds.Add(colId);
            }

            // Update global previous values with this event's columns
            foreach (var kvp in evt.RawColumns)
            {
                prevValues[kvp.Key] = kvp.Value;
            }

            yield return evt;
        }
    }

    /// <summary>
    /// Parse column entries from raw event record data.
    /// </summary>
    private static (Dictionary<int, byte[]> columns, List<int> refCols, List<int> colDefs, byte[]? metadata)
        ParseColumnEntries(byte[] recordData)
    {
        var columns = new Dictionary<int, byte[]>();
        var refCols = new List<int>();
        var colDefs = new List<int>();
        byte[]? metadata = null;

        int pos = 0;
        int length = recordData.Length;

        while (pos < length)
        {
            if (pos + 3 > length)
                break;

            byte colId = recordData[pos];
            byte sep = recordData[pos + 1];
            int dlen = recordData[pos + 2];
            pos += 3;

            // Extended length: when the length byte is 0xFF and this is a data column (sep == 0x00)
            if (dlen == 0xFF && sep == 0x00)
            {
                if (pos + 4 > length)
                    break;
                dlen = (int)BinaryPrimitives.ReadUInt32LittleEndian(recordData.AsSpan(pos));
                pos += 4;
            }

            if (pos + dlen > length)
                break;

            var colData = recordData.AsSpan(pos, dlen).ToArray();
            pos += dlen;

            if (sep == 0xFF)
            {
                // System/metadata marker
                if (colId == MarkerColumnDefs)
                {
                    // First uint16 is byte count of column ID list
                    if (colData.Length >= 2)
                    {
                        int nbytes = BinaryPrimitives.ReadUInt16LittleEndian(colData.AsSpan(0));
                        for (int i = 2; i + 2 <= 2 + nbytes && i + 2 <= colData.Length; i += 2)
                        {
                            colDefs.Add(BinaryPrimitives.ReadUInt16LittleEndian(colData.AsSpan(i)));
                        }
                    }
                }
                else if (colId == MarkerColRef)
                {
                    // List of column IDs to inherit from previous event
                    for (int i = 0; i + 2 <= colData.Length; i += 2)
                    {
                        refCols.Add(BinaryPrimitives.ReadUInt16LittleEndian(colData.AsSpan(i)));
                    }
                }
                else if (colId == MarkerMetadata)
                {
                    metadata = colData;
                }
                // MarkerTerminator has zero-length data, nothing to do
            }
            else
            {
                // Regular data column
                columns[colId] = colData;
            }
        }

        return (columns, refCols, colDefs, metadata);
    }
}
