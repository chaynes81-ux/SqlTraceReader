namespace SqlTraceReader;

/// <summary>
/// Static registry mapping SQL Server trace column IDs to names, internal type codes,
/// and CLR types. Type codes are sourced from pfclnt.dll decompilation:
///   1=int32, 2=int64, 3=float, 4=double, 5=FILETIME(DateTime), 6=SYSTEMTIME(DateTime),
///   7=byte[], 8=string, 9=string, 10=Guid
/// </summary>
public static class TrcColumnInfo
{
    private record ColumnInfo(string Name, int TypeCode, Type DataType);

    private static readonly Dictionary<int, ColumnInfo> _byId = new()
    {
        // string (type 8)
        [1]  = new("TextData",          8, typeof(string)),
        // byte[] (type 7)
        [2]  = new("BinaryData",        7, typeof(byte[])),
        // int32 (type 1)
        [3]  = new("DatabaseID",        1, typeof(int)),
        // int64 (type 2)
        [4]  = new("TransactionID",     2, typeof(long)),
        // int32 (type 1)
        [5]  = new("LineNumber",        1, typeof(int)),
        // string (type 8)
        [6]  = new("NTUserName",        8, typeof(string)),
        [7]  = new("NTDomainName",      8, typeof(string)),
        [8]  = new("HostName",          8, typeof(string)),
        // int32 (type 1)
        [9]  = new("ClientProcessID",   1, typeof(int)),
        // string (type 8)
        [10] = new("ApplicationName",   8, typeof(string)),
        [11] = new("LoginName",         8, typeof(string)),
        // int32 (type 1)
        [12] = new("SPID",              1, typeof(int)),
        // int64 (type 2)
        [13] = new("Duration",          2, typeof(long)),
        // SYSTEMTIME/DateTime (type 6)
        [14] = new("StartTime",         6, typeof(DateTime)),
        [15] = new("EndTime",           6, typeof(DateTime)),
        // int64 (type 2)
        [16] = new("Reads",             2, typeof(long)),
        [17] = new("Writes",            2, typeof(long)),
        // int32 (type 1)
        [18] = new("CPU",               1, typeof(int)),
        // int64 (type 2)
        [19] = new("Permissions",       2, typeof(long)),
        // int32 (type 1)
        [20] = new("Severity",          1, typeof(int)),
        [21] = new("EventSubClass",     1, typeof(int)),
        [22] = new("ObjectID",          1, typeof(int)),
        [23] = new("Success",           1, typeof(int)),
        [24] = new("IndexID",           1, typeof(int)),
        [25] = new("IntegerData",       1, typeof(int)),
        // string (type 8)
        [26] = new("ServerName",        8, typeof(string)),
        // int32 (type 1)
        [27] = new("EventClass",        1, typeof(int)),
        [28] = new("ObjectType",        1, typeof(int)),
        [29] = new("NestLevel",         1, typeof(int)),
        [30] = new("State",             1, typeof(int)),
        [31] = new("Error",             1, typeof(int)),
        [32] = new("Mode",              1, typeof(int)),
        // int64 (type 2)
        [33] = new("Handle",            2, typeof(long)),
        // string (type 8)
        [34] = new("ObjectName",        8, typeof(string)),
        [35] = new("DatabaseName",      8, typeof(string)),
        [36] = new("FileName",          8, typeof(string)),
        [37] = new("OwnerName",         8, typeof(string)),
        [38] = new("RoleName",          8, typeof(string)),
        [39] = new("TargetUserName",    8, typeof(string)),
        [40] = new("DBUserName",        8, typeof(string)),
        // byte[] (type 7)
        [41] = new("LoginSid",          7, typeof(byte[])),
        // string (type 8)
        [42] = new("TargetLoginName",   8, typeof(string)),
        // byte[] (type 7)
        [43] = new("TargetLoginSid",    7, typeof(byte[])),
        // int32 (type 1)
        [44] = new("ColumnPermissions", 1, typeof(int)),
        // string (type 8)
        [45] = new("LinkedServerName",  8, typeof(string)),
        [46] = new("ProviderName",      8, typeof(string)),
        [47] = new("MethodName",        8, typeof(string)),
        // int64 (type 2)
        [48] = new("RowCounts",         2, typeof(long)),
        // int32 (type 1)
        [49] = new("RequestID",         1, typeof(int)),
        // int64 (type 2)
        [50] = new("XactSequence",      2, typeof(long)),
        [51] = new("EventSequence",     2, typeof(long)),
        [52] = new("BigintData1",       2, typeof(long)),
        // Guid (type 10)
        [53] = new("GUID",             10, typeof(Guid)),
        // int32 (type 1)
        [54] = new("IntegerData2",      1, typeof(int)),
        // int64 (type 2)
        [55] = new("ObjectID2",         2, typeof(long)),
        // int32 (type 1)
        [56] = new("Type",              1, typeof(int)),
        [57] = new("OwnerID",           1, typeof(int)),
        // string (type 8)
        [58] = new("ParentName",        8, typeof(string)),
        // int32 (type 1)
        [59] = new("IsSystem",          1, typeof(int)),
        [60] = new("Offset",            1, typeof(int)),
        [61] = new("SourceDatabaseID",  1, typeof(int)),
        // byte[] (type 7)
        [62] = new("SqlHandle",         7, typeof(byte[])),
        // Note: column 63 does not exist
        // string (type 8)
        [64] = new("SessionLoginName",  8, typeof(string)),
    };

    // Case-insensitive reverse lookup: name → column ID
    private static readonly Dictionary<string, int> _byName =
        _byId.ToDictionary(
            kvp => kvp.Value.Name,
            kvp => kvp.Key,
            StringComparer.OrdinalIgnoreCase);

    /// <summary>Returns the column name for the given column ID.</summary>
    /// <exception cref="KeyNotFoundException">If the column ID is unknown.</exception>
    public static string GetName(int columnId)
    {
        if (!_byId.TryGetValue(columnId, out var info))
            throw new KeyNotFoundException($"Unknown trace column ID: {columnId}");
        return info.Name;
    }

    /// <summary>Returns the internal type code for the given column ID.</summary>
    /// <exception cref="KeyNotFoundException">If the column ID is unknown.</exception>
    public static int GetTypeCode(int columnId)
    {
        if (!_byId.TryGetValue(columnId, out var info))
            throw new KeyNotFoundException($"Unknown trace column ID: {columnId}");
        return info.TypeCode;
    }

    /// <summary>Returns the CLR type for the given column ID.</summary>
    /// <exception cref="KeyNotFoundException">If the column ID is unknown.</exception>
    public static Type GetDataType(int columnId)
    {
        if (!_byId.TryGetValue(columnId, out var info))
            throw new KeyNotFoundException($"Unknown trace column ID: {columnId}");
        return info.DataType;
    }

    /// <summary>
    /// Attempts a case-insensitive lookup of a column by name.
    /// Returns true and sets <paramref name="columnId"/> on success;
    /// returns false and sets <paramref name="columnId"/> to 0 on failure.
    /// </summary>
    public static bool TryGetColumnId(string name, out int columnId)
    {
        if (_byName.TryGetValue(name, out columnId))
            return true;
        columnId = 0;
        return false;
    }
}
