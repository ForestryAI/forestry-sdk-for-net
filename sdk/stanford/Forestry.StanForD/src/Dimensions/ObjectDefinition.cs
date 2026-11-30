using Forestry.Serialization;

namespace Forestry.StanForD {
    /// <summary>
    /// A harvesting object loaded into the machine, from StanForD <c>ObjectDefinition</c>; an
    /// object belongs to a contract, and stems reference it through their object key
    /// </summary>
    public sealed class ObjectDefinition : Telemetry
    {
        #region identification
        /// <summary>
        /// "{machine user id}-{object key}", e.g. "H9-283"; not a global identifier
        /// (<see cref="Identification"/>)
        /// </summary>
        public string Id { get; set; } = string.Empty;

        /// <summary>
        /// Object identifier, from StanForD <c>ObjectDefinition/ObjectKey</c>; a running number
        /// created by the machine
        /// </summary>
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
        #endregion
    }
}
