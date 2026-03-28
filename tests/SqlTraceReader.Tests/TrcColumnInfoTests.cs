using SqlTraceReader;

namespace SqlTraceReader.Tests;

public class TraceColumnEnumTests
{
    [Theory]
    [InlineData(TraceColumn.TextData, 1)]
    [InlineData(TraceColumn.BinaryData, 2)]
    [InlineData(TraceColumn.DatabaseID, 3)]
    [InlineData(TraceColumn.TransactionID, 4)]
    [InlineData(TraceColumn.LineNumber, 5)]
    [InlineData(TraceColumn.SPID, 12)]
    [InlineData(TraceColumn.Duration, 13)]
    [InlineData(TraceColumn.StartTime, 14)]
    [InlineData(TraceColumn.EndTime, 15)]
    [InlineData(TraceColumn.LoginName, 11)]
    [InlineData(TraceColumn.SessionLoginName, 64)]
    [InlineData(TraceColumn.SqlHandle, 62)]
    [InlineData(TraceColumn.GUID, 53)]
    public void TraceColumn_HasCorrectIntegerValues(TraceColumn column, int expectedValue)
    {
        Assert.Equal(expectedValue, (int)column);
    }

    [Fact]
    public void TraceColumn_NoColumn63()
    {
        var values = Enum.GetValues<TraceColumn>().Select(c => (int)c).ToList();
        Assert.DoesNotContain(63, values);
        Assert.Contains(62, values);
        Assert.Contains(64, values);
    }

    [Fact]
    public void TraceColumn_Has63Members()
    {
        // Columns 1-62 plus 64 (no column 63) = 63 distinct enum members
        var values = Enum.GetValues<TraceColumn>();
        Assert.Equal(63, values.Length);
    }
}

public class TrcColumnInfoGetNameTests
{
    [Theory]
    [InlineData(1, "TextData")]
    [InlineData(2, "BinaryData")]
    [InlineData(12, "SPID")]
    [InlineData(13, "Duration")]
    [InlineData(14, "StartTime")]
    [InlineData(11, "LoginName")]
    [InlineData(64, "SessionLoginName")]
    [InlineData(53, "GUID")]
    [InlineData(62, "SqlHandle")]
    public void GetName_ReturnsCorrectName(int columnId, string expectedName)
    {
        Assert.Equal(expectedName, TrcColumnInfo.GetName(columnId));
    }

    [Fact]
    public void GetName_ThrowsForUnknownColumnId()
    {
        Assert.Throws<KeyNotFoundException>(() => TrcColumnInfo.GetName(63));
        Assert.Throws<KeyNotFoundException>(() => TrcColumnInfo.GetName(0));
        Assert.Throws<KeyNotFoundException>(() => TrcColumnInfo.GetName(999));
    }
}

public class TrcColumnInfoGetDataTypeTests
{
    [Theory]
    // int32 (type 1)
    [InlineData(3)]   // DatabaseID
    [InlineData(5)]   // LineNumber
    [InlineData(9)]   // ClientProcessID
    [InlineData(12)]  // SPID
    [InlineData(18)]  // CPU
    [InlineData(20)]  // Severity
    [InlineData(21)]  // EventSubClass
    [InlineData(22)]  // ObjectID
    [InlineData(23)]  // Success
    [InlineData(24)]  // IndexID
    [InlineData(25)]  // IntegerData
    [InlineData(27)]  // EventClass
    [InlineData(28)]  // ObjectType
    [InlineData(29)]  // NestLevel
    [InlineData(30)]  // State
    [InlineData(31)]  // Error
    [InlineData(32)]  // Mode
    [InlineData(44)]  // ColumnPermissions
    [InlineData(49)]  // RequestID
    [InlineData(54)]  // IntegerData2
    [InlineData(56)]  // Type
    [InlineData(57)]  // OwnerID
    [InlineData(59)]  // IsSystem
    [InlineData(60)]  // Offset
    [InlineData(61)]  // SourceDatabaseID
    public void GetDataType_ReturnsInt_ForInt32Columns(int columnId)
    {
        Assert.Equal(typeof(int), TrcColumnInfo.GetDataType(columnId));
    }

    [Theory]
    // int64 (type 2)
    [InlineData(4)]   // TransactionID
    [InlineData(13)]  // Duration
    [InlineData(16)]  // Reads
    [InlineData(17)]  // Writes
    [InlineData(19)]  // Permissions
    [InlineData(33)]  // Handle
    [InlineData(48)]  // RowCounts
    [InlineData(50)]  // XactSequence
    [InlineData(51)]  // EventSequence
    [InlineData(52)]  // BigintData1
    [InlineData(55)]  // ObjectID2
    public void GetDataType_ReturnsLong_ForInt64Columns(int columnId)
    {
        Assert.Equal(typeof(long), TrcColumnInfo.GetDataType(columnId));
    }

    [Theory]
    // SYSTEMTIME/DateTime (type 6)
    [InlineData(14)]  // StartTime
    [InlineData(15)]  // EndTime
    public void GetDataType_ReturnsDateTime_ForDateTimeColumns(int columnId)
    {
        Assert.Equal(typeof(DateTime), TrcColumnInfo.GetDataType(columnId));
    }

