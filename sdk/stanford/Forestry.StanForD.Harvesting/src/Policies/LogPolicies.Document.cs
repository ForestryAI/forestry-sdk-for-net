using Forestry.Serialization;
using Forestry.Serialization.Policies;
using Forestry.Serialization.Reading;

namespace Forestry.StanForD.Harvesting.Policies {
    /// <summary>
    /// A log's document and object values, through its stem (FR-007, FR-009)
    /// </summary>
    internal sealed class LogDocumentPolicy : EnumerationPolicy
    {
        /// <inheritdoc/>
        /// <exception cref="InvalidDataException">No enclosing stem, no header creation date, no object key
        /// on the stem, or no such object</exception>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            ContextTelemetry stem = HarvestingContext.StemTelemetry(telemetry, context);
            string what = $"Log {telemetry.Telemetry.AsType<Log>().LogKey} of Stem {stem.Telemetry.AsType<Stem>().StemKey}";
            DateTimeOffset creationTime = HarvestingContext.HarvestingCreationTime(context, what);
            ObjectDefinition definition = HarvestingContext.Object(stem, context, what);

            telemetry.Set(nameof(Log.HarvestingCreationTime), creationTime);
            telemetry.SetText(nameof(Log.ObjectName), definition.ObjectName);

            next(telemetry);
        }
    }
}
