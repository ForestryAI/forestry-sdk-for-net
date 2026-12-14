using Forestry.Serialization;
using Forestry.Serialization.Policies;
using Forestry.Serialization.Reading;

namespace Forestry.StanForD.Harvesting.Policies {
    /// <summary>
    /// A diameter never comes out; its value lands in the log member its diameter category and its
    /// measurement's category match
    /// </summary>
    /// <param name="unmatched">What happens to a diameter matching no member</param>
    internal sealed class LogDiameterPolicy(UnmatchedOccurrence unmatched) : EnumerationPolicy
    {
        /// <summary>
        /// The log's members by <c>logDiameterCategory</c>, from their <see cref="StanForDCategoryAttribute"/>
        /// </summary>
        private static readonly IReadOnlyDictionary<string, string> s_members = StanForDCategoryAttribute.Members<Log>(nameof(LogDiameter));

        /// <inheritdoc/>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            telemetry.Enumerate(false);

            LogDiameter diameter = telemetry.Telemetry.AsType<LogDiameter>();
            ContextTelemetry log = ConditionalMapping.Log(telemetry, context, nameof(LogDiameter));
            string measurementCategory = context.Ancestors(telemetry)
                .FirstOrDefault(ancestor => ancestor.Telemetry is LogMeasurement)?.Telemetry.AsType<LogMeasurement>().LogMeasurementCategory ?? string.Empty;

            if (ConditionalMapping.IsIgnored(measurementCategory))
            {
                next(telemetry);
                return;
            }

            string? member = measurementCategory == ConditionalMapping.Machine
                && s_members.TryGetValue(diameter.LogDiameterCategory, out string? found) ? found : null;
            string occurrence = $"{nameof(LogDiameter)} (logDiameterCategory \"{diameter.LogDiameterCategory}\", logMeasurementCategory \"{measurementCategory}\")";

            ConditionalMapping.Set(log, context, member, diameter.Value, occurrence, unmatched);

            next(telemetry);
        }
    }
}
