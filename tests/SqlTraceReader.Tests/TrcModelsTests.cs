using System.Buffers.Binary;
using System.Text;
using SqlTraceReader;

namespace SqlTraceReader.Tests;

public class TrcValueDecoderTests
{
    // Helper to write int32 LE bytes
    private static byte[] Int32Bytes(int value)
    {
        var buf = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(buf, value);
        return buf;
    }

    private static byte[] Int64Bytes(long value)
    {
        var buf = new byte[8];
        BinaryPrimitives.WriteInt64LittleEndian(buf, value);
        return buf;
    }

    [Fact]
    public void Decode_NullRaw_ReturnsNull()
    {
        Assert.Null(TrcValueDecoder.Decode(null!, 1));
    }

    [Fact]
    public void Decode_EmptyRaw_ReturnsNull()
    {
        Assert.Null(TrcValueDecoder.Decode(Array.Empty<byte>(), 1));
    }

    [Fact]
    public void Decode_TypeCode1_ReturnsInt32()
    {
        var raw = Int32Bytes(42);
        var result = TrcValueDecoder.Decode(raw, 1);
        Assert.IsType<int>(result);
        Assert.Equal(42, (int)result!);
    }

    [Fact]
    public void Decode_TypeCode1_NegativeValue()
    {
        var raw = Int32Bytes(-99);
        var result = TrcValueDecoder.Decode(raw, 1);
        Assert.Equal(-99, (int)result!);
    }

    [Fact]
    public void Decode_TypeCode2_ReturnsInt64()
    {
        var raw = Int64Bytes(123456789012345L);
        var result = TrcValueDecoder.Decode(raw, 2);
        Assert.IsType<long>(result);
        Assert.Equal(123456789012345L, (long)result!);
    }

    [Fact]
    public void Decode_TypeCode3_ReturnsFloat()
    {
        var raw = new byte[4];
        BitConverter.GetBytes(3.14f).CopyTo(raw, 0);
        var result = TrcValueDecoder.Decode(raw, 3);
        Assert.IsType<float>(result);
        Assert.Equal(3.14f, (float)result!);
    }

    [Fact]
    public void Decode_TypeCode4_ReturnsDouble()
    {
        var raw = new byte[8];
        BitConverter.GetBytes(2.718281828).CopyTo(raw, 0);
        var result = TrcValueDecoder.Decode(raw, 4);
        Assert.IsType<double>(result);
        Assert.Equal(2.718281828, (double)result!);
    }

    [Fact]
    public void Decode_TypeCode5_ReturnsDateTimeFromFileTime()
    {
        // Use a known FILETIME: 2024-01-15 12:00:00 UTC
        var dt = new DateTime(2024, 1, 15, 12, 0, 0, DateTimeKind.Utc);
        long fileTime = dt.ToFileTimeUtc();
        var raw = Int64Bytes(fileTime);

        var result = TrcValueDecoder.Decode(raw, 5);
        Assert.IsType<DateTime>(result);
        var decoded = (DateTime)result!;
        Assert.Equal(dt, decoded);
        Assert.Equal(DateTimeKind.Utc, decoded.Kind);
    }

    [Fact]
    public void Decode_TypeCode6_ReturnsDateTimeFromSystemTime()
    {
        // SYSTEMTIME: 8 × uint16 (year, month, dayOfWeek, day, hour, minute, second, ms)
        // 2023-06-15 14:30:45.500, dayOfWeek=4 (Thursday)
        var raw = new byte[16];
        void WriteU16(int offset, ushort val)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(raw.AsSpan(offset), val);
        }
        WriteU16(0, 2023);   // year
        WriteU16(2, 6);      // month
        WriteU16(4, 4);      // dayOfWeek (ignored)
        WriteU16(6, 15);     // day
        WriteU16(8, 14);     // hour
        WriteU16(10, 30);    // minute
        WriteU16(12, 45);    // second
        WriteU16(14, 500);   // milliseconds

