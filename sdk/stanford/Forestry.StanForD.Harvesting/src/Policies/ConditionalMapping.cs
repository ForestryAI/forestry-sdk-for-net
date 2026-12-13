using Forestry.Serialization;
using Forestry.Serialization.Policies;
using Forestry.Serialization.Reading;

namespace Forestry.StanForD.Harvesting.Policies {
    /// <summary>
    /// Sets a member of the open <see cref="Log"/> from a measurement telemetry whose categories matched (FR-010 to
    /// FR-013)
    /// </summary>
    internal static class ConditionalMapping
    {
        /// <summary>
        /// The measurement category every condition needs: the machine's measurement (M1)
        /// </summary>
        public const string Machine = "Machine";

        /// <summary>
        /// Measurement categories deliberately ignored (FR-011): the operator's own measurement (M2), seen
        /// beside the machine's in real Harvesting documents; to be looked into later (developer,
        /// 2026-11-14, #109). Quality-check measurements (M3) are not expected in Harvesting documents
        /// </summary>
        private static readonly HashSet<string> s_ignored = new(StringComparer.Ordinal) { "Operator" };

        /// <summary>
        /// Whether a measurement of <paramref name="measurementCategory"/> is deliberately ignored, neither
        /// setting a member nor counting as unmatched
        /// </summary>
        public static bool IsIgnored(string measurementCategory) => s_ignored.Contains(measurementCategory);

        /// <summary>
        /// The <see cref="Log"/> open around a measurement telemetry
        /// </summary>
        /// <exception cref="InvalidDataException">The telemetry is not inside a log</exception>
        public static ContextTelemetry Log(ContextTelemetry telemetry, DeserializeContext context, string element) =>
            context.Ancestors(telemetry).FirstOrDefault(ancestor => ancestor.Telemetry is Log)
                ?? throw new InvalidDataException($"A {element} is not inside a Log.");

        /// <summary>
        /// The log, as named in an error, e.g. "Log 1 of Stem 619254"
        /// </summary>
        public static string Describe(ContextTelemetry log, DeserializeContext context) =>
            $"Log {log.Telemetry.AsType<Log>().LogKey} of Stem {HarvestingContext.Stem(log, context).StemKey}";

        /// <summary>
        /// Sets <paramref name="member"/> on the log, or handles an unmatched occurrence
        /// </summary>
        /// <param name="log">The open log</param>
        /// <param name="context"></param>
        /// <param name="member">The matching member, or null when the categories match none</param>
        /// <param name="value"></param>
        /// <param name="occurrence">The element and its categories, as named in an error</param>
        /// <param name="unmatched">What happens when <paramref name="member"/> is null</param>
        /// <exception cref="InvalidDataException">No match and <see cref="UnmatchedOccurrence.Fail"/> (FR-012),
        /// or the member is set already (FR-013)</exception>
        public static void Set<TValue>(
            ContextTelemetry log,
            DeserializeContext context,
            string? member,
            TValue value,
            string occurrence,
            UnmatchedOccurrence unmatched)
        {
            if (member is null)
            {
                if (unmatched == UnmatchedOccurrence.Fail)
                {
                    throw new InvalidDataException($"{occurrence} in {Describe(log, context)} matches no {nameof(Log)} member.");
                }

                return;
            }

            if (log.IsSet(member))
            {
                throw new InvalidDataException($"{occurrence} in {Describe(log, context)} sets {member} a second time.");
            }

            log.Set(member, value);
        }
    }
}
