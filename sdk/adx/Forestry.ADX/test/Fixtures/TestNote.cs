using Forestry.Serialization;
using Forestry.Serialization.Xml;

namespace Forestry.ADX.Tests.Fixtures
{
    /// <summary>
    /// A telemetry <see cref="TestBlobDefinition"/> leaves out
    /// </summary>
    [XmlElementName("Note")]
    public sealed class TestNote : Telemetry
    {
        public string Text { get; set; } = string.Empty;
    }
}
