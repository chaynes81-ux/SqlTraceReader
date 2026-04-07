using System.Data;
using SqlTraceReader;

namespace SqlTraceReader.Compat;

/// <summary>
/// IDataReader drop-in replacement for Microsoft.SqlServer.Management.Trace.TraceFile.
/// Wraps TrcParser and exposes the same usage pattern as the original API.
/// </summary>
public sealed class TraceFile : IDataReader
{
    // Well-known EventClass column ID
    private const int EventClassColumnId = 27;

    private TrcParser? _parser;
    private IEnumerator<TrcEvent>? _enumerator;
    private TrcEvent? _current;

    // Ordered list of column IDs that define the schema for this trace
    private List<int> _columnIds = new();

    // Tracks how many columns were in Header.ColumnIds when we last built the schema.
    // When the parser discovers new columns, this falls behind and triggers a rebuild.
    private int _lastKnownColumnCount;

    // Case-insensitive name → ordinal lookup
    private Dictionary<string, int> _nameToOrdinal = new(StringComparer.OrdinalIgnoreCase);

    private bool _isClosed;

    // ── Lifecycle ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Opens the trace file and prepares the reader.
    /// Must be called before Read().
    /// </summary>
    public void InitializeAsReader(string filePath)
    {
        if (_parser != null)
            throw new InvalidOperationException("Already initialized.");

        _parser = new TrcParser(filePath);
        _enumerator = _parser.ReadEvents().GetEnumerator();
        _isClosed = false;

        // We need to build the column list. The header's ColumnIds are populated
        // after the first event is consumed in ReadEvents(). We'll build the schema
        // lazily on the first Read(), but pre-create a placeholder here.
        _columnIds = new List<int>();
        _nameToOrdinal = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Builds the column schema from the parser header's ColumnIds list.
    /// Also ensures EventClass is always present.
    /// </summary>
    private void BuildSchema()
    {
        var ids = _parser!.Header.ColumnIds;

        // If no column IDs were found in the header, fall back to all known columns
        if (ids.Count == 0)
        {
            // At minimum, add EventClass
            ids = new List<int> { EventClassColumnId };
        }

        // Ensure EventClass is present
        if (!ids.Contains(EventClassColumnId))
        {
            ids = new List<int>(ids) { EventClassColumnId };
        }

        _columnIds = new List<int>(ids);
        _lastKnownColumnCount = _parser!.Header.ColumnIds.Count;
        _nameToOrdinal = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < _columnIds.Count; i++)
        {
            int colId = _columnIds[i];
            // Use TrcColumnInfo for name; skip unknown columns gracefully
            try
            {
                string name = TrcColumnInfo.GetName(colId);
                // If there's a duplicate name (shouldn't happen), prefer the first
                if (!_nameToOrdinal.ContainsKey(name))
                    _nameToOrdinal[name] = i;
            }
            catch (KeyNotFoundException)
            {
                // Unknown column ID — use a generated name
                string name = $"Column{colId}";
                if (!_nameToOrdinal.ContainsKey(name))
                    _nameToOrdinal[name] = i;
            }
        }
    }

    // ── IDataReader: navigation ───────────────────────────────────────────────

    public bool Read()
    {
        if (_isClosed || _enumerator == null)
            return false;

        if (!_enumerator.MoveNext())
        {
            _current = null;
            return false;
        }

        _current = _enumerator.Current;

        // Build schema after the first read, or rebuild when parser discovers new columns
        if (_columnIds.Count == 0 || _parser!.Header.ColumnIds.Count != _lastKnownColumnCount)
            BuildSchema();

        return true;
    }

    public bool NextResult() => false;

    // ── IDataReader: schema ───────────────────────────────────────────────────

    public int FieldCount => _columnIds.Count;
    public int Depth => 0;
    public bool IsClosed => _isClosed;
    public int RecordsAffected => 0;

    public string GetName(int ordinal)
    {
        ValidateOrdinal(ordinal);
        int colId = _columnIds[ordinal];
        try
        {
            return TrcColumnInfo.GetName(colId);
        }
        catch (KeyNotFoundException)
        {
            return $"Column{colId}";
        }
    }

    public int GetOrdinal(string name)
    {
        if (_nameToOrdinal.TryGetValue(name, out int ordinal))
            return ordinal;
        throw new IndexOutOfRangeException($"Column '{name}' not found in trace.");
    }

    public Type GetFieldType(int ordinal)
    {
        ValidateOrdinal(ordinal);
        int colId = _columnIds[ordinal];
        try
        {
            return TrcColumnInfo.GetDataType(colId);
        }
        catch (KeyNotFoundException)
        {
            return typeof(object);
        }
    }

    public string GetDataTypeName(int ordinal)
    {
        return GetFieldType(ordinal).Name;
    }

