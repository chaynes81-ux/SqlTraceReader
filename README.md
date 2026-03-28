# SqlTraceReader

Cross-platform .NET library for reading SQL Server .trc trace files without any SQL Server dependency

<!-- TODO: NuGet badge -->
<!-- TODO: Build status badge -->
<!-- TODO: License badge -->

---

## The Problem

SQL Server `.trc` trace files use a proprietary binary format. Microsoft's official reader (`pfclnt.dll`) is Windows-only, 32-bit, and has been removed from modern SMO packages. Historically, reading `.trc` files required either a live SQL Server instance (`fn_trace_gettable`) or SQL Server Profiler — neither of which is practical in CI pipelines, Linux environments, or on developer machines without SQL Server installed.

This library was built by reverse-engineering the binary format directly from Microsoft's `pfclnt.dll` (the native DLL that SQL Server Profiler uses internally) and cross-validating the results against `fn_trace_gettable` output. No SQL Server installation is required at runtime.

---

## Packages

### SqlTraceReader

The core library. Provides a modern streaming API over `.trc` files.

```bash
dotnet add package SqlTraceReader
```

**Read all events:**

```csharp
var parser = new TrcParser("trace.trc");
foreach (var evt in parser.ReadEvents())
{
    Console.WriteLine($"[{evt.EventClass}] {evt.StartTime} SPID={evt.SPID} {evt.TextData?.Substring(0, Math.Min(80, evt.TextData?.Length ?? 0))}");
}
```

**Filter with LINQ:**

```csharp
var slowQueries = parser.ReadEvents()
    .Where(e => e.EventClass == 12 && e.Duration > 1000000) // BatchCompleted, >1sec
    .Select(e => new { e.TextData, e.Duration, e.StartTime });
```

---

### SqlTraceReader.Compat

A drop-in replacement for `Microsoft.SqlServer.Management.Trace.TraceFile`. Implements `IDataReader` so existing code can be migrated with minimal changes.

```bash
dotnet add package SqlTraceReader.Compat
```

```csharp
// Before (required SQL Server + Windows):
// using Microsoft.SqlServer.Management.Trace;

// After (works everywhere, no SQL Server needed):
using SqlTraceReader.Compat;

var tf = new TraceFile();
tf.InitializeAsReader("trace.trc");
while (tf.Read())
{
    int eventClass = tf.GetInt32(tf.GetOrdinal("EventClass"));
    string textData = tf.GetString(tf.GetOrdinal("TextData"));
    int spid = tf.GetInt32(tf.GetOrdinal("SPID"));
}
tf.Close();
```

---

### trc-convert

A command-line tool for converting `.trc` files to CSV or JSON Lines.

```bash
dotnet tool install -g TrcConvert
```

**Convert to CSV:**

```bash
trc-convert trace.trc --format csv --output trace.csv
```

**Convert to JSON Lines:**

```bash
trc-convert trace.trc --format json --output trace.json
```

**Count events by type:**

```bash
trc-convert trace.trc --count
```

**Select specific columns:**

```bash
trc-convert trace.trc --columns EventClass,TextData,Duration,SPID --format csv
```

---

## Supported Columns

All 63 SQL Server trace columns are supported with full type fidelity.

| ID | Name | .NET Type |
|----|------|-----------|
| 1 | TextData | `string` |
| 2 | BinaryData | `byte[]` |
| 3 | DatabaseID | `int` |
| 4 | TransactionID | `long` |
| 5 | LineNumber | `int` |
| 6 | NTUserName | `string` |
| 7 | NTDomainName | `string` |
| 8 | HostName | `string` |
| 9 | ClientProcessID | `int` |
| 10 | ApplicationName | `string` |
| 11 | LoginName | `string` |
| 12 | SPID | `int` |
| 13 | Duration | `long` |
| 14 | StartTime | `DateTime` |
| 15 | EndTime | `DateTime` |
| 16 | Reads | `long` |
| 17 | Writes | `long` |
| 18 | CPU | `int` |
| 19 | Permissions | `long` |
| 20 | Severity | `int` |
| 21 | EventSubClass | `int` |
| 22 | ObjectID | `int` |
| 23 | Success | `int` |
| 24 | IndexID | `int` |
| 25 | IntegerData | `int` |
| 26 | ServerName | `string` |
| 27 | EventClass | `int` |
| 28 | ObjectType | `int` |
| 29 | NestLevel | `int` |
| 30 | State | `int` |
| 31 | Error | `int` |
| 32 | Mode | `int` |
| 33 | Handle | `long` |
| 34 | ObjectName | `string` |
| 35 | DatabaseName | `string` |
| 36 | FileName | `string` |
| 37 | OwnerName | `string` |
| 38 | RoleName | `string` |
| 39 | TargetUserName | `string` |
| 40 | DBUserName | `string` |
| 41 | LoginSid | `byte[]` |
| 42 | TargetLoginName | `string` |
| 43 | TargetLoginSid | `byte[]` |
| 44 | ColumnPermissions | `int` |
| 45 | LinkedServerName | `string` |
| 46 | ProviderName | `string` |
| 47 | MethodName | `string` |
| 48 | RowCounts | `long` |
| 49 | RequestID | `int` |
| 50 | XactSequence | `long` |
| 51 | EventSequence | `long` |
| 52 | BigintData1 | `long` |
| 53 | GUID | `Guid` |
| 54 | IntegerData2 | `int` |
| 55 | ObjectID2 | `long` |
| 56 | Type | `int` |
| 57 | OwnerID | `int` |
| 58 | ParentName | `string` |
| 59 | IsSystem | `int` |
| 60 | Offset | `int` |
| 61 | SourceDatabaseID | `int` |
| 62 | SqlHandle | `byte[]` |
| 64 | SessionLoginName | `string` |

> Note: Column ID 63 does not exist in the SQL Server trace format.

---

## Performance

- **Streaming design** — memory usage is constant regardless of file size; events are not buffered.
- **Tested with 1 GB+ trace files** containing 3.5 million or more events.
- **Throughput:** approximately 196,000 events per second on typical hardware.

---

## Platform Support

| Runtime | Supported |
|---------|-----------|
| .NET 8+ | Yes |
| Windows | Yes |
| Linux | Yes |
| macOS | Yes |

No native dependencies. No SQL Server installation required.

---

## How It Was Built

The `.trc` binary format is undocumented. This library was built by decompiling Microsoft's `pfclnt.dll` — the native 32-bit DLL that SQL Server Profiler uses to read trace files — and reverse-engineering the parsing logic. The resulting implementation was cross-validated against `fn_trace_gettable` output on a live SQL Server instance to confirm correctness across all column types and event layouts, including delta-compressed fields.

---

## License

MIT. See [LICENSE](LICENSE).
