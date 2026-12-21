using Forestry.Serialization;
using Forestry.Serialization.Xml;

namespace Forestry.StanForD.Forwarding
{
    /// <summary>
    /// A delivery's density, from StanForD <c>DeliveryDefinition/Density</c>; never comes out, its values are copied onto
    /// the <see cref="DeliveryDefinition"/>
    /// </summary>
    [XmlElementName("Density")]
    public sealed class DeliveryDensity : Telemetry
    {
        /// <summary>
        /// The volume the density is per, as written, from the <c>densityCategory</c> attribute of versions before 4.1
        /// </summary>
        [XmlAttributeName("densityCategory")]
        public string DensityCategory { get; set; } = string.Empty;

        /// <summary>
        /// The density in kg/m³; <c>null</c> when the element is empty
        /// </summary>
        [XmlElementText]
        public decimal? Value { get; set; }
    }

    /// <summary>
    /// How a delivery's amount is estimated, from StanForD <c>DeliveryDefinition/DeliveryEstimation</c>; never comes out,
    /// its values are copied onto the <see cref="DeliveryDefinition"/>
    /// </summary>
    public sealed class DeliveryEstimation : Telemetry
    {
        /// <summary>
        /// The method, as written, from StanForD <c>DeliveryEstimation/DeliveryEstimationMethod</c>
        /// </summary>
        public string DeliveryEstimationMethod { get; set; } = string.Empty;

        /// <summary>
        /// The unit estimated in, as written, from StanForD <c>DeliveryEstimation/DeliveryEstimationUnit</c>
        /// </summary>
        public string DeliveryEstimationUnit { get; set; } = string.Empty;
    }
}
