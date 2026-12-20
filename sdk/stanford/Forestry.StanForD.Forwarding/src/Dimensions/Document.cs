using Forestry.Serialization;
using Forestry.Serialization.Xml;

namespace Forestry.StanForD.Forwarding
{
    /// <summary>
    /// The root of a Forwarding document, from StanForD <c>ForwardedProduction</c>; never comes out, but gives every
    /// partial load its units (spec 004, R50) and, in version 4.1, every landing its coordinate reference system
    /// </summary>
    public sealed class ForwardedProduction : Telemetry
    {
        /// <summary>
        /// The unit of every volume in the document, e.g. "m3", from the <c>volumeUnit</c> attribute
        /// </summary>
        [XmlAttributeName("volumeUnit")]
        public string VolumeUnit { get; set; } = string.Empty;

        /// <summary>
        /// The unit of every weight in the document, e.g. "kg", from the <c>weightUnit</c> attribute
        /// </summary>
        [XmlAttributeName("weightUnit")]
        public string WeightUnit { get; set; } = string.Empty;

        /// <summary>
        /// What every coordinate in the document refers to, from the <c>coordinateReferenceSystem</c> attribute of version
        /// 4.1; earlier versions write it on the coordinates
        /// </summary>
        [XmlAttributeName("coordinateReferenceSystem")]
        public CoordinateReferenceSystem? CoordinateReferenceSystem { get; set; }
    }

    /// <summary>
    /// The header of a Forwarding document, from StanForD <c>ForwardedProductionHeader</c>; never comes out, but gives
    /// every metric its creation time
    /// </summary>
    public sealed class ForwardedProductionHeader : Telemetry
    {
        /// <summary>
        /// When the machine created the document, with the machine's local offset, from StanForD
        /// <c>ForwardedProductionHeader/CreationDate</c>
        /// </summary>
        public DateTimeOffset CreationDate { get; set; }
    }
}
