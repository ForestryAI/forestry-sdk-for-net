using Forestry.Serialization;

namespace Forestry.StanForD.Forwarding
{
    /// <summary>
    /// A delivery, from StanForD <c>DeliveryDefinition</c>: what is sorted together at a landing and where it is going.
    /// Never comes out; kept until the document ends, so partial loads can copy its values
    /// </summary>
    public sealed class DeliveryDefinition : Telemetry
    {
        /// <summary>
        /// The delivery's key, from StanForD <c>DeliveryDefinition/DeliveryKey</c>. Meant as a running number, but some
        /// machines start again at 1 in every document, so it only finds a delivery within its own document
        /// </summary>
        public int DeliveryKey { get; set; }

        /// <summary>
        /// Free text about the delivery, from StanForD <c>DeliveryDefinition/DeliveryInfo</c>; see
        /// <see cref="PartialLoad.DeliveryInfo"/>
        /// </summary>
        public string DeliveryInfo { get; set; } = string.Empty;

        /// <summary>
        /// Where the delivery is going, from StanForD <c>DeliveryDefinition/DeliveryDestination</c>
        /// </summary>
        public string DeliveryDestination { get; set; } = string.Empty;

        /// <summary>
        /// The delivery's name, from StanForD <c>DeliveryDefinition/DeliveryName</c>
        /// </summary>
        public string DeliveryName { get; set; } = string.Empty;

        /// <summary>
        /// The delivery's external reference, from StanForD <c>DeliveryDefinition/DeliveryUserID</c>
        /// </summary>
        public string DeliveryUserID { get; set; } = string.Empty;

        /// <summary>
        /// The delivery's version, from StanForD <c>DeliveryDefinition/DeliveryVersion</c>
        /// </summary>
        public string DeliveryVersion { get; set; } = string.Empty;
    }
}
