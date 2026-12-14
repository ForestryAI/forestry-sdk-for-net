using Forestry.Serialization;
using Forestry.Serialization.Definitions;
using Forestry.Serialization.Policies;
using Forestry.Serialization.Reading;

namespace Forestry.StanForD.Harvesting.Policies {
    /// <summary>
    /// Stem coordinates never come out; the altitude and coordinate reference system are copied onto the stem
    /// </summary>
    internal sealed class StemCoordinatesPolicy : EnumerationPolicy
    {
        /// <inheritdoc/>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            telemetry.Enumerate(false);

            ContextTelemetry stem = StemMetrics.Stem(telemetry, context, nameof(StemCoordinates));
            StemCoordinates coordinates = telemetry.Telemetry.AsType<StemCoordinates>();

            if (StemMetrics.Member(nameof(StemCoordinates.Altitude), coordinates) is not { } altitude)
            {
                next(telemetry);  // another receiver position, e.g. the crane tip: a stem takes the base machine's
                return;
            }

            if (telemetry.IsSet(nameof(StemCoordinates.Altitude)))
            {
                stem.Set(altitude, coordinates.Altitude);
            }

            if (telemetry.IsSet(nameof(StemCoordinates.CoordinateReferenceSystem)))
            {
                stem.Set(nameof(Harvesting.Stem.CoordinateReferenceSystem), coordinates.CoordinateReferenceSystem);
            }

            next(telemetry);
        }
    }
}
