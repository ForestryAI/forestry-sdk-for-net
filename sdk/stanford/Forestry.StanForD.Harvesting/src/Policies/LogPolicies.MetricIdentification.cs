using Forestry.Serialization;
using Forestry.Serialization.Policies;
using Forestry.Serialization.Reading;

namespace Forestry.StanForD.Harvesting.Policies {
    /// <summary>
    /// A log's <c>Id</c>, from the configured <see cref="MetricIdentification"/> (spec 003, FR-002; ADX spec 003, R15):
    /// StanForD's "{MachineKey}_{StemKey}_{LogKey}" by default. Runs after the dimension and document policies, so the
    /// identification sees every member they set
    /// </summary>
    internal sealed class LogMetricIdentificationPolicy(MetricIdentification identification) : EnumerationPolicy
    {
        /// <inheritdoc/>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            telemetry.Set(nameof(Log.Id), identification.LogId(telemetry.Telemetry.AsType<Log>()));
            next(telemetry);
        }
    }
}
