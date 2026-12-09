using System.Globalization;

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
        /// What separates the machine reference and the keys of an identification
        /// </summary>
        public const char Delimiter = '_';

        /// <summary>
        /// StanForD's identification of a metric: the machine reference and the keys making the metric unique within
        /// the machine, joined by <see cref="Delimiter"/>, e.g. "{MachineKey}_{StemKey}_{LogKey}"
        /// </summary>
        /// <remarks>
        /// The machine reference is used as written, never reformatted. A reference holding <see cref="Delimiter"/>
        /// cannot make two identifications equal: keys are digits and each kind of metric has a fixed number of them.
        /// Keys are written in the invariant culture.
        /// </remarks>
        /// <param name="machineReference">The machine's key, as written</param>
        /// <param name="keys">The keys, outermost first (e.g. the stem key, then the log key)</param>
        /// <returns>The identification</returns>
        /// <exception cref="ArgumentException">The machine reference is null or empty</exception>
        public static string Create(string machineReference, params ReadOnlySpan<int> keys)
        {
            ArgumentException.ThrowIfNullOrEmpty(machineReference);

            // An int is at most 11 characters ("-2147483648"), so the delimiters and keys fit in a buffer sized up front
            int most = machineReference.Length + keys.Length * 12;
            Span<char> buffer = most <= 256 ? stackalloc char[most] : new char[most];

            machineReference.AsSpan().CopyTo(buffer);
            int written = machineReference.Length;

            foreach (int key in keys)
            {
                buffer[written++] = Delimiter;
                key.TryFormat(buffer[written..], out int digits, provider: CultureInfo.InvariantCulture);
                written += digits;
            }

            return new string(buffer[..written]);
        }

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
