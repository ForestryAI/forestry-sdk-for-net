using Forestry.Serialization;

namespace Forestry.StanForD {
    /// <summary>
    /// The machine producing the document, from StanForD <c>Machine</c>. StanForD identifies every metric by its
    /// <see cref="MachineKey"/> and the metric's own keys; Forestry AI by the contract number and its
    /// <see cref="MachineUserID"/> instead of the machine key. It never comes out: a context-only telemetry,
    /// read so its values can be copied onto the metrics as dimensions
    /// </summary>
    /// <remarks>
    /// It extends <see cref="Telemetry"/> for a mechanical reason, since deserialization materialises only telemetries;
    /// what is written out extends <see cref="Metric"/>
    /// </remarks>
    public sealed class Machine : Telemetry
    {
        /// <summary>
        /// The machine's own key, from StanForD <c>Machine/MachineKey</c>, as written, never reformatted. StanForD
        /// asks for a GUID, hard coded by the manufacturer; machines of some control systems write other forms (some
        /// 18 digits), and nothing registers it. Whether a key that is not a GUID fails, warns or is ignored is
        /// <see cref="StanForDOptions.MachineKeyNotGuid"/>
        /// </summary>
        public string MachineKey { get; set; } = string.Empty;

        /// <summary>
        /// The machine as its user names it, from StanForD <c>Machine/MachineUserID</c>: set by a person or
        /// business, unique within that organisation at best; required
        /// </summary>
        public string MachineUserID { get; set; } = string.Empty;

        /// <summary>
        /// The machine's owner, from StanForD <c>Machine/MachineOwnerID</c>, as written; empty when the document has
        /// none. Set by the owner, like the user id, and given no form by StanForD
        /// </summary>
        public string MachineOwnerID { get; set; } = string.Empty;

        /// <summary>
        /// The logging contractor's business identity, from StanForD
        /// <c>Machine/LoggingContractor/BusinessID</c>; set by a policy from a <see cref="LoggingContractor"/>
        /// </summary>
        public string LoggingContractorBusinessID { get; set; } = string.Empty;
    }
}
