namespace Forestry.StanForD {
    /// <summary>
    /// The identification of StanForD telemetries: the parts StanForD gives, separated by dashes. <b>Never a
    /// global identifier</b>: StanForD has none for stems or logs (README, "Identification")
    /// </summary>
    /// <remarks>
    /// <para>
    /// A stem is "{operational contract number}-{machine user id}-{stem key}", a log adds its log key, a
    /// common definition is "{machine user id}-{key}". Each part is unique only within a scope of its own:
    /// the contract number within the Swedish forest industry (likely), the machine user id within the
    /// organisation that sets it, the stem key within the machine's own key, and the log key within its stem.
    /// The machine's own <c>MachineKey</c> is not used: StanForD asks for a GUID, but machines write other
    /// values, and StanForD tells users of the data to identify a machine by its <c>MachineUserID</c>.
    /// </para>
    /// <para>
    /// The parts are not escaped: a part holding a dash (a machine user id may) can make two identifiers the
    /// same text. The same stem read from two documents (a document repeats the previous one's last stem)
    /// gets the same identifier.
    /// </para>
    /// </remarks>
    public static class Identification
    {
        /// <summary>
        /// "{machine user id}-{key}", e.g. a common definition
        /// </summary>
        public static string Format(string machineUserId, int key) =>
            $"{machineUserId}-{key}";

        /// <summary>
        /// "{operational contract number}-{machine user id}-{stem key}", a stem
        /// </summary>
        public static string Format(string operationalContractNumber, string machineUserId, int stemKey) =>
            $"{operationalContractNumber}-{machineUserId}-{stemKey}";

        /// <summary>
        /// "{operational contract number}-{machine user id}-{stem key}-{log key}", a log within its stem
        /// </summary>
        public static string Format(string operationalContractNumber, string machineUserId, int stemKey, int logKey) =>
            $"{operationalContractNumber}-{machineUserId}-{stemKey}-{logKey}";
    }
}
