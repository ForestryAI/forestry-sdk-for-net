using System.Globalization;

namespace Forestry.StanForD {
    /// <summary>
    /// StanForD's identification of a metric: the machine's key and the keys making the metric unique within the
    /// machine, e.g. a stem "{MachineKey}_{StemKey}", a log "{MachineKey}_{StemKey}_{LogKey}". Each message package
    /// builds its metrics' identifications with <see cref="Create"/>, from a machine reference: the machine's key for
    /// StanForD's, or the value another interpretation identifies the machine by
    /// </summary>
    /// <remarks>
    /// StanForD sets every key on the machine: a stem key is unique within its machine and never reset, a log key
    /// within its stem, so machine, stem and log together are unique (the 2010 schemas, V4p1, and <i>Introduction to
    /// StanForD 2010</i>). Unique as far as machine keys are: StanForD asks for a GUID, but some control systems write
    /// other forms and nothing registers them (README, "Identification").
    /// <para>
    /// <see cref="Delimiter"/> is <c>_</c>: it needs no encoding in URLs, blob paths, KQL, JSON, CSV or file names, and
    /// papiNet's use case 05 already writes a log as <c>StemKey_LogKey</c>.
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
        /// <param name="machineReference">The machine reference, as written: the machine's key for StanForD's
        /// identification, or the value another interpretation identifies the machine by</param>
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
    }
}
