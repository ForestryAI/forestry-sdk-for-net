using Forestry.Serialization;
using Forestry.Serialization.Policies;
using Forestry.Serialization.Reading;

namespace Forestry.StanForD.Harvesting.Policies {
    /// <summary>
    /// A measurement never comes out; a machine measurement's length lands in the log's length
    /// </summary>
    /// <param name="unmatched">What happens to a length under a measurement that is not the machine's</param>
    internal sealed class LogMeasurementPolicy(UnmatchedOccurrence unmatched) : EnumerationPolicy
    {
        /// <inheritdoc/>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            telemetry.Enumerate(false);

            if (telemetry.IsSet(nameof(LogMeasurement.LogLength))
                && !ConditionalMapping.IsIgnored(telemetry.Telemetry.AsType<LogMeasurement>().LogMeasurementCategory))
            {
                LogMeasurement measurement = telemetry.Telemetry.AsType<LogMeasurement>();
                ContextTelemetry log = ConditionalMapping.Log(telemetry, context, nameof(LogMeasurement));
                string? member = measurement.LogMeasurementCategory == ConditionalMapping.Machine ? nameof(Log.MachineLength) : null;
                string occurrence = $"{nameof(LogMeasurement)}/{nameof(LogMeasurement.LogLength)} (logMeasurementCategory \"{measurement.LogMeasurementCategory}\")";

                ConditionalMapping.Set(log, context, member, measurement.LogLength, occurrence, unmatched);
            }

            next(telemetry);
        }
    }
}