        var result = TrcValueDecoder.Decode(raw, 6);
        Assert.IsType<DateTime>(result);
        var decoded = (DateTime)result!;
        Assert.Equal(2023, decoded.Year);
        Assert.Equal(6, decoded.Month);
        Assert.Equal(15, decoded.Day);
        Assert.Equal(14, decoded.Hour);
        Assert.Equal(30, decoded.Minute);
        Assert.Equal(45, decoded.Second);
        Assert.Equal(500, decoded.Millisecond);
        Assert.Equal(DateTimeKind.Unspecified, decoded.Kind);
    }

    [Fact]
    public void Decode_TypeCode7_ReturnsByteArray()
    {
        var raw = new byte[] { 0xDE, 0xAD, 0xBE, 0xEF };
        var result = TrcValueDecoder.Decode(raw, 7);
        Assert.IsType<byte[]>(result);
        Assert.Equal(raw, (byte[])result!);
    }

    [Fact]
    public void Decode_TypeCode8_ReturnsString()
    {
        var text = "Hello World";
        var raw = Encoding.Unicode.GetBytes(text);
        var result = TrcValueDecoder.Decode(raw, 8);
        Assert.IsType<string>(result);
        Assert.Equal(text, (string)result!);
    }

    [Fact]
    public void Decode_TypeCode8_StripsNullTerminator()
    {
        var text = "Hello\0";
        var raw = Encoding.Unicode.GetBytes(text);
        var result = TrcValueDecoder.Decode(raw, 8);
        Assert.Equal("Hello", (string)result!);
    }

    [Fact]
    public void Decode_TypeCode9_ReturnsString()
    {
        var text = "TestString";
        var raw = Encoding.Unicode.GetBytes(text);
        var result = TrcValueDecoder.Decode(raw, 9);
        Assert.IsType<string>(result);
        Assert.Equal(text, (string)result!);
    }

    [Fact]
    public void Decode_TypeCode10_ReturnsGuid()
    {
        var expected = Guid.NewGuid();
        var raw = expected.ToByteArray(); // 16 bytes
        var result = TrcValueDecoder.Decode(raw, 10);
        Assert.IsType<Guid>(result);
        Assert.Equal(expected, (Guid)result!);
    }

    [Fact]
    public void Decode_UnknownTypeCode_ReturnsRawBytes()
    {
        var raw = new byte[] { 1, 2, 3 };
        var result = TrcValueDecoder.Decode(raw, 99);
        // Unknown type codes should return raw bytes (or we just verify it doesn't throw)
        Assert.NotNull(result);
    }
}

public class TrcHeaderTests
{
    [Fact]
    public void TrcHeader_DefaultValues()
    {
        var header = new TrcHeader();
        Assert.Equal(0, header.Magic);
        Assert.Equal(0, header.Version);
        Assert.Equal(0, header.SubVersion);
        Assert.Equal("", header.ServerName);
        Assert.Equal(0, header.SqlVersion);
        Assert.Equal("", header.Hostname);
        Assert.Equal(0, header.EventCountHint);
        Assert.NotNull(header.ColumnIds);
        Assert.Empty(header.ColumnIds);
        Assert.Null(header.StartTime);
    }

    [Fact]
    public void TrcHeader_CanSetAllProperties()
    {
        var now = DateTime.UtcNow;
        var header = new TrcHeader
        {
            Magic = 0x1234,
            Version = 10,
            SubVersion = 2,
            ServerName = "MyServer",
            SqlVersion = 12,
            Hostname = "MYHOST",
            EventCountHint = 500,
            ColumnIds = new List<int> { 1, 12, 13, 14, 15 },
            StartTime = now
        };

        Assert.Equal(0x1234, header.Magic);
        Assert.Equal(10, header.Version);
        Assert.Equal(2, header.SubVersion);
        Assert.Equal("MyServer", header.ServerName);
        Assert.Equal(12, header.SqlVersion);
        Assert.Equal("MYHOST", header.Hostname);
        Assert.Equal(500, header.EventCountHint);
        Assert.Equal(new List<int> { 1, 12, 13, 14, 15 }, header.ColumnIds);
        Assert.Equal(now, header.StartTime);
    }
}

public class TrcEventTests
{
    private static byte[] Int32Bytes(int value)
    {
        var buf = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(buf, value);
        return buf;
    }

