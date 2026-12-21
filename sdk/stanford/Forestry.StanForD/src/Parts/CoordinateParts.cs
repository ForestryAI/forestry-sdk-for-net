using Forestry.Serialization;
using Forestry.Serialization.Xml;

namespace Forestry.StanForD {
    /// <summary>
    /// A latitude, from StanForD <c>Latitude</c>, e.g. in <c>StemCoordinates</c> or <c>LocationCoordinates</c>; never comes
    /// out, its value is copied onto a metric by the message package, signed by its category
    /// </summary>
    public sealed class Latitude : Telemetry
    {
        /// <summary>
        /// "North" or "South", from the <c>latitudeCategory</c> attribute
        /// </summary>
        [XmlAttributeName("latitudeCategory")]
        public string LatitudeCategory { get; set; } = string.Empty;

        /// <summary>
        /// The latitude's absolute value in decimal degrees; <c>null</c> when the element is empty
        /// </summary>
        [XmlElementText]
        public decimal? Value { get; set; }

        /// <summary>
        /// The latitude with its sign: positive north of the equator, negative south
        /// </summary>
        /// <param name="degrees">The signed decimal degrees; 0 when the category is another, or
        /// <see cref="Value"/> is <c>null</c></param>
        /// <returns>Whether the category is "North" or "South"; another is not guessed, the caller decides what
        /// happens (<see cref="UnmatchedOccurrence"/>)</returns>
        public bool TryGetSigned(out decimal degrees)
        {
            switch (LatitudeCategory)
            {
                case "North":
                    degrees = Value ?? 0m;
                    return true;
                case "South":
                    degrees = -(Value ?? 0m);
                    return true;
                default:
                    degrees = 0m;
                    return false;
            }
        }
    }

    /// <summary>
    /// A longitude, from StanForD <c>Longitude</c>, e.g. in <c>StemCoordinates</c> or <c>LocationCoordinates</c>; never comes
    /// out, its value is copied onto a metric by the message package, signed by its category
    /// </summary>
    public sealed class Longitude : Telemetry
    {
        /// <summary>
        /// "East" or "West", from the <c>longitudeCategory</c> attribute
        /// </summary>
        [XmlAttributeName("longitudeCategory")]
        public string LongitudeCategory { get; set; } = string.Empty;

        /// <summary>
        /// The longitude's absolute value in decimal degrees; <c>null</c> when the element is empty
        /// </summary>
        [XmlElementText]
        public decimal? Value { get; set; }

        /// <summary>
        /// The longitude with its sign: positive east of the prime meridian, negative west
        /// </summary>
        /// <param name="degrees">The signed decimal degrees; 0 when the category is another, or
        /// <see cref="Value"/> is <c>null</c></param>
        /// <returns>Whether the category is "East" or "West"; another is not guessed, the caller decides what
        /// happens (<see cref="UnmatchedOccurrence"/>)</returns>
        public bool TryGetSigned(out decimal degrees)
        {
            switch (LongitudeCategory)
            {
                case "East":
                    degrees = Value ?? 0m;
                    return true;
                case "West":
                    degrees = -(Value ?? 0m);
                    return true;
                default:
                    degrees = 0m;
                    return false;
            }
        }
    }
}
