using Forestry.Serialization;
using Forestry.Serialization.Xml;

namespace Forestry.ADX.Tests.Fixtures
{
    /// <summary>
    /// A telemetry of the tests' own, so Forestry.ADX is tested without any standard (constitution A4)
    /// </summary>
    [XmlElementName("Reading")]
    public sealed class TestReading : Telemetry
    {
        public string Source { get; set; } = string.Empty;

        /// <summary>
        /// When its document was created; the same for every reading of a document
        /// </summary>
        public DateTimeOffset Created { get; set; }

        public long Sequence { get; set; }

        public string Contract { get; set; } = string.Empty;

        public DateOnly Day { get; set; }

        public decimal Value { get; set; }
    }
}
