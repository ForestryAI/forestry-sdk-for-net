using Forestry.Serialization;
using Forestry.Serialization.Definitions;
using Forestry.Serialization.Policies;
using Forestry.Serialization.Reading;

namespace Forestry.StanForD.Harvesting.Policies {
    /// <summary>
    /// A latitude never comes out; a stem's is copied onto the stem, positive north of the equator, negative
    /// south. A latitude outside <see cref="StemCoordinates"/> (e.g. in a bark function) is ignored
    /// </summary>
    /// <param name="unmatched">What happens to a latitude category other than "North" or "South"</param>
    internal sealed class LatitudePolicy(UnmatchedOccurrence unmatched) : EnumerationPolicy
    {
        /// <inheritdoc/>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            telemetry.Enumerate(false);

            if (HarvestingContext.Enclosing<StemCoordinates>(telemetry, context) is not { } coordinates)
            {
                next(telemetry);  // not a stem's coordinate, e.g. a species group's bark function (T088)
                return;
            }

            if (StemMetrics.Member(nameof(Latitude), coordinates.Telemetry.AsType<StemCoordinates>()) is not { } member)
            {
                next(telemetry);  // another receiver position, e.g. the crane tip: a stem takes the base machine's
                return;
            }

            Latitude latitude = telemetry.Telemetry.AsType<Latitude>();
            decimal? signed = latitude.LatitudeCategory switch
            {
                "North" => latitude.Value,
                "South" => -latitude.Value,
                _ => null
            };

            StemMetrics.Set(
                StemMetrics.Stem(telemetry, context, nameof(Latitude)),
                signed is null ? null : member,
                signed ?? 0m,
                $"{nameof(Latitude)} (latitudeCategory \"{latitude.LatitudeCategory}\")",
                unmatched);

            next(telemetry);
        }
    }
}
