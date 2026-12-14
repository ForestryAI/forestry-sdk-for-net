using Forestry.Serialization;
using Forestry.Serialization.Policies;
using Forestry.Serialization.Reading;

namespace Forestry.StanForD.Harvesting.Policies {
    /// <summary>
    /// A volume never comes out; its value lands in the log member its volume and measurement categories
    /// match
    /// </summary>
    /// <param name="unmatched">What happens to a volume matching no member</param>
    internal sealed class LogVolumePolicy(UnmatchedOccurrence unmatched) : EnumerationPolicy
    {
        /// <summary>
        /// The log's members by <c>logVolumeCategory</c>, from their <see cref="StanForDCategoryAttribute"/>
        /// </summary>
        private static readonly IReadOnlyDictionary<string, string> s_members = StanForDCategoryAttribute.Members<Log>(nameof(LogVolume));

        /// <inheritdoc/>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            telemetry.Enumerate(false);

            LogVolume volume = telemetry.Telemetry.AsType<LogVolume>();

            if (ConditionalMapping.IsIgnored(volume.LogMeasurementCategory))
            {
                next(telemetry);
                return;
            }

            ContextTelemetry log = ConditionalMapping.Log(telemetry, context, nameof(LogVolume));
            string? member = volume.LogMeasurementCategory == ConditionalMapping.Machine
                && s_members.TryGetValue(volume.LogVolumeCategory, out string? found) ? found : null;
            string occurrence = $"{nameof(LogVolume)} (logVolumeCategory \"{volume.LogVolumeCategory}\", logMeasurementCategory \"{volume.LogMeasurementCategory}\")";

            ConditionalMapping.Set(log, context, member, volume.Value, occurrence, unmatched);

            next(telemetry);
        }
    }
}
