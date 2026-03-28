using System.Buffers.Binary;
using System.Text;

namespace SqlTraceReader;

/// <summary>
/// Low-level streaming binary reader for SQL Server .trc trace files.
/// Parses the 656-byte file header at construction time, then yields raw
/// (EventClass, byte[] recordData) tuples one at a time without buffering
/// the entire file into memory.
/// </summary>
public sealed class TrcBinaryReader : IDisposable
{
    private const int HeaderSize = 0x290;
    private const ushort ExpectedMagic = 0xFEFF;

    // Marker bytes that precede each event record
    private static readonly byte[] EventMarker = [0xF6, 0xFF, 0x06];

    public TrcHeader Header { get; }

    private readonly string _filePath;

    public TrcBinaryReader(string filePath)
    {
        _filePath = filePath ?? throw new ArgumentNullException(nameof(filePath));

        // Read and parse the 656-byte file header
        using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        var headerBuf = new byte[HeaderSize];
        int read = fs.Read(headerBuf, 0, HeaderSize);
        if (read < HeaderSize)
            throw new InvalidDataException($"File too small to contain a valid .trc header (got {read} bytes, need {HeaderSize}).");

        Header = ParseHeader(headerBuf);
    }

    private static TrcHeader ParseHeader(byte[] buf)
    {
        var magic = BinaryPrimitives.ReadUInt16LittleEndian(buf.AsSpan(0x000));
        if (magic != ExpectedMagic)
            throw new InvalidDataException($"Invalid .trc magic: expected 0x{ExpectedMagic:X4}, got 0x{magic:X4}.");

        var version = BinaryPrimitives.ReadUInt16LittleEndian(buf.AsSpan(0x002));
        var subVersion = BinaryPrimitives.ReadUInt16LittleEndian(buf.AsSpan(0x004));

        // Server product name: 384 bytes (192 UTF-16LE characters), null-padded at 0x006
        var serverName = ReadUtf16LeString(buf, 0x006, 384);

        var sqlVersion = BinaryPrimitives.ReadUInt16LittleEndian(buf.AsSpan(0x186));

        // Server hostname: 256 bytes (128 UTF-16LE characters), null-padded at 0x18E
        var hostname = ReadUtf16LeString(buf, 0x18E, 256);

        var eventCountHint = BinaryPrimitives.ReadUInt16LittleEndian(buf.AsSpan(0x28E));

        return new TrcHeader
        {
            Magic = magic,
            Version = version,
            SubVersion = subVersion,
            ServerName = serverName,
            SqlVersion = sqlVersion,
            Hostname = hostname,
            EventCountHint = eventCountHint,
        };
    }

    /// <summary>
    /// Reads a UTF-16LE null-terminated string from a fixed-size field in a byte buffer.
    /// </summary>
    private static string ReadUtf16LeString(byte[] buf, int offset, int maxBytes)
    {
        var span = buf.AsSpan(offset, maxBytes);

        // Find the first double-null on a 2-byte boundary
        int len = span.Length;
        for (int i = 0; i + 1 < span.Length; i += 2)
        {
            if (span[i] == 0 && span[i + 1] == 0)
            {
                len = i;
                break;
            }
        }

        return Encoding.Unicode.GetString(span[..len]).TrimEnd('\0');
    }

    /// <summary>
    /// Streams raw events from the .trc file. Opens the file fresh on each call,
    /// seeks past the header, and yields (EventClass, recordData) tuples one at a time.
    /// Stops when the event marker is not found or EOF is reached.
    /// </summary>
    public IEnumerable<(int EventClass, byte[] RecordData)> ReadRawEvents()
    {
        using var fs = new FileStream(_filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        fs.Seek(HeaderSize, SeekOrigin.Begin);

        // Reusable buffer for reading the 9-byte event header
        var eventHeader = new byte[9];

        while (true)
        {
            // Read the 9-byte event header: 3 marker + 2 EventClass + 4 RecordLength
            int totalRead = ReadExact(fs, eventHeader, 0, 9);
            if (totalRead == 0)
                yield break; // Clean EOF

            if (totalRead < 9)
                yield break; // Truncated file — stop gracefully

            // Validate marker bytes
            if (eventHeader[0] != EventMarker[0] ||
                eventHeader[1] != EventMarker[1] ||
                eventHeader[2] != EventMarker[2])
            {
                yield break; // Marker mismatch — stop streaming
            }

            var eventClass = BinaryPrimitives.ReadUInt16LittleEndian(eventHeader.AsSpan(3));
            var recordLength = BinaryPrimitives.ReadUInt32LittleEndian(eventHeader.AsSpan(5));

            var recordData = new byte[recordLength];
            int dataRead = ReadExact(fs, recordData, 0, (int)recordLength);
            if (dataRead < (int)recordLength)
                yield break; // Truncated record — stop gracefully

            yield return (eventClass, recordData);
        }
    }

    /// <summary>
    /// Reads exactly <paramref name="count"/> bytes from the stream into the buffer.
    /// Returns the number of bytes actually read (may be less on EOF).
    /// </summary>
    private static int ReadExact(Stream stream, byte[] buffer, int offset, int count)
    {
        int total = 0;
        while (total < count)
        {
            int read = stream.Read(buffer, offset + total, count - total);
            if (read == 0)
                break; // EOF
            total += read;
        }
        return total;
    }

    public void Dispose()
    {
        // Nothing to dispose — file handles are opened and closed within each method
    }
}
