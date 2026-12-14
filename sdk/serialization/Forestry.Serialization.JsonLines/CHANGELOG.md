# Release History

## 1.0.0-rc.1 (2026-12-14)

The first release, on nuget.org.

### Features Added
- **The JSON Lines format** for Forestry.Serialization: `SerializeJsonLinesOptions` writes each telemetry as one
  JSON object on its own line, text escaped only as JSON requires (non-ASCII stays UTF-8).
- **Values**: enums by name (or `[EnumMemberName]`) or by number (`[JsonLinesEnumForm]`); a NaN or infinite
  `double` is refused, naming the member.