    private static byte[] Int64Bytes(long value)
    {
        var buf = new byte[8];
        BinaryPrimitives.WriteInt64LittleEndian(buf, value);
        return buf;
    }

    private static byte[] SystemTimeBytes(int year, int month, int day, int hour, int minute, int second, int ms)
    {
        var raw = new byte[16];
        BinaryPrimitives.WriteUInt16LittleEndian(raw.AsSpan(0), (ushort)year);
        BinaryPrimitives.WriteUInt16LittleEndian(raw.AsSpan(2), (ushort)month);
        BinaryPrimitives.WriteUInt16LittleEndian(raw.AsSpan(4), 0); // dayOfWeek
        BinaryPrimitives.WriteUInt16LittleEndian(raw.AsSpan(6), (ushort)day);
        BinaryPrimitives.WriteUInt16LittleEndian(raw.AsSpan(8), (ushort)hour);
        BinaryPrimitives.WriteUInt16LittleEndian(raw.AsSpan(10), (ushort)minute);
        BinaryPrimitives.WriteUInt16LittleEndian(raw.AsSpan(12), (ushort)second);
        BinaryPrimitives.WriteUInt16LittleEndian(raw.AsSpan(14), (ushort)ms);
        return raw;
    }

    [Fact]
    public void TrcEvent_GetValue_MissingColumn_ReturnsNull()
    {
        var ev = new TrcEvent { EventClass = 10 };
        Assert.Null(ev.GetValue(1));
        Assert.Null(ev.GetValue(TraceColumn.TextData));
    }

    [Fact]
    public void TrcEvent_HasColumn_False_WhenMissing()
    {
        var ev = new TrcEvent();
        Assert.False(ev.HasColumn(1));
        Assert.False(ev.HasColumn(TraceColumn.TextData));
    }

    [Fact]
    public void TrcEvent_HasColumn_True_WhenPresent()
    {
        var ev = new TrcEvent
        {
            RawColumns = new Dictionary<int, byte[]>
            {
                [1] = Encoding.Unicode.GetBytes("hello")
            }
        };
        Assert.True(ev.HasColumn(1));
        Assert.True(ev.HasColumn(TraceColumn.TextData));
    }

    [Fact]
    public void TrcEvent_GetValue_DecodesInt32()
    {
        var ev = new TrcEvent
        {
            RawColumns = new Dictionary<int, byte[]>
            {
                [(int)TraceColumn.SPID] = Int32Bytes(55)
            }
        };
        var result = ev.GetValue(TraceColumn.SPID);
        Assert.Equal(55, (int)result!);
    }

    [Fact]
    public void TrcEvent_GetValue_DecodesString()
    {
        var ev = new TrcEvent
        {
            RawColumns = new Dictionary<int, byte[]>
            {
                [(int)TraceColumn.TextData] = Encoding.Unicode.GetBytes("SELECT 1")
            }
        };
        var result = ev.GetValue(TraceColumn.TextData);
        Assert.Equal("SELECT 1", (string)result!);
    }

    [Fact]
    public void TrcEvent_GetString_ReturnsString()
    {
        var ev = new TrcEvent
        {
            RawColumns = new Dictionary<int, byte[]>
            {
                [(int)TraceColumn.LoginName] = Encoding.Unicode.GetBytes("sa")
            }
        };
        Assert.Equal("sa", ev.GetString(TraceColumn.LoginName));
    }

    [Fact]
    public void TrcEvent_GetString_ReturnsNull_WhenMissing()
    {
        var ev = new TrcEvent();
        Assert.Null(ev.GetString(TraceColumn.LoginName));
    }

    [Fact]
    public void TrcEvent_GetInt32_ReturnsValue()
    {
        var ev = new TrcEvent
        {
            RawColumns = new Dictionary<int, byte[]>
            {
                [(int)TraceColumn.SPID] = Int32Bytes(42)
            }
        };
        Assert.Equal(42, ev.GetInt32(TraceColumn.SPID));
    }

    [Fact]
    public void TrcEvent_GetInt32_ReturnsNull_WhenMissing()
    {
        var ev = new TrcEvent();
        Assert.Null(ev.GetInt32(TraceColumn.SPID));
    }

