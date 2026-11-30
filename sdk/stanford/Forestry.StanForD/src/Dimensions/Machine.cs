using Forestry.Serialization;

namespace Forestry.StanForD {
    /// <summary>
    /// The harvesting machine producing the document, from StanForD <c>Machine</c>.  Its user id is part of
    /// every stem, log and definition identifier (<see cref="Identification"/>); its own <c>MachineKey</c> is not
    /// read.
    /// </summary>
    public sealed class Machine : Telemetry
    {
        /// <summary>
        /// The machine as its user names it, from StanForD <c>Machine/MachineUserID</c>: set by a person or
        /// business, unique within that organisation at best; required
        /// </summary>
        public string MachineUserID { get; set; } = string.Empty;

        /// <summary>
        /// The logging contractor's business identity, from StanForD
        /// <c>Machine/LoggingContractor/BusinessID</c>; set by a policy from a <see cref="LoggingContractor"/>
        /// </summary>
        public string LoggingContractorBusinessID { get; set; } = string.Empty;
    }
}
