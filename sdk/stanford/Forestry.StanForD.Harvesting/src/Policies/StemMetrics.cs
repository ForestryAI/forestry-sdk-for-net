using Forestry.Serialization;
using Forestry.Serialization.Definitions;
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
}