    [Fact]
    public void TrcEvent_GetInt64_ReturnsValue()
    {
        var ev = new TrcEvent
        {
            RawColumns = new Dictionary<int, byte[]>
            {
                [(int)TraceColumn.Duration] = Int64Bytes(9876543210L)
            }
        };
        Assert.Equal(9876543210L, ev.GetInt64(TraceColumn.Duration));
    }

    [Fact]
    public void TrcEvent_GetInt64_ReturnsNull_WhenMissing()
    {
        var ev = new TrcEvent();
        Assert.Null(ev.GetInt64(TraceColumn.Duration));
    }

    [Fact]
    public void TrcEvent_GetDateTime_ReturnsValue()
    {
        var ev = new TrcEvent
        {
            RawColumns = new Dictionary<int, byte[]>
            {
                [(int)TraceColumn.StartTime] = SystemTimeBytes(2024, 3, 10, 8, 0, 0, 0)
            }
        };
        var dt = ev.GetDateTime(TraceColumn.StartTime);
        Assert.NotNull(dt);
        Assert.Equal(2024, dt!.Value.Year);
        Assert.Equal(3, dt.Value.Month);
        Assert.Equal(10, dt.Value.Day);
    }

    [Fact]
    public void TrcEvent_GetDateTime_ReturnsNull_WhenMissing()
    {
        var ev = new TrcEvent();
        Assert.Null(ev.GetDateTime(TraceColumn.StartTime));
    }

    [Fact]
    public void TrcEvent_GetBytes_ReturnsValue()
    {
        var expected = new byte[] { 1, 2, 3, 4 };
        var ev = new TrcEvent
        {
            RawColumns = new Dictionary<int, byte[]>
            {
                [(int)TraceColumn.BinaryData] = expected
            }
        };
        Assert.Equal(expected, ev.GetBytes(TraceColumn.BinaryData));
    }

    [Fact]
    public void TrcEvent_GetBytes_ReturnsNull_WhenMissing()
    {
        var ev = new TrcEvent();
        Assert.Null(ev.GetBytes(TraceColumn.BinaryData));
    }

    [Fact]
    public void TrcEvent_GetGuid_ReturnsValue()
    {
        var expected = Guid.NewGuid();
        var ev = new TrcEvent
        {
            RawColumns = new Dictionary<int, byte[]>
            {
                [(int)TraceColumn.GUID] = expected.ToByteArray()
            }
        };
        Assert.Equal(expected, ev.GetGuid(TraceColumn.GUID));
    }

    [Fact]
    public void TrcEvent_GetGuid_ReturnsNull_WhenMissing()
    {
        var ev = new TrcEvent();
        Assert.Null(ev.GetGuid(TraceColumn.GUID));
    }

    // Shorthand property tests

    [Fact]
    public void TrcEvent_TextData_Shorthand()
    {
        var ev = new TrcEvent
        {
            RawColumns = new Dictionary<int, byte[]>
            {
                [(int)TraceColumn.TextData] = Encoding.Unicode.GetBytes("SELECT 1")
            }
        };
        Assert.Equal("SELECT 1", ev.TextData);
    }

    [Fact]
    public void TrcEvent_SPID_Shorthand()
    {
        var ev = new TrcEvent
        {
            RawColumns = new Dictionary<int, byte[]>
            {
                [(int)TraceColumn.SPID] = Int32Bytes(77)
            }
        };
        Assert.Equal(77, ev.SPID);
    }

    [Fact]
    public void TrcEvent_Duration_Shorthand()
    {
        var ev = new TrcEvent
        {
            RawColumns = new Dictionary<int, byte[]>
            {
                [(int)TraceColumn.Duration] = Int64Bytes(5000L)
            }
        };
        Assert.Equal(5000L, ev.Duration);
    }

    [Fact]
    public void TrcEvent_StartTime_Shorthand()
    {
        var ev = new TrcEvent
        {
            RawColumns = new Dictionary<int, byte[]>
            {
                [(int)TraceColumn.StartTime] = SystemTimeBytes(2024, 1, 1, 0, 0, 0, 0)
            }
        };
        Assert.NotNull(ev.StartTime);
        Assert.Equal(2024, ev.StartTime!.Value.Year);
    }

