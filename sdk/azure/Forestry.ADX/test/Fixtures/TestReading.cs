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

        /// <summary>
        /// Its first part's value, 0 without parts: with <see cref="Value"/>, its fingerprint, as a stem's
        /// <c>ButtLogLength</c> is (ADX spec 003, research R3)
        /// </summary>
        public decimal FirstPartValue { get; set; }
    }
}
