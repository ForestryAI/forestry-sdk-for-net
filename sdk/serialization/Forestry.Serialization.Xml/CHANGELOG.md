# Release History

## 1.0.0-rc.1 (2026-12-14)

The first release, on nuget.org. Earlier work went by the name Forestry.Deserialize.Xml and was never released.

### Features Added
- **The XML format** for Forestry.Serialization: `DeserializeXmlOptions` reads UTF-8 forward with Forestry.Xml's
  `Utf8XmlReader`, from a string, memory, or asynchronously from a pipe or stream.
- **Names in the document**: `XmlElementNameAttribute` (a telemetry's element or a member's child element),
  `XmlAttributeNameAttribute` and `XmlElementTextAttribute`; a member with more than one source fails when the
  options lock.
- **Values**: XML Schema booleans, enums by name (ignoring case) or by number (`[XmlEnumForm]`), and `TimeSpan`
  as an XML Schema duration (`PT1H30M`).
