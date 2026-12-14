using Forestry.Serialization;
using Forestry.Serialization.Definitions;
using Forestry.Serialization.Policies;
using Forestry.Serialization.Reading;

namespace Forestry.StanForD.Harvesting.Policies {
    /// <summary>
    /// A longitude never comes out; a stem's is copied onto the stem, positive east of the prime meridian,
    /// negative west. A longitude outside <see cref="StemCoordinates"/> is ignored
    /// </summary>
    /// <param name="unmatched">What happens to a longitude category other than "East" or "West"</param>
    internal sealed class LongitudePolicy(UnmatchedOccurrence unmatched) : EnumerationPolicy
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

            if (StemMetrics.Member(nameof(Longitude), coordinates.Telemetry.AsType<StemCoordinates>()) is not { } member)
            {
                next(telemetry);  // another receiver position, e.g. the crane tip: a stem takes the base machine's
                return;
            }

            Longitude longitude = telemetry.Telemetry.AsType<Longitude>();
            decimal? signed = longitude.LongitudeCategory switch
            {
                "East" => longitude.Value,
                "West" => -longitude.Value,
                _ => null
            };

            StemMetrics.Set(
                StemMetrics.Stem(telemetry, context, nameof(Longitude)),
                signed is null ? null : member,
                signed ?? 0m,
                $"{nameof(Longitude)} (longitudeCategory \"{longitude.LongitudeCategory}\")",
                unmatched);

            next(telemetry);
        }
    }
}
