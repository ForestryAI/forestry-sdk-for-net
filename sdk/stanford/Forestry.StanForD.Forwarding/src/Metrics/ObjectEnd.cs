using Forestry.Serialization.Xml;

namespace Forestry.StanForD.Forwarding
{
    /// <summary>
    /// Forwarding on one machine's object has ended, from StanForD <c>ObjectDefinition/EndDate</c>. It comes out only when
    /// the object has an end date, so "is it finished?" is whether there is one. Identified by
    /// <c>{MachineKey}_{ObjectKey}</c> (<see cref="Metric.Id"/>, <see cref="Identification"/>)
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>The name is ours</b>: StanForD has no "object end", only the optional <c>EndDate</c>, mandatory when the object is
    /// finished.
    /// </para>
    /// <para>
    /// <b>Remove copies by <see cref="Metric.Id"/> and <see cref="OperationalContractNumber"/> together</b>: some machines
    /// write object key 1 on every contract, so two contracts' ends can have the same <see cref="Metric.Id"/>.
    /// </para>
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
        /// The machine's own key, from StanForD <c>Machine/MachineKey</c>, as written: the start of <c>Id</c>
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
