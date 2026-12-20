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
        /// The volume, in the document's volume unit; <c>null</c> when the element is empty
        /// </summary>
        [XmlElementText]
        public decimal? Value { get; set; }
    }

    /// <summary>
    /// One of a partial load's weights, from StanForD <c>PartialLoad/LoadGreenMass</c>; never comes out, its value lands in
    /// the <see cref="PartialLoad"/> member its method matches (spec 004, R46)
    /// </summary>
    public sealed class LoadGreenMass : Telemetry
    {
        /// <summary>
        /// When it was weighed, "Loading" or "Unloading", from the <c>loadGreenMassMethod</c> attribute, which StanForD
        /// makes optional
        /// </summary>
        [XmlAttributeName("loadGreenMassMethod")]
        public string LoadGreenMassMethod { get; set; } = string.Empty;

        /// <summary>
        /// The weight, in the document's weight unit; <c>null</c> when the element is empty
        /// </summary>
        [XmlElementText]
        public decimal? Value { get; set; }
    }

    /// <summary>
    /// A partial load's number of logs or bundles, from StanForD <c>PartialLoad/LoadNumberOfItems</c>; never comes out, its
    /// value lands in the <see cref="PartialLoad"/> member its category matches (spec 004, R46)
    /// </summary>
    public sealed class LoadNumberOfItems : Telemetry
    {
        /// <summary>
        /// What is counted, e.g. "Number of bundles", from the <c>loadNumberOfCategory</c> attribute
        /// </summary>
        [XmlAttributeName("loadNumberOfCategory")]
        public string LoadNumberOfCategory { get; set; } = string.Empty;

        /// <summary>
        /// The number; <c>null</c> when the element is empty
        /// </summary>
        [XmlElementText]
        public int? Value { get; set; }
    }
}
