using Forestry.Serialization;
using Forestry.Serialization.Xml;

namespace Forestry.StanForD.Forwarding
{
    /// <summary>
    /// Where a landing is, from StanForD <c>LocationDefinition/LocationCoordinates</c>; never comes out, its values are
    /// copied onto the <see cref="LocationDefinition"/>
    /// </summary>
    public sealed class LocationCoordinates : Telemetry
    {
        /// <summary>
        /// What the coordinates refer to, from the <c>coordinateReferenceSystem</c> attribute of versions before 4.1;
        /// version 4.1 writes it on the root element, <see cref="ForwardedProduction.CoordinateReferenceSystem"/>
        /// </summary>
        [XmlAttributeName("coordinateReferenceSystem")]
        public CoordinateReferenceSystem? CoordinateReferenceSystem { get; set; }

        /// <summary>
        /// The latitude, negative south; set by a policy from the <see cref="Latitude"/> inside
        /// </summary>
        public decimal? SignedLatitude { get; set; }

        /// <summary>
        /// The longitude, negative west; set by a policy from the <see cref="Longitude"/> inside
        /// </summary>
        public decimal? SignedLongitude { get; set; }
    }
}