    public DataTable? GetSchemaTable()
    {
        var dt = new DataTable("SchemaTable");
        dt.Columns.Add("ColumnName", typeof(string));
        dt.Columns.Add("ColumnOrdinal", typeof(int));
        dt.Columns.Add("DataType", typeof(Type));
        dt.Columns.Add("ColumnSize", typeof(int));
        dt.Columns.Add("AllowDBNull", typeof(bool));

        for (int i = 0; i < _columnIds.Count; i++)
        {
            int colId = _columnIds[i];
            Type dataType;
            string colName;

            try
            {
                colName = TrcColumnInfo.GetName(colId);
                dataType = TrcColumnInfo.GetDataType(colId);
            }
            catch (KeyNotFoundException)
            {
                colName = $"Column{colId}";
                dataType = typeof(object);
            }

            int columnSize = dataType == typeof(string) || dataType == typeof(byte[]) ? -1 : 0;

            dt.Rows.Add(colName, i, dataType, columnSize, true);
        }

        return dt;
    }

    // ── IDataReader: data access ──────────────────────────────────────────────

    public object GetValue(int ordinal)
    {
        ValidateOrdinal(ordinal);
        EnsureRow();

        int colId = _columnIds[ordinal];

        // EventClass is a virtual column — always return from the event directly
        if (colId == EventClassColumnId)
            return _current!.EventClass;

        object? val = _current!.GetValue(colId);
        return val ?? DBNull.Value;
    }

    public int GetValues(object[] values)
    {
        int count = Math.Min(values.Length, _columnIds.Count);
        for (int i = 0; i < count; i++)
            values[i] = GetValue(i);
        return count;
    }

    public bool IsDBNull(int ordinal)
    {
        ValidateOrdinal(ordinal);
        EnsureRow();

        int colId = _columnIds[ordinal];

        if (colId == EventClassColumnId)
            return false; // EventClass is always present

        return _current!.GetValue(colId) == null;
    }

    // ── Typed accessors ───────────────────────────────────────────────────────

    public int GetInt32(int ordinal)
    {
        object val = GetValue(ordinal);
        if (val is DBNull) throw new InvalidCastException($"Value at ordinal {ordinal} is null.");
        return Convert.ToInt32(val);
    }

    public long GetInt64(int ordinal)
    {
        object val = GetValue(ordinal);
        if (val is DBNull) throw new InvalidCastException($"Value at ordinal {ordinal} is null.");
        return Convert.ToInt64(val);
    }

    public string GetString(int ordinal)
    {
        object val = GetValue(ordinal);
        if (val is DBNull) throw new InvalidCastException($"Value at ordinal {ordinal} is null.");
        return (string)val;
    }

    public DateTime GetDateTime(int ordinal)
    {
        object val = GetValue(ordinal);
        if (val is DBNull) throw new InvalidCastException($"Value at ordinal {ordinal} is null.");
        return (DateTime)val;
    }

    public Guid GetGuid(int ordinal)
    {
        object val = GetValue(ordinal);
        if (val is DBNull) throw new InvalidCastException($"Value at ordinal {ordinal} is null.");
        return (Guid)val;
    }

    // ── Unsupported typed accessors ───────────────────────────────────────────

    public bool GetBoolean(int ordinal)    => throw new NotSupportedException();
    public byte GetByte(int ordinal)       => throw new NotSupportedException();
    public char GetChar(int ordinal)       => throw new NotSupportedException();
    public decimal GetDecimal(int ordinal) => throw new NotSupportedException();
    public double GetDouble(int ordinal)   => throw new NotSupportedException();
    public float GetFloat(int ordinal)     => throw new NotSupportedException();
    public short GetInt16(int ordinal)     => throw new NotSupportedException();

    public long GetBytes(int ordinal, long fieldOffset, byte[]? buffer, int bufferOffset, int length)
        => throw new NotSupportedException();

    public long GetChars(int ordinal, long fieldOffset, char[]? buffer, int bufferOffset, int length)
        => throw new NotSupportedException();

    public IDataReader GetData(int ordinal) => throw new NotSupportedException();

    // ── Indexers ──────────────────────────────────────────────────────────────

    public object this[int ordinal]    => GetValue(ordinal);
    public object this[string name]    => GetValue(GetOrdinal(name));

    // ── IDisposable / Close ───────────────────────────────────────────────────

    public void Close()
    {
        if (!_isClosed)
        {
            _enumerator?.Dispose();
            _enumerator = null;
            _current = null;
            _isClosed = true;
        }
    }

    public void Dispose()
    {
        Close();
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private void ValidateOrdinal(int ordinal)
    {
        if (ordinal < 0 || ordinal >= _columnIds.Count)
            throw new IndexOutOfRangeException($"Ordinal {ordinal} is out of range (0..{_columnIds.Count - 1}).");
    }

    private void EnsureRow()
    {
        if (_current == null)
            throw new InvalidOperationException("No current row. Call Read() first.");
    }
}
