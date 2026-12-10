using Forestry.Serialization;
using Forestry.Serialization.Policies;
using Forestry.Serialization.Reading;

namespace Forestry.StanForD.Harvesting.Policies {
    /// <summary>
    /// Sets the open <see cref="Stem"/>'s metric members from the wrapper telemetries below it (FR-024)
    /// </summary>
    internal static class StemMetrics
    {
        /// <summary>
        /// The stem member taking a coordinate, <c>StemCoordinates/</c><paramref name="element"/>, of
        /// <paramref name="coordinates"/>' receiver position, from its <see cref="StanForDCategoryAttribute"/>; null
        /// for another position, which is ignored. Without <c>receiverPosition</c> (required by the schema) the
        /// coordinates are taken as the base machine's
        /// </summary>
        public static string? Member(string element, StemCoordinates coordinates) =>
            s_coordinates[element].TryGetValue(coordinates.ReceiverPosition is "" ? "Base machine" : coordinates.ReceiverPosition, out string? member) ? member : null;

        private static readonly Dictionary<string, IReadOnlyDictionary<string, string>> s_coordinates = new(StringComparer.Ordinal)
        {
            [nameof(Latitude)] = StanForDCategoryAttribute.Members<Stem>($"{nameof(StemCoordinates)}/{nameof(Latitude)}"),
            [nameof(Longitude)] = StanForDCategoryAttribute.Members<Stem>($"{nameof(StemCoordinates)}/{nameof(Longitude)}"),
            [nameof(StemCoordinates.Altitude)] = StanForDCategoryAttribute.Members<Stem>($"{nameof(StemCoordinates)}/{nameof(StemCoordinates.Altitude)}"),
        };

        /// <summary>
        /// The <see cref="Stem"/> open around a wrapper telemetry
        /// </summary>
        /// <exception cref="InvalidDataException">The telemetry is not inside a stem</exception>
        public static ContextTelemetry Stem(ContextTelemetry telemetry, DeserializeContext context, string element) =>
            HarvestingContext.Enclosing<Stem>(telemetry, context) ?? throw new InvalidDataException($"A {element} is not inside a Stem.");

        /// <summary>
        /// Sets <paramref name="member"/> on the stem, or handles an unmatched category
        /// </summary>
        /// <param name="stem">The open stem</param>
        /// <param name="member">The matching member, or null when the category matches none</param>
        /// <param name="value"></param>
        /// <param name="occurrence">The element and its category, as named in an error</param>
        /// <param name="unmatched">What happens when <paramref name="member"/> is null</param>
        /// <exception cref="InvalidDataException">No match and <see cref="UnmatchedOccurrence.Fail"/>
        /// (FR-012), or the member is set already</exception>
        public static void Set<TValue>(ContextTelemetry stem, string? member, TValue value, string occurrence, UnmatchedOccurrence unmatched)
        {
            string what = $"Stem {stem.Telemetry.AsType<Stem>().StemKey}";

            if (member is null)
            {
                if (unmatched == UnmatchedOccurrence.Fail)
                {
                    throw new InvalidDataException($"{occurrence} in {what} matches no {nameof(Stem)} member.");
                }

                return;
            }

            if (stem.IsSet(member))
            {
                throw new InvalidDataException($"{occurrence} in {what} sets {member} a second time.");
            }

            stem.Set(member, value);
        }
    }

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

    /// <summary>
    /// A boom positioning never comes out; its angle and extension are copied onto the stem members of its
    /// category
    /// </summary>
    /// <param name="unmatched">What happens to a category other than "Felling" or "Last log cut"</param>
    internal sealed class BoomPositioningPolicy(UnmatchedOccurrence unmatched) : EnumerationPolicy
    {
        private static readonly Dictionary<string, (string Angle, string Extension)> s_members = new(StringComparer.Ordinal)
        {
            ["Felling"] = (nameof(Harvesting.Stem.BoomAngleFelling), nameof(Harvesting.Stem.BoomExtensionFelling)),
            ["Last log cut"] = (nameof(Harvesting.Stem.BoomAngleLastLogCut), nameof(Harvesting.Stem.BoomExtensionLastLogCut)),
        };

        /// <inheritdoc/>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            telemetry.Enumerate(false);

            BoomPositioning positioning = telemetry.Telemetry.AsType<BoomPositioning>();
            ContextTelemetry stem = StemMetrics.Stem(telemetry, context, nameof(BoomPositioning));
            bool found = s_members.TryGetValue(positioning.BoomPositioningCategory, out (string Angle, string Extension) members);
            string occurrence = $"{nameof(BoomPositioning)} (boomPositioningCategory \"{positioning.BoomPositioningCategory}\")";

            if (!found)
            {
                StemMetrics.Set<int>(stem, null, 0, occurrence, unmatched);
            }
            else
            {
                if (telemetry.IsSet(nameof(BoomPositioning.BoomAngle)))
                {
                    StemMetrics.Set(stem, members.Angle, positioning.BoomAngle, occurrence, unmatched);
                }

                if (telemetry.IsSet(nameof(BoomPositioning.BoomExtension)))
                {
                    StemMetrics.Set(stem, members.Extension, positioning.BoomExtension, occurrence, unmatched);
                }
            }

            next(telemetry);
        }
    }

    /// <summary>
    /// A single-tree processed stem's wrapper never comes out; its DBH is copied onto the stem
    /// </summary>
    internal sealed class SingleTreeProcessedStemPolicy : EnumerationPolicy
    {
        /// <inheritdoc/>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            telemetry.Enumerate(false);

            if (telemetry.IsSet(nameof(SingleTreeProcessedStem.DBH)))
            {
                StemMetrics.Stem(telemetry, context, nameof(SingleTreeProcessedStem))
                    .Set(nameof(Harvesting.Stem.DBH), telemetry.Telemetry.AsType<SingleTreeProcessedStem>().DBH);
            }

            next(telemetry);
        }
    }
}