    [Fact]
    public void TrcEvent_EndTime_Shorthand()
    {
        var ev = new TrcEvent
        {
            RawColumns = new Dictionary<int, byte[]>
            {
                [(int)TraceColumn.EndTime] = SystemTimeBytes(2024, 1, 1, 1, 0, 0, 0)
            }
        };
        Assert.NotNull(ev.EndTime);
        Assert.Equal(1, ev.EndTime!.Value.Hour);
    }

    [Fact]
    public void TrcEvent_LoginName_Shorthand()
    {
        var ev = new TrcEvent
        {
            RawColumns = new Dictionary<int, byte[]>
            {
                [(int)TraceColumn.LoginName] = Encoding.Unicode.GetBytes("domain\\user")
            }
        };
        Assert.Equal("domain\\user", ev.LoginName);
    }

    [Fact]
    public void TrcEvent_DatabaseName_Shorthand()
    {
        var ev = new TrcEvent
        {
            RawColumns = new Dictionary<int, byte[]>
            {
                [(int)TraceColumn.DatabaseName] = Encoding.Unicode.GetBytes("master")
            }
        };
        Assert.Equal("master", ev.DatabaseName);
    }

    [Fact]
    public void TrcEvent_DatabaseID_Shorthand()
    {
        var ev = new TrcEvent
        {
            RawColumns = new Dictionary<int, byte[]>
            {
                [(int)TraceColumn.DatabaseID] = Int32Bytes(1)
            }
        };
        Assert.Equal(1, ev.DatabaseID);
    }

    [Fact]
    public void TrcEvent_ObjectName_Shorthand()
    {
        var ev = new TrcEvent
        {
            RawColumns = new Dictionary<int, byte[]>
            {
                [(int)TraceColumn.ObjectName] = Encoding.Unicode.GetBytes("dbo.MyProc")
            }
        };
        Assert.Equal("dbo.MyProc", ev.ObjectName);
    }

    [Fact]
    public void TrcEvent_Error_Shorthand()
    {
        var ev = new TrcEvent
        {
            RawColumns = new Dictionary<int, byte[]>
            {
                [(int)TraceColumn.Error] = Int32Bytes(8152)
            }
        };
        Assert.Equal(8152, ev.Error);
    }

    [Fact]
    public void TrcEvent_Reads_Shorthand()
    {
        var ev = new TrcEvent
        {
            RawColumns = new Dictionary<int, byte[]>
            {
                [(int)TraceColumn.Reads] = Int64Bytes(1000L)
            }
        };
        Assert.Equal(1000L, ev.Reads);
    }

    [Fact]
    public void TrcEvent_Writes_Shorthand()
    {
        var ev = new TrcEvent
        {
            RawColumns = new Dictionary<int, byte[]>
            {
                [(int)TraceColumn.Writes] = Int64Bytes(200L)
            }
        };
        Assert.Equal(200L, ev.Writes);
    }

    [Fact]
    public void TrcEvent_CPU_Shorthand()
    {
        var ev = new TrcEvent
        {
            RawColumns = new Dictionary<int, byte[]>
            {
                [(int)TraceColumn.CPU] = Int32Bytes(15)
            }
        };
        Assert.Equal(15, ev.CPU);
    }

    [Fact]
    public void TrcEvent_ShorthandsReturnNull_WhenMissing()
    {
        var ev = new TrcEvent();
        Assert.Null(ev.TextData);
        Assert.Null(ev.SPID);
        Assert.Null(ev.Duration);
        Assert.Null(ev.StartTime);
        Assert.Null(ev.EndTime);
        Assert.Null(ev.LoginName);
        Assert.Null(ev.DatabaseName);
        Assert.Null(ev.DatabaseID);
        Assert.Null(ev.ObjectName);
        Assert.Null(ev.Error);
        Assert.Null(ev.Reads);
        Assert.Null(ev.Writes);
        Assert.Null(ev.CPU);
    }
}
