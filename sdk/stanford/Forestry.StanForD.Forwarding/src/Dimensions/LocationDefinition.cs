using Forestry.Serialization;

namespace Forestry.StanForD.Forwarding
{
    /// <summary>
    /// A landing, from StanForD <c>LocationDefinition</c>: where the forwarder unloads beside the road. Never comes out;
    /// kept until the document ends, so partial loads can copy its values
    /// </summary>
    public sealed class LocationDefinition : Telemetry
    {
        /// <summary>
        /// The landing's key, from StanForD <c>LocationDefinition/LocationKey</c>; created by the machine
        /// </summary>
        public int LocationKey { get; set; }

        /// <summary>
        /// The object the landing belongs to, from StanForD <c>LocationDefinition/ObjectKey</c>: the way from a partial
        /// load to its contract
        /// </summary>
        public int ObjectKey { get; set; }

        /// <summary>
        /// The landing's external reference, from StanForD <c>LocationDefinition/LocationUserID</c>
        /// </summary>
        public string LocationUserID { get; set; } = string.Empty;

        /// <summary>
        /// The landing's name, from StanForD <c>LocationDefinition/LocationName</c>
        /// </summary>
        public string LocationName { get; set; } = string.Empty;

        /// <summary>
        /// Free text about the landing, from StanForD <c>LocationDefinition/LocationInfo</c>
        /// </summary>
        public string LocationInfo { get; set; } = string.Empty;

        /// <summary>
        /// Free text about the road at the landing, from StanForD <c>LocationDefinition/RoadCondition</c>
        /// </summary>
        public string RoadCondition { get; set; } = string.Empty;

        /// <summary>
        /// Latitude in decimal degrees, negative south; set by a policy from <see cref="LocationCoordinates"/>
        /// </summary>
        public decimal? LocationLatitude { get; set; }

        /// <summary>
        /// Longitude in decimal degrees, negative west; set by a policy from <see cref="LocationCoordinates"/>
        /// </summary>
        public decimal? LocationLongitude { get; set; }

        /// <summary>
        /// What the coordinates refer to; set by a policy from <see cref="LocationCoordinates"/> or the root element
        /// </summary>
        public CoordinateReferenceSystem? CoordinateReferenceSystem { get; set; }
    }
}
