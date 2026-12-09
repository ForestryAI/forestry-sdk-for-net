using Forestry.Serialization;

namespace Forestry.StanForD.Harvesting {
    /// <summary>
    /// The header of a Harvesting document, from StanForD <c>HarvestedProductionHeader</c>; never comes
    /// out, but gives every stem and log its creation time
    /// </summary>
    public sealed class HarvestedProductionHeader : Telemetry
    {
        /// <summary>
        /// When the harvesting machine created the document, with the machine's local offset, from
        /// StanForD <c>HarvestedProductionHeader/CreationDate</c>
        /// </summary>
        public DateTimeOffset CreationDate { get; set; }
    }
}
