using Forestry.Serialization;
using Forestry.Serialization.Xml;

namespace Forestry.ADX.Tests.Fixtures
{
    /// <summary>
    /// A part of a <see cref="TestReading"/>, read inside it, so it reaches the observers before its reading, as a log
    /// before its stem (ADX spec 003, research R2). It carries its reading's source, contract and sequence, as a log
    /// carries its stem's dimensions
    /// </summary>
    [XmlElementName("Part")]
    public sealed class TestPart : Telemetry
    {
        public string Source { get; set; } = string.Empty;

        public string Contract { get; set; } = string.Empty;

        /// <summary>
        /// Its reading's sequence
        /// </summary>
        public long Sequence { get; set; }

        /// <summary>
        /// Its place within its reading, from 1
        /// </summary>
        public int Index { get; set; }

        public decimal Value { get; set; }

        /// <summary>
        /// Its reading's value, copied as a log carries its stem's DBH, so the first part gives its reading's fingerprint
        /// (ADX spec 003, research R2)
        /// </summary>
        public decimal ReadingValue { get; set; }

        /// <summary>
        /// When its document was created, as its reading's: in its blob's name, so a later document's parts are stored
        /// apart from an earlier one's
        /// </summary>
        public DateTimeOffset Created { get; set; }
    }
}
