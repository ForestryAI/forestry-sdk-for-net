using Forestry.Serialization;
using Forestry.Serialization.Xml;

namespace Forestry.StanForD.Harvesting {
    /// <summary>
    /// Where a stem was felled, from StanForD <c>Stem/StemCoordinates</c>; never comes out, its altitude
    /// and coordinate reference system are copied onto the <see cref="Stem"/>
    /// </summary>
    public sealed class StemCoordinates : Telemetry
    {
        /// <summary>
        /// Where the receiver was, from the <c>receiverPosition</c> attribute: the stem members whose
        /// <see cref="StanForDCategoryAttribute"/> names it take these coordinates, the base machine's; another
        /// position, such as "Crane tip position when felling the tree", is ignored
        /// </summary>
        [XmlAttributeName("receiverPosition")]
        public string ReceiverPosition { get; set; } = string.Empty;

        /// <summary>
        /// The coordinate reference system, e.g. "WGS84", from the <c>coordinateReferenceSystem</c> attribute
        /// </summary>
        [XmlAttributeName("coordinateReferenceSystem")]
        public CoordinateReferenceSystem CoordinateReferenceSystem { get; set; }

        /// <summary>
        /// Height above sea level, from StanForD <c>StemCoordinates/Altitude</c>
        /// </summary>
        public decimal Altitude { get; set; }
    }

    /// <summary>
    /// A stem's latitude, from StanForD <c>StemCoordinates/Latitude</c>; never comes out, its value is
    /// copied onto the <see cref="Stem"/>, signed by its category
    /// </summary>
    public sealed class Latitude : Telemetry
    {
        /// <summary>
        /// "North" or "South", from the <c>latitudeCategory</c> attribute
        /// </summary>
        [XmlAttributeName("latitudeCategory")]
        public string LatitudeCategory { get; set; } = string.Empty;

        /// <summary>
        /// The latitude's absolute value in decimal degrees
        /// </summary>
        [XmlElementText]
        public decimal Value { get; set; }
    }

    /// <summary>
    /// A stem's longitude, from StanForD <c>StemCoordinates/Longitude</c>; never comes out, its value is
    /// copied onto the <see cref="Stem"/>, signed by its category
    /// </summary>
    public sealed class Longitude : Telemetry
    {
        /// <summary>
        /// "East" or "West", from the <c>longitudeCategory</c> attribute
        /// </summary>
        [XmlAttributeName("longitudeCategory")]
        public string LongitudeCategory { get; set; } = string.Empty;

        /// <summary>
        /// The longitude's absolute value in decimal degrees
        /// </summary>
        [XmlElementText]
        public decimal Value { get; set; }
    }

    /// <summary>
    /// How the boom stood, from StanForD <c>Stem/BoomPositioning</c>; never comes out, its angle and
    /// extension are copied onto the <see cref="Stem"/> members of its category
    /// </summary>
    public sealed class BoomPositioning : Telemetry
    {
        /// <summary>
        /// "Felling" or "Last log cut", from the <c>boomPositioningCategory</c> attribute
        /// </summary>
        [XmlAttributeName("boomPositioningCategory")]
        public string BoomPositioningCategory { get; set; } = string.Empty;

        /// <summary>
        /// Boom angle (0-360 degrees), from StanForD <c>BoomPositioning/BoomAngle</c>
        /// </summary>
        public int BoomAngle { get; set; }

        /// <summary>
        /// Boom extension, in the document's length unit, from StanForD <c>BoomPositioning/BoomExtension</c>
        /// </summary>
        public int BoomExtension { get; set; }
    }

    /// <summary>
    /// A single-tree processed stem's own measurements, from StanForD <c>Stem/SingleTreeProcessedStem</c>;
    /// never comes out, its DBH is copied onto the <see cref="Stem"/>
    /// </summary>
    public sealed class SingleTreeProcessedStem : Telemetry
    {
        /// <summary>
        /// Diameter at breast height, in the document's diameter unit, from StanForD
        /// <c>SingleTreeProcessedStem/DBH</c>
        /// </summary>
        public int DBH { get; set; }
    }
}