    [Theory]
    // string (type 8)
    [InlineData(1)]   // TextData
    [InlineData(6)]   // NTUserName
    [InlineData(7)]   // NTDomainName
    [InlineData(8)]   // HostName
    [InlineData(10)]  // ApplicationName
    [InlineData(11)]  // LoginName
    [InlineData(26)]  // ServerName
    [InlineData(34)]  // ObjectName
    [InlineData(35)]  // DatabaseName
    [InlineData(36)]  // FileName
    [InlineData(37)]  // OwnerName
    [InlineData(38)]  // RoleName
    [InlineData(39)]  // TargetUserName
    [InlineData(40)]  // DBUserName
    [InlineData(42)]  // TargetLoginName
    [InlineData(45)]  // LinkedServerName
    [InlineData(46)]  // ProviderName
    [InlineData(47)]  // MethodName
    [InlineData(58)]  // ParentName
    [InlineData(64)]  // SessionLoginName
    public void GetDataType_ReturnsString_ForStringColumns(int columnId)
    {
        Assert.Equal(typeof(string), TrcColumnInfo.GetDataType(columnId));
    }

    [Theory]
    // byte[] (type 7)
    [InlineData(2)]   // BinaryData
    [InlineData(41)]  // LoginSid
    [InlineData(43)]  // TargetLoginSid
    [InlineData(62)]  // SqlHandle
    public void GetDataType_ReturnsByteArray_ForByteArrayColumns(int columnId)
    {
        Assert.Equal(typeof(byte[]), TrcColumnInfo.GetDataType(columnId));
    }

    [Fact]
    public void GetDataType_ReturnsGuid_ForGuidColumn()
    {
        Assert.Equal(typeof(Guid), TrcColumnInfo.GetDataType(53)); // GUID
    }

    [Fact]
    public void GetDataType_ThrowsForUnknownColumnId()
    {
        Assert.Throws<KeyNotFoundException>(() => TrcColumnInfo.GetDataType(63));
        Assert.Throws<KeyNotFoundException>(() => TrcColumnInfo.GetDataType(0));
    }
}

public class TrcColumnInfoGetTypeCodeTests
{
    [Theory]
    [InlineData(3, 1)]   // DatabaseID → int32
    [InlineData(12, 1)]  // SPID → int32
    [InlineData(4, 2)]   // TransactionID → int64
    [InlineData(13, 2)]  // Duration → int64
    [InlineData(14, 6)]  // StartTime → SYSTEMTIME
    [InlineData(15, 6)]  // EndTime → SYSTEMTIME
    [InlineData(1, 8)]   // TextData → string
    [InlineData(11, 8)]  // LoginName → string
    [InlineData(64, 8)]  // SessionLoginName → string
    [InlineData(2, 7)]   // BinaryData → byte[]
    [InlineData(62, 7)]  // SqlHandle → byte[]
    [InlineData(53, 10)] // GUID → Guid
    public void GetTypeCode_ReturnsCorrectCode(int columnId, int expectedTypeCode)
    {
        Assert.Equal(expectedTypeCode, TrcColumnInfo.GetTypeCode(columnId));
    }

    [Fact]
    public void GetTypeCode_ThrowsForUnknownColumnId()
    {
        Assert.Throws<KeyNotFoundException>(() => TrcColumnInfo.GetTypeCode(63));
    }
}

public class TrcColumnInfoTryGetColumnIdTests
{
    [Theory]
    [InlineData("TextData", 1)]
    [InlineData("SPID", 12)]
    [InlineData("Duration", 13)]
    [InlineData("StartTime", 14)]
    [InlineData("LoginName", 11)]
    [InlineData("SessionLoginName", 64)]
    [InlineData("GUID", 53)]
    [InlineData("SqlHandle", 62)]
    public void TryGetColumnId_ReturnsTrueAndCorrectId_ForKnownNames(string name, int expectedId)
    {
        bool result = TrcColumnInfo.TryGetColumnId(name, out int columnId);
        Assert.True(result);
        Assert.Equal(expectedId, columnId);
    }

    [Theory]
    [InlineData("textdata", 1)]      // lowercase
    [InlineData("spid", 12)]         // lowercase
    [InlineData("DURATION", 13)]     // uppercase
    [InlineData("starttime", 14)]    // lowercase
    [InlineData("loginname", 11)]    // lowercase
    [InlineData("sessionloginname", 64)] // lowercase
    public void TryGetColumnId_IsCaseInsensitive(string name, int expectedId)
    {
        bool result = TrcColumnInfo.TryGetColumnId(name, out int columnId);
        Assert.True(result);
        Assert.Equal(expectedId, columnId);
    }

    [Theory]
    [InlineData("Unknown")]
    [InlineData("")]
    [InlineData("Column63")]
    [InlineData("NotAColumn")]
    public void TryGetColumnId_ReturnsFalse_ForUnknownNames(string name)
    {
        bool result = TrcColumnInfo.TryGetColumnId(name, out int columnId);
        Assert.False(result);
        Assert.Equal(0, columnId);
    }
}
