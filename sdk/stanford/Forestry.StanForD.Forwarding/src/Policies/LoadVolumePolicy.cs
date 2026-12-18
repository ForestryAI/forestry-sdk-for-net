using Forestry.Serialization;
using Forestry.Serialization.Policies;
using Forestry.Serialization.Reading;

namespace Forestry.StanForD.Forwarding.Policies
{
    /// <summary>
    /// A volume never comes out; its value lands in the partial load member its category matches (R46)
    /// </summary>
    /// <param name="unmatched">What happens to a volume matching no member (FR-014)</param>
    internal sealed class LoadVolumePolicy(UnmatchedOccurrence unmatched) : EnumerationPolicy
    {
        /// <summary>
        /// The partial load's members by <c>loadVolumeCategory</c>, from their <see cref="StanForDCategoryAttribute"/>
        /// </summary>
        private static readonly IReadOnlyDictionary<string, string> s_members = StanForDCategoryAttribute.Members<PartialLoad>(nameof(LoadVolume));

        /// <inheritdoc/>
        /// <exception cref="InvalidDataException">Not inside a partial load, an unknown category when configured to fail,
        /// or a category the partial load has already</exception>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            telemetry.Enumerate(false);

            LoadVolume volume = telemetry.Telemetry.AsType<LoadVolume>();
            string occurrence = $"{nameof(LoadVolume)} (loadVolumeCategory \"{volume.LoadVolumeCategory}\")";
            ContextTelemetry partialLoad = ForwardingContext.Enclosing<PartialLoad>(telemetry, context)
                ?? throw new InvalidDataException($"A {occurrence} is not inside a {nameof(PartialLoad)}.");

            if (s_members.TryGetValue(volume.LoadVolumeCategory, out string? member))
            {
                if (partialLoad.IsSet(member))
                {
                    throw new InvalidDataException($"{occurrence} in {ForwardingContext.Describe(partialLoad, context)} sets {member} a second time.");
                }

                partialLoad.Set<decimal?>(member, volume.Value);
            }
            else if (unmatched == UnmatchedOccurrence.Fail)
            {
                throw new InvalidDataException($"{occurrence} in {ForwardingContext.Describe(partialLoad, context)} matches no {nameof(PartialLoad)} member.");
            }

            next(telemetry);
        }
    }
}
