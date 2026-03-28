# Changelog

## [1.0.0] - 2026-03-28

### Added
- Core `TrcParser` with streaming event reader and delta compression support
- All 63 SQL Server trace columns with typed accessors
- `SqlTraceReader.Compat` package with `TraceFile` class implementing `IDataReader`
- `trc-convert` CLI tool with CSV and JSON output formats
- Support for 1GB+ trace files with constant memory usage
- Cross-platform support (Windows, Linux, macOS)
