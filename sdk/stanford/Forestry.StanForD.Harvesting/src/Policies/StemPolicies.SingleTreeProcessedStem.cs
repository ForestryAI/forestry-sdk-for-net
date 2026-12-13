using Forestry.Serialization;
using Forestry.Serialization.Definitions;
using Forestry.Serialization.Policies;
using Forestry.Serialization.Reading;

namespace Forestry.StanForD.Harvesting.Policies {
    /// <summary>
    /// A single-tree processed stem's wrapper never comes out; its DBH is copied onto the stem as soon as it is read,
    /// before the logs inside the wrapper, so every log can copy it (ADX spec 003, research R2)
    /// </summary>
    internal sealed class SingleTreeProcessedStemPolicy : EnumerationPolicy
    {
        /// <inheritdoc/>
        public override void Set<T>(ContextTelemetry telemetry, PropertyDefinition<T> property, T value, DeserializeContext context, Action<ContextTelemetry, T> next)
        {
            next(telemetry, value);

            if (property.Name == nameof(SingleTreeProcessedStem.DBH) && value is int dbh)
            {
                StemMetrics.Stem(telemetry, context, nameof(SingleTreeProcessedStem)).Set(nameof(Harvesting.Stem.DBH), dbh);
            }
        }

        /// <inheritdoc/>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            telemetry.Enumerate(false);
            next(telemetry);
        }
    }
}
