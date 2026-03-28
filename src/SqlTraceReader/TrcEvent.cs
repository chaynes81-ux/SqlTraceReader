namespace SqlTraceReader;

/// <summary>A single parsed SQL Server trace event.</summary>
public sealed class TrcEvent
{
    public int EventClass { get; internal set; }
    internal Dictionary<int, byte[]> RawColumns { get; set; } = new();
    internal List<int> RefColumns { get; set; } = new();

    // ── Presence checks ──────────────────────────────────────────────────────

    public bool HasColumn(int columnId) => RawColumns.ContainsKey(columnId);
    public bool HasColumn(TraceColumn column) => HasColumn((int)column);

    // ── Raw value access ─────────────────────────────────────────────────────

    public object? GetValue(int columnId)
    {
        if (!RawColumns.TryGetValue(columnId, out var raw)) return null;
        return TrcValueDecoder.Decode(raw, TrcColumnInfo.GetTypeCode(columnId));
    }

    public object? GetValue(TraceColumn column) => GetValue((int)column);

    // ── Typed accessors ───────────────────────────────────────────────────────

    public string? GetString(int columnId) => GetValue(columnId) as string;
    public string? GetString(TraceColumn column) => GetString((int)column);

    public int? GetInt32(int columnId) => GetValue(columnId) is int v ? v : null;
    public int? GetInt32(TraceColumn column) => GetInt32((int)column);

    public long? GetInt64(int columnId) => GetValue(columnId) is long v ? v : null;
    public long? GetInt64(TraceColumn column) => GetInt64((int)column);

    public DateTime? GetDateTime(int columnId) => GetValue(columnId) is DateTime v ? v : null;
    public DateTime? GetDateTime(TraceColumn column) => GetDateTime((int)column);

    public byte[]? GetBytes(int columnId) => GetValue(columnId) as byte[];
    public byte[]? GetBytes(TraceColumn column) => GetBytes((int)column);

    public Guid? GetGuid(int columnId) => GetValue(columnId) is Guid v ? v : null;
    public Guid? GetGuid(TraceColumn column) => GetGuid((int)column);

    // ── Shorthand properties ──────────────────────────────────────────────────

    public string? TextData     => GetString(TraceColumn.TextData);
    public int?    SPID         => GetInt32(TraceColumn.SPID);
    public long?   Duration     => GetInt64(TraceColumn.Duration);
    public DateTime? StartTime  => GetDateTime(TraceColumn.StartTime);
    public DateTime? EndTime    => GetDateTime(TraceColumn.EndTime);
    public string? LoginName    => GetString(TraceColumn.LoginName);
    public string? DatabaseName => GetString(TraceColumn.DatabaseName);
    public int?    DatabaseID   => GetInt32(TraceColumn.DatabaseID);
    public string? ObjectName   => GetString(TraceColumn.ObjectName);
    public int?    Error        => GetInt32(TraceColumn.Error);
    public long?   Reads        => GetInt64(TraceColumn.Reads);
    public long?   Writes       => GetInt64(TraceColumn.Writes);
    public int?    CPU          => GetInt32(TraceColumn.CPU);
}
