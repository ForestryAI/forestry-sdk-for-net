using Forestry.Serialization.Xml;

namespace Forestry.StanForD.Forwarding
{
    /// <summary>
    /// Forwarding on one machine's object has ended, from StanForD <c>ObjectDefinition/EndDate</c>. It comes out only when
    /// the object has an end date, so "is it finished?" is whether there is one
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>The name is ours</b>: StanForD has no "object end", only the optional <c>EndDate</c>, mandatory when the object is
    /// finished.
    /// </para>
    /// <para>
    /// <b>What identifies it</b> is members of its own, and which ones is an interpretation, chosen where metrics are written:
    /// </para>
    /// <list type="bullet">
    /// <item><b>Forestry AI</b>: <see cref="OperationalContractNumber"/>, <see cref="MachineUserID"/>,
    /// <see cref="ObjectKey"/>, <see cref="EndDate"/></item>
    /// <item><b>StanForD</b>: <see cref="MachineKey"/>, <see cref="ObjectKey"/>. Some machines write object key 1 on every contract, so
    /// two contracts' ends then look like duplicates</item>
    /// </list>
    /// <para>
    /// A contract with several objects or machines is finished only when each of them has ended. In a document the end
    /// comes out before the partial loads, so keep reading after it.
    /// </para>
    /// </remarks>
    [XmlElementName("EndDate")]
    public sealed class ObjectEnd : Metric
    {
        #region identification
        /// <summary>
        /// The machine's own key, from StanForD <c>Machine/MachineKey</c>, as written
        /// </summary>
        public string MachineKey { get; set; } = string.Empty;

        /// <summary>
        /// The object's key, from StanForD <c>ObjectDefinition/ObjectKey</c>
        /// </summary>
        /// <remarks>
        /// Some machines write 1 on every contract, so tell objects apart by contract too
        /// </remarks>
        public int ObjectKey { get; set; }
        #endregion

        #region time
        /// <summary>
        /// When forwarding on the object ended, in UTC, from StanForD <c>ObjectDefinition/EndDate</c>
        /// </summary>
        /// <remarks>
        /// As the document says. A forwarder that returns later can still unload after it
        /// </remarks>
        [XmlElementText]
        public DateTimeOffset EndDate { get; set; }

        /// <summary>
        /// When work on the object started, in UTC, from StanForD <c>ObjectDefinition/StartDate</c>; <c>null</c> when
        /// missing
        /// </summary>
        /// <remarks>
        /// Some machines give the document's own creation time here, in every document. For how long forwarding took, use
        /// the first <see cref="PartialLoad.UnloadingTime"/> instead
        /// </remarks>
        public DateTimeOffset? StartDate { get; set; }

        /// <summary>
        /// When the machine created the document, in UTC, from StanForD <c>ForwardedProductionHeader/CreationDate</c>
        /// </summary>
        public DateTimeOffset ForwardingCreationTime { get; set; }
        #endregion

        #region object
        /// <summary>
        /// The operational contract, from StanForD <c>ObjectDefinition/ContractNumber</c>; empty when the object has none
        /// (<see cref="ForwardingOptions.ContractNumberMissing"/>)
        /// </summary>
        public string OperationalContractNumber { get; set; } = string.Empty;

        /// <summary>
        /// The object's name, from StanForD <c>ObjectDefinition/ObjectName</c>
        /// </summary>
        public string ObjectName { get; set; } = string.Empty;

        /// <summary>
        /// The object's external reference, from StanForD <c>ObjectDefinition/ObjectUserID</c>
        /// </summary>
        public string ObjectUserID { get; set; } = string.Empty;
        #endregion

        #region machine
        /// <summary>
        /// The machine as its user names it, from StanForD <c>Machine/MachineUserID</c>. StanForD requires it; empty when a
        /// document has none and <see cref="ForwardingOptions.MachineUserIDMissing"/> lets it through
        /// </summary>
        public string MachineUserID { get; set; } = string.Empty;

        /// <summary>
        /// The machine's owner, from StanForD <c>Machine/MachineOwnerID</c>
        /// </summary>
        public string MachineOwnerID { get; set; } = string.Empty;

        /// <summary>
        /// The logging contractor's business identity, from StanForD <c>Machine/LoggingContractor/BusinessID</c>
        /// </summary>
        public string LoggingContractorBusinessID { get; set; } = string.Empty;
        #endregion
    }
}
