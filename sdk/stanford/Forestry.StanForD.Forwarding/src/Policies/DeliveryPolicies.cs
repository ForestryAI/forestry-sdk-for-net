using Forestry.Serialization;
using Forestry.Serialization.Policies;
using Forestry.Serialization.Reading;

namespace Forestry.StanForD.Forwarding.Policies
{
    /// <summary>
    /// A density never comes out; a delivery's is copied onto its <see cref="DeliveryDefinition"/> (R51)
    /// </summary>
    internal sealed class DeliveryDensityPolicy : EnumerationPolicy
    {
        /// <inheritdoc/>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            telemetry.Enumerate(false);

            if (ForwardingContext.Enclosing<DeliveryDefinition>(telemetry, context) is { } delivery)
            {
                DeliveryDensity density = telemetry.Telemetry.AsType<DeliveryDensity>();
                delivery.Set(nameof(DeliveryDefinition.DeliveryDensity), density.Value);
                delivery.SetText(nameof(DeliveryDefinition.DeliveryDensityCategory), density.DensityCategory);
            }

            next(telemetry);
        }
    }

    /// <summary>
    /// How a delivery's amount is estimated never comes out; it is copied onto its <see cref="DeliveryDefinition"/> (R51)
    /// </summary>
    internal sealed class DeliveryEstimationPolicy : EnumerationPolicy
    {
        /// <inheritdoc/>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            telemetry.Enumerate(false);

            if (ForwardingContext.Enclosing<DeliveryDefinition>(telemetry, context) is { } delivery)
            {
                DeliveryEstimation estimation = telemetry.Telemetry.AsType<DeliveryEstimation>();
                delivery.SetText(nameof(DeliveryDefinition.EstimationMethod), estimation.DeliveryEstimationMethod);
                delivery.SetText(nameof(DeliveryDefinition.EstimationUnit), estimation.DeliveryEstimationUnit);
            }

            next(telemetry);
        }
    }
}
