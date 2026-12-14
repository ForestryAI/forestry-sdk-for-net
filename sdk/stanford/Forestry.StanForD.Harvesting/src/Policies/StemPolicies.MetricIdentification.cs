using Forestry.Serialization;
using Forestry.Serialization.Policies;
using Forestry.Serialization.Reading;

namespace Forestry.StanForD.Harvesting.Policies {
    /// <summary>
    /// A stem's <c>Id</c>, from the configured <see cref="MetricIdentification"/> (spec 003, FR-002; ADX spec 003, R15):
    /// StanForD's "{MachineKey}_{StemKey}" by default. Runs after the dimension and document policies, so the
    /// identification sees every member they set
    /// </summary>
    internal sealed class StemMetricIdentificationPolicy(MetricIdentification identification) : EnumerationPolicy
    {
        /// <inheritdoc/>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            telemetry.Set(nameof(Stem.Id), identification.StemId(telemetry.Telemetry.AsType<Stem>()));
            next(telemetry);
        }
    }
}
