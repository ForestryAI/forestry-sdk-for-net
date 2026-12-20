using Forestry.Serialization;
using Forestry.Serialization.Policies;
using Forestry.Serialization.Reading;

namespace Forestry.StanForD.Harvesting.Policies {
    /// <summary>
    /// A stem's document and object values (FR-007, FR-009): <c>HarvestingCreationTime</c> (the header's
    /// creation date in UTC) and the object's <c>ObjectName</c>; the contract is part of its identification
    /// </summary>
    internal sealed class StemDocumentPolicy : EnumerationPolicy
    {
        /// <inheritdoc/>
        /// <exception cref="InvalidDataException">No header creation date, no object key, or no such
        /// object</exception>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            string what = $"Stem {telemetry.Telemetry.AsType<Stem>().StemKey}";
            DateTimeOffset creationTime = HarvestingContext.HarvestingCreationTime(context, what);
            ObjectDefinition definition = HarvestingContext.Object(telemetry, context, what);

            telemetry.Set(nameof(Stem.HarvestingCreationTime), creationTime);
            telemetry.SetText(nameof(Stem.ObjectName), definition.ObjectName);

            next(telemetry);
        }
    }
}
