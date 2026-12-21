using Forestry.Serialization;

namespace Forestry.StanForD {
    /// <summary>
    /// A harvesting object loaded into the machine, from StanForD <c>ObjectDefinition</c>; an
    /// object belongs to a contract, and stems reference it through their object key
    /// </summary>
    /// <remarks>
    /// Context-only: it extends <see cref="Telemetry"/> for a mechanical reason, since deserialization materialises only
    /// telemetries, and it gives dimensions to the metrics; it is never written out (<see cref="Metric"/>)
    /// </remarks>
    public sealed class ObjectDefinition : Telemetry
    {
        #region identification
        /// <summary>
        /// Object identifier, from StanForD <c>ObjectDefinition/ObjectKey</c>; a running number
        /// created by the machine
        /// </summary>
        /// <remarks>
        /// An <c>int</c>: StanForD types keys as <c>unsignedLong</c> without saying why, and 2.1 billion is beyond what a
        /// machine numbers in its lifetime. A wider key fails where it is read, naming the member (#197)
        /// </remarks>
        public int ObjectKey { get; set; }

        /// <summary>
        /// Descriptive name of the harvesting object, from StanForD
        /// <c>ObjectDefinition/ObjectName</c>
        /// </summary>
        public string ObjectName { get; set; } = string.Empty;

        /// <summary>
        /// The object's external reference, from StanForD <c>ObjectDefinition/ObjectUserID</c>
        /// </summary>
        public string ObjectUserID { get; set; } = string.Empty;

        /// <summary>
        /// The operational contract the object belongs to, from StanForD
        /// <c>ObjectDefinition/ContractNumber</c>; copied onto stems and logs as <c>OperationalContractNumber</c>,
        /// a part of their identification
        /// </summary>
        public string ContractNumber { get; set; } = string.Empty;
        #endregion

        #region dimensions
        /// <summary>
        /// When production on the object started, with the machine's local offset, from StanForD
        /// <c>ObjectDefinition/StartDate</c>; <c>null</c> when missing
        /// </summary>
        /// <remarks>
        /// As written. Some machines give the document's own creation time here, in every document (spec 004, R40)
        /// </remarks>
        public DateTimeOffset? StartDate { get; set; }
        #endregion
    }
}
