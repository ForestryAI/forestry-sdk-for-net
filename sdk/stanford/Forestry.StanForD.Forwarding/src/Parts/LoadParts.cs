using Forestry.Serialization;
using Forestry.Serialization.Xml;

namespace Forestry.StanForD.Forwarding
{
    /// <summary>
    /// One of a partial load's volumes, from StanForD <c>PartialLoad/LoadVolume</c>; never comes out, its value lands in
    /// the <see cref="PartialLoad"/> member its category matches (spec 004, R46)
    /// </summary>
    public sealed class LoadVolume : Telemetry
    {
        /// <summary>
        /// Volume category, e.g. "Volume, m3sub", from the <c>loadVolumeCategory</c> attribute
        /// </summary>
        [XmlAttributeName("loadVolumeCategory")]
        public string LoadVolumeCategory { get; set; } = string.Empty;

        /// <summary>
        /// The volume, in the document's volume unit
        /// </summary>
        [XmlElementText]
        public decimal Value { get; set; }
    }
}
