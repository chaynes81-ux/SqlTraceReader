using System.Buffers.Binary;
using System.Text;

namespace SqlTraceReader;

/// <summary>
/// Internal static class that decodes raw column bytes into CLR objects
/// based on internal type codes from pfclnt.dll.
///   1=int32, 2=int64, 3=float, 4=double, 5=FILETIME(DateTime), 6=SYSTEMTIME(DateTime),
///   7=byte[], 8=string, 9=string, 10=Guid
/// </summary>
internal static class TrcValueDecoder
{
    public static object? Decode(byte[] raw, int typeCode)
    {
        if (raw == null || raw.Length == 0)
            return null;

        return typeCode switch
        {
            1  => raw.Length >= 4  ? BinaryPrimitives.ReadInt32LittleEndian(raw)                          : (object?)null,
            2  => raw.Length >= 8  ? BinaryPrimitives.ReadInt64LittleEndian(raw)                          : (object?)null,
            3  => raw.Length >= 4  ? BitConverter.ToSingle(raw, 0)                                        : (object?)null,
            4  => raw.Length >= 8  ? BitConverter.ToDouble(raw, 0)                                        : (object?)null,
            5  => raw.Length >= 8  ? DateTime.FromFileTimeUtc(BinaryPrimitives.ReadInt64LittleEndian(raw)) : (object?)null,
            6  => raw.Length >= 16 ? DecodeSystemTime(raw)                                                 : (object?)null,
            7  => raw,
            8  => DecodeUnicodeString(raw),
            9  => DecodeUnicodeString(raw),
            10 => raw.Length >= 16 ? new Guid(raw.AsSpan(0, 16))                                          : (object?)null,
            _  => raw,
        };
    }

    private static DateTime DecodeSystemTime(byte[] raw)
    {
        // SYSTEMTIME: 8 × uint16 (year, month, dayOfWeek, day, hour, minute, second, ms)
        var year        = BinaryPrimitives.ReadUInt16LittleEndian(raw.AsSpan(0));
        var month       = BinaryPrimitives.ReadUInt16LittleEndian(raw.AsSpan(2));
        // dayOfWeek at offset 4 is ignored for DateTime construction
        var day         = BinaryPrimitives.ReadUInt16LittleEndian(raw.AsSpan(6));
        var hour        = BinaryPrimitives.ReadUInt16LittleEndian(raw.AsSpan(8));
        var minute      = BinaryPrimitives.ReadUInt16LittleEndian(raw.AsSpan(10));
        var second      = BinaryPrimitives.ReadUInt16LittleEndian(raw.AsSpan(12));
        var millisecond = BinaryPrimitives.ReadUInt16LittleEndian(raw.AsSpan(14));

        return new DateTime(year, month, day, hour, minute, second, millisecond, DateTimeKind.Unspecified);
    }

    private static string DecodeUnicodeString(byte[] raw)
    {
        var s = Encoding.Unicode.GetString(raw);
        // Strip null terminator(s) from the end
        return s.TrimEnd('\0');
    }
}
