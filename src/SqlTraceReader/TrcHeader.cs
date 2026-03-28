namespace SqlTraceReader;

/// <summary>Parsed .trc file header metadata.</summary>
public sealed class TrcHeader
{
    public ushort Magic { get; internal set; }
    public ushort Version { get; internal set; }
    public ushort SubVersion { get; internal set; }
    public string ServerName { get; internal set; } = "";
    public ushort SqlVersion { get; internal set; }
    public string Hostname { get; internal set; } = "";
    public ushort EventCountHint { get; internal set; }
    public List<int> ColumnIds { get; internal set; } = new();
    public DateTime? StartTime { get; internal set; }
}
